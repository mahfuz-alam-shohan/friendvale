using System.Collections.Generic;
using Friendvale.Cars;
using UnityEngine;

namespace Friendvale.Places
{
    /// <summary>
    /// Where a car stops: a bay at a pump, the middle of the wash, the lift. It takes any reasonable stop near by and roughly straight, and rolls
    /// the car the last metres into its exact place by itself. Numbers are in the space of the house or yard it belongs to.
    /// </summary>
    public sealed class Berth
    {
        /// <summary>A car stands along x here, or along z.</summary>
        public readonly bool AlongX;
        public readonly Vector3 Middle;
        public readonly Vector2 Half;           // across, along
        readonly Transform of;

        /// <summary>How far before and behind the middle a car is taken (negative: on that side), and how far beside it (Left and Right: no further on that side);
        /// what more is allowed for each metre outside a door.</summary>
        public float From = -4.6f, To = 4.6f, Aside = 1.8f, Left = -99f, Right = 99f, Door = 99f, Wider;
        /// <summary>The last metres are driven straight, where a door or posts are close.</summary>
        public float Straight = 0.4f;
        /// <summary>How straight the car must stand already: the cosine.</summary>
        public float Turned = 0.5f;
        /// <summary>From outside only with the nose inwards.</summary>
        public bool NoseFirst;
        /// <summary>Where there is room to move back and forth when the car stands beside its place: 1 or -1 along, 0 ahead of the car.</summary>
        public float Room;

        public Berth(Transform of, Vector3 middle, bool alongX, Vector2 half) { this.of = of; Middle = middle; AlongX = alongX; Half = half; }

        /// <summary>x: how far along from the middle, y: how far beside it.</summary>
        Vector2 On(Vector3 world) { var p = of.InverseTransformPoint(world) - Middle; return AlongX ? new Vector2(p.x, p.z) : new Vector2(p.z, p.x); }
        Vector2 Way(Vector3 world) { var d = of.InverseTransformDirection(world); return AlongX ? new Vector2(d.x, d.z) : new Vector2(d.z, d.x); }
        Vector3 World(Vector2 p, float up) => of.TransformPoint(Middle + (AlongX ? new Vector3(p.x, up, p.y) : new Vector3(p.y, up, p.x)));
        Vector3 WorldWay(Vector2 d) => of.TransformDirection(AlongX ? new Vector3(d.x, 0f, d.y) : new Vector3(d.y, 0f, d.x));

        /// <summary>Near enough and straight enough: from here it is brought in.</summary>
        public bool Takes(CarBody c)
        {
            if (c == null) return false;
            Vector2 p = On(c.transform.position), f = Way(c.transform.forward);
            if (p.x < From || p.x > To || Mathf.Abs(of.InverseTransformPoint(c.transform.position).y) > 0.9f || Mathf.Abs(f.x) < Turned || p.y < Left || p.y > Right) return false;
            if (NoseFirst && Mathf.Abs(p.x) > 3f && p.x * f.x > 0f) return false;
            float outside = Mathf.Abs(p.x) - Door;
            return Mathf.Abs(p.y) < (outside > 0f ? Mathf.Min(Aside, Wider + outside * 0.35f) : Aside);
        }

        /// <summary>In its place already, for the eye.</summary>
        public bool Holds(CarBody c)
        {
            Vector2 p = On(c.transform.position), f = Way(c.transform.forward);
            return Mathf.Abs(p.x) < 0.25f && Mathf.Abs(p.y) < 0.15f && Mathf.Abs(f.x) > 0.997f;
        }

        /// <summary>How far a car is from it, beside counting double; for choosing among several.</summary>
        public float Far(CarBody c) { var p = On(c.transform.position); return Mathf.Abs(p.x) + Mathf.Abs(p.y) * 2f; }

        /// <summary>Which way this car goes along it.</summary>
        public float Heading(CarBody c) => Way(c.transform.forward).x < 0f ? -1f : 1f;

