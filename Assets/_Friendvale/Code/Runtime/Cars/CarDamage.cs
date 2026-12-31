using System.Collections.Generic;
using Friendvale.People;
using UnityEngine;

namespace Friendvale.Cars
{
    /// <summary>
    /// What crashes leave on one car: the bent shape, the parts that fall off, tyres and engine that give up, steam, smoke and fire. A whole
    /// car does nothing here. CarHurt holds the facts, CarDents makes the shape from them, the garage mends them.
    /// </summary>
    public sealed class CarDamage : MonoBehaviour
    {
        public CarHurt Hurt { get; private set; } = new CarHurt();
        /// <summary>The tank is empty.</summary>
        public bool Dry { get => dry; set { if (dry == value) return; dry = value; Tell(); } }
        /// <summary>It burns; seconds since it began.</summary>
        public float Burning { get; private set; } = -1f;
        /// <summary>Its new shape is still being worked out.</summary>
        public bool Busy => making != null || again;
        /// <summary>It goes nowhere by itself any more.</summary>
        public bool Stuck => Hurt.Wreck || dry;
        /// <summary>Told when something about the damage changed.</summary>
        public event System.Action Changed;

        const float Burns = 34f;        // seconds from the first flame to the last

        CarBody body;
        Car car;
        CarShape.Making making;
        bool again, dry;
        float last = -10f, lastFast, puff, burnTell;
        string rims = "";

        static readonly Queue<LostPart> parts = new Queue<LostPart>();
        const int MostParts = 10;

        internal static CarDamage Make(CarBody b)
        {
            var d = b.GetComponent<CarDamage>();
            if (d == null) d = b.gameObject.AddComponent<CarDamage>();
            if (d.body != null) return d;
            d.body = b; d.car = b.Car;
            b.Hit += d.Crash;
            d.rims = b.Car.Look.rims ?? "";
            if (d.rims != "") d.Shape();
            return d;
        }

        /// <summary>As it was saved, or as a friend's phone says it is.</summary>
        public void Set(CarHurt hurt)
        {
            Hurt = hurt.Copy();
            if (Hurt.burnt > 0f && Hurt.burnt < 1f) Hurt.burnt = 1f;
            Burning = -1f;
            Tell();
            Shape();
        }

        /// <summary>
        /// A friend's phone says how it is by now. What is new breaks here as it broke there: glass, parts, flames. burning: seconds since
        /// it caught fire, below 0 when it doesn't burn.
        /// </summary>
        public void Follow(CarHurt now, float burning)
        {
            var before = Hurt;
            Hurt = now.Copy();
            bool burns = burning >= 0f && burning < Burns;
            if (!burns) { Burning = -1f; if (Hurt.burnt > 0f && Hurt.burnt < 1f) Hurt.burnt = 1f; }
            else if (Burning < 0f || Mathf.Abs(Burning - burning) > 4f) Burning = burning;
            float deeper = 0f; Dent worst = default;
            foreach (var d in Hurt.dents)
            {
                float was = 0f;
                foreach (var o in before.dents) if ((o.at - d.at).sqrMagnitude < 0.04f) was = Mathf.Max(was, o.deep);
                if (d.deep - was > deeper) { deeper = d.deep - was; worst = d; }
            }
            if (deeper > 0.02f)
            {
                last = Time.time;
                bool end = Mathf.Abs(worst.into.z) > 0.7f;
                body.Felt(new Crash(body, transform.TransformPoint(worst.at), 3f + deeper / (end ? 0.029f : 0.017f), false, transform.TransformDirection(worst.into), worst.wide));
            }
            Glass(before);
            Tell();
            var lost = new List<Sheet>();
            for (int i = 1; i < 16; i++) if ((Hurt.gone >> i & 1) != 0 && (before.gone >> i & 1) == 0) lost.Add((Sheet)i);
            if (deeper > 0.02f && (lost.Count > 0 || Hurt.wheels >> 4 != before.wheels >> 4)) Fall(before, lost.ToArray());
            Shape();
        }

        /// <summary>The garage mends a part (Hurt.Part tells which are broken).</summary>
        public void Mend(int part)
        {
            Hurt.Mend(part);
            Burning = -1f;
            Tell();
            Shape();
        }

        /// <summary>Another car's wheels, or its own again (null or empty).</summary>
        public void Wheels(string kind)
        {
            var look = car.Look;
            look.rims = kind == car.Kind.id ? "" : kind ?? "";
            car.Wear(look);
            if (look.rims == rims) return;
            rims = look.rims;
            Shape();
        }

