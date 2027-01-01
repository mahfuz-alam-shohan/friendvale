using Friendvale.Cars;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Places
{
    /// <summary>
    /// The car wash. In the hall a bridge with three brushes goes over the car: water and foam, brushes, clear water, warm air. Before the hall
    /// stands a washer with a lance for those who like to do it by hand; it takes the dust off from where its water lands.
    /// </summary>
    public sealed class WashPlace : Place
    {
        const float Whole = 27f, Rest = 4.35f;

        Transform bridge, left, right, top, washer;
        CarBody car;
        float time = -1f, clean, at = Rest, spin, close, low = 2.3f;
        Berth middle;

        public WashPlace(PlotData plot) : base(plot) { }

        protected override ServicePlaces.Spot House => ServicePlaces.WashHouse;
        protected override ServicePlaces.Spot Outside => ServicePlaces.Washer;
        protected override string InsideFile => "carwash";
        protected override Vector3 Room => new Vector3(6.6f, 0.02f, 3.1f);
        protected override string OutsideFile => "carwash_out";
        protected override bool Used => time >= 0f || holding;
        public bool Washing => time >= 0f;

        protected override void Furnish()
        {
            // From well before either door, if it stands in line with it; inside there are walls and guides on both sides anyway.
            var size = new Vector2(ServicePlaces.BayWide * 0.5f, ServicePlaces.BayLong * 0.5f);
            middle = new Berth(Home, new Vector3(0f, 0.02f, 0f), true, size) { From = -11f, To = 11f, Door = 6.6f, Aside = 1.6f, Wider = 0.9f, Turned = 0.7f, NoseFirst = true, Straight = 2.5f };
            // The stop and go lamp on the far wall (tools/art/places.py: carwash_in); a berth's own x looks along -z here, its z along x.
            glow = new Berth.Glow(Home, size, new Vector3(-2.45f, 2.65f, ServicePlaces.WashHalf - LampIn));
            bridge = Piece(inside, "gantry", Home, room, false);
            left = Piece(inside, "brush_side", Home, room, false);
            right = Piece(inside, "brush_side", Home, room, false);
            top = Piece(inside, "brush_top", Home, room, false);
            Set();
        }

        /// <summary>How far before the end of the hall the glass of its lamp is.</summary>
        const float LampIn = 0.46f;

        protected override void Unfurnish() { middle?.Stop(); middle = null; Dim(); bridge = left = right = top = null; }

        protected override void SetOut()
        {
            washer = Piece(outside, "washer", Yard, sunny, true);
            Box(washer, new Vector3(0f, 0.95f, 0f), new Vector3(0.6f, 1.9f, 0.5f));
        }

        protected override void TakeIn() { PutBack(); washer = null; }

        void Set()
        {
            if (bridge == null) return;
            bridge.localPosition = new Vector3(at, 0.02f, 0f);
            bridge.localRotation = Quaternion.Euler(0f, 90f, 0f);
            float z = Mathf.Lerp(1.62f, Side + 0.30f, close);
            left.localPosition = new Vector3(at - 0.1f, 1.08f, z); right.localPosition = new Vector3(at - 0.1f, 1.08f, -z);
            left.localRotation = Quaternion.Euler(0f, spin, 0f); right.localRotation = Quaternion.Euler(0f, -spin, 0f);
            top.localPosition = new Vector3(at + 0.1f, low, 0f);
            top.localRotation = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(spin, 0f, 0f);
        }

        float Side => car != null ? car.Car.Model.Axles.x + 0.12f : 0.95f;

        /// <summary>How high the car is under the top brush.</summary>
        float Under(float x)
        {
            if (car == null) return 1f;
            var box = car.Car.Model.Box;
            // Along the car, its nose positive: over the bonnet, the glass, the roof and down behind it.
            float s = (x - Home.InverseTransformPoint(car.transform.position).x) * Mathf.Sign(Home.InverseTransformDirection(car.transform.forward).x), half = box.extents.z;
            if (Mathf.Abs(s) > half + 0.35f) return 0.75f;
            float roof = box.max.y, hood = box.max.y * 0.66f;
            float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(half * 0.52f, half * 0.12f, s)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-half * 0.98f, -half * 0.45f, s));
            return Mathf.Lerp(hood, roof, up);
        }

        public override int Offer(out string icon, out string words, out float share)
        {
            icon = words = null; share = -1f;
            if (middle != null && middle.Rolling) { icon = "wash"; words = "Rolling in"; share = middle.Share; return 4; }
            if (Washing) { icon = "wash"; words = "Washing"; share = time / Whole; return 4; }
            if (holding) { icon = "stop"; words = "Put it back"; return 6; }
            var mine = Mine;
            if (clean <= 0f && Inside && Slow(mine) && !mine.Damage.Hurt.Wreck && InHall(mine))
            {
                icon = "wash"; words = "Start the wash"; return 5;
            }
            if (washer != null && OnFoot && Flat(places.transform.position, washer.position) < 1.9f) { icon = "hose"; words = "Take the washer"; return 4; }
            return 0;
        }

        /// <summary>In the hall or in line before its door; from there it rolls to the middle by itself.</summary>
        bool InHall(CarBody c) => middle != null && middle.Takes(c) && middle.Clear(c);

        public override bool Tell(out string icon, out string words)
        {
            icon = "wash"; words = null;
            if (!Inside || !Here(Home, 22f, ServicePlaces.WashHouse.Back, out var c)) return false;
            words = c == null ? "Come by car to have it washed" : c.Damage.Hurt.Wreck ? "Mend it at the garage first" : clean > 0f ? "All clean. Drive on out" : InHall(c) ? "Stop here" : "Line up with the door at the side";
            return true;
        }

        public override void Do()
        {
            if (Washing) return;
            if (holding) { PutBack(); return; }
            if (Mine == null) { TakeLance(); return; }
            if (middle == null) return;
            car = Mine;
            time = 0f;
            middle.Begin(car);
        }

        protected override void Step(float dt)
        {
            Hand(dt);
            clean = Mathf.Max(0f, clean - dt);
            Floor(dt);
            if (time < 0f) return;
            if (car == null || Mine != car) { End(); return; }
            // The car rolls to the middle; then the bridge comes.
            if (middle != null && middle.Rolling)
            {
                if (middle.Roll(dt)) Noises.Say("knock_soft", Home.TransformPoint(0f, 0.5f, 0f), 0.6f);
                return;
            }
            time += dt;
            Programme(0f);
            if (time >= Whole) End();
        }

        /// <summary>The place to stop shines on the floor, and the lamp on the wall says go or stop.</summary>
        void Floor(float dt)
        {
            if (glow == null || middle == null) return;
            if (Washing) { glow.Show(middle, 1f, true, middle.Rolling ? -1f : time / Whole, dt, middle.Rolling); return; }
            bool here = Here(Home, 24f, ServicePlaces.WashHouse.Back, out var c) && c != null && !c.Damage.Hurt.Wreck;
            glow.Show(here && clean <= 0f ? middle : null, here ? middle.Heading(c) : 1f, here && InHall(c), -1f, dt);
        }

        /// <summary>Four ways over the car: foam, brushes, water, air.</summary>
        void Programme(float more)
        {
            float dt = more > 0f ? more : Time.deltaTime;
            time += more;
            float t = Mathf.Clamp01((time - 1f) / (Whole - 2f)) * 4f;
            int way = Mathf.Min(3, (int)t);
            float u = Mathf.SmoothStep(0f, 1f, t - way);
            at = Mathf.Lerp(Rest, -Rest, way % 2 == 0 ? u : 1f - u);
            float over = Mathf.Abs(at) < car.Car.Model.Box.extents.z + 0.4f ? 1f : 0f;
            bool brushes = way == 1 || way == 2 && u < 0.5f;
            close = Mathf.MoveTowards(close, brushes && over > 0f ? 1f : 0f, dt * 1.6f);
            low = Mathf.Lerp(low, brushes ? Mathf.Min(2.35f, Under(at) + 0.40f) : 2.35f, 1f - Mathf.Exp(-6f * dt));
            spin += dt * (brushes ? 620f : 0f);
            Set();
            var mid = Home.TransformPoint(new Vector3(at, 1.2f, 0f));
            var across = Home.forward;
            if (over > 0f && way != 1 && way < 3) Noises.Make(Noise.Water, mid, 1f);
            if (brushes) Noises.Make(Noise.Brush, mid, 1f);
            Noises.Make(Noise.Motor, mid, way == 3 ? 0.9f : 0.35f);
            if (over > 0f)
            {
                float wide = Side + 0.45f;
                foreach (float s in new[] { -1f, 1f })
                    for (int i = 0; i < 2; i++)
                    {
                        var nozzle = mid + across * (s * wide) + Vector3.up * (i * 0.75f - 0.5f);
                        if (way == 0) { Puffs.Water(nozzle, -across * (s * 4f) + Vector3.up * 0.3f, 0.12f, 26f, 1.3f); if (Random.value < dt * 16f) Puffs.Burst(Puff.Foam, nozzle - across * (s * 0.35f), Vector3.down * 0.3f, 0.12f, 0.35f, 2); }
                        else if (way == 1) { if (Random.value < dt * 22f) Puffs.Burst(Puff.Foam, nozzle - across * (s * 0.3f), across * (s * 0.8f), 0.25f, 1.1f, 2); }
                        else if (way == 2) Puffs.Water(nozzle, -across * (s * 5f), 0.10f, 38f, 1.2f);
                        else if (Random.value < dt * 5f) Puffs.Burst(Puff.Spray, nozzle - across * (s * 0.4f), Vector3.down * 0.8f, 0.2f, 0.6f, 1);
                    }
                if (way != 3) Puffs.Water(mid + Vector3.up * 1.25f, Vector3.down * 4f, 0.30f, way == 1 ? 14f : 34f, 1.2f);
                if (way < 3) car.Car.Water(3f, dt * (way == 1 ? 0.75f : 0.35f));
            }
            if (way == 3) { var look = car.Car.Look; look.wet = Mathf.MoveTowards(look.wet, 0.25f, dt * 0.14f); look.wetTop = Mathf.MoveTowards(look.wetTop, 0.12f, dt * 0.17f); car.Car.Wear(look); }
        }

        /// <summary>For pictures: the car under the brushes, as the programme is after some seconds.</summary>
        internal void Still(CarBody c, float seconds)
        {
            car = c;
            c.Stand(Home.TransformPoint(new Vector3(0f, 0.02f, 0f)), Home.eulerAngles.y + 90f);
            time = 2f;
            for (; time < seconds;) Programme(0.05f);
        }

        void End()
        {
            middle?.Stop();
            time = -1f; close = 0f; low = 2.35f; at = Rest;
            Set();
            if (car != null)
            {
                var look = car.Car.Look; look.dust = look.dustTop = 0f; car.Car.Wear(look);
                car.Held = false;
                clean = 7f;
                CarPark.Current?.Keep();
            }
            car = null;
        }

        // ---------------------------------------------------------------- by hand

        bool holding;
        Rope rope;
        Transform lance;
        float splash;

        void TakeLance()
        {
            holding = true;
            lance = Piece(outside, "lance", null, sunny, false);
            rope = Rope.Make(sunny, 0.013f, new Color32(20, 20, 22, 255));
            places.Carry(lance);
        }

        void PutBack()
        {
            if (!holding) return;
            holding = false;
            places.Carry(null);
            lance = null;
            if (rope != null) Object.Destroy(rope.gameObject);
            rope = null;
            CarPark.Current?.Keep();
        }

        void Hand(float dt)
        {
            if (!holding) return;
            var eye = Camera.main;
            if (!OnFoot || eye == null || washer == null || Flat(places.transform.position, washer.position) > 11f) { PutBack(); return; }
            if (!Places.Hand(out var hand)) return;
            // Where one looks, water goes; the player turns that way.
            var see = eye.transform.forward;
            Physics.Raycast(eye.transform.position + see * 2.5f, see, out var seen, 16f, ~(1 << LooseThings.Layer), QueryTriggerInteraction.Ignore);
            var aim = seen.collider != null ? seen.point : eye.transform.position + see * 14f;
            var way = (aim - hand).normalized;
            lance.rotation = Quaternion.LookRotation(way);
            var mouth = hand + lance.rotation * new Vector3(0f, 0.07f, 0.84f);
            rope.Hang(washer.TransformPoint(new Vector3(0f, 2.98f, -1.1f)), Vector3.down, hand, Vector3.down * 0.6f - way * 0.4f, 0.25f, washer.position.y);
            Noises.Make(Noise.Water, mouth, 0.7f);
            Puffs.Water(mouth, way * 13f, 0.022f, 95f, 1.1f);
            splash -= dt;
            if (!Physics.Raycast(mouth, way, out var hit, 9f, ~(1 << LooseThings.Layer), QueryTriggerInteraction.Ignore)) return;
            if (splash <= 0f) { splash = 0.07f; Puffs.Burst(Puff.Spray, hit.point + hit.normal * 0.06f, hit.normal * 1.2f, 0.05f, 0.9f, 1); }
            var body = hit.rigidbody != null ? hit.rigidbody.GetComponent<CarBody>() : null;
            if (body == null) return;
            // It runs down from where it lands, so what lies below gets clean too.
            body.Car.Water(body.transform.InverseTransformPoint(hit.point).y + 0.30f, dt * 0.42f);
            body.Used = true;
        }
    }
}
