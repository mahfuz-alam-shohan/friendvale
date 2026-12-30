using System;
using Friendvale.People;

namespace Friendvale.Cars
{
    /// <summary>What one car is like to drive, from Resources/Cars/kinds.json ("drive"). Metres, kilograms, seconds.</summary>
    [Serializable]
    public sealed class CarSetup
    {
        public float weight = 1500f;
        /// <summary>How high the middle of the weight lies. Lower: leans less.</summary>
        public float middle = 0.50f;
        /// <summary>Grip on a dry road, in weights of the car, and how much more the rear has than the front (what keeps it from spinning).</summary>
        public float grip = 1.05f, rearGrip = 1.10f;
        /// <summary>Swings a second of the body on its springs: 1.3 soft, 2 firm. And how much the axles hold the body up in bends, 0 to 1.</summary>
        public float springs = 1.4f, roll = 0.25f;
        /// <summary>Share of the engine that drives the front wheels.</summary>
        public float front = 0.5f;
        /// <summary>Furthest the front wheels turn, degrees, and seconds the wheel takes to follow the thumb.</summary>
        public float lockAngle = 35f, steerTime = 0.13f;
    }

    /// <summary>What a wheel finds under it.</summary>
    public struct Footing
    {
        public bool Hit;
        /// <summary>From the wheel's middle down to the ground, along the car's own down.</summary>
        public float Far;
        public Vec Up;
        /// <summary>1 on a dry road, less on grass; and what the surface takes away from a rolling wheel, as a share of the weight.</summary>
        public float Grip, Drag;
    }

    /// <summary>
    /// How a car moves: springs, dampers, tyres, engine, brakes and a driver's calm hands. Plain C#, so every drive can be tried and
    /// measured without Unity (tools/cars/drive). It is told where the car is and what is under the wheels, and answers with a force and a
    /// turning force; Unity's own physics does the moving, and the bumping into things.
    ///
    /// Tyres: each contact patch is a small spring that is dragged along. Rolling, that gives a side force that grows with the slip
    /// angle and fades gently past its peak; standing, it holds the car on a slope without creeping or trembling.
    /// </summary>
    public sealed class CarDrive
    {
        public const float Gravity = 9.81f;
        /// <summary>How far a spring gives under the resting car (soft ones more), and how far it can give beyond that.</summary>
        public readonly float Droop;
        public const float Bump = 0.10f;
        const float Settle = 0.32f;         // metres a wheel rolls before its side force is there
        const float Peak = 0.125f;          // slip (tangent of the angle) at which a tyre holds most

        /// <summary>0 to 1; Wheel -1 to 1.</summary>
        public float Gas, Brake, Wheel;
        /// <summary>Nobody at the wheel: the handbrake is on.</summary>
        public bool Parked;

        /// <summary>What crashes and an empty tank leave of the engine, 0 to 1.</summary>
        public float Power = 1f;
        /// <summary>For each wheel: how much lower the car stands on it (a flat tyre, none at all), what is left of its grip, and what it holds back.</summary>
        public readonly float[] Low = new float[4], GripLeft = { 1f, 1f, 1f, 1f }, Drags = new float[4];

        public readonly CarSetup Setup;
        public readonly float HalfTrack, FrontZ, RearZ, Radius, Top, Pull, Stop;
        /// <summary>How the weight is spread: turning about x (nodding), y (turning) and z (leaning).</summary>
        public readonly Vec Spread;
        /// <summary>The middle of the weight in the car's own space.</summary>
        public readonly Vec Middle;

        public float Speed { get; private set; }
        public float Steer { get; private set; }                       // front wheels to the right, degrees
        public bool Backwards { get; private set; }
        public int Touching { get; private set; }
        public bool Braking { get; private set; }
        /// <summary>How far each spring is pressed beyond the resting car (below 0: hangs).</summary>
        public readonly float[] Squeeze = new float[4];
        /// <summary>1: this tyre is at its limit; above: it slides.</summary>
        public readonly float[] Slip = new float[4];
        /// <summary>Weight on each wheel, newtons.</summary>
        public readonly float[] Load = new float[4];

        readonly float[] press = new float[4], dx = new float[4], dy = new float[4];
        readonly bool[] was = new bool[4];
        readonly float spring, slow, quick, bar, frontShare;
        float steerSpeed, engine, brakes, still, calm;
        bool stands;                    // it came to rest and waits, on a slope too, until somebody asks for more