        /// <summary>Another car stands in it.</summary>
        public bool Taken(CarBody but)
        {
            if (CarPark.Current == null) return false;
            foreach (var c in CarPark.Current.Cars)
            {
                if (c == null || c == but) continue;
                var p = On(c.transform.position);
                if (Mathf.Abs(p.x) < 3.4f && Mathf.Abs(p.y) < 1.7f && Mathf.Abs(c.transform.position.y - of.position.y) < 2f) return true;
            }
            return false;
        }

        /// <summary>No other car stands in it or on the way this one would roll.</summary>
        public bool Clear(CarBody c)
        {
            if (CarPark.Current == null) return true;
            if (Taken(c)) return false;
            Vector2 p = On(c.transform.position), f = Way(c.transform.forward);
            float need = Need(p.y, Mathf.Clamp(f.y / Mathf.Max(0.2f, Mathf.Abs(f.x)), -2f, 2f)), end = Mathf.Abs(p.x) < need * 0.8f ? p.x + (Room != 0f ? Room : Mathf.Sign(f.x)) * need : 0f;
            float from = Mathf.Min(p.x, end), to = Mathf.Max(p.x, end);
            foreach (var o in CarPark.Current.Cars)
            {
                if (o == null || o == c) continue;
                var q = On(o.transform.position);
                if (q.x > from - 4.3f && q.x < to + 4.3f && Mathf.Abs(q.y - p.y * 0.5f) < 1.8f + Mathf.Abs(p.y) * 0.5f && Mathf.Abs(o.transform.position.y - of.position.y) < 2f) return false;
            }
            return true;
        }

        // ---------------------------------------------------------------- the car rolls in by itself

        CarBody car;
        float from, end, beside, slope, way, gone, pace, turned, height;
        bool again;         // a second way back, after making room ahead

        public bool Rolling => car != null;
        /// <summary>How far it has come, 0 to 1.</summary>
        public float Share { get; private set; }

        public void Begin(CarBody c)
        {
            car = c;
            pace = Mathf.Abs(c.Speed);
            bool back = c.Speed < -0.2f;
            c.Held = true;
            height = of.InverseTransformPoint(c.transform.position).y;
            Share = 0f;
            Leg(back);
        }

        /// <summary>Lays the way from where the car is: a soft curve that ends in line, or first a little ahead when there is no length for one.</summary>
        void Leg(bool back)
        {
            Vector2 p = On(car.transform.position), f = Way(car.transform.forward);
            from = p.x; beside = p.y; slope = Mathf.Clamp(f.y / (Mathf.Abs(f.x) < 0.2f ? 0.2f * Mathf.Sign(f.x) : f.x), -2f, 2f);
            turned = Mathf.Atan2(f.y, Mathf.Abs(f.x)) * Mathf.Sign(f.x);
            gone = 0f;
            float need = Need(beside, slope);
            again = Mathf.Abs(from) < need * 0.8f;
            float d = Mathf.Sign(f.x);
            end = again ? from + (Room != 0f ? Room : back ? -d : d) * need : 0f;
            way = Mathf.Sign(end - from);
            if (way != (back ? -d : d)) pace = 0f;          // it changes its gear
        }

        /// <summary>How many metres it takes to get in line from there.</summary>
        static float Need(float beside, float slope) => Mathf.Abs(beside) < 0.06f && Mathf.Abs(slope) < 0.04f ? 0f : Mathf.Min(5f, 0.5f + Mathf.Abs(beside) * 2.4f + Mathf.Abs(slope) * 2.6f);