        void Crash(Crash c)
        {
            if (c.Light || body.Followed) return;       // their phone says what broke
            // One crash reports several times while the car presses on; only a harder knock counts again.
            if (Time.time - last < 0.35f && c.Fast < lastFast * 1.25f) return;
            if (Mathf.Abs(c.Into.y) > 0.75f && c.OnCar.y < 0.9f) return;        // came down on its wheels
            last = Time.time; lastFast = c.Fast;
            var before = Hurt.Copy();
            float luck = Mathf.Repeat(c.At.x * 3.71f + c.At.z * 1.93f + c.Fast, 1f);       // the same crash ends the same way on every phone
            var model = car.Model;
            var lost = Hurt.Take(c.OnCar, c.Into, c.Fast, c.Wide, model.Box.extents, model.Axles, luck);
            if (c.Fast <= 3f) return;
            Glass(before);
            if (c.Fast > 26f && c.Side != CarSide.Roof && luck > 0.35f) Ignite();
            Tell();
            if (lost.Length > 0 || Hurt.wheels >> 4 != before.wheels >> 4) Fall(before, lost);
            Shape();
        }

        /// <summary>A very bad crash: fuel meets something hot.</summary>
        public void Ignite()
        {
            if (Burning >= 0f || Hurt.burnt > 0f) return;
            Burning = 0f;
            Hurt.engine = 1f;
            Tell();
        }

        /// <summary>Tells the driving and the drawing what is left of the car.</summary>
        void Tell()
        {
            var m = body.Motion;
            m.Power = dry || Hurt.engine >= 1f || Burning >= 0f ? 0f : 1f - 0.55f * Hurt.engine;
            float r = car.Model.WheelRadius;
            var flat = Vector4.zero;
            for (int i = 0; i < 4; i++)
            {
                bool off = Hurt.WheelOff(i), soft = Hurt.Flat(i) || Hurt.burnt > 0.7f;
                m.Low[i] = off ? r - 0.17f : soft ? 0.07f : 0f;
                m.GripLeft[i] = off ? 0.35f : soft ? 0.55f : 1f;
                m.Drags[i] = off ? 0.40f : soft ? 0.07f : 0f;
                if (soft && !off) flat[i] = 0.93f;
            }
            car.Flat = flat;
            car.Burnt = Hurt.burnt;
            if (body.Rigid.isKinematic && (Hurt.wheels != 0 || Hurt.burnt > 0.7f)) body.Wake();       // it settles on what wheels it has, then parks again
            Changed?.Invoke();
        }

        void Shape()
        {
            if (making != null) { again = true; return; }
            again = false;
            var other = string.IsNullOrEmpty(rims) ? null : CarKinds.Find(rims);
            if (!Hurt.Shaped && Hurt.Whole && other == null) { car.Shape(null); return; }
            making = CarShape.Begin(car.Kind, Hurt, other);
        }

        // ---------------------------------------------------------------- pieces

        void Glass(CarHurt before)
        {
            var box = car.Model.Box;
            int fell = (Hurt.panes >> 8) & ~(before.panes >> 8);
            for (int i = 0; i < 6; i++)
            {
                if ((fell >> i & 1) == 0) continue;
                float y = box.max.y * 0.78f;
                var at = i == 0 ? new Vector3(0f, y, 0.9f) : i == 1 ? new Vector3(0f, y, -1.3f) : new Vector3((i & 1) == 0 ? -box.extents.x * 0.85f : box.extents.x * 0.85f, y, i < 4 ? 0.2f : -0.75f);
                Puffs.Burst(Puff.Glass, transform.TransformPoint(at), body.Going * 0.6f + transform.TransformDirection(new Vector3(Mathf.Sign(at.x) * 1.2f, 0.4f, 0f)), 0.32f, 2.2f, 26);
            }
            if (fell != 0) Noises.Say("knock_glass", transform.position + Vector3.up, 0.9f);
            Broke?.Invoke(this, fell);
        }

        /// <summary>Panes that just fell out, a bit for each.</summary>
        public static event System.Action<CarDamage, int> Broke;

