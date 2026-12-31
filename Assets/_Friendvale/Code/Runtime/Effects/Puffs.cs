using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale
{
    public enum Puff { Smoke, Flame, Drop, Spray, Foam, Glass, Spark }

    /// <summary>
    /// Smoke, fire, water, foam and crumbs of glass: small pictures that always face the camera, all of them in one mesh and one draw. Nothing
    /// is there while nothing smokes. The sums are plain, a few hundred at most; the light is worked out at the corners, not in every pixel.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class Puffs : MonoBehaviour
    {
        public const int Most = 420;

        struct One
        {
            public Puff kind; public Vector3 at, speed; public float age, life, from, to, turn, spin, light, alpha; public byte cell; public bool rests;
        }

        struct Corner { public Vector3 at; public Color32 colour; public Vector3 uv; }      // uv.z: 1 shines by itself

        static Puffs here;
        static readonly System.Random dice = new System.Random(5);

        readonly One[] all = new One[Most];
        readonly float[] depth = new float[Most];
        readonly int[] order = new int[Most];
        readonly Corner[] corners = new Corner[Most * 4];
        int count;
        Mesh mesh;
        MeshRenderer drawn;
        Camera eye;

        public static int Count => here != null ? here.count : 0;

        static Puffs Here
        {
            get
            {
                if (here != null) return here;
                var go = new GameObject("Puffs");
                if (Application.isPlaying) DontDestroyOnLoad(go); else go.hideFlags = HideFlags.HideAndDontSave;
                here = go.AddComponent<Puffs>();
                here.Make();
                return here;
            }
        }

        void Make()
        {
            mesh = new Mesh { name = "Puffs", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(Most * 4, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3));
            var tri = new ushort[Most * 6];
            for (int i = 0; i < Most; i++)
            {
                int t = i * 6, c = i * 4;
                tri[t] = (ushort)c; tri[t + 1] = (ushort)(c + 1); tri[t + 2] = (ushort)(c + 2); tri[t + 3] = (ushort)c; tri[t + 4] = (ushort)(c + 2); tri[t + 5] = (ushort)(c + 3);
            }
            mesh.SetIndexBufferParams(tri.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(tri, 0, 0, tri.Length);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            drawn = gameObject.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = Resources.Load<Material>("Effects/Puffs") ?? Skin();
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            drawn.lightProbeUsage = LightProbeUsage.Off;
            drawn.reflectionProbeUsage = ReflectionProbeUsage.Off;
            drawn.enabled = false;
        }

        static Material Skin()
        {
            var m = new Material(Resources.Load<Shader>("Effects/Puffs")) { hideFlags = HideFlags.HideAndDontSave };
            m.SetTexture("_Sheet", Resources.Load<Texture2D>("Effects/puffs"));
            return m;
        }

        void OnDestroy() { if (here == this) here = null; if (mesh != null) DestroyImmediate(mesh); }

        static float Roll(float a, float b) => a + (b - a) * (float)dice.NextDouble();

        static void Add(One p)
        {
            var h = Here;
            if (h.count >= Most)
            {
                // Full: the one nearest its end makes room.
                int old = 0; float most = -1f;
                for (int i = 0; i < Most; i += 3) { float t = h.all[i].age / h.all[i].life; if (t > most) { most = t; old = i; } }
                h.all[old] = p;
                return;
            }
            h.all[h.count++] = p;
        }

        /// <summary>grey: 1 white steam, 0 black.</summary>
        public static void Smoke(Vector3 at, Vector3 speed, float from, float to, float life, float grey, float alpha) => Add(new One
        {
            kind = Puff.Smoke, at = at, speed = speed + new Vector3(Roll(-0.25f, 0.25f), Roll(-0.1f, 0.25f), Roll(-0.25f, 0.25f)), from = from, to = to * Roll(0.8f, 1.2f), life = life * Roll(0.8f, 1.2f),
            turn = Roll(0f, 6.3f), spin = Roll(-0.35f, 0.35f), light = grey, alpha = alpha, cell = (byte)Roll(0f, 1.99f),
        });

        public static void Flame(Vector3 at, Vector3 speed, float size, float life, float strong) => Add(new One
        {
            kind = Puff.Flame, at = at, speed = speed, from = size, to = size * 0.35f, life = life * Roll(0.7f, 1.3f), turn = Roll(-0.35f, 0.35f), spin = Roll(-0.6f, 0.6f), light = 1f, alpha = 0.6f + 0.4f * strong, cell = (byte)(2 + (int)Roll(0f, 1.99f)),
        });

        /// <summary>A jet of water: single drops with a fine mist round them. Call it each frame; much: drops a second.</summary>
        public static void Water(Vector3 at, Vector3 speed, float spread, float much, float size = 1f)
        {
            float n = much * (Application.isPlaying ? Time.deltaTime : 0.05f);
            int whole = (int)n + ((float)dice.NextDouble() < n - (int)n ? 1 : 0);
            float fast = speed.magnitude;
            for (int i = 0; i < whole; i++)
            {
                var v = speed + new Vector3(Roll(-1f, 1f), Roll(-1f, 1f), Roll(-1f, 1f)) * (spread * fast);
                bool mist = (i & 3) == 0;
                Add(new One { kind = mist ? Puff.Spray : Puff.Drop, at = at + v * Roll(0f, 0.02f), speed = v, from = (mist ? 0.10f : 0.028f) * size, to = (mist ? 0.42f : 0.022f) * size, life = mist ? 0.55f : 0.8f, turn = Roll(0f, 6.3f), light = 1f, alpha = mist ? 0.16f : 0.7f, cell = (byte)(mist ? 5 : 4) });
            }
        }

        /// <summary>Several at once from about one place.</summary>
        public static void Burst(Puff kind, Vector3 at, Vector3 speed, float room, float fast, int many)
        {
            for (int i = 0; i < many; i++)
            {
                var v = speed + new Vector3(Roll(-1f, 1f), Roll(-0.3f, 1f), Roll(-1f, 1f)) * fast;
                var from = at + new Vector3(Roll(-1f, 1f), Roll(-0.6f, 0.6f), Roll(-1f, 1f)) * room;
                if (kind == Puff.Glass) Add(new One { kind = kind, at = from, speed = v, from = Roll(0.012f, 0.03f), to = 0.012f, life = Roll(3f, 7f), turn = Roll(0f, 6.3f), spin = Roll(-9f, 9f), light = 1f, alpha = 0.85f, cell = 7 });
                else if (kind == Puff.Foam) Add(new One { kind = kind, at = from, speed = v, from = Roll(0.03f, 0.08f), to = 0.03f, life = Roll(0.6f, 1.5f), turn = Roll(0f, 6.3f), light = 1f, alpha = 0.9f, cell = 6 });
                else if (kind == Puff.Spark) Add(new One { kind = kind, at = from, speed = v, from = Roll(0.010f, 0.020f), to = 0.006f, life = Roll(0.2f, 0.5f), light = 1f, alpha = 1f, cell = 4 });
                else Add(new One { kind = Puff.Spray, at = from, speed = v, from = 0.12f, to = Roll(0.5f, 1.0f), life = Roll(0.5f, 1.1f), turn = Roll(0f, 6.3f), spin = Roll(-1f, 1f), light = 1f, alpha = 0.24f, cell = 5 });
            }
        }

        public static void Clear() { if (here != null) here.count = 0; }

        void LateUpdate() => Step(Time.deltaTime);

        /// <summary>Moves everything on and draws it anew. Pictures in the editor call it themselves.</summary>
        public static void Forward(float seconds, Camera with)
        {
            Here.eye = with;
            for (float t = 0f; t < seconds; t += 0.05f) Here.Step(0.05f);
            Here.Step(0f);
        }

        void Step(float dt)
        {
            if (count == 0) { if (drawn.enabled) drawn.enabled = false; return; }
            for (int i = 0; i < count; i++)
            {
                ref var p = ref all[i];
                p.age += dt;
                if (p.age >= p.life) { all[i--] = all[--count]; continue; }
                if (p.rests) continue;
                float slows = 0f, falls = 0f;
                switch (p.kind)
                {
                    case Puff.Smoke: slows = 0.9f; falls = -0.35f; break;
                    case Puff.Flame: slows = 0.6f; falls = -1.5f; break;
                    case Puff.Drop: slows = 0.15f; falls = 9.8f; break;
                    case Puff.Spray: slows = 2.6f; falls = 1.2f; break;
                    case Puff.Foam: slows = 0.8f; falls = 6f; break;
                    case Puff.Spark: slows = 0.6f; falls = 7f; break;
                    case Puff.Glass: slows = 0.2f; falls = 9.8f; break;
                }
                p.speed *= 1f / (1f + slows * dt);
                p.speed.y -= falls * dt;
                p.at += p.speed * dt;
                p.turn += p.spin * dt;
                if (p.kind != Puff.Glass || p.speed.y >= 0f) continue;
                // Crumbs lie still where they land.
                float floor = World.Map.MapLayout.Current != null ? World.Map.MapLayout.HeightAt(p.at.x, p.at.z) + 0.015f : 0.015f;
                if (p.at.y < floor) { p.at.y = floor; p.rests = true; }
            }
            if (eye == null) eye = Camera.main;
            if (eye == null || count == 0) { drawn.enabled = false; return; }
            Draw();
        }

        void Draw()
        {
            var t = eye.transform;
            Vector3 from = t.position, ahead = t.forward, right = t.right, up = t.up;
            for (int i = 0; i < count; i++) { order[i] = i; depth[i] = -Vector3.Dot(all[i].at - from, ahead); }
            Array.Sort(depth, order, 0, count);         // the furthest first
            for (int n = 0; n < count; n++)
            {
                ref var p = ref all[order[n]];
                float a = p.age / p.life, size = p.from + (p.to - p.from) * (p.kind == Puff.Smoke || p.kind == Puff.Spray ? Mathf.Sqrt(a) : a);
                float see = p.alpha;
                switch (p.kind)
                {
                    case Puff.Smoke: see *= Mathf.Min(1f, a * 6f) * (1f - a) * (1f - a * 0.4f); break;
                    case Puff.Flame: see *= Mathf.Min(1f, a * 8f) * (1f - a * a); break;
                    case Puff.Spray: see *= 1f - a; break;
                    case Puff.Glass: see *= Mathf.Min(1f, (1f - a) * 4f); break;
                    default: see *= Mathf.Min(1f, (1f - a) * 3f); break;
                }
                // What comes very near the eye thins out instead of filling the picture.
                see *= Mathf.Clamp01((-depth[n] - 0.35f) / Mathf.Max(0.3f, size));
                float c = Mathf.Cos(p.turn) * size, s = Mathf.Sin(p.turn) * size;
                Vector3 x = right * c + up * s, y = up * c - right * s;
                if (p.kind == Puff.Drop || p.kind == Puff.Spark)
                {
                    // Drops are streaks along their way.
                    var way = p.speed - ahead * Vector3.Dot(p.speed, ahead);
                    float w = way.magnitude;
                    if (w > 0.5f) { way /= w; y = way * (size + w * 0.012f); x = Vector3.Cross(ahead, way) * size * 0.6f; }
                }
                byte light = (byte)(255f * Mathf.Clamp01(p.light)), alpha = (byte)(255f * Mathf.Clamp01(see));
                var colour = p.kind == Puff.Spark ? new Color32(255, 214, 140, alpha) : p.kind == Puff.Flame ? new Color32(255, (byte)(255 - 60 * a), (byte)(255 - 150 * a), alpha) : new Color32(light, light, light, alpha);
                float u = (p.cell & 3) * 0.25f, v = p.cell < 4 ? 0.5f : 0f, own = p.kind == Puff.Flame || p.kind == Puff.Spark ? 1f : 0f;
                const float e = 0.004f;
                int k = n * 4;
                corners[k] = new Corner { at = p.at - x - y, colour = colour, uv = new Vector3(u + e, v + e, own) };
                corners[k + 1] = new Corner { at = p.at - x + y, colour = colour, uv = new Vector3(u + e, v + 0.5f - e, own) };
                corners[k + 2] = new Corner { at = p.at + x + y, colour = colour, uv = new Vector3(u + 0.25f - e, v + 0.5f - e, own) };
                corners[k + 3] = new Corner { at = p.at + x - y, colour = colour, uv = new Vector3(u + 0.25f - e, v + e, own) };
            }
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
            mesh.SetVertexBufferData(corners, 0, 0, count * 4, 0, quiet);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, count * 6) { bounds = mesh.bounds, vertexCount = count * 4 }, quiet);
            drawn.enabled = true;
        }
    }
}
