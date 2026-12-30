using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// What stands on the ground leaves its mark on it: bare earth and old leaves round a trunk, a worn strip under a
    /// fence, damp soil along a wall, and the dark where hardly any sky reaches. On open land the marks go into each
    /// cell's own map (what grows where), four to a metre; on verges and pavements they are a few faces of the same
    /// surface with their shade worked in. All of it is worked out here once, so the phone reads as much as before.
    /// </summary>
    public sealed class Footings
    {
        /// <summary>Pixels to a metre in a cell's map where something stands.</summary>
        public const int Fine = 4;

        /// <summary>A round or a turned box on the ground. soil: how bare (0 to 1), out to `reach` metres; shade: how dark, out to `fall`.</summary>
        struct Mark { public float x, z, hx, hz, sin, cos, soil, reach, shade, fall; }

        readonly List<Mark> marks = new List<Mark>();
        List<int>[] byCell;

        public int Count => marks.Count;

        public void Round(float x, float z, float radius, float soil, float reach, float shade, float fall) =>
            Box(x, z, 0f, 0f, 0f, soil, reach + radius, shade, fall + radius);

        /// <summary>A trunk, half as wide as `girth` metres: bare earth and old leaves, fewer and fewer between the blades further out.</summary>
        public void Tree(float x, float z, float girth)
        {
            Round(x, z, girth * 1.6f, 1f, 0.55f + girth * 2.6f, 0.72f, 0.35f + girth * 1.2f);
            Round(x, z, girth, 0.55f, 1.1f + girth * 5f, 0f, 0f);
        }

        /// <summary>A bush keeps the light from the soil under it; small plants only a little.</summary>
        public void Bush(float x, float z, float radius, bool low)
        {
            if (low) Round(x, z, radius, 0.6f, 0.2f, 0.4f, 0.25f);
            else Round(x, z, radius, 0.9f, 0.55f, 0.8f, 0.6f);
        }

        public void Rock(float x, float z, float radius) => Round(x, z, radius * 0.8f, 0.85f, 0.35f + 0.2f * radius, 0.7f, 0.25f + 0.25f * radius);

        public void Box(float x, float z, float halfX, float halfZ, float yaw, float soil, float reach, float shade, float fall)
        {
            float a = yaw * Mathf.PI / 180f;
            marks.Add(new Mark { x = x, z = z, hx = halfX, hz = halfZ, sin = Mathf.Sin(a), cos = Mathf.Cos(a), soil = soil, reach = reach, shade = shade, fall = fall });
            byCell = null;
        }

        List<int> In(int cx, int cz)
        {
            if (byCell == null)
            {
                byCell = new List<int>[MapLayout.CellsPerSide * MapLayout.CellsPerSide];
                for (int i = 0; i < marks.Count; i++)
                {
                    var m = marks[i];
                    float r = Mathf.Sqrt(m.hx * m.hx + m.hz * m.hz) + 1.5f * Mathf.Max(m.reach, m.fall) + 0.5f;
                    MapLayout.CellOf(m.x - r, m.z - r, out int x0, out int z0);
                    MapLayout.CellOf(m.x + r, m.z + r, out int x1, out int z1);
                    for (int z = Mathf.Max(0, z0); z <= Mathf.Min(MapLayout.CellsPerSide - 1, z1); z++)
                    for (int x = Mathf.Max(0, x0); x <= Mathf.Min(MapLayout.CellsPerSide - 1, x1); x++)
                    {
                        int c = z * MapLayout.CellsPerSide + x;
                        if (byCell[c] == null) byCell[c] = new List<int>();
                        byCell[c].Add(i);
                    }
                }
            }
            return byCell[cz * MapLayout.CellsPerSide + cx];
        }

        /// <summary>
        /// A cell's map (lawn, forest, stone; over half dry, under half shaded) made finer, with the marks of all that
        /// stands there. Gives the same map back where nothing does.
        /// </summary>
        public Color32[] Stamp(Color32[] rough, int side, int cx, int cz, out int across)
        {
            across = side;
            var here = In(cx, cz);
            if (here == null) return rough;
            int n = across = side * Fine;
            var kind = new Vector3[n * n];
            var dim = new float[n * n];
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                float u = Mathf.Clamp((x + 0.5f) / Fine - 0.5f, 0f, side - 1f), v = Mathf.Clamp((z + 0.5f) / Fine - 0.5f, 0f, side - 1f);
                int x0 = Mathf.Min((int)u, side - 2), z0 = Mathf.Min((int)v, side - 2);
                float fx = u - x0, fz = v - z0;
                Color32 a = rough[z0 * side + x0], b = rough[z0 * side + x0 + 1], c = rough[(z0 + 1) * side + x0], d = rough[(z0 + 1) * side + x0 + 1];
                float Mix(byte p, byte q, byte r, byte s) => ((p * (1f - fx) + q * fx) * (1f - fz) + (r * (1f - fx) + s * fx) * fz) / 255f;
                kind[z * n + x] = new Vector3(Mix(a.r, b.r, c.r, d.r), Mix(a.g, b.g, c.g, d.g), Mix(a.b, b.b, c.b, d.b));
                dim[z * n + x] = Mix(a.a, b.a, c.a, d.a);
            }
            float ox = cx * MapLayout.CellSize, oz = cz * MapLayout.CellSize, step = 1f / Fine;
            var soil = new float[n * n];
            var open = new float[n * n];
            for (int i = 0; i < open.Length; i++) open[i] = 1f;
            foreach (int k in here)
            {
                var m = marks[k];
                float far = 1.5f * Mathf.Max(m.reach, m.fall), ex = Mathf.Abs(m.cos) * m.hx + Mathf.Abs(m.sin) * m.hz + far, ez = Mathf.Abs(m.sin) * m.hx + Mathf.Abs(m.cos) * m.hz + far;
                int x0 = Mathf.Max(0, (int)((m.x - ex - ox) * Fine)), x1 = Mathf.Min(n - 1, (int)((m.x + ex - ox) * Fine) + 1);
                int z0 = Mathf.Max(0, (int)((m.z - ez - oz) * Fine)), z1 = Mathf.Min(n - 1, (int)((m.z + ez - oz) * Fine) + 1);
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float wx = ox + (x + 0.5f) * step, wz = oz + (z + 0.5f) * step, dx = wx - m.x, dz = wz - m.z;
                    float ax = Mathf.Max(0f, Mathf.Abs(dx * m.cos - dz * m.sin) - m.hx), az = Mathf.Max(0f, Mathf.Abs(dx * m.sin + dz * m.cos) - m.hz);
                    float d = Mathf.Sqrt(ax * ax + az * az);
                    // Never an even ring: the edge wanders in and out by almost half.
                    float wander = 0.55f + 0.9f * (0.5f * Noise(wx * 1.1f, wz * 1.1f) + 0.5f * Noise(wx * 3.3f, wz * 3.3f));
                    int at = z * n + x;
                    float s = m.reach > 0f ? m.soil * Fade(d / (m.reach * wander)) : 0f;
                    if (s > soil[at]) soil[at] = s;
                    if (m.fall > 0f) open[at] = Mathf.Min(open[at], 1f - m.shade * Fade(d / m.fall));
                }
            }
            var fine = new Color32[n * n];
            for (int i = 0; i < fine.Length; i++)
            {
                float s = soil[i], dry = Mathf.Max(0f, dim[i] * 2f - 1f), dark = Mathf.Max(0f, 1f - dim[i] * 2f);
                dark = 1f - (1f - dark) * open[i];
                var w = kind[i];
                byte B(float q) => (byte)(Mathf.Clamp01(q) * 255f + 0.5f);
                fine[i] = new Color32(B(w.x * (1f - s)), B(w.y + (1f - w.y) * s), B(w.z * (1f - s)), B(0.5f + 0.5f * dry * (1f - s) * (1f - dark) - 0.5f * dark));
            }
            return fine;
        }

        /// <summary>1 at the foot, 0 at the edge, soft at both ends.</summary>
        static float Fade(float t) { t = Mathf.Clamp01(1f - t); return t * t * (3f - 2f * t); }

        static float Noise(float x, float z)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z);
            float u = x - xi, v = z - zi;
            u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
            return Mathf.Lerp(Mathf.Lerp(H(xi, zi), H(xi + 1, zi), u), Mathf.Lerp(H(xi, zi + 1), H(xi + 1, zi + 1), u), v);
        }

        static float H(int x, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        // ---------------------------------------------------------------- on verges and pavements

        const float Above = 0.016f;   // over the surface it belongs to

        /// <summary>
        /// The dark round a foot on a street's surface. `along` is the way the street runs, its y the rise to a metre; stretch: how much
        /// longer than wide. The
        /// outer edge has the surface's own shade and picture, so no edge shows; on a verge the shader turns the dark part to bare earth.
        /// </summary>
        public static void Disc(MeshBatch m, Vector3 at, Vector3 along, float inner, float outer, float stretch, Surface s, float dark, float open, int seed)
        {
            const int k = 9;
            int c = m.Corner(at + Vector3.up * Above, Vector3.up, s, MeshBatch.White, 0f, dark);
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < k; i++)
                {
                    float a = (i + 0.5f * ring) * Mathf.PI * 2f / k, r = ring == 1 ? outer : inner * (0.72f + 0.56f * H(seed + i, 17));
                    float run = Mathf.Cos(a) * r * stretch, side = Mathf.Sin(a) * r;
                    var o = new Vector3(along.x * run - along.z * side, 0f, along.z * run + along.x * side);
                    o.y = (o.x * along.x + o.z * along.z) * along.y + Above;
                    m.Corner(at + o, Vector3.up, s, MeshBatch.White, 0f, ring == 1 ? open : Mathf.Lerp(dark, open, 0.42f));
                }
            for (int i = 0; i < k; i++)
            {
                int j = (i + 1) % k, a = c + 1 + i, b = c + 1 + j, p = c + 1 + k + i, q = c + 1 + k + (i + k - 1) % k;
                m.tri.Add(c); m.tri.Add(b); m.tri.Add(a);
                m.tri.Add(a); m.tri.Add(b); m.tri.Add(p);
                m.tri.Add(a); m.tri.Add(p); m.tri.Add(q);
            }
        }

        /// <summary>The same under something with corners: a bench, a planter.</summary>
        public static void Under(MeshBatch m, Vector3 at, float yaw, Vector3 along, float halfX, float halfZ, float reach, Surface s, float dark, float open)
        {
            float a = yaw * Mathf.PI / 180f, sn = Mathf.Sin(a), cs = Mathf.Cos(a);
            int c = m.pos.Count;
            void P(float x, float z, float shade)
            {
                var o = new Vector3(x * cs + z * sn, 0f, -x * sn + z * cs);
                o.y = (o.x * along.x + o.z * along.z) * along.y + Above;
                m.Corner(at + o, Vector3.up, s, MeshBatch.White, 0f, shade);
            }
            float ix = halfX, iz = halfZ, ox = halfX + reach, oz = halfZ + reach;
            // Clockwise from above: inner corners 0 to 3, then two outer corners for each.
            P(-ix, -iz, dark); P(-ix, iz, dark); P(ix, iz, dark); P(ix, -iz, dark);
            P(-ix, -oz, open); P(-ox, -iz, open); P(-ox, iz, open); P(-ix, oz, open);
            P(ix, oz, open); P(ox, iz, open); P(ox, -iz, open); P(ix, -oz, open);
            void T(int i, int j, int k) { m.tri.Add(c + i); m.tri.Add(c + j); m.tri.Add(c + k); }
            T(0, 1, 2); T(0, 2, 3);
            T(0, 4, 5); T(1, 6, 7); T(2, 8, 9); T(3, 10, 11);
            T(0, 5, 6); T(0, 6, 1); T(1, 7, 8); T(1, 8, 2); T(2, 9, 10); T(2, 10, 3); T(3, 11, 4); T(3, 4, 0);
        }
    }
}
