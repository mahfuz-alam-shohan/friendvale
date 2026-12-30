using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale
{
    /// <summary>
    /// Wild grass and flowers around the camera. The ground is cut into 16 m tiles; the tiles in range each
    /// get one small mesh, made when the player comes near and used again for another tile later. At most one
    /// tile is made per frame, so walking never stutters. Every tuft has its own distance at which the shader lets it
    /// sink into the ground, so the grass thins out and never ends in a ring.
    /// </summary>
    public sealed class GrassField : MonoBehaviour
    {
        public Material material;

        public const int Tile = 16;
        // Low, Medium, High: range in metres, share of the clumps kept.
        static readonly float[] Range = { 20f, 28f, 38f };
        static readonly float[] Share = { 0.8f, 0.92f, 1f };
        // Uncut grass at fences and walls is low, so it is only there close by.
        const float EdgeRange = 18f;
        static readonly int RangeId = Shader.PropertyToID("_FvGrassRange");

        sealed class Patch { public int tx, tz; public LandCell land; public Mesh mesh; public GameObject go; public bool edges; }

        struct Vertex { public Vector3 pos; public Color32 col; public Vector2 uv, corner; }

        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2),   // metres to the side, metres up
        };

        readonly Dictionary<long, Patch> live = new Dictionary<long, Patch>();
        readonly Stack<Patch> spare = new Stack<Patch>();
        readonly List<long> gone = new List<long>();
        Vertex[] verts = new Vertex[Tile * Tile * 20];
        ushort[] tris = new ushort[Tile * Tile * 30];
        Camera cam;
        int level = -1, landVersion = -1;

        // Cut close to each picture, so little of a card is worked out for nothing: its width at the foot, its width at the
        // top and its height, as parts of the picture. Printed by tools/art/grass.py.
        static readonly float[] Cut =
        {
            0.98f, 0.78f, 0.87f, 0.90f, 0.89f, 0.95f, 0.98f, 0.81f, 0.86f, 0.94f, 0.83f, 0.93f,
            0.64f, 0.94f, 0.94f, 0.60f, 0.72f, 0.91f, 0.70f, 0.69f, 0.88f, 0.78f, 0.69f, 0.88f,
            0.72f, 0.94f, 0.84f, 0.52f, 0.95f, 0.78f, 0.74f, 0.94f, 0.85f, 0.80f, 0.98f, 0.76f,
            0.74f, 0.98f, 0.83f, 0.66f, 0.98f, 0.89f, 0.72f, 0.98f, 0.86f, 0.50f, 0.96f, 0.81f,
        };
        // Pictures of the ground sheet (4 x 4, tools/art/grass.py) for each growth: grass, tall grass, white, yellow, purple, red, blue, clover.
        static readonly int[] First = { 0, 4, 8, 9, 10, 11, 12, 13 };

        static long Key(int tx, int tz) => ((long)tx << 32) | (uint)tz;

        void Update()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null || MapLayout.Current == null) return;
            int now = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, 2);
            if (now != level)
            {
                level = now;
                foreach (var p in live.Values) { p.go.SetActive(false); spare.Push(p); }
                live.Clear();
            }
            if (LandCell.Version != landVersion)
            {
                // A cell came or went: only the tiles on it are made again, or all grass would blink.
                landVersion = LandCell.Version;
                gone.Clear();
                foreach (var pair in live) if (pair.Value.land != LandOf(pair.Value.tx, pair.Value.tz)) gone.Add(pair.Key);
                foreach (long k in gone) { var p = live[k]; live.Remove(k); p.go.SetActive(false); spare.Push(p); }
            }
            Fill(cam.transform.position, 1);
        }

        /// <summary>All grass in reach of a place at once, for a camera that has jumped there.</summary>
        public void FillNow(Vector3 eye)
        {
            if (level < 0) level = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, 2);
            Fill(eye, int.MaxValue);
        }

        void Fill(Vector3 eye, int most)
        {
            float range = Range[level];
            Shader.SetGlobalFloat(RangeId, range);

            gone.Clear();
            foreach (var pair in live)
            {
                float d = DistanceTo(pair.Value.tx, pair.Value.tz, eye);
                if (d > range + 6f) gone.Add(pair.Key);
                else if (pair.Value.edges && pair.Value.go.activeSelf != d < EdgeRange) pair.Value.go.SetActive(d < EdgeRange);
            }
            foreach (long k in gone) { var p = live[k]; live.Remove(k); p.go.SetActive(false); spare.Push(p); }

            int tx0 = Mathf.FloorToInt((eye.x - range) / Tile), tx1 = Mathf.FloorToInt((eye.x + range) / Tile);
            int tz0 = Mathf.FloorToInt((eye.z - range) / Tile), tz1 = Mathf.FloorToInt((eye.z + range) / Tile);
            while (most-- > 0)
            {
                // The nearest missing tile.
                float best = range; int bx = 0, bz = 0; bool found = false;
                for (int tz = tz0; tz <= tz1; tz++)
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    if (live.ContainsKey(Key(tx, tz))) continue;
                    float d = DistanceTo(tx, tz, eye);
                    if (d < best || (!found && d <= best)) { best = d; bx = tx; bz = tz; found = true; }
                }
                if (!found) return;
                live[Key(bx, bz)] = Make(bx, bz);
            }
        }

        static float DistanceTo(int tx, int tz, Vector3 eye)
        {
            float dx = Mathf.Max(0f, Mathf.Max(tx * Tile - eye.x, eye.x - (tx + 1) * Tile));
            float dz = Mathf.Max(0f, Mathf.Max(tz * Tile - eye.z, eye.z - (tz + 1) * Tile));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static LandCell LandOf(int tx, int tz)
        {
            int cell = (int)MapLayout.CellSize;
            return LandCell.At(Mathf.FloorToInt(tx * Tile / (float)cell), Mathf.FloorToInt(tz * Tile / (float)cell));
        }

        static uint Hash(int x, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        Patch Make(int tx, int tz)
        {
            var p = spare.Count > 0 ? spare.Pop() : NewPatch();
            p.tx = tx; p.tz = tz;
            float ox = tx * Tile, oz = tz * Tile;
            int cell = (int)MapLayout.CellSize;
            int cx = Mathf.FloorToInt(ox / cell), cz = Mathf.FloorToInt(oz / cell);
            var land = LandCell.At(cx, cz);
            p.land = land;
            int nv = 0, nt = 0;
            float low = float.MaxValue, high = float.MinValue;
            if (land != null && land.growth != null && land.growth.Length == cell * cell)
            {
                float share = Share[level];
                for (int z = 0; z < Tile; z++)
                for (int x = 0; x < Tile; x++)
                {
                    int gx = tx * Tile + x, gz = tz * Tile + z;
                    int kind = land.growth[(gz - cz * cell) * cell + (gx - cx * cell)];
                    if (kind == 0) continue;
                    uint h = Hash(gx, gz);
                    if ((h & 255) / 255f > share) continue;
                    Clump(kind - 1, gx + ((h >> 8) & 255) / 255f, gz + ((h >> 16) & 255) / 255f, h, ox, oz, ref nv, ref nt, ref low, ref high);
                }
            }
            p.edges = nt == 0;      // nothing wild here: the tile only shows when its low tufts can be seen
            if (land != null && land.tufts != null)
                foreach (uint t in land.tufts)
                {
                    float x = cx * cell + (t & 4095) / 32f, z = cz * cell + (t >> 12 & 4095) / 32f;
                    if (x < ox || z < oz || x >= ox + Tile || z >= oz + Tile || nv + 4 > verts.Length) continue;
                    Edge(x, z, (t >> 24 & 15) / 50f, (t >> 28) / 15f, ox, oz, ref nv, ref nt, ref low, ref high);
                }
            p.edges &= nt > 0;
            var m = p.mesh;
            m.Clear();
            p.go.SetActive(nt > 0);
            if (nt == 0) return p;
            m.SetVertexBufferParams(nv, Layout);
            m.SetVertexBufferData(verts, 0, 0, nv);
            m.SetIndexBufferParams(nt, IndexFormat.UInt16);
            m.SetIndexBufferData(tris, 0, 0, nt);
            m.subMeshCount = 1;
            m.SetSubMesh(0, new SubMeshDescriptor(0, nt), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            m.bounds = new Bounds(new Vector3(Tile * 0.5f, (low + high) * 0.5f, Tile * 0.5f), new Vector3(Tile + 2f, high - low + 3f, Tile + 2f));
            p.go.transform.position = new Vector3(ox, 0f, oz);
            return p;
        }

        /// <summary>
        /// What grows on one square metre: a few tufts, each one card that the shader turns to the viewer. The first ones
        /// are seen from furthest away, the last only close by, so the grass thins out softly with distance.
        /// </summary>
        void Clump(int kind, float x, float z, uint h, float ox, float oz, ref int nv, ref int nt, ref float low, ref float high)
        {
            float drift = Mathf.PerlinNoise(x * 0.045f, z * 0.045f);
            for (int q = 0; q < 4 + (h >> 7 & 1); q++)
            {
                uint k = Hash((int)(h & 0xFFFFF) + q * 7919, q * 104729 + 13);
                float a = (k & 255) / 255f, b = ((k >> 8) & 255) / 255f, c = ((k >> 16) & 127) / 127f, d = ((k >> 23) & 127) / 127f;
                float rx = q == 0 ? x : x + (c - 0.5f) * 1.5f, rz = q == 0 ? z : z + (d - 0.5f) * 1.5f, y = MapLayout.HeightAt(rx, rz) - 0.015f;
                int cell; float size, wide = 1.2f;
                if (q == 0 && kind > 1) { cell = kind == 2 && b > 0.5f ? 14 : kind == 3 && b > 0.5f ? 15 : First[kind]; size = 0.42f + 0.20f * a; wide = 1f; }
                else if (kind == 1 && q < 2) { cell = q == 1 && b > 0.6f ? 7 : 4 + (int)(b * 2.99f); size = 0.62f + 0.42f * a; wide = 0.85f; }
                else { cell = (int)(b * 3.99f); size = 0.20f + 0.24f * a * a + 0.08f * drift; wide = 2.3f; }
                // How far away it still stands, as a part of the range.
                float far = q == 0 ? 0.45f + 0.55f * d : q == 1 ? 0.15f + 0.60f * c : q == 2 ? 0.44f * c : 0.28f * c;
                Card(cell, rx, y, rz, size, wide, far, k, drift, ox, oz, ref nv, ref nt, ref low, ref high);
            }
        }

        /// <summary>One tuft where the mower doesn't reach.</summary>
        void Edge(float x, float z, float up, float tall, float ox, float oz, ref int nv, ref int nt, ref float low, ref float high)
        {
            uint k = Hash((int)(x * 32f), (int)(z * 32f));
            float a = (k & 255) / 255f, b = ((k >> 8) & 255) / 255f, c = ((k >> 16) & 127) / 127f;
            bool high1 = b < tall * 0.7f;
            int cell = high1 ? 4 + (int)(c * 2.99f) : (int)(c * 3.99f);
            float size = high1 ? 0.30f + 0.26f * a * tall : 0.13f + 0.15f * a + 0.08f * tall, far = Mathf.Min(1f, (8f + 9f * ((k >> 23 & 127) / 127f)) / Range[level]);
            Card(cell, x, MapLayout.HeightAt(x, z) + up - 0.012f, z, size, high1 ? 0.8f : 1.9f, far, k, Mathf.PerlinNoise(x * 0.045f, z * 0.045f), ox, oz, ref nv, ref nt, ref low, ref high);
        }

        void Card(int cell, float rx, float y, float rz, float size, float wide, float far, uint k, float drift, float ox, float oz, ref int nv, ref int nt, ref float low, ref float high)
        {
            {
                low = Mathf.Min(low, y); high = Mathf.Max(high, y + 1.1f);
                float foot = Cut[cell * 3], head = Cut[cell * 3 + 1], tall = Cut[cell * 3 + 2];
                float u = (cell % 4 + 0.5f) / 4f, v0 = 1f - (cell / 4 + 1) / 4f + 0.002f, v1 = v0 + 0.248f * tall, side = (k >> 30 & 1) == 1 ? -0.125f : 0.125f;
                // Calm greens that shift slowly over the land, and a little of each tuft's own.
                float own = 0.86f + 0.14f * ((k >> 4 & 63) / 63f);
                var tint = new Color32((byte)(255f * own * (0.84f + 0.16f * drift)), (byte)(255f * own), (byte)(255f * own * (0.96f - 0.10f * drift)), (byte)(255f * far));
                var root = new Vector3(rx - ox, y, rz - oz);
                float half = size * wide * 0.5f;
                int n = nv;
                verts[nv++] = new Vertex { pos = root, col = tint, uv = new Vector2(u - side * foot, v0), corner = new Vector2(-half * foot, 0f) };
                verts[nv++] = new Vertex { pos = root, col = tint, uv = new Vector2(u + side * foot, v0), corner = new Vector2(half * foot, 0f) };
                verts[nv++] = new Vertex { pos = root, col = tint, uv = new Vector2(u - side * head, v1), corner = new Vector2(-half * head, size * tall) };
                verts[nv++] = new Vertex { pos = root, col = tint, uv = new Vector2(u + side * head, v1), corner = new Vector2(half * head, size * tall) };
                tris[nt++] = (ushort)n; tris[nt++] = (ushort)(n + 2); tris[nt++] = (ushort)(n + 1);
                tris[nt++] = (ushort)(n + 1); tris[nt++] = (ushort)(n + 2); tris[nt++] = (ushort)(n + 3);
            }
        }

        /// <summary>For the speed test: grass away, or back.</summary>
        public void Hide(bool on)
        {
            enabled = !on;
            foreach (var p in live.Values) p.go.SetActive(false);
            if (on) return;
            foreach (var p in live.Values) spare.Push(p);
            live.Clear();
        }

        Patch NewPatch()
        {
            var go = new GameObject("Grass");
            go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = "Grass" };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return new Patch { go = go, mesh = mesh };
        }

        void OnDestroy() => ClearAll();

        void ClearAll()
        {
            foreach (var p in live.Values) spare.Push(p);
            live.Clear();
            while (spare.Count > 0)
            {
                var p = spare.Pop();
                if (Application.isPlaying) { Destroy(p.mesh); Destroy(p.go); }
                else { DestroyImmediate(p.mesh); DestroyImmediate(p.go); }
            }
        }

        /// <summary>For the builder's still pictures: all grass around a point at once. Call EndStill afterwards.</summary>
        public void Still(Vector3 eye, int quality)
        {
            ClearAll();
            level = quality;
            Fill(eye, 1000);
        }

        public void EndStill() => ClearAll();
    }
}