        /// <summary>What came off lies about for a while.</summary>
        void Fall(CarHurt before, Sheet[] lost)
        {
            var file = CarModel.File(car.Kind.file);
            var now = Hurt.Copy();
            var made = new List<(CarDents.Parts, bool)>();
            foreach (var s in lost) made.Add((file.Lost(before, now, s), false));
            var other = string.IsNullOrEmpty(rims) ? null : CarModel.Get(CarKinds.Find(rims).file);
            for (int w = 0; w < 4; w++) if (Hurt.WheelOff(w) && !before.WheelOff(w)) made.Add((file.Lost(before, now, Sheet.None, w + 1), true));
            foreach (var (m, wheel) in made)
            {
                if (m.Solid.Length == 0) continue;
                while (parts.Count >= MostParts) { var old = parts.Dequeue(); if (old != null) Destroy(old.gameObject); }
                parts.Enqueue(LostPart.Make(body, m, wheel));
            }
        }

        // ---------------------------------------------------------------- steam, smoke, fire

        void Update()
        {
            if (making != null)
            {
                var done = making.Ready();
                if (done != null)
                {
                    making = null;
                    car.Shape(done);
                    if (again) Shape();
                }
            }
            if (Burning >= 0f) Burn();
            else if (Hurt.engine > 0.3f) Steam();
        }

        void Steam()
        {
            // A dead engine steams for a while after the crash and then lies still; a hurt one as long as it runs.
            bool runs = body.Runs && Hurt.engine < 1f && !dry;
            float since = Time.time - last;
            if (!runs && since > 25f) return;
            if (runs && body.Driven && Hurt.engine > 0.45f)
            {
                // It overheats: driven on, it dies.
                float was = Hurt.engine;
                Hurt.engine = Mathf.Min(1f, Hurt.engine + Time.deltaTime * (0.0012f + 0.006f * body.Gas));
                if (was < 1f && Hurt.engine >= 1f || (int)(was * 20f) != (int)(Hurt.engine * 20f)) Tell();
            }
            puff -= Time.deltaTime;
            if (puff > 0f || !car.Body.isVisible) return;
            float bad = Mathf.InverseLerp(0.3f, 1f, Hurt.engine) * (runs ? 1f : Mathf.Clamp01(1f - since / 25f));
            puff = Mathf.Lerp(0.30f, 0.11f, bad);
            float grey = Mathf.Lerp(0.85f, 0.22f, Mathf.InverseLerp(0.55f, 0.95f, Hurt.engine));
            Puffs.Smoke(Nose(), Vector3.up * 0.9f + body.Going * 0.35f, 0.22f, 1.5f, 2.4f, grey, 0.34f + 0.22f * bad);
        }

        Vector3 Nose()
        {
            var box = car.Model.Box;
            return transform.TransformPoint(new Vector3(Random.Range(-0.45f, 0.45f), box.max.y * 0.60f, car.Model.Axles.z + Random.Range(-0.1f, 0.35f)));
        }

        void Burn()
        {
            float dt = Time.deltaTime;
            Burning += dt;
            float strong = Mathf.Clamp01(Burning / 5f) * Mathf.Clamp01((Burns - Burning) / 8f);
            Hurt.burnt = Mathf.Clamp01((Burning - 3f) / 20f);
            Noises.Make(Noise.Fire, transform.position + Vector3.up, strong);
            car.Burnt = Hurt.burnt;
            burnTell -= dt;
            if (burnTell <= 0f)
            {
                burnTell = 0.5f;
                if (Hurt.burnt > 0.6f) { Hurt.Break(Pane.DoorL); Hurt.Break(Pane.DoorR); Hurt.Break(Pane.Front); Hurt.Break(Pane.Rear); Hurt.Break(Pane.BackL); Hurt.Break(Pane.BackR); }
                Tell();
                car.Soot(Hurt.burnt);
                // Whoever sits in it, or stands too close, gets out or gets hurt.
                var me = PlayerHealth.Current;
                if (me != null && strong > 0.1f)
                {
                    bool inside = Ride.Current != null && Ride.Current.In == body;
                    float far = inside ? 0f : Vector3.Distance(me.transform.position, transform.position + transform.forward * 1.2f);
                    if (inside && Burning > 2.5f) me.Take(0.055f * strong); else if (!inside && far < 1.9f) me.Take(0.03f * strong);
                }
            }
            if (Burning > Burns) { Burning = -1f; Hurt.burnt = 1f; last = Time.time; Tell(); Shape(); return; }
            puff -= dt;
            if (puff > 0f) return;
            puff = 0.045f;
            var up = Vector3.up * (1.6f + strong) + body.Going * 0.4f;
            Puffs.Flame(Nose(), up, Random.Range(0.30f, 0.62f) * (0.45f + 0.55f * strong), 0.55f, strong);
            if (Burning > 9f && Random.value < 0.5f) Puffs.Flame(transform.TransformPoint(new Vector3(Random.Range(-0.5f, 0.5f), 1.0f, Random.Range(-0.9f, 0.7f))), up, Random.Range(0.25f, 0.5f), 0.5f, strong);
            if (Random.value < 0.28f) Puffs.Smoke(Nose() + Vector3.up * 0.9f, up * 1.1f, 0.45f, 2.4f, 3.6f, 0.07f, 0.55f * strong);
        }