        public CarDrive(CarSetup setup, float halfTrack, float frontZ, float rearZ, float radius, float length, float top, float pull, float stop)
        {
            Setup = setup; HalfTrack = halfTrack; FrontZ = frontZ; RearZ = rearZ; Radius = radius; Top = top; Pull = pull; Stop = stop;
            float m = setup.weight, wide = halfTrack * 2f + 0.25f;
            Middle = new Vec(0f, setup.middle, (frontZ + rearZ) * 0.5f + 0.06f);
            Spread = new Vec(m * (length * length + 1.2f) / 12f * 0.85f, m * (length * length + wide * wide) / 12f * 0.9f, m * (wide * wide + 1.3f) / 12f * 1.05f);
            float w = setup.springs * Bend.Tau, corner = m * 0.25f, still2 = 2f * corner * w;
            Droop = Gravity / (w * w);
            spring = corner * w * w;
            slow = still2 * 0.40f;      // while a wheel is pushed up
            quick = still2 * 0.85f;     // while it comes down again: what keeps the body from bouncing
            bar = spring * setup.roll;
            frontShare = (Middle.Z - rearZ) / (frontZ - rearZ);
            Forget();
        }

        /// <summary>Put somewhere new: nothing of the old place is left in springs and tyres.</summary>
        public void Forget()
        {
            for (int i = 0; i < 4; i++) { press[i] = Squeeze[i] = dx[i] = dy[i] = Slip[i] = 0f; was[i] = false; }
            Steer = steerSpeed = engine = brakes = still = calm = Speed = 0f;
            Backwards = false;
            brakes = 6f;
            stands = true;
        }

        /// <summary>Metres a wheel's middle is above the ground on the resting car.</summary>
        public float Reach => Radius + Droop;

        /// <summary>The furthest the front wheels turn at a speed: all the way when parking, small angles when fast, a little more than the tyres can use.</summary>
        public static float MostSteer(float speed, float wheelBase, float most = 35f, float grip = 1.05f)
        {
            float bend = (float)(Math.Atan(wheelBase * grip * Gravity * 0.92f / Math.Max(1f, speed * speed)) * 57.29578);
            return Math.Min(most, bend + 3.2f);
        }

        /// <summary>
        /// One step. `turned` turns the car's directions into the world's, `speed` and `turning` are those of the middle of the weight in the
        /// world, `under` what is below each wheel (front left, front right, rear left, rear right). Force and turning force come back.
        /// </summary>
        public void Step(float dt, in Turn turned, in Vec speed, in Vec turning, Footing[] under, out Vec force, out Vec twist)
        {
            var back = turned.Back;
            Vec v = back * speed, w = back * turning;          // in the car's own directions
            float m = Setup.weight;
            Speed = v.Z;
            float fast = Math.Abs(v.Z);
            Hands(dt, v, w, fast);
            Feet(dt, fast, out float push, out float hold);

            force = twist = default;
            float air = 0.42f * (float)Math.Sqrt(v.X * v.X + v.Z * v.Z);
            force += new Vec(-v.X * air * 2f, 0f, -v.Z * air);
            Touching = 0;
            for (int i = 0; i < 4; i++)
            {
                ref var u = ref under[i];
                float p = u.Hit ? Reach - Low[i] - u.Far : -1f;           // how far the spring is pressed, 0 where it just touches
                if (!u.Hit || p <= 0f) { press[i] = -1f; continue; }
                press[i] = Math.Min(p, Droop + Bump + 0.12f);
                Touching++;
            }
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2, left = (i & 1) == 0;
                if (press[i] < 0f)
                {
                    Squeeze[i] = Math.Max(-Droop, Squeeze[i] - 1.6f * dt);
                    dx[i] = dy[i] = Slip[i] = Load[i] = 0f; was[i] = false;
                    continue;
                }
                ref var u = ref under[i];
                float now = press[i] - Droop, other = press[i ^ 1] < 0f ? -Droop : press[i ^ 1] - Droop;
                float moving = was[i] ? (now - Squeeze[i]) / dt : 0f;
                Squeeze[i] = now;
                was[i] = true;
                var rest = m * Gravity * (front ? frontShare : 1f - frontShare) * 0.5f;
                float load = rest * (1f + now / Droop);
                load += Bend.Clamp(moving, -2.5f, 0.75f) * (moving > 0f ? slow : quick) + (now - other) * bar * 0.5f;
                float deep = now - Bump * 0.6f;
                if (deep > 0f) load += deep * spring * (2f + deep * 60f) * (moving < 0f ? 0.35f : 1f) + Bend.Clamp(moving, 0f, 3f) * slow * Bend.Clamp01(deep * 30f);   // the rubber stop gives back a third
                load = Bend.Clamp(load, 0f, m * Gravity * 1.6f);
                Load[i] = load;

                // Along and across the wheel, on the ground it stands on.
                var arm = new Vec(left ? -HalfTrack : HalfTrack, Radius - u.Far, front ? FrontZ : RearZ) - Middle;
                var up = (back * u.Up).Unit;
                float a = front ? Steer * 0.01745329f : 0f;
                var ahead = new Vec((float)Math.Sin(a), 0f, (float)Math.Cos(a));
                ahead = (ahead - up * Vec.Dot(ahead, up)).Unit;
                var side = Vec.Cross(up, ahead);
                var at = v + Vec.Cross(w, arm);
                float along = Vec.Dot(at, ahead), across = Vec.Dot(at, side);

                float most = load * Setup.grip * (front ? 1f : Setup.rearGrip) * u.Grip * GripLeft[i];
                float share = front ? Setup.front : 1f - Setup.front;
                Tyre(i, dt, along, across, most, push * share * 0.5f, hold * (front ? 0.62f : 0.38f) * 0.5f + load * (u.Drag + Drags[i]), m * 0.25f, out float fx, out float fy);
                var f = up * load + ahead * fx + side * fy;
                force += f;
                // The body is held a little above the road (its suspension's own middle), so it leans as a car does and not as a boat.
                twist += Vec.Cross(arm, up * load) + Vec.Cross(arm + new Vec(0f, Middle.Y * 0.18f, 0f), ahead * fx + side * fy);
            }
            twist += Calm(dt, v, w);
            force = turned * force;
            twist = turned * twist;
        }

