using System;
using Friendvale.People;
using Friendvale.World.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale
{
    /// <summary>
    /// The mayonnaise that comes where another game shows blood. A hit throws drops; they land as thick splats on ground and walls, stick to
    /// the clothes of whoever was hit, and dry away after a while. Everything is one mesh and one draw, and nothing at all while the town is clean.
    /// Where a drop lands is worked out once, when it is thrown. A stain is a piece of the person's own clothes, cut out where it hit,
    /// so it bends with every step.
    /// </summary>
    [DefaultExecutionOrder(210)]
    public sealed class Mayo : MonoBehaviour
    {
        public const int MostDrops = 56, MostSplats = 72, MostStains = 24;
        const int StainCorners = 120, StainTriangles = 198;
        const float SplatStays = 34f, StainStays = 50f, Dries = 7f, Falls = 9.8f;

        struct Drop
        {
            public Vector3 from, speed, land, up;
            public float age, lands, size, turn;
            public bool sticks;
        }

        struct Splat
        {
            public Vector3 a, b, c, d, middle, up, along;
            public float age, stays, grows;
            public byte shape;
        }

        /// <summary>A piece of somebody's clothes.</summary>
        sealed class Stain
        {
            public Person who;
            public Outfit on;
            public int corners, triangles;
            public readonly ushort[] of = new ushort[StainCorners], tri = new ushort[StainTriangles * 3];
            public readonly Vector2[] uv = new Vector2[StainCorners], creeps = new Vector2[StainCorners];     // where it hit; how much further down it has crept in the end
            public readonly float[] thick = new float[StainCorners];
            public readonly Vector3[] ups = new Vector3[StainCorners];      // the cloth's own way out, smoothed, as the body stands unbent
            public float age;
            public byte shape;
            public Vector3 along;       // the shape's own right hand, as the bone that carries it holds it
            public int bone;
            public Vector3 side;        // on a face: which way it looks, as the head holds it
            public readonly Vector3[] off = new Vector3[StainCorners];      // on a face: how far from that corner, as the bone that carries it holds it
            public bool face, drop;
        }

        struct Corner { public Vector3 at; public uint normal, tangent; public Color32 state; public Vector2 uv; }

        static Mayo here;
        static readonly System.Random dice = new System.Random(11);

        readonly Drop[] drops = new Drop[MostDrops];
        readonly Splat[] splats = new Splat[MostSplats];
        readonly Stain[] stains = new Stain[MostStains];
        readonly Corner[] corners = new Corner[(MostDrops + MostSplats) * 4 + MostStains * StainCorners];
        readonly ushort[] triangles = new ushort[(MostDrops + MostSplats) * 6 + MostStains * StainTriangles * 3];
        int dropCount, splatCount, stainCount;
        bool changed;
        Mesh mesh;
        MeshRenderer drawn;
        Camera eye;

        // For cutting out a stain: everybody's clothes as they hang right now. Made once, kept.
        static Vector3[] bent = new Vector3[0];
        static readonly int[] taken = new int[65536];

        public static int Drops => here != null ? here.dropCount : 0;
        public static int Splats => here != null ? here.splatCount : 0;
        public static int Stains => here != null ? here.stainCount : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => here = null;

        static Mayo Here
        {
            get
            {
                if (here != null) return here;
                var go = new GameObject("Mayo");
                if (Application.isPlaying) DontDestroyOnLoad(go); else go.hideFlags = HideFlags.HideAndDontSave;
                here = go.AddComponent<Mayo>();
                here.Make();
                return here;
            }
        }

        void Make()
        {
            mesh = new Mesh { name = "Mayo", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(corners.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            mesh.SetIndexBufferParams(triangles.Length, IndexFormat.UInt16);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            drawn = gameObject.AddComponent<MeshRenderer>();
            var skin = new Material(Resources.Load<Shader>("Effects/Mayo")) { hideFlags = HideFlags.HideAndDontSave };
            skin.SetTexture("_Sheet", Resources.Load<Texture2D>("Effects/mayo"));
            drawn.sharedMaterial = skin;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.lightProbeUsage = LightProbeUsage.Off;
            drawn.reflectionProbeUsage = ReflectionProbeUsage.Off;
            drawn.enabled = false;
            for (int i = 0; i < stains.Length; i++) stains[i] = new Stain();
        }

        void OnDestroy()
        {
            if (here == this) here = null;
            if (mesh != null) DestroyImmediate(mesh);
            if (drawn != null && drawn.sharedMaterial != null) DestroyImmediate(drawn.sharedMaterial);
        }

        static float Roll(float a, float b) => a + (b - a) * (float)dice.NextDouble();

        // ---------------------------------------------------------------- what the rest of the game asks for

        /// <summary>Somebody or something was hit: way is where the blow went, strong 0 (a slap) to 1 (a car).</summary>
        public static void Hit(Vector3 at, Vector3 way, float strong, Person who = null)
        {
            strong = Mathf.Clamp01(strong);
            way = way.sqrMagnitude > 0.0001f ? way.normalized : Vector3.up;
            // Drops leave from where the fist landed, not from inside the head: some on past it, some back.
            met = at;
            if (who != null) Smear(who, at, way, Mathf.Lerp(0.07f, 0.15f, strong) * Roll(0.85f, 1.2f), (byte)Roll(0f, 2.99f));
            int many = Mathf.RoundToInt(Mathf.Lerp(6f, 20f, strong));
            for (int i = 0; i < many; i++)
            {
                var v = way * (who != null && i % 3 == 0 ? -Roll(0.3f, 1.4f) : Roll(0.4f, 2.2f + 3.2f * strong)) + new Vector3(Roll(-1f, 1f), Roll(0.1f, 1.5f), Roll(-1f, 1f)) * (1f + 1.1f * strong);
                // A few thick dollops among many small drops.
                float big = Roll(0f, 1f);
                Throw(met + v * 0.015f, v, Mathf.Lerp(0.007f, 0.021f, big * big) * (i == 0 ? 1.5f : 1f) * (1f + 0.5f * strong));
            }
        }

        static Vector3 met;
        static int[] nearest = new int[512];
        static float[] howNear = new float[512];

        /// <summary>One drop on its way.</summary>
        public static void Throw(Vector3 at, Vector3 speed, float size)
        {
            var h = Here;
            var d = new Drop { from = at, speed = speed, size = size, turn = Roll(0f, 6.28f) };
            // Its whole way in four straight pieces, once.
            const float Piece = 0.2f;
            var p = at;
            d.lands = Piece * 7f;
            for (int i = 1; i <= 7; i++)
            {
                float t = i * Piece;
                var q = at + speed * t + Vector3.down * (0.5f * Falls * t * t);
                if (Meets(p, q, out var hit, out var up, out bool sticks, out float share)) { d.land = hit; d.up = up; d.sticks = sticks; d.lands = (i - 1 + share) * Piece; break; }
                p = q;
            }
            if (h.dropCount < MostDrops) h.drops[h.dropCount++] = d; else h.drops[dice.Next(MostDrops)] = d;
        }

        static bool Meets(Vector3 p, Vector3 q, out Vector3 at, out Vector3 up, out bool sticks, out float share)
        {
            var way = q - p;
            float far = way.magnitude;
            if (Physics.Raycast(p, way / far, out var hit, far, ~0, QueryTriggerInteraction.Ignore))
            {
                at = hit.point; up = hit.normal; share = hit.distance / far;
                sticks = !(hit.collider is CharacterController) && hit.rigidbody == null;       // on what moves nothing stays
                return true;
            }
            at = q; up = Vector3.up; sticks = true; share = 1f;
            if (MapLayout.Current == null) { if (q.y > 0f) return false; share = Mathf.Clamp01(p.y / Mathf.Max(0.001f, p.y - q.y)); at = Vector3.Lerp(p, q, share); at.y = 0f; return true; }
            float land = MapLayout.HeightAt(q.x, q.z);
            if (q.y > land) return false;
            at.y = land;
            return true;
        }

        /// <summary>A pool that spreads slowly, under somebody who doesn't get up.</summary>
        public static void Pool(Vector3 at, float size) => Lay(at, Vector3.up, size, 2, 5f, SplatStays * 1.6f);

        /// <summary>A splat right there.</summary>
        public static void Lay(Vector3 at, Vector3 up, float size, byte shape, float grows = 0.13f, float stays = SplatStays)
        {
            var h = Here;
            float turn = Roll(0f, 6.28f);
            var along = Vector3.Cross(up, Mathf.Abs(up.y) > 0.7f ? new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) : Vector3.up).normalized;
            if (Mathf.Abs(up.y) <= 0.7f) along = Quaternion.AngleAxis(turn * Mathf.Rad2Deg, up) * along;
            var across = Vector3.Cross(up, along);
            var s = new Splat { middle = at + up * 0.006f, up = up, along = along, shape = shape, grows = grows, stays = stays * Roll(0.85f, 1.15f) };
            // Over a kerb or a wall's corner it grows smaller until all four corners lie on the same thing.
            for (int tries = 0; tries < 3; tries++, size *= 0.6f)
            {
                Vector3 x = along * size, y = across * size;
                if (Lies(at - x - y, up, out s.a) & Lies(at - x + y, up, out s.b) & Lies(at + x + y, up, out s.c) & Lies(at + x - y, up, out s.d)) break;
            }
            if (h.splatCount < MostSplats) { h.splats[h.splatCount++] = s; h.changed = true; return; }
            int old = 0;
            for (int i = 1; i < MostSplats; i++) if (h.splats[i].age / h.splats[i].stays > h.splats[old].age / h.splats[old].stays) old = i;
            h.splats[old] = s;
            h.changed = true;
        }

        static bool Lies(Vector3 p, Vector3 up, out Vector3 on)
        {
            on = p + up * 0.006f;
            if (!Physics.Raycast(p + up * 0.12f, -up, out var hit, 0.24f, ~0, QueryTriggerInteraction.Ignore) || hit.collider is CharacterController) return MapLayout.Current == null || up.y > 0.95f && Mathf.Abs(MapLayout.HeightAt(p.x, p.z) - p.y) < 0.1f;
            if (Mathf.Abs(hit.distance - 0.12f) > 0.045f) return false;
            on = hit.point + up * 0.006f;
            return true;
        }

        /// <summary>The wet slap of it.</summary>
        public static void Heard(Vector3 at, float loud) => Noises.Say("mayo_splat_" + UnityEngine.Random.Range(1, 4), at, loud);

        /// <summary>Whether somebody who steps here treads into a fresh splat.</summary>
        public static bool Slick(Vector3 at)
        {
            if (here == null) return false;
            for (int i = 0; i < here.splatCount; i++)
            {
                ref var s = ref here.splats[i];
                if (s.age > 20f || s.up.y < 0.7f) continue;
                var d = s.middle - at;
                float half = (s.a - s.c).sqrMagnitude * 0.08f;      // the middle of it; half its corners' way apart squared, and a little less
                if (Mathf.Abs(d.y) < 0.3f && d.x * d.x + d.z * d.z < half) return true;
            }
            return false;
        }

        /// <summary>Puts a stain on somebody's clothes or skin, where a blow from `way` meets them near `at`.</summary>
        public static bool Smear(Person who, Vector3 at, Vector3 way, float size, byte shape)
        {
            var skin = who.Outfit?.Skin;
            if (skin == null || who.Mover == null) return false;
            var h = Here;
            var body = who.transform;
            Vector3 p0 = body.InverseTransformPoint(at), dir = body.InverseTransformDirection(way);
            p0 -= dir * 0.6f;
            int n = skin.Places.Length;
            if (bent.Length < n) bent = new Vector3[Mathf.Max(n, 3000)];
            var rows = who.Rows;
            for (int i = 0; i < n; i++) bent[i] = Bent(skin.Places[i], rows);
            var t = skin.Triangles;

            // The first cloth in the blow's way; a blow that goes past takes the nearest.
            float best = 1.6f;
            int first = -1;
            Vector3 up = Vector3.zero, spot = Vector3.zero;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = bent[t[i]], e1 = bent[t[i + 1]] - a, e2 = bent[t[i + 2]] - a, c = Vector3.Cross(dir, e2);
                float det = Vector3.Dot(e1, c);
                if (det > -1e-9f && det < 1e-9f) continue;
                float inv = 1f / det;
                var s = p0 - a;
                float u = Vector3.Dot(s, c) * inv;
                if (u < 0f || u > 1f) continue;
                var q = Vector3.Cross(s, e1);
                float v = Vector3.Dot(dir, q) * inv, far = Vector3.Dot(e2, q) * inv;
                if (v < 0f || u + v > 1f || far < 0f || far >= best) continue;
                best = far; first = i;
                up = Vector3.Cross(e1, e2).normalized;
                spot = p0 + dir * far;
            }
            if (first < 0)
            {
                float near = 0.35f * 0.35f;
                var want = p0 + dir * 0.6f;
                for (int i = 0; i < t.Length; i += 3)
                {
                    float far = (bent[t[i]] - want).sqrMagnitude;
                    if (far >= near) continue;
                    near = far; first = i; spot = bent[t[i]];
                    up = Vector3.Cross(bent[t[i + 1]] - spot, bent[t[i + 2]] - spot).normalized;
                }
                if (first < 0) return false;
            }

            met = body.TransformPoint(spot);
            if (skin.PartOf(t[first]) == 0)
            {
                // A face is made far too finely to cut a piece out of it, and a splat as wide as a shirt's would be a mask.
                // Out is away from the middle of the head: what was met may be a lock of hair or an ear, seen from behind.
                who.BonePlace(Bone.Head, out var head, out var held);
                var middle = body.InverseTransformPoint(head + held * new Vector3(0f, 0.07f, 0f));
                var outward = (spot - middle).normalized;
                if (Vector3.Dot(outward, dir) > -0.25f) dir = -outward;       // one that only brushed past
                Told = $"{spot - middle:F3} way {dir:F2} hit {up:F2}";
                // (The third shape is a plain blob, which on a face looks like a patch stuck on.)
                if (!Coats(who, spot, middle, dir, Mathf.Clamp(size * 0.5f, 0.03f, 0.048f), (byte)(shape % 2), false)) return false;
                int more = (int)Roll(2f, 3.99f);
                for (int tries = 0; tries < 60 && more > 0; tries++)
                {
                    int i = dice.Next(t.Length / 3) * 3;
                    if (skin.PartOf(t[i]) != 0) continue;
                    var beside = (bent[t[i]] + bent[t[i + 1]] + bent[t[i + 2]]) / 3f;
                    float far = (beside - spot).magnitude;
                    if (far < 0.045f || far > 0.1f || Vector3.Dot(beside - spot, dir) > 0.06f) continue;
                    if (Coats(who, beside, middle, dir, Roll(0.007f, 0.014f), (byte)(more == 1 ? 2 : 3), true)) more--;
                }
                return true;
            }
            Stain got = null;
            if (h.stainCount < MostStains) got = h.stains[h.stainCount++];
            else foreach (var s in h.stains) if (got == null || s.age > got.age) got = s;
            got.who = who; got.on = who.Outfit; got.age = 0f; got.shape = shape; got.corners = got.triangles = 0; got.face = got.drop = false;
            float roll = Roll(0f, 6.28f);
            var side = Vector3.Cross(up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 x = Quaternion.AngleAxis(roll * Mathf.Rad2Deg, up) * side, y = Vector3.Cross(up, x);
            // On something upright the middle of it creeps down as a tongue (the same sums as in mayo_look.py).
            var low = Vector3.Cross(up, side);
            if (low.y > 0f) low = -low;
            float sags = Mathf.Clamp01(-low.y * 1.6f - 0.6f), whole = size * (1.45f + 0.5f * sags);
            got.bone = Carries(skin.Places[t[first]].Bones, skin.Places[t[first]].Weights);
            int m = got.bone * 3;
            got.along = new Vector3(rows[m].x * x.x + rows[m + 1].x * x.y + rows[m + 2].x * x.z, rows[m].y * x.x + rows[m + 1].y * x.y + rows[m + 2].y * x.z, rows[m].z * x.x + rows[m + 1].z * x.y + rows[m + 2].z * x.z);
            int part = skin.PartOf(t[first]);
            // The nearest cloth first: where a shirt is finely made there is more of it than a stain can hold, and then only its rim is left out.
            int many = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                if (skin.PartOf(t[i]) != part) continue;        // not the trousers under the shirt
                Vector3 a = bent[t[i]] - spot, b = bent[t[i + 1]] - spot, c = bent[t[i + 2]] - spot;
                if (a.sqrMagnitude > whole * whole && b.sqrMagnitude > whole * whole && c.sqrMagnitude > whole * whole && (a + b + c).sqrMagnitude > 9f * whole * whole) continue;
                if (Vector3.Dot(Vector3.Cross(b - a, c - a).normalized, up) < -0.1f) continue;        // round the side and at the back
                int moves = Carries(skin.Places[t[i]].Bones, skin.Places[t[i]].Weights);
                if (moves == Bone.EyeL || moves == Bone.EyeR || Apart(got.bone, moves)) continue;
                if (many == nearest.Length) { Array.Resize(ref nearest, many * 2); Array.Resize(ref howNear, many * 2); }
                nearest[many] = i;
                howNear[many++] = (a + b + c).sqrMagnitude;
            }
            Array.Sort(howNear, nearest, 0, many);
            for (int n1 = 0; n1 < many && got.triangles < StainTriangles && got.corners <= StainCorners - 3; n1++)
            {
                int i = nearest[n1];
                for (int k = 0; k < 3; k++)
                {
                    int of = t[i + k], at1 = -1;
                    if (taken[of] < got.corners && got.of[taken[of]] == of) at1 = taken[of];
                    if (at1 < 0)
                    {
                        at1 = got.corners++;
                        taken[of] = at1;
                        got.of[at1] = (ushort)of;
                        var d = bent[of] - spot;
                        got.uv[at1] = new Vector2(Vector3.Dot(d, x), Vector3.Dot(d, y)) / (2f * size) + new Vector2(0.5f, 0.5f);
                        float down = Vector3.Dot(d, low), wide = Vector3.Dot(d, side) / size, thin = 1f - Mathf.Min(1f, d.sqrMagnitude / (size * size * 0.55f));
                        float creep = down > 0f ? down * (1f - 1f / (1f + sags * Mathf.Exp(-5f * wide * wide))) : 0f;
                        got.creeps[at1] = new Vector2(Vector3.Dot(low, x), Vector3.Dot(low, y)) * (-creep / (2f * size));
                        got.thick[at1] = size * 0.11f * thin * thin;
                    }
                    got.tri[got.triangles * 3 + k] = (ushort)at1;
                }
                got.triangles++;
            }
            Even(got, up);
            return true;
        }

        const int Across = 10, Down = 12;
        static readonly float[] high = new float[Across * Down], even = new float[Across * Down];
        static readonly int[] holds = new int[Across * Down], number = new int[Across * Down];
        static readonly Vector3[] lies = new Vector3[Across * Down];

        /// <summary>
        /// A splat on a face: a small net of its own laid over nose and cheeks, which thick mayonnaise evens out (patch in mayo_look.py does the same).
        /// Every knot hangs on the corner of the face next to it, so it goes along when they talk.
        /// </summary>
        static bool Coats(Person who, Vector3 spot, Vector3 middle, Vector3 dir, float size, byte shape, bool drop)
        {
            var h = Here;
            var skin = who.Outfit.Skin;
            var rows = who.Rows;
            var t = skin.Triangles;
            int nx = drop ? 4 : Across, ny = drop ? 5 : Down, knots = nx * ny;
            // Which way the face slopes around there, and a corner that only the head itself carries.
            float reach = Mathf.Max(size * 1.9f, 0.045f), around = Mathf.Max(size, 0.03f), nearHead = 9f;
            Vector3 up = Vector3.zero;
            int many = 0, anchor = -1;
            for (int i = 0; i < t.Length; i += 3)
            {
                if (skin.PartOf(t[i]) != 0) continue;
                Vector3 a = bent[t[i]];
                if ((a - spot).sqrMagnitude > 0.04f) continue;
                Vector3 b = bent[t[i + 1]], c = bent[t[i + 2]];
                float far = ((a + b + c) / 3f - spot).sqrMagnitude;
                if (far < nearHead && Carries(skin.Places[t[i]].Bones, skin.Places[t[i]].Weights) == Bone.Head) { nearHead = far; anchor = t[i]; }
                if (far > reach * reach) continue;
                if (many == nearest.Length) { Array.Resize(ref nearest, many * 2); Array.Resize(ref howNear, many * 2); }
                nearest[many++] = i;
                var n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, a - middle) < 0f) n = -n;
                if (far < around * around && Vector3.Dot(n, dir) < 0f) up += n;
            }
            if (anchor < 0 || up.sqrMagnitude < 1e-16f) return false;
            up = up.normalized;
            var side = Vector3.Cross(up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var low = Vector3.Cross(up, side);
            if (low.y > 0f) low = -low;
            float sags = Mathf.Clamp01(-low.y * 1.6f - 0.6f) * (drop ? 0.3f : 1f), roll = Roll(0f, 6.28f);
            Vector3 x = side * Mathf.Cos(roll) + Vector3.Cross(up, side) * Mathf.Sin(roll), y = Vector3.Cross(up, x);
            float left = -1.02f * size, stepX = -2f * left / (nx - 1), stepY = size * (2.04f + 0.45f * sags) / (ny - 1);
            for (int k = 0; k < knots; k++) { high[k] = -9f; holds[k] = -1; }
            for (int m = 0; m < many; m++)
            {
                int i = nearest[m];
                Vector3 a = Flat(t[i]), b = Flat(t[i + 1]), c = Flat(t[i + 2]);
                Near(a, t[i]); Near(b, t[i + 1]); Near(c, t[i + 2]);
                float whole = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
                if (whole > -1e-12f && whole < 1e-12f) continue;
                int x0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - left) / stepX)), x1 = Mathf.Min(nx - 1, Mathf.FloorToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) - left) / stepX));
                int y0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(a.y, Mathf.Min(b.y, c.y)) - left) / stepY)), y1 = Mathf.Min(ny - 1, Mathf.FloorToInt((Mathf.Max(a.y, Mathf.Max(b.y, c.y)) - left) / stepY));
                for (int r = y0; r <= y1; r++)
                    for (int g = x0; g <= x1; g++)
                    {
                        float px = left + g * stepX - c.x, py = left + r * stepY - c.y;
                        float l = ((b.y - c.y) * px + (c.x - b.x) * py) / whole, k = ((c.y - a.y) * px + (a.x - c.x) * py) / whole;
                        if (l < -0.001f || k < -0.001f || l + k > 1.001f) continue;
                        float z = l * a.z + k * b.z + (1f - l - k) * c.z;
                        if (z > high[r * nx + g]) { high[r * nx + g] = z; holds[r * nx + g] = l > 0.5f ? t[i] : k > 0.5f ? t[i + 1] : t[i + 2]; }
                    }
            }

            who.BonePlace(Bone.Head, out _, out var held);
            var faces = Quaternion.Inverse(held) * who.transform.TransformDirection(-dir);
            // A face keeps its eyes, nose and mouth: two splashes at most, on different sides of it, and a few drops. One that lands where
            // mayonnaise sits already takes its place; more than that would be a mask.
            Stain got = null, oldest = null;
            int same = 0;
            foreach (var s in h.stains)
            {
                if (s.who != who || !s.face || s.drop != drop) continue;
                same++;
                if (oldest == null || s.age > oldest.age) oldest = s;
                if (!drop && Vector3.Dot(s.side, faces) > 0.5f) got = s;
            }
            if (got == null && same >= (drop ? 4 : 2)) got = oldest;
            if (got == null)
            {
                if (h.stainCount < MostStains) got = h.stains[h.stainCount++];
                else foreach (var s in h.stains) if (got == null || s.age > got.age) got = s;
            }
            got.who = who; got.on = who.Outfit; got.age = 0f; got.shape = shape; got.corners = got.triangles = 0; got.face = true; got.drop = drop;
            got.side = faces;
            got.bone = Bone.Head;
            got.along = Unturned(x, Bone.Head, rows);

            for (int k = 0; k < knots; k++)
            {
                number[k] = -1;
                even[k] = high[k];
                if (high[k] < -1.1f * size - 0.01f) { holds[k] = -1; continue; }
                int r = k / nx, g = k % nx, all = 0;
                float sum = 0f;
                for (int q = Mathf.Max(0, r - 1); q <= Mathf.Min(ny - 1, r + 1); q++)
                    for (int w = Mathf.Max(0, g - 1); w <= Mathf.Min(nx - 1, g + 1); w++)
                        if (high[q * nx + w] >= -1.1f * size - 0.01f) { sum += high[q * nx + w]; all++; }
                even[k] = Mathf.Max(high[k], sum / all);
            }
            for (int k = 0; k < knots; k++) lies[k] = side * (left + k % nx * stepX) + low * (left + k / nx * stepY) + up * even[k];
            for (int k = 0; k < knots; k++)
            {
                if (holds[k] < 0) continue;
                int r = k / nx, g = k % nx, at = got.corners++;
                number[k] = at;
                var n = Vector3.Cross(Knot(g + 1, r, k) - Knot(g - 1, r, k), Knot(g, r + 1, k) - Knot(g, r - 1, k));
                if (Vector3.Dot(n, up) < 0f) n = -n;
                n = n.sqrMagnitude > 1e-14f ? n.normalized : up;
                int of = holds[k], moves = Carries(skin.Places[of].Bones, skin.Places[of].Weights);
                if (moves != Bone.Head && moves != Bone.Jaw && moves != Bone.Neck) { of = anchor; moves = Bone.Head; }       // it doesn't blink, nor look about
                var d = lies[k];
                got.of[at] = (ushort)of;
                got.off[at] = Unturned(spot + d - bent[of], moves, rows);
                got.ups[at] = Unturned(n, moves, rows);
                got.uv[at] = new Vector2(Vector3.Dot(d, x), Vector3.Dot(d, y)) / (2f * size) + new Vector2(0.5f, 0.5f);
                float down = Vector3.Dot(d, low), wide = Vector3.Dot(d, side) / size, thin = 1f - Mathf.Min(1f, d.sqrMagnitude / (size * size * 0.55f));
                float creep = down > 0f ? down * (1f - 1f / (1f + sags * Mathf.Exp(-5f * wide * wide))) : 0f;
                got.creeps[at] = new Vector2(Vector3.Dot(low, x), Vector3.Dot(low, y)) * (-creep / (2f * size));
                got.thick[at] = size * 0.11f * thin * thin;
            }
            for (int r = 0; r < ny - 1; r++)
                for (int g = 0; g < nx - 1; g++)
                {
                    int a = number[r * nx + g], b = number[r * nx + g + 1], c = number[(r + 1) * nx + g], e = number[(r + 1) * nx + g + 1];
                    if (a < 0 || e < 0) continue;
                    if (c >= 0) Add(a, c, e);
                    if (b >= 0) Add(a, e, b);
                }
            return true;

            Vector3 Flat(int of) { var d = bent[of] - spot; return new Vector3(Vector3.Dot(d, side), Vector3.Dot(d, low), Vector3.Dot(d, up)); }
            // A bump between the knots lifts the nearest one, or a nose would look through.
            void Near(Vector3 p, int of)
            {
                int g = Mathf.RoundToInt((p.x - left) / stepX), r = Mathf.RoundToInt((p.y - left) / stepY);
                if (g < 0 || g >= nx || r < 0 || r >= ny || p.z - 0.002f <= high[r * nx + g]) return;
                high[r * nx + g] = p.z - 0.002f;
                holds[r * nx + g] = of;
            }
            Vector3 Knot(int g, int r, int or) => g >= 0 && g < nx && r >= 0 && r < ny && holds[r * nx + g] >= 0 ? lies[r * nx + g] : lies[or];
            void Add(int a, int b, int c) { got.tri[got.triangles * 3] = (ushort)a; got.tri[got.triangles * 3 + 1] = (ushort)b; got.tri[got.triangles * 3 + 2] = (ushort)c; got.triangles++; }
        }

        /// <summary>
        /// It runs over a shirt's edges and buttons as one skin: every corner leans the way its neighbours do, and what lies a little lower is
        /// filled up to them. Without this the splat breaks in a hard line where the two sides of a shirt meet. Once for each stain.
        /// </summary>
        static void Even(Stain s, Vector3 up)
        {
            const float Reach = 0.035f, Deep = 0.02f;
            var paints = s.on.Skin.Paints;
            for (int i = 0; i < s.corners; i++)
            {
                var sum = Vector3.zero;
                float higher = 0f, all = 0f;
                for (int j = 0; j < s.corners; j++)
                {
                    var d = bent[s.of[j]] - bent[s.of[i]];
                    float high = Vector3.Dot(d, up), share = 1f - (d.sqrMagnitude - high * high) / (Reach * Reach);
                    if (share <= 0f || high > Deep * 2f || high < -Deep * 2f) continue;
                    share *= share;
                    sum += Numbers(paints[s.of[j]].Normal) * share;
                    higher += Mathf.Clamp(high, -Deep, Deep) * share;
                    all += share;
                }
                s.ups[i] = sum.sqrMagnitude > 1f ? sum.normalized : Numbers(paints[s.of[i]].Normal).normalized;
                if (higher > 0f) s.thick[i] += higher / all;
            }
        }

        static Vector3 Bent(in PlaceVertex v, Vector4[] rows)
        {
            float x = 0f, y = 0f, z = 0f;
            uint bones = v.Bones, weights = v.Weights;
            for (int k = 0; k < 4; k++, bones >>= 8, weights >>= 8)
            {
                float w = (weights & 255) * (1f / 255f);
                if (w == 0f) continue;
                int b = (int)(bones & 255) * 3;
                x += w * (rows[b].x * v.X + rows[b].y * v.Y + rows[b].z * v.Z + rows[b].w);
                y += w * (rows[b + 1].x * v.X + rows[b + 1].y * v.Y + rows[b + 1].z * v.Z + rows[b + 1].w);
                z += w * (rows[b + 2].x * v.X + rows[b + 2].y * v.Y + rows[b + 2].z * v.Z + rows[b + 2].w);
            }
            return new Vector3(x, y, z);
        }

        /// <summary>The bone that carries a corner most.</summary>
        static int Carries(uint bones, uint weights)
        {
            int b = 0;
            uint most = 0;
            for (int k = 0; k < 4; k++) { uint w = weights >> (k * 8) & 255; if (w > most) { most = w; b = (int)(bones >> (k * 8) & 255); } }
            return b;
        }

        /// <summary>Do two bones move past each other? Then one stain can't lie on both: a hand beside the hip, one leg and the other.</summary>
        public static bool Apart(int a, int b)
        {
            int p = Limb(a), q = Limb(b);
            if (p == q) return false;
            if (p > q) { int k = p; p = q; q = k; }
            return p != 0 || q == 3 || q == 4 ? !(p == 1 && q == 3 || p == 2 && q == 4) : false;
        }

        /// <summary>0 the trunk and head, 1 and 2 the upper arms, 3 and 4 the arms from the elbow, 5 and 6 the legs.</summary>
        static int Limb(int b)
        {
            if (b >= Bone.ThighL && b < Bone.ThighL + 4) return 5;
            if (b >= Bone.ThighR && b < Bone.ThighR + 4) return 6;
            if (b == Bone.ArmL) return 1;
            if (b == Bone.ArmR) return 2;
            if (b > Bone.ArmL && b < Bone.ShoulderR) return 3;
            return b > Bone.ArmR && b < Bone.ThighL ? 4 : 0;
        }

        static Vector3 Turned(Vector3 v, int bone, Vector4[] rows)
        {
            int b = bone * 3;
            return new Vector3(rows[b].x * v.x + rows[b].y * v.y + rows[b].z * v.z, rows[b + 1].x * v.x + rows[b + 1].y * v.y + rows[b + 1].z * v.z, rows[b + 2].x * v.x + rows[b + 2].y * v.y + rows[b + 2].z * v.z);
        }

        static Vector3 Unturned(Vector3 v, int bone, Vector4[] rows)
        {
            int b = bone * 3;
            return new Vector3(rows[b].x * v.x + rows[b + 1].x * v.y + rows[b + 2].x * v.z, rows[b].y * v.x + rows[b + 1].y * v.y + rows[b + 2].y * v.z, rows[b].z * v.x + rows[b + 1].z * v.y + rows[b + 2].z * v.z);
        }

        static Vector3 Numbers(uint n) => new Vector3((sbyte)(n & 255), (sbyte)(n >> 8 & 255), (sbyte)(n >> 16 & 255));

        /// <summary>For pictures: where the last one on a face went.</summary>
        public static string Told = "";

        /// <summary>Which way the newest splat on this face looks, for a camera that wants to see it; none when the face is clean.</summary>
        public static bool OnFace(Person who, out Vector3 way)
        {
            way = Vector3.zero;
            float age = float.MaxValue;
            if (here != null)
                foreach (var s in here.stains)
                    if (s.who == who && s.face && !s.drop && s.age < age) { age = s.age; way = s.side; }
            return age < float.MaxValue;
        }

        /// <summary>A clean shirt again: for somebody who goes away or washes.</summary>
        public static void Wipe(Person who)
        {
            if (here == null) return;
            for (int i = 0; i < here.stainCount; i++) if (here.stains[i].who == who) here.Remove(i--);
        }

        public static void Clear() { if (here != null) { here.dropCount = here.splatCount = 0; while (here.stainCount > 0) here.Remove(0); here.changed = true; } }

        void Remove(int i)
        {
            var s = stains[i];
            stains[i] = stains[--stainCount];
            stains[stainCount] = s;
            s.who = null; s.on = null; s.face = false;
            changed = true;
        }

        // ---------------------------------------------------------------- every frame

        void LateUpdate() => Step(Time.deltaTime);

        /// <summary>For pictures in the editor, where nothing runs by itself.</summary>
        public static void Forward(float seconds, Camera with)
        {
            Here.eye = with;
            for (float t = 0f; t < seconds; t += 0.05f) Here.Step(0.05f);
            Here.changed = true;
            Here.Step(0f);
        }

        void Step(float dt)
        {
            if (dropCount + splatCount + stainCount == 0) { if (drawn.enabled) drawn.enabled = false; return; }
            for (int i = 0; i < dropCount; i++)
            {
                ref var d = ref drops[i];
                d.age += dt;
                if (d.age < d.lands) continue;
                bool sticks = d.sticks;
                Vector3 land = d.land, up = d.up;
                float size = d.size;
                drops[i--] = drops[--dropCount];
                if (sticks) Lay(land, up, size * Roll(4f, 6.4f), (byte)(size < 0.013f ? 3 : (int)Roll(0f, 2.99f)));
            }
            for (int i = 0; i < splatCount; i++)
            {
                ref var s = ref splats[i];
                changed |= s.age < s.grows || s.age > s.stays - Dries;
                s.age += dt;
                if (s.age >= s.stays) { splats[i--] = splats[--splatCount]; changed = true; }
            }
            for (int i = 0; i < stainCount; i++)
            {
                var s = stains[i];
                s.age += dt;
                if (s.age >= StainStays || s.who == null || s.who.Outfit != s.on) Remove(i--);
            }
            if (!changed && dropCount + stainCount == 0) return;
            if (eye == null) eye = Camera.main;
            if (eye == null) return;
            Draw();
            changed = false;
        }

        static uint Bytes(Vector3 v) => (uint)((byte)(sbyte)(v.x * 127f) | (byte)(sbyte)(v.y * 127f) << 8 | (byte)(sbyte)(v.z * 127f) << 16 | 127 << 24);
        static byte Part(float v) => (byte)(Mathf.Clamp01(v) * 255f + 0.5f);

        void Draw()
        {
            int c = 0, t = 0;
            for (int i = 0; i < splatCount; i++)
            {
                ref var s = ref splats[i];
                // It lands, spreads a little too far and draws back.
                float a = Mathf.Clamp01(s.age / s.grows), grown = s.grows < 1f ? Mathf.Lerp(0.35f, 1f, a) + 0.22f * Mathf.Sin(a * Mathf.PI) : Mathf.Lerp(0.12f, 1f, 1f - (1f - a) * (1f - a));
                var state = new Color32(Part((s.stays - s.age) / Dries), Part(1.1f - s.age / s.stays), 255, (byte)(s.shape * 85));
                uint n = Bytes(s.up), l = Bytes(s.along);
                Four(ref c, ref t, s.middle + (s.a - s.middle) * grown, s.middle + (s.b - s.middle) * grown, s.middle + (s.c - s.middle) * grown, s.middle + (s.d - s.middle) * grown, n, l, state);
            }
            Vector3 from = eye.transform.position;
            for (int i = 0; i < stainCount; i++)
            {
                var s = stains[i];
                if (s.who.Hidden || !s.who.Body.enabled) continue;
                var body = s.who.transform;
                var toEye = from - body.position;
                if (toEye.sqrMagnitude > 45f * 45f) continue;
                var rows = s.who.Rows;
                var state = new Color32(Part((StainStays - s.age) / Dries), Part(1.1f - s.age / StainStays), 158, (byte)(s.shape * 85));
                bool turned = body.rotation != Quaternion.identity;
                int start = c;
                float crept = Mathf.Clamp01(s.age / 9f), left = Mathf.Clamp01((StainStays - s.age) / Dries);
                crept *= 2f - crept;
                var right1 = Turned(s.along, s.bone, rows);
                if (turned) right1 = body.rotation * right1;
                for (int k = 0; k < s.corners; k++)
                {
                    int of = s.of[k];
                    ref var place = ref s.on.Skin.Places[of];
                    var p = Bent(place, rows);
                    int moves = Carries(place.Bones, place.Weights);
                    var up = Turned(s.ups[k], moves, rows).normalized;
                    if (s.face) p += Turned(s.off[k], moves, rows);
                    if (turned) up = body.rotation * up;
                    p = body.TransformPoint(p) + up * ((s.face ? 0.002f : 0.003f) + s.thick[k] * left);
                    // A little towards the eye, so that the folds of the finer mesh don't come through.
                    var way = from - p;
                    p += way * (s.face ? 0.002f / Mathf.Max(0.2f, way.magnitude) + 0.001f : 0.012f / Mathf.Max(0.2f, way.magnitude));
                    var along = right1 - up * Vector3.Dot(right1, up);
                    corners[c++] = new Corner { at = p, normal = Bytes(up), tangent = Bytes(along.normalized), state = state, uv = s.uv[k] + s.creeps[k] * crept };
                }
                for (int k = 0; k < s.triangles * 3; k++) triangles[t++] = (ushort)(start + s.tri[k]);
            }
            Vector3 right = eye.transform.right, high = eye.transform.up, back = -eye.transform.forward;
            uint facing = Bytes(back), level = Bytes(right);
            for (int i = 0; i < dropCount; i++)
            {
                ref var d = ref drops[i];
                var p = d.from + d.speed * d.age + Vector3.down * (0.5f * Falls * d.age * d.age);
                // A thick drop wobbles: long along its way, then round again.
                var now = d.speed + Vector3.down * (Falls * d.age);
                var way = now - back * Vector3.Dot(now, back);
                float fast = way.magnitude, pull = 1f + 0.35f * Mathf.Sin(d.age * 31f + d.turn) + Mathf.Min(1.3f, fast * 0.28f);
                Vector3 x = right, y = high;
                if (fast > 0.4f) { y = way / fast; x = Vector3.Cross(y, back); }
                x *= d.size / Mathf.Sqrt(pull); y *= d.size * pull;
                Four(ref c, ref t, p - x - y, p - x + y, p + x + y, p + x - y, facing, Bytes(x.normalized), new Color32(255, 255, 0, 255));
            }
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
            mesh.SetVertexBufferData(corners, 0, 0, c, 0, quiet);
            mesh.SetIndexBufferData(triangles, 0, 0, t, quiet);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, t) { bounds = mesh.bounds, vertexCount = c }, quiet);
            drawn.enabled = t > 0;
        }

        void Four(ref int c, ref int t, Vector3 a, Vector3 b, Vector3 d, Vector3 e, uint normal, uint tangent, Color32 state)
        {
            triangles[t++] = (ushort)c; triangles[t++] = (ushort)(c + 1); triangles[t++] = (ushort)(c + 2);
            triangles[t++] = (ushort)c; triangles[t++] = (ushort)(c + 2); triangles[t++] = (ushort)(c + 3);
            corners[c++] = new Corner { at = a, normal = normal, tangent = tangent, state = state, uv = new Vector2(0f, 0f) };
            corners[c++] = new Corner { at = b, normal = normal, tangent = tangent, state = state, uv = new Vector2(0f, 1f) };
            corners[c++] = new Corner { at = d, normal = normal, tangent = tangent, state = state, uv = new Vector2(1f, 1f) };
            corners[c++] = new Corner { at = e, normal = normal, tangent = tangent, state = state, uv = new Vector2(1f, 0f) };
        }
    }
}