        void OnDestroy()
        {
            if (body != null) body.Hit -= Crash;
        }
    }

    /// <summary>A bumper, a bonnet, a door or a wheel that came off: rolls and slides as it would, lies about for a while and is gone.</summary>
    public sealed class LostPart : MonoBehaviour
    {
        const float Stays = 75f, Far = 90f;
        Mesh mesh;
        Material skin;
        float age;

        internal static LostPart Make(CarBody from, CarDents.Parts m, bool wheel)
        {
            Vector3 low = Vector3.one * 99f, high = Vector3.one * -99f;
            foreach (int i in m.Solid) { low = Vector3.Min(low, m.V[i]); high = Vector3.Max(high, m.V[i]); }
            var mid = (low + high) * 0.5f;
            for (int i = 0; i < m.Count; i++) { m.V[i] -= mid; m.C[i] = new Color32(0, 0, 0, 0); }       // a loose wheel is turned by the physics, not by the drawing
            var points = CarDents.Write(m, out var tri, out int count);
            var go = new GameObject("Lost part") { layer = LooseThings.Layer };
            go.transform.SetPositionAndRotation(from.transform.TransformPoint(mid), from.transform.rotation);
            var p = go.AddComponent<LostPart>();
            var size = high - low;
            p.mesh = CarModel.Make("Lost part", points, count, tri, tri.Length, new Bounds(Vector3.zero, size));
            go.AddComponent<MeshFilter>().sharedMesh = p.mesh;
            p.skin = new Material(from.Car.Paintwork) { hideFlags = HideFlags.HideAndDontSave };
            p.skin.EnableKeyword("_HURT");
            p.skin.SetFloat("_Cull", 0f);
            p.skin.SetVector("_Flat", Vector4.zero);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = p.skin;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            if (wheel)
            {
                // Eight sides are round enough to roll a little and then lie down.
                float half = size.y * 0.5f;
                for (int i = 0; i < 2; i++)
                {
                    var side = new GameObject("Round") { layer = LooseThings.Layer };
                    side.transform.SetParent(go.transform, false);
                    side.transform.localRotation = Quaternion.Euler(45f * i, 0f, 0f);
                    side.AddComponent<BoxCollider>().size = new Vector3(size.x, half * 1.92f * 0.924f, half * 0.80f);
                    side.AddComponent<BoxCollider>().size = new Vector3(size.x, half * 0.80f, half * 1.92f * 0.924f);
                }
            }
            else go.AddComponent<BoxCollider>().size = Vector3.Max(size * 0.86f, Vector3.one * 0.05f);
            var b = go.AddComponent<Rigidbody>();
            b.mass = wheel ? 18f : 9f;
            b.angularDamping = 0.4f; b.linearDamping = 0.1f;
            b.maxDepenetrationVelocity = 2f;
            b.interpolation = RigidbodyInterpolation.Interpolate;
            var out_ = from.transform.TransformDirection(new Vector3(mid.x * 1.2f, 0f, mid.z * 0.5f));
            b.linearVelocity = from.Going * 0.35f + out_ * 1.3f + Vector3.up * 1.6f;
            b.angularVelocity = new Vector3(Mathf.Sin(mid.x * 9f + mid.z), Mathf.Sin(mid.z * 5f), Mathf.Sin(mid.x * 4f + 1f)) * (wheel ? 1f : 3f);
            foreach (var c in from.GetComponents<Collider>()) foreach (var o in go.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(c, o);
            return p;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age < Stays) return;
            var eye = Camera.main;
            // Not before somebody's eyes, unless it lies there for very long.
            if (age > Stays * 4f || eye == null || !GetComponent<Renderer>().isVisible || Vector3.Distance(eye.transform.position, transform.position) > Far) Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (skin != null) Destroy(skin);
        }
    }
}