        /// <summary>One frame of it. True once the car stands in its place; the caller lets it go.</summary>
        public bool Roll(float dt)
        {
            if (car == null) return true;
            float whole = Mathf.Abs(end - from), left = whole - gone;
            pace = Mathf.MoveTowards(pace, Mathf.Min(2.4f, Mathf.Sqrt(2f * 1.1f * Mathf.Max(0f, left)) + 0.06f), dt * (pace > 2f ? 4f : 1.6f));
            float step = Mathf.Min(left, pace * dt);
            gone += step;
            // Beside: falls to nothing where the straight piece begins; its slope is the way the nose points.
            float curve = Mathf.Max(whole * 0.5f, whole - (again ? 0f : Straight)), t = curve > 0.001f ? Mathf.Clamp01(gone / curve) : 1f, u = 1f - t, run = curve * way;
            float off = beside * (1f + 2f * t) * u * u + run * slope * t * u * u;
            float lean = curve > 0.001f ? (beside * (-6f * t * u) + run * slope * u * (1f - 3f * t)) / run : 0f;
            float x = from + way * gone;
            float d = Mathf.Sign(Way(car.transform.forward).x);
            var nose = new Vector2(d, d * lean).normalized;
            float now = Mathf.Atan2(nose.y, Mathf.Abs(nose.x)) * d;
            var at = World(new Vector2(x, off), 0f);
            if (Physics.Raycast(at + Vector3.up * 1f, Vector3.down, out var hit, 2f, CarBody.Ground, QueryTriggerInteraction.Ignore) && hit.rigidbody == null)
                height = Mathf.MoveTowards(height, of.InverseTransformPoint(hit.point).y, dt * 0.25f);
            at.y = of.position.y + height;
            var body = car.transform;
            body.SetPositionAndRotation(at, Quaternion.LookRotation(WorldWay(nose), Vector3.up));
            car.Rigid.position = at; car.Rigid.rotation = body.rotation;
            if (step > 1e-5f)
            {
                var axles = car.Car.Model.Axles;
                // (+ along, + beside) is a right-handed pair seen from above for x and z, and a left-handed one for z and x.
                float steer = Mathf.Atan((axles.z - axles.w) * (now - turned) / step * way * d) * Mathf.Rad2Deg * (AlongX ? -1f : 1f);
                car.Car.Steer = Mathf.Lerp(car.Car.Steer, Mathf.Clamp(steer, -32f, 32f), 1f - Mathf.Exp(-9f * dt));
                float roll = step * way * d / car.Car.Model.WheelRadius;
                car.Car.FrontRoll += roll; car.Car.RearRoll += roll;
            }
            turned = now;
            Noises.Make(Noise.Motor, at, 0.25f + pace * 0.1f);
            Share = Mathf.Max(Share, again ? 0.4f * gone / Mathf.Max(0.01f, whole) : Mathf.Lerp(0.4f, 1f, gone / Mathf.Max(0.01f, whole)));
            if (gone < whole - 0.002f) return false;
            if (again) { Leg(false); if (!again) return false; }       // one try is enough: what is left now is too little to see
            car.Car.Steer = 0f;
            at = World(Vector2.zero, 0f); at.y = of.position.y + height;
            body.SetPositionAndRotation(at, Quaternion.LookRotation(WorldWay(new Vector2(d, 0f)), Vector3.up));
            car.Rigid.position = body.position; car.Rigid.rotation = body.rotation;
            car = null;
            return true;
        }

        /// <summary>It is left alone where it is.</summary>
        public void Stop() { if (car != null) { car.Car.Steer = 0f; car.Held = false; } car = null; }

        // ---------------------------------------------------------------- what is seen of it

        /// <summary>The light on the ground of one place. It lies in the berth that is meant now, and fades in and out.</summary>
        public sealed class Glow
        {
            static readonly int ColourId = Shader.PropertyToID("_Colour"), HalfId = Shader.PropertyToID("_Half"), StateId = Shader.PropertyToID("_State");
            static readonly Color Come = new Color(1f, 0.66f, 0.08f), Good = new Color(0.16f, 0.92f, 0.38f);

            readonly Transform at;
            readonly Material skin;
            readonly Mesh mesh;
            Berth on;
            float seen, good;

