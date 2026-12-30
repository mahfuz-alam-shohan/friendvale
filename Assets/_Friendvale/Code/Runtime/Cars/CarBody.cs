using System.Collections.Generic;
using Friendvale.People;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Cars
{
    public enum CarSide { Front, Rear, Left, Right, Roof }

    /// <summary>One knock: where on the car, from which side and how hard. What damage and repair will go by.</summary>
    public readonly struct Crash
    {
        /// <summary>In the world, and in the car's own space (metres from its middle on the ground: x right, y up, z forward).</summary>
        public readonly Vector3 At, OnCar;
        /// <summary>Metres a second, straight into it.</summary>
        public readonly float Fast;
        public readonly CarSide Side;
        /// <summary>Only a bin, a cone, a sign or a ball.</summary>
        public readonly bool Light;

        /// <summary>Which way it went into the car, in the car's own space, and half as wide as what it met.</summary>
        public readonly Vector3 Into;
        public readonly float Wide;

        public Crash(CarBody car, Vector3 at, float fast, bool light, Vector3 into = default, float wide = 0.3f)
        {
            At = at; Fast = fast; Light = light; Wide = wide;
            Into = car.transform.InverseTransformDirection(into);
            OnCar = car.transform.InverseTransformPoint(at);
            var box = car.Car.Model.Box;
            float x = (OnCar.x - box.center.x) / box.extents.x, y = (OnCar.y - box.center.y) / box.extents.y, z = (OnCar.z - box.center.z) / box.extents.z;
            Side = y > 0.8f && Mathf.Abs(z) < 0.6f ? CarSide.Roof : Mathf.Abs(z) >= Mathf.Abs(x) ? (z > 0f ? CarSide.Front : CarSide.Rear) : x > 0f ? CarSide.Right : CarSide.Left;
        }
    }

    /// <summary>
    /// A car as a thing with weight in the world. CarDrive works out what springs, tyres, engine and brakes do; this class looks for the
    /// ground under the wheels, hands the forces to Unity and lets it do the bumping into things. Works on anything with a collider
    /// (streets, kerbs, the flyover, meadows). The driver, a thumb or a program, sets Gas, Brake and Wheel. While nobody drives, the car
    /// stands parked and costs nothing; bumped hard enough it gives way and parks again.
    /// </summary>
    [RequireComponent(typeof(Car))]
    public sealed partial class CarBody : MonoBehaviour
    {
        /// <summary>Cars and what belongs to them; springs must not feel the car they carry.</summary>
        public const int Layer = 2;     // Ignore Raycast
        /// <summary>What a car stands on: not itself, not a bin it runs over.</summary>
        public const int Ground = ~(1 << Layer | 1 << LooseThings.Layer);
        const float Lift = 0.5f;        // rays start this far above the wheel's middle
        const float Ahead = 0.24f;      // a round wheel meets a kerb this far before its middle does
        const float Step = 0.24f;       // higher things aren't climbed, the body runs into them

        /// <summary>0 to 1.</summary>
        public float Gas, Brake;
        /// <summary>-1 full left, 1 full right.</summary>
        public float Wheel;

        public Car Car { get; private set; }
        public Rigidbody Rigid { get; private set; }
        public CarDrive Motion { get; private set; }
        /// <summary>Metres a second forwards; below 0 backwards.</summary>
        public float Speed => Followed ? pace : Rigid == null || Rigid.isKinematic ? 0f : Motion.Speed;
        public bool Driven { get; private set; }
        /// <summary>The car's own number in the town (parked.json), 0 for none; and whether anybody drove it since it was put there.</summary>
        public int Number;
        public bool Used { get; internal set; }
        /// <summary>Something else moves it: the lift, the wash. It has no weight of its own meanwhile.</summary>
        public bool Held
        {
            get => held;
            set
            {
                if (held == value) return;
                held = value;
                Rigid.isKinematic = true;
                Rigid.interpolation = RigidbodyInterpolation.None;
                Motion.Forget();
                if (!held && (Driven || Damage.Hurt.wheels != 0)) Wake();
            }
        }
        bool held;
        /// <summary>How hard it pulls away (above 0) or brakes, m/s², softly followed. Worked out in the physics' own even steps, so it never trembles.</summary>
        public float Pull { get; private set; }
        /// <summary>How many wheels touch something.</summary>
        public int Touching => Followed ? 4 : Motion.Touching;
        /// <summary>Told when the car runs into something, or something into it.</summary>
        public event System.Action<Crash> Hit;
        /// <summary>What is broken on it.</summary>
        public CarDamage Damage { get; private set; }

        readonly Footing[] under = new Footing[4];
        readonly float[] road = new float[4];
        float onItsBack, before;
        static PhysicsMaterial metal;
        static readonly Dictionary<Collider, bool> soft = new Dictionary<Collider, bool>();
        static CarBody moving;          // the car somebody drives; those near it stand on real springs, so they give way when it hits them

        public static CarBody Make(Car car)
        {
            var b = car.GetComponent<CarBody>();
            if (b == null) b = car.gameObject.AddComponent<CarBody>();
            b.Car = car;
            b.Build();
            b.Damage = CarDamage.Make(b);
            return b;
        }

        void Build()
        {
            if (Rigid != null) return;
            gameObject.layer = Layer;
            var model = Car.Model;
            var kind = Car.Kind;
            var box = model.Box;
            Motion = new CarDrive(kind.drive ?? new CarSetup(), model.Axles.x, model.Axles.z, model.Axles.w, model.WheelRadius, box.size.z, kind.topSpeed, kind.pull, kind.brake);
            // Two boxes: the body from just above a kerb to the window line, a little shorter at the corners, and the cabin above it. Mirrors stay out.
            if (metal == null) metal = new PhysicsMaterial("Car") { dynamicFriction = 0.22f, staticFriction = 0.22f, bounciness = 0.12f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Maximum };
            float width = model.Axles.x * 2f + 0.22f, low = 0.27f, belt = box.max.y * 0.66f;
            Add(new Vector3(0f, (low + belt) * 0.5f, box.center.z), new Vector3(width, belt - low, box.size.z * 0.86f));
            Add(new Vector3(0f, (low + 0.06f + belt) * 0.5f, box.center.z), new Vector3(width * 0.80f, belt - low - 0.06f, box.size.z * 0.97f));
            Add(new Vector3(0f, (belt + box.max.y) * 0.5f, box.center.z - box.size.z * 0.06f), new Vector3(width * 0.74f, box.max.y - belt, box.size.z * 0.44f));
            Rigid = gameObject.AddComponent<Rigidbody>();
            Rigid.mass = Motion.Setup.weight;
            Rigid.centerOfMass = To(Motion.Middle);
            Rigid.inertiaTensor = To(Motion.Spread);
            Rigid.inertiaTensorRotation = Quaternion.identity;
            Rigid.linearDamping = 0f;
            Rigid.angularDamping = 0.05f;
            Rigid.maxDepenetrationVelocity = 3f;        // pushed out of a wall, never shot out of it
            Rigid.solverIterations = 10;
            Rigid.isKinematic = true;
        }

        void Add(Vector3 middle, Vector3 size)
        {
            var c = gameObject.AddComponent<BoxCollider>();
            c.center = middle;
            c.size = size;
            c.sharedMaterial = metal;
        }

        static Vector3 To(in Vec v) => new Vector3(v.X, v.Y, v.Z);
        static Vec Of(Vector3 v) => new Vec(v.x, v.y, v.z);

        /// <summary>Somebody takes the wheel, or lets go of it.</summary>
        public void Drive(bool on)
        {
            if (Driven == on) return;
            if (on) Unfollow(false);
            Driven = on;
            Gas = Brake = Wheel = 0f;
            Car.Braking = false;
            if (on && Rigid.isKinematic) Wake();
            if (on) Used = true;
            if (on) moving = this; else if (moving == this) moving = null;
            Motion.Parked = !on;
        }

        internal void Wake()
        {
            if (held || Followed || sliding) return;
            Rigid.isKinematic = false;
            Rigid.interpolation = RigidbodyInterpolation.Interpolate;
            Rigid.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Motion.Forget();
            Motion.Parked = !Driven;
            for (int i = 0; i < 4; i++) road[i] = float.NaN;
        }

        /// <summary>Puts the car somewhere at once, standing still on its wheels.</summary>
        public void Stand(Vector3 place, float turn)
        {
            sliding = false;
            transform.SetPositionAndRotation(place, Quaternion.Euler(0f, turn, 0f));
            Rigid.position = place;
            Rigid.rotation = transform.rotation;
            if (!Rigid.isKinematic) { Rigid.linearVelocity = Vector3.zero; Rigid.angularVelocity = Vector3.zero; }
            Motion.Forget();
            Pull = before = 0f;
            for (int i = 0; i < 4; i++) road[i] = float.NaN;
            Car.Drop = Vector4.zero;
        }

        /// <summary>The furthest the front wheels turn at a speed: full lock when parking, small angles when fast.</summary>
        public static float MostSteer(float speed, float wheelBase) => CarDrive.MostSteer(speed, wheelBase);

        void FixedUpdate()
        {
            if (Rigid == null || held || Followed || sliding) return;
            bool near = false;
            if (moving != null && moving != this)
            {
                float reach = 7f + moving.Rigid.linearVelocity.magnitude * 0.35f;
                near = (moving.Rigid.position - transform.position).sqrMagnitude < reach * reach;
            }
            if (Rigid.isKinematic) { if (!near) return; Wake(); }
            float dt = Time.fixedDeltaTime;
            Gather(dt);
            Burn(dt);
            var rot = Rigid.rotation;
            var pos = Rigid.position;
            var speed = Rigid.linearVelocity;
            Motion.Gas = Gas; Motion.Brake = Brake; Motion.Wheel = Wheel;
            Feel(dt, pos, rot, Vector3.Dot(speed, rot * Vector3.forward));
            Motion.Step(dt, new Turn(rot.x, rot.y, rot.z, rot.w), Of(speed), Of(Rigid.angularVelocity), under, out var force, out var twist);
            Rigid.AddForce(To(force));
            Rigid.AddTorque(To(twist));
            // The world's edge holds a car like deep sand, before its wheels are over it.
            float outX = speed.x - PlayerController.Inside(pos.x, speed.x), outZ = speed.z - PlayerController.Inside(pos.z, speed.z);
            if (outX != 0f || outZ != 0f) Rigid.AddForce(new Vector3(-outX, 0f, -outZ) * Mathf.Min(1f, 8f * dt), ForceMode.VelocityChange);
            Pull = Mathf.Lerp(Pull, Mathf.Clamp((Motion.Speed - before) / dt, -12f, 8f), 1f - Mathf.Exp(-6f * dt));
            before = Motion.Speed;
            Car.Braking = Motion.Braking;
            var s = Motion.Squeeze;
            Car.Drop = new Vector4(-s[0], -s[1], -s[2], -s[3]);

            // On its roof or side for a moment: back on its wheels.
            float up = (rot * Vector3.up).y, fast = speed.magnitude;
            onItsBack = up < 0.35f && fast < 1.5f ? onItsBack + dt : 0f;
            if (onItsBack > 1.5f) { onItsBack = 0f; Stand(pos + Vector3.up * 0.4f, rot.eulerAngles.y); }

            // Left alone and standing still: parked again, at no cost.
            if (!Driven && !near && fast < 0.04f && Motion.Touching >= 3 && Rigid.angularVelocity.sqrMagnitude < 0.0004f) Rigid.isKinematic = true;
        }

        float dusty;

        /// <summary>Dust settles as the car goes: slowly on streets, soon on earth and grass.</summary>
        void Gather(float dt)
        {
            if (Motion.Touching == 0) return;
            var on = CarKinds.Dusting;
            float drag = under[2].Hit ? under[2].Drag : 0f;       // a rear wheel's ground
            dusty += Mathf.Abs(Motion.Speed) * dt / Mathf.Max(1f, drag > 0.05f ? on.grass : drag > 0f ? on.earth : on.road);
            if (dusty < 0.004f) return;                              // one step of the byte it is sent in
            var look = Car.Look;
            look.dust = Mathf.Min(1f, look.dust + dusty * 1.4f);          // the wheels throw it at the doors first
            look.dustTop = Mathf.Min(1f, look.dustTop + dusty);
            dusty = 0f;
            Car.Wear(look);
        }

        float used;

        /// <summary>Petrol runs down with every metre, more under full gas, and a little while the engine only turns.</summary>
        void Burn(float dt)
        {
            if (!Driven) return;
            var look = Car.Look;
            if (look.fuel <= 0f) { Damage.Dry = true; return; }
            Damage.Dry = false;
            used += (Mathf.Abs(Motion.Speed) * (0.65f + 0.7f * Gas) + 1.2f) * dt / Mathf.Max(1000f, Car.Kind.range);
            if (used < 0.002f) return;
            look.fuel = Mathf.Max(0f, look.fuel - used);
            used = 0f;
            Car.Wear(look);
        }

        /// <summary>What is under each wheel. A second look a little ahead lets a round wheel roll up a kerb and down again, instead of jumping.</summary>
        void Feel(float dt, Vector3 pos, Quaternion rot, float forwards)
        {
            var axles = Car.Model.Axles;
            Vector3 up = rot * Vector3.up, look = rot * Vector3.forward * (forwards < 0f ? -Ahead : Ahead);
            float reach = Motion.Reach, len = Lift + reach + 0.05f, steep = Mathf.Max(0.2f, up.y), climb = (0.35f + Mathf.Abs(forwards) * 0.5f) * dt;
            for (int i = 0; i < 4; i++)
            {
                var hub = pos + rot * new Vector3((i & 1) == 0 ? -axles.x : axles.x, axles.y, i < 2 ? axles.z : axles.w);
                var from = hub + up * Lift;
                float far = float.MaxValue, grip = 1f, drag = 0f;
                var normal = Vector3.up;
                bool hit = Physics.Raycast(from, -up, out var h, len, Ground, QueryTriggerInteraction.Ignore);
                if (hit)
                {
                    far = h.distance; normal = h.normal;
                    if (Soft(h.collider)) Meadow(h.point, ref far, ref grip, ref drag);
                }
                else
                {
                    // Where the ground isn't loaded yet, or a corner came through it, the map itself still knows its height.
                    float land = MapLayout.HeightAt(from.x, from.z), down = (from.y - land) / steep;
                    if (down < len && down > -3f) { hit = true; far = Mathf.Max(0.05f, down); }
                }
                if (!hit) { under[i].Hit = false; road[i] = float.NaN; continue; }
                float ground = from.y - far * steep;
                if (Physics.Raycast(from + look, -up, out var a, len, Ground, QueryTriggerInteraction.Ignore))
                {
                    float higher = from.y - a.distance * steep - ground;     // beyond the car's own slope
                    if (higher > 0.03f && higher < Step) ground += higher;
                }
                // Up and down edges at the pace a round wheel does. Slopes are slower than that and pass unchanged.
                road[i] = float.IsNaN(road[i]) ? ground : Mathf.MoveTowards(road[i], ground, climb + (ground < road[i] ? 1.2f * dt : 0f));
                under[i] = new Footing { Hit = true, Far = (from.y - road[i]) / steep - Lift, Up = Of(normal.y > 0.55f ? normal : Vector3.up), Grip = grip, Drag = drag };
            }
        }

        /// <summary>True for the land itself; streets, squares and bridges are their own things.</summary>
        static bool Soft(Collider c)
        {
            if (soft.TryGetValue(c, out bool is_)) return is_;
            if (soft.Count > 400) soft.Clear();
            string n = c.name;
            return soft[c] = n.StartsWith("Land ") || n.StartsWith("Floor ");
        }

        /// <summary>Grass: less grip, it holds the wheels back, and it is never quite even. Country roads are painted on the land and drive like roads.</summary>
        static void Meadow(Vector3 at, ref float far, ref float grip, ref float drag)
        {
            var map = MapLayout.Current;
            if (map != null)
                foreach (var r in map.roads)
                {
                    if (!r.built || r.kind == "flyover") continue;
                    float half = r.width * 0.5f;
                    if (MapLayout.NearestOnRoad(r, at.x, at.z, half, out _, out _) >= half) continue;
                    if (r.kind != "lane") return;
                    grip = 0.85f; drag = 0.02f;     // trodden earth
                    far -= 0.004f * Mathf.Sin(at.x * 4.3f + at.z) * Mathf.Sin(at.z * 5.1f);
                    return;
                }
            grip = 0.62f; drag = 0.07f;
            far -= 0.007f * Mathf.Sin(at.x * 4.3f + at.z) * Mathf.Sin(at.z * 5.1f - at.x * 0.7f);
        }

        void OnCollisionEnter(Collision c)
        {
            if (c.contactCount == 0 || Followed) return;       // what happens to a friend's car, their phone says
            var first = c.GetContact(0);
            var meets = c.relativeVelocity;
            if (c.rigidbody != null && c.rigidbody.TryGetComponent<CarBody>(out var other) && other.Followed) meets += other.Going;      // Unity thinks it stands
            float into = Mathf.Abs(Vector3.Dot(meets, first.normal));
            if (into <= 0.8f) return;
            // Its middle, and how far apart the outermost places lie: a wall is wide, a post is narrow.
            Vector3 low = first.point, high = low;
            for (int i = 1; i < c.contactCount; i++) { var p = c.GetContact(i).point; low = Vector3.Min(low, p); high = Vector3.Max(high, p); }
            Hit?.Invoke(new Crash(this, (low + high) * 0.5f, into, c.gameObject.layer == LooseThings.Layer, first.normal, 0.17f + Flat(high - low) * 0.5f));
        }

        static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

        void Update()
        {
            if (sliding) SlideOn();
            if (Rigid == null || Rigid.isKinematic) return;
            Car.Steer = Motion.Steer;
            float roll = Motion.Speed / Car.Model.WheelRadius * Time.deltaTime;
            Car.FrontRoll += roll;
            Car.RearRoll += roll;
        }
    }
}
