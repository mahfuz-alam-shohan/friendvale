using System.Collections.Generic;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Faces collected for one mesh that uses the shared building material: position, normal,
    /// (texture u, v, layer, spare number) and colour (paint in rgb, baked shade in alpha).
    /// Streets, fences, houses and street pieces all end up in batches like this, so a whole
    /// block of town is one draw.
    /// </summary>
    public sealed class MeshBatch
    {
        public readonly List<Vector3> pos = new List<Vector3>();
        public readonly List<Vector3> nrm = new List<Vector3>();
        public readonly List<Vector4> uv = new List<Vector4>();
        public readonly List<Color32> col = new List<Color32>();
        public readonly List<int> tri = new List<int>();

        public static readonly Color32 White = new Color32(255, 255, 255, 255);

        /// <summary>One flat-shaded face through four corners. Its front is the side `facing` points to.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Surface s, Color32 paint, float spare = 0f)
        {
            Face(a, b, c, d, facing, s, paint, spare, 1f, 1f, 1f, 1f);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 facing, Surface s, Color32 paint)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            if (n.sqrMagnitude < 0.5f) return;
            bool flip = Vector3.Dot(n, facing) < 0f;
            if (flip) n = -n;
            int k = pos.Count;
            Add(a, n, s, paint, 0f, 1f); Add(b, n, s, paint, 0f, 1f); Add(c, n, s, paint, 0f, 1f);
            tri.Add(k); tri.Add(flip ? k + 2 : k + 1); tri.Add(flip ? k + 1 : k + 2);
        }

        /// <summary>The same with a shade (0 dark to 1 open) at each corner.</summary>
        public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Surface s, Color32 paint, float spare,
            float sa, float sb, float sc, float sd)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(c - a, d - a);
            if (n.sqrMagnitude < 1e-10f) return;
            n = n.normalized;
            bool flip = Vector3.Dot(n, facing) < 0f;
            if (flip) n = -n;
            int k = pos.Count;
            Add(a, n, s, paint, spare, sa); Add(b, n, s, paint, spare, sb);
            Add(c, n, s, paint, spare, sc); Add(d, n, s, paint, spare, sd);
            if (!flip) { tri.Add(k); tri.Add(k + 1); tri.Add(k + 2); tri.Add(k); tri.Add(k + 2); tri.Add(k + 3); }
            else { tri.Add(k); tri.Add(k + 2); tri.Add(k + 1); tri.Add(k); tri.Add(k + 3); tri.Add(k + 2); }
        }

        /// <summary>
        /// Adds another batch, moved, without its smallest loose parts: anything whose whole skin is under `least`
        /// square metres (knobs, posts, trims). For things seen from far away.
        /// </summary>
        public void AddWithout(MeshBatch other, Vector3 move, float least)
        {
            // Parts are found by corners that lie in the same spot.
            var spot = new Dictionary<(int, int, int), int>();
            var root = new int[other.pos.Count];
            for (int i = 0; i < root.Length; i++)
            {
                var p = other.pos[i];
                var key = (Mathf.RoundToInt(p.x * 100f), Mathf.RoundToInt(p.y * 100f), Mathf.RoundToInt(p.z * 100f));
                if (!spot.TryGetValue(key, out int first)) spot[key] = first = i;
                root[i] = first;
            }
            int Find(int a) { while (root[a] != a) a = root[a] = root[root[a]]; return a; }
            for (int i = 0; i < other.tri.Count; i += 3)
            {
                int a = Find(other.tri[i]);
                root[Find(other.tri[i + 1])] = a;
                root[Find(other.tri[i + 2])] = Find(a);
            }
            var skin = new Dictionary<int, float>();
            for (int i = 0; i < other.tri.Count; i += 3)
            {
                Vector3 a = other.pos[other.tri[i]], b = other.pos[other.tri[i + 1]], c = other.pos[other.tri[i + 2]];
                int r = Find(other.tri[i]);
                skin.TryGetValue(r, out float have);
                skin[r] = have + Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            }
            var to = new int[other.pos.Count];
            for (int i = 0; i < to.Length; i++) to[i] = -1;
            for (int i = 0; i < other.tri.Count; i++)
            {
                int v = other.tri[i];
                if (skin[Find(v)] < least) continue;
                if (to[v] < 0)
                {
                    to[v] = pos.Count;
                    pos.Add(other.pos[v] + move); nrm.Add(other.nrm[v]); uv.Add(other.uv[v]); col.Add(other.col[v]);
                }
                tri.Add(to[v]);
            }
        }

        /// <summary>One corner on its own, for shapes that share theirs. Gives its number.</summary>
        internal int Corner(Vector3 p, Vector3 n, Surface s, Color32 paint, float spare, float shade)
        {
            Add(p, n, s, paint, spare, shade);
            return pos.Count - 1;
        }

        void Add(Vector3 p, Vector3 n, Surface s, Color32 paint, float spare, float shade)
        {
            pos.Add(p);
            nrm.Add(n);
            var t = Planar(p, n) / Tile(s);
            uv.Add(new Vector4(t.x, t.y, (int)s, spare));
            col.Add(new Color32(paint.r, paint.g, paint.b, (byte)(Mathf.Clamp01(shade) * 255f)));
        }

        /// <summary>Texture position in metres on a face; the building shader works out bump directions the same way.</summary>
        static Vector2 Planar(Vector3 p, Vector3 n)
        {
            if (Mathf.Abs(n.y) > 0.99f) return new Vector2(p.x, p.z);
            var t = Vector3.Cross(n, Vector3.up).normalized;
            var b = Vector3.Cross(t, n);
            return new Vector2(Vector3.Dot(p, t), Vector3.Dot(p, b));
        }

        static readonly float[] Tiles = { 3f, 2f, 1.7f, 2.6f, 2.2f, 2.4f, 2f, 2f, 1.5f, 1f, 2.4f, 5f, 3f, 1.6f, 2f, 1.5f, 4f, 1.6f, 2.5f, 1f, 4f, 2.4f, 1.2f, 1f };
        public static float Tile(Surface s) => Tiles[(int)s];
    }

    /// <summary>The surfaces in the building texture array, in order (tools/art/kit.py LAYERS).</summary>
    public enum Surface
    {
        Plaster, Brick, Siding, ClayTile, Slate, Shingle, Stone, Wood, Paint, Glass,
        Paving, Asphalt, Cobble, Metal, PaleBrick, Hedge, Lawn, Planks, Soil, Signs,
        Concrete, WornBrick, Tiles, Signs2,
    }
}