            /// <summary>lamp: where the red of a stop and go lamp is, in the berth's space; the green one hangs `under` it.</summary>
            public Glow(Transform parent, Vector2 half, Vector3? lamp = null, float under = 0.28f)
            {
                skin = new Material(Resources.Load<Shader>("Places/Berth")) { hideFlags = HideFlags.HideAndDontSave };
                var corners = new List<Vector3>(); var uv = new List<Vector3>(); var tri = new List<int>();
                void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 size, float kind)
                {
                    int n = corners.Count;
                    corners.AddRange(new[] { a, b, c, d });
                    uv.AddRange(new[] { new Vector3(-size.x, -size.y, kind), new Vector3(size.x, -size.y, kind), new Vector3(size.x, size.y, kind), new Vector3(-size.x, size.y, kind) });
                    tri.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
                }
                Face(new Vector3(-half.x, 0f, -half.y), new Vector3(half.x, 0f, -half.y), new Vector3(half.x, 0f, half.y), new Vector3(-half.x, 0f, half.y), half, 0f);
                // A low shine that stands up from its edges, so the bay is seen from a low seat and over a bonnet.
                const float high = 0.42f;
                foreach (float s in new[] { -1f, 1f })
                {
                    float x = s * (half.x - 0.09f), z = s * (half.y - 0.09f);
                    Face(new Vector3(x, 0f, -half.y + 0.09f), new Vector3(x, 0f, half.y - 0.09f), new Vector3(x, high, half.y - 0.09f), new Vector3(x, high, -half.y + 0.09f), Vector2.one, 3f);
                    Face(new Vector3(-half.x + 0.09f, 0f, z), new Vector3(half.x - 0.09f, 0f, z), new Vector3(half.x - 0.09f, high, z), new Vector3(-half.x + 0.09f, high, z), Vector2.one, 3f);
                }
                if (lamp is Vector3 l)
                    for (int i = 0; i < 2; i++)
                    {
                        const float r = 0.24f;
                        var c = l + Vector3.down * (under * i);
                        Face(c + new Vector3(-r, -r, 0f), c + new Vector3(r, -r, 0f), c + new Vector3(r, r, 0f), c + new Vector3(-r, r, 0f), Vector2.one, 1f + i);
                    }
                mesh = new Mesh { name = "Berth", hideFlags = HideFlags.HideAndDontSave };
                mesh.SetVertices(corners); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds();
                var go = new GameObject("Berth") { hideFlags = HideFlags.DontSave };
                at = go.transform;
                at.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                Place.Quiet(go.AddComponent<MeshRenderer>(), skin);
                go.SetActive(false);
            }

            /// <summary>Which berth is meant (null: none), the way the arrows run, whether the car is taken from here, how far what goes on has come
            /// (below 0: nothing does), and whether the lamp says go.</summary>
            public void Show(Berth b, float heading, bool takes, float share, float dt, bool go = true)
            {
                bool other = b != null && b != on;
                // It goes out in one bay before it comes up in the next.
                seen = Mathf.MoveTowards(seen, b == null || other && seen > 0f ? 0f : 1f, dt * (other ? 7f : 3.5f));
                if (b != null && seen <= 0f) { on = b; good = 0f; }
                if (on != null && b == null && seen <= 0f) on = null;
                if (at == null) return;
                if (at.gameObject.activeSelf != (on != null)) at.gameObject.SetActive(on != null);
                if (on == null) return;
                if (other) takes = false;
                bool busy = share >= 0f;
                good = Mathf.MoveTowards(good, takes || busy ? 1f : 0f, dt * 5f);
                at.localPosition = on.Middle + Vector3.up * 0.03f;
                at.localRotation = Quaternion.Euler(0f, on.AlongX ? 90f : 0f, 0f);
                skin.SetColor(ColourId, Color.Lerp(Come, Good, good));
                skin.SetVector(HalfId, new Vector4(on.Half.x, on.Half.y, heading < 0f ? -1f : 1f, 1f - good));
                skin.SetVector(StateId, new Vector4(good, Mathf.Max(0f, share), seen * (busy ? 0.75f : 0.95f), go ? 1f : 0f));
            }

            public void Away()
            {
                if (at != null) Gone(at.gameObject);
                Gone(skin); Gone(mesh);
            }

            static void Gone(Object o) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
        }
    }
}