        /// <summary>
        /// The driver's hands. The wheels follow the thumb as a heavy thing on a soft spring does, without a jerk at either end; the faster, the
        /// smaller the angles. When the tail steps out, the hands turn into it by themselves, as any practised driver's do.
        /// </summary>
        void Hands(float dt, in Vec v, in Vec w, float fast)
        {
            float most = MostSteer(fast, FrontZ - RearZ, Setup.lockAngle, Setup.grip);
            float want = Bend.Clamp(Wheel, -1f, 1f) * most;
            if (v.Z > 5f && Touching > 0)
            {
                float drift = (float)Math.Atan2(v.X - w.Y * (Middle.Z - RearZ), v.Z) * 57.29578f, much = Math.Abs(drift) - 4f;
                if (much > 0f) want = Bend.Clamp(want + Math.Sign(drift) * Math.Min(much, 25f) * 0.9f, -Setup.lockAngle, Setup.lockAngle);
            }
            // A damped spring: it neither overshoots nor stops dead. Slower at speed, quicker back to straight.
            float time = Setup.steerTime * (1f + 0.35f * Bend.Clamp01(fast / 30f)) * (Math.Abs(want) < Math.Abs(Steer) ? 0.8f : 1f);
            float k = 2f / time, x = k * dt, fade = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x);
            float gap = Steer - want, step = (steerSpeed + k * gap) * dt;
            steerSpeed = (steerSpeed - k * step) * fade;
            Steer = want + (gap + step) * fade;
        }

        /// <summary>
        /// The pedals: one goes, one stops and, once the car stands, goes backwards. The engine takes a moment to answer; brakes bite softly
        /// and let go softly just before the car stands, so nobody nods.
        /// </summary>
        void Feet(float dt, float fast, out float push, out float hold)
        {
            still = fast < 0.4f ? still + dt : 0f;
            if (Speed > 0.8f) Backwards = false;
            else if (Brake > 0.1f && Gas < 0.1f && still > 0.18f) Backwards = true;
            else if (Gas > 0.1f && Speed > -0.4f) Backwards = false;
            float go = Backwards ? Brake : Gas, stop = Backwards ? Gas : Brake;
            if (Parked) { go = 0f; stop = 0f; }
            if (go > 0.05f || fast > 2.5f) stands = false; else if (fast < 0.4f) stands = true;
            engine += (go - engine) * (1f - (float)Math.Exp(-dt / (go > engine ? 0.16f : 0.07f)));
            float top = Backwards ? 8f : Top, pull = Backwards ? 2.8f : Pull, share = Bend.Clamp01(1f - fast * fast / (top * top));
            push = engine * Power * pull * share * Setup.weight * (Backwards ? -1f : 1f);

            float want = stop * Stop;
            Braking = !Parked && (stop > 0.05f && fast > 0.3f || go < 0.05f && fast < 0.3f);
            float rests = fast < 0.08f ? 6f : 2.8f;
            if (Parked) want = stands ? rests : 4f;
            else if (go < 0.05f) want = Math.Max(want, stands ? rests : 0.5f + 0.012f * fast);     // rolls out on the engine, then stands
            if (stop > 0.05f && fast < 3f && (!stands || fast > 0.08f)) want = Math.Min(want, 2.2f + 2.4f * fast);
            if (go > 0.05f) want = stop * Stop;
            brakes = want > brakes ? Math.Min(want, brakes + 48f * dt) : brakes + (want - brakes) * (1f - (float)Math.Exp(-dt / 0.05f));
            hold = brakes * Setup.weight;
        }

        void Tyre(int i, float dt, float along, float across, float most, float push, float hold, float mass, out float fx, out float fy)
        {
            if (most < 1f) { fx = fy = dx[i] = dy[i] = 0f; Slip[i] = 0f; return; }
            // The patch is dragged sideways by the slip and rolls out of it again as the wheel turns.
            float stiff = most / (Settle * Peak), rolls = Math.Abs(along) / Settle;
            dy[i] = (dy[i] - across * dt) / (1f + rolls * dt);
            const float give = Settle * Peak * 3.2f;
            dy[i] = Bend.Clamp(dy[i], -give, give);
            // Brakes hold the wheel still against its own patch; rolling freely it doesn't care.
            float grab = Math.Min(hold, most) / stiff;
            dx[i] = Bend.Clamp(dx[i] - along * dt, -grab, grab);
            float bite = stiff * dx[i];
            // The damping keeps a standing car from swinging on its patches. It never pushes harder than it takes to stop.
            float slowly = 1f - Bend.Clamp01(Math.Abs(along) / 4f), stopIt = mass / dt * 0.35f;
            float ease = Math.Min(2f * (float)Math.Sqrt(stiff * mass) * 0.7f, stopIt);
            fy = stiff * dy[i] - across * ease * slowly;
            float most2 = Math.Abs(bite) > 0f ? Math.Max(Math.Abs(bite), Math.Min(hold, most)) : Math.Min(hold, most);
            bite = Bend.Clamp(bite - along * ease * slowly * (hold > 1f ? 1f : 0f), -most2, most2);
            fx = push + bite;
            // Traction and brakes leave the tyre something to steer with.
            fx = Bend.Clamp(fx, -most * 0.94f, most * 0.90f);
            float x = fx / most, y = fy / most, asked = (float)Math.Sqrt(x * x + y * y);
            Slip[i] = asked;
            if (asked > 1e-4f)
            {
                float gives = Hold(asked) / asked;
                fx *= gives; fy *= gives;
            }
        }

        /// <summary>What a tyre gives of what it is asked: nearly all at first, most at 1.35, and a little less the further it slides. No edge anywhere.</summary>
        public static float Hold(float asked)
        {
            if (asked < 0.55f) return asked;
            if (asked < 1.45f) { float t = (asked - 0.55f) / 0.9f; return 0.55f + 0.9f * (t - 0.5f * t * t); }   // bends over to a flat top at 1.0
            return 1f - 0.12f * Bend.Smooth((asked - 1.45f) / 2f);
        }

        /// <summary>Holds the turning back when the car turns faster than its front wheels ask: no spin comes from nothing.</summary>
        Vec Calm(float dt, in Vec v, in Vec w)
        {
            if (Touching < 3 || v.Z < 6f) { calm = 0f; return default; }
            float asks = v.Z * (float)Math.Tan(Steer * 0.01745329f) / (FrontZ - RearZ), hold = Setup.grip * Gravity / v.Z;
            asks = Bend.Clamp(asks, -hold, hold);
            float over = w.Y - asks, much = Math.Abs(over) - 0.03f;
            float want = much > 0f ? -Math.Sign(over) * Math.Min(much, 1f) * Spread.Y * 6f : 0f;
            calm += (want - calm) * (1f - (float)Math.Exp(-dt / 0.05f));
            return new Vec(0f, calm, 0f);
        }
    }
}
