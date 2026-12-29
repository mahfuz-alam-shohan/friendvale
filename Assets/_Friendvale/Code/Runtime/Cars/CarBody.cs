using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Cars
{
    /// <summary>
    /// The weight of a car: four springs that feel the road, tyres that hold until they are asked too much, an engine and brakes.
    /// Works on anything with a collider (streets, kerbs, the flyover, meadows). The driver, a thumb or a program, sets
    /// Gas, Brake and Wheel; everything else follows. While nobody drives it stands parked and costs nothing.
    /// </summary>
    [RequireComponent(typeof(Car))]
    public sealed class CarBody : MonoBehaviour
    {
        const float Weight = 1500f, Sag = 0.14f, Bump = 0.12f, Lift = 0.5f;
        const float Spring = Weight * 9.81f / 4f / Sag, Damper = 2900f;
        const float FrontGrip = 1.12f, RearGrip = 1.28f;
        /// <summary>Cars and what belongs to them; springs must not feel the car they carry.</summary>
        public const int Layer = 2;     // Ignore Raycast
        const int Ground = ~(1 << Layer);

        /// <summary>0 to 1.</summary>
        public float Gas, Brake;
        /// <summary>-1 full left, 1 full right.</summary>
        public float Wheel;

        public Car Car { get; private set; }
        public Rigidbody Rigid { get; private set; }
        /// <summary>Metres a second forwards; below 0 backwards.</summary>
        public float Speed { get; private set; }
        public bool Driven { get; private set; }
        /// <summary>How many wheels touch something.</summary>
        public int Touching { get; private set; }

        readonly float[] road = new float[4], squeezed = new float[4];
        readonly bool[] onRoad = new bool[4];
        float steer, onItsBack;
        bool backwards;

        public static CarBody Make(Car car)
        {
            var b = car.GetComponent<CarBody>();
            if (b == null) b = car.gameObject.AddComponent<CarBody>();
            b.Car = car;
            b.Build();
            return b;
        }

        void Build()
        {
            if (Rigid != null) return;
            gameObject.layer = Layer;
            var box = Car.Model.Box;
            // The body from just above the kerb to the window line, and the cabin above it. Mirrors stay out.
            float width = Car.Model.Axles.x * 2f + 0.22f, low = 0.24f, belt = box.max.y * 0.66f;
            Add(new Vector3(0f, (low + belt) * 0.5f, box.center.z), new Vector3(width, belt - low, box.size.z * 0.97f));
            Add(new Vector3(0f, (belt + box.max.y) * 0.5f, box.center.z - box.size.z * 0.06f), new Vector3(width * 0.74f, box.max.y - belt, box.size.z * 0.44f));
            Rigid = gameObject.AddComponent<Rigidbody>();
            Rigid.mass = Weight;
            Rigid.centerOfMass = new Vector3(0f, 0.42f, (Car.Model.Axles.z + Car.Model.Axles.w) * 0.5f + 0.05f);
            Rigid.linearDamping = 0f;
            Rigid.angularDamping = 0.6f;
            Rigid.isKinematic = true;
        }

        void Add(Vector3 middle, Vector3 size)
        {
            var c = gameObject.AddComponent<BoxCollider>();
            c.center = middle;
            c.size = size;
        }

        /// <summary>Somebody takes the wheel, or lets go of it.</summary>
        public void Drive(bool on)
        {
            if (Driven == on) return;
            Driven = on;
            Gas = Brake = Wheel = 0f;
            Car.Braking = false;
            if (on)
            {
                Rigid.isKinematic = false;
                Rigid.interpolation = RigidbodyInterpolation.Interpolate;
                Rigid.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                for (int i = 0; i < 4; i++) { road[i] = float.NaN; squeezed[i] = Sag; }
            }
        }

        /// <summary>Puts the car somewhere at once, standing still on its wheels.</summary>
        public void Stand(Vector3 place, float turn)
        {
            transform.SetPositionAndRotation(place, Quaternion.Euler(0f, turn, 0f));
            Rigid.position = place;
            Rigid.rotation = transform.rotation;
            if (!Rigid.isKinematic) { Rigid.linearVelocity = Vector3.zero; Rigid.angularVelocity = Vector3.zero; }
            for (int i = 0; i < 4; i++) { road[i] = float.NaN; squeezed[i] = Sag; }
            Car.Drop = Vector4.zero;
        }

        /// <summary>The furthest the front wheels turn at a speed: full lock when parking, small angles when fast, always within what the tyres can hold.</summary>
        public static float MostSteer(float speed, float wheelBase)
        {
            float hold = Mathf.Atan(wheelBase * 8.5f / Mathf.Max(1f, speed * speed)) * Mathf.Rad2Deg;
            return Mathf.Min(35f, hold * 1.25f + 0.8f);
        }

        void FixedUpdate()
        {
            if (Rigid == null || Rigid.isKinematic) return;
            float dt = Time.fixedDeltaTime;
            var axles = Car.Model.Axles;
            float radius = Car.Model.WheelRadius;
            var rot = Rigid.rotation;
            var pos = Rigid.position;
            Vector3 up = rot * Vector3.up, ahead = rot * Vector3.forward;
            Speed = Vector3.Dot(Rigid.linearVelocity, ahead);
            float fast = Mathf.Abs(Speed);

            float want = Wheel * MostSteer(fast, axles.z - axles.w);
            steer = Mathf.MoveTowards(steer, want, (Mathf.Abs(want) < Mathf.Abs(steer) ? 150f : 95f) * dt);

            // One pedal forwards, one that brakes and then goes backwards.
            if (Speed > 0.8f) backwards = false;
            else if (Brake > 0.1f && Speed < 0.5f) backwards = true;
            else if (Gas > 0.1f && Speed > -0.5f) backwards = false;
            float push = backwards ? -Brake : Gas, stop = backwards ? Gas : Brake;
            float top = backwards ? 7f : Car.Kind.topSpeed, most = backwards ? 2.6f : Car.Kind.pull;
            float engine = push * most * Mathf.Clamp01(1f - Mathf.Pow(fast / top, 2f)) * Weight;
            float brakes = stop * Car.Kind.brake * Weight;
            bool rests = Gas < 0.05f && Brake < 0.05f || !Driven;
            if (rests) brakes = Mathf.Max(brakes, (fast < 0.6f || !Driven ? 5f : 0.55f) * Weight);   // rolls out, then stands, on slopes too
            Car.Braking = Driven && stop > 0.05f && fast > 0.3f || Driven && rests && fast < 0.3f;

            Touching = 0;
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                var hub = pos + rot * new Vector3(i % 2 == 0 ? -axles.x : axles.x, axles.y, front ? axles.z : axles.w);
                var from = hub + up * Lift;
                float reach = Lift + radius + Sag, far = reach;
                var normal = Vector3.up;
                bool hit = Physics.Raycast(from, -up, out var h, reach, Ground, QueryTriggerInteraction.Ignore);
                if (hit) { far = h.distance; normal = h.normal; }
                else
                {
                    // Where the ground isn't loaded yet the map itself still knows its height.
                    float land = MapLayout.HeightAt(from.x, from.z);
                    float down = (from.y - land) / Mathf.Max(0.2f, up.y);
                    if (down < reach && down > -3f) { hit = true; far = Mathf.Max(0.05f, down); }
                }
                float squeeze = 0f;
                if (hit)
                {
                    // A round wheel rolls up a kerb; it doesn't jump onto it.
                    float ground = from.y - far;
                    if (!onRoad[i] || float.IsNaN(road[i])) road[i] = ground;
                    road[i] = ground > road[i] ? Mathf.MoveTowards(road[i], ground, Mathf.Max((0.8f + fast * 0.45f) * dt, (ground - road[i]) * 0.25f)) : ground;
                    squeeze = reach - (from.y - road[i]);
                }
                onRoad[i] = hit && squeeze > 0f;
                if (!onRoad[i]) { squeezed[i] = Mathf.MoveTowards(squeezed[i], 0f, 1.5f * dt); road[i] = float.NaN; continue; }
                Touching++;
                squeeze = Mathf.Min(squeeze, Sag + Bump + 0.1f);
                float moving = (squeeze - squeezed[i]) / dt;
                squeezed[i] = squeeze;
                float load = Spring * squeeze + Damper * Mathf.Clamp(moving, -2f, 2f) + Mathf.Max(0f, squeeze - Sag - Bump * 0.8f) * Spring * 5f;
                load = Mathf.Clamp(load, 0f, Weight * 9.81f);

                var touch = hub - up * (radius + Sag - squeeze);
                var way = front ? Quaternion.AngleAxis(steer, up) * ahead : ahead;
                way = Vector3.ProjectOnPlane(way, normal).normalized;
                var side = Vector3.Cross(normal, way);
                var v = Rigid.GetPointVelocity(touch);
                float along = Vector3.Dot(v, way), across = Vector3.Dot(v, side);
                float cancel = Weight * 0.25f / dt;
                float drive = engine * 0.25f - Mathf.Clamp(along * cancel * 0.6f, -brakes * 0.25f, brakes * 0.25f);
                float hold = -across * cancel * 0.35f;
                float limit = load * (front ? FrontGrip : RearGrip);
                float asked = Mathf.Sqrt(drive * drive + hold * hold);
                if (asked > limit) { drive *= limit / asked; hold *= limit / asked; }
                Rigid.AddForceAtPosition(normal * load, touch);
                // Sideways a little higher than the road, so the body leans but never tips over.
                Rigid.AddForceAtPosition(way * drive + side * hold, touch + up * 0.27f);
            }
            Car.Drop = new Vector4(Sag - squeezed[0], Sag - squeezed[1], Sag - squeezed[2], Sag - squeezed[3]);

            // On its roof or side for a moment: back on its wheels.
            onItsBack = up.y < 0.35f && fast < 1.5f ? onItsBack + dt : 0f;
            if (onItsBack > 1.5f) { onItsBack = 0f; Stand(pos + Vector3.up * 0.6f, rot.eulerAngles.y); }

            // Left alone and standing still: parked again, at no cost.
            if (!Driven && fast < 0.05f && Touching == 4 && Rigid.angularVelocity.sqrMagnitude < 0.0004f) { Rigid.isKinematic = true; Speed = 0f; }
        }

        void Update()
        {
            if (Rigid == null || Rigid.isKinematic) return;
            Car.Steer = steer;
            float roll = Speed / Car.Model.WheelRadius * Time.deltaTime;
            Car.FrontRoll += roll;
            Car.RearRoll += roll;
        }
    }
}
