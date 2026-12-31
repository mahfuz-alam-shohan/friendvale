using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Townsfolk
{
    /// <summary>
    /// Where people walk: both pavements of the town's streets and the paths of the square, as points a few steps apart with their
    /// neighbours. Made once from the map, without looking at the world, so it costs nothing while playing.
    /// </summary>
    public sealed class WalkMap
    {
        public const float Step = 6f;

        public readonly List<Vector3> At = new List<Vector3>();
        public readonly List<List<int>> Next = new List<List<int>>();
        readonly Dictionary<int, List<int>> cells = new Dictionary<int, List<int>>();
        const float Cell = 16f;
        readonly List<int> close = new List<int>();

        public WalkMap(MapData map)
        {
            if (map == null || map.town == null) return;
            var line = new List<int>();
            var ends = new HashSet<int>();
            foreach (var r in map.roads)
            {
                if (!r.built || r.kind != "street") continue;
                float beside = r.width * 0.5f + 2.7f;
                foreach (float side in new[] { 1f, -1f })
                {
                    int before = -1;
                    bool fresh = true;     // the line has just begun: at its start, or past a side street
                    for (int i = 0; i + 1 < r.points.Length; i++)
                    {
                        var a = new Vector3(r.points[i].x, 0f, r.points[i].z); var b = new Vector3(r.points[i + 1].x, 0f, r.points[i + 1].z);
                        float length = (b - a).magnitude;
                        if (length < 0.5f) continue;
                        var along = (b - a) / length;
                        var off = new Vector3(along.z, 0f, -along.x) * (beside * side);
                        int parts = Mathf.Max(1, Mathf.RoundToInt(length / Step));
                        for (int k = 0; k <= parts; k++)
                        {
                            var p = a + along * (length * k / parts) + off;
                            if (Taken(map, p)) { if (before >= 0) ends.Add(before); before = -1; fresh = true; continue; }
                            if (before >= 0 && (At[before] - p).sqrMagnitude < 2.5f * 2.5f) continue;     // a bend: one point is enough
                            int me = Add(p);
                            if (before >= 0) Link(before, me);
                            before = me;
                            if (fresh) { ends.Add(me); fresh = false; }
                        }
                    }
                    if (before >= 0) ends.Add(before);
                }
            }
            Square(map);
            // Over the road at the corners, straight across.
            foreach (int i in ends)
            {
                Near(At[i], 14.5f, line);
                foreach (int j in line)
                {
                    if (j == i) continue;
                    var d = At[j] - At[i];
                    if (Mathf.Min(Mathf.Abs(d.x), Mathf.Abs(d.z)) < 1.6f && Flat(d) > 81f && Taken(map, (At[i] + At[j]) * 0.5f)) Link(i, j);
                }
            }
            // Where two ways only nearly meet: from one line to the next where they come close.
            int all = At.Count;
            for (int i = 0; i < all; i++)
            {
                Near(At[i], 9.6f, line);
                foreach (int j in line)
                {
                    if (j <= i || Next[i].Contains(j) || Next[i].Count > 2 && Next[j].Count > 2) continue;
                    // Straight on, two steps away, is no corner.
                    bool known = false;
                    foreach (int n in Next[i]) if (Next[n].Contains(j)) { known = true; break; }
                    if (known) continue;
                    // Across a road only at a corner, where a line ends.
                    if (Taken(map, (At[i] + At[j]) * 0.5f) && Next[i].Count > 1 && Next[j].Count > 1) continue;
                    Link(i, j);
                }
            }
        }

        /// <summary>The paths of the square and the court round its fountain, as the town's builder lays them (TownBuilder.Square).</summary>
        void Square(MapData map)
        {
            var s = map.town.square;
            if (s == null) return;
            float hw = s.width * 0.5f, front = s.z - s.depth * 0.5f, mid = front + s.depth * 0.42f;
            var ring = new int[12];
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                ring[i] = Add(new Vector3(s.x + Mathf.Sin(a) * 7.4f, 0f, mid + Mathf.Cos(a) * 7.4f));
                if (i > 0) Link(ring[i - 1], ring[i]);
            }
            Link(ring[11], ring[0]);
            int Path(int from, Vector3 a, Vector3 b)
            {
                int parts = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / Step));
                for (int k = 0; k <= parts; k++) { int me = Add(Vector3.Lerp(a, b, k / (float)parts)); Link(from, me); from = me; }
                return from;
            }
            foreach (float x in new[] { -1.5f, 1.5f })
            {
                Path(ring[x < 0f ? 7 : 5], new Vector3(s.x + x, 0f, mid - 12f), new Vector3(s.x + x, 0f, front + 2f));
                Path(ring[x < 0f ? 11 : 1], new Vector3(s.x + x, 0f, mid + 12f), new Vector3(s.x + x, 0f, front + s.depth - 21f));
            }
            Path(ring[9], new Vector3(s.x - 12f, 0f, mid), new Vector3(s.x - hw + 1f, 0f, mid));
            Path(ring[3], new Vector3(s.x + 12f, 0f, mid), new Vector3(s.x + hw - 1f, 0f, mid));
        }

        int Add(Vector3 p)
        {
            // Where two pavements meet at a corner they share the point.
            Near(p, 1.2f, close);
            if (close.Count > 0) return close[0];
            int me = At.Count, key = Key(p.x, p.z);
            At.Add(p);
            Next.Add(new List<int>(4));
            if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<int>();
            list.Add(me);
            return me;
        }

        void Link(int a, int b)
        {
            if (a == b || Next[a].Contains(b)) return;
            Next[a].Add(b);
            Next[b].Add(a);
        }

        static int Key(float x, float z) => Mathf.FloorToInt(x / Cell) * 4096 + Mathf.FloorToInt(z / Cell);

        /// <summary>The points within reach of a place.</summary>
        public void Near(Vector3 from, float reach, List<int> into)
        {
            into.Clear();
            for (float x = Mathf.Floor((from.x - reach) / Cell) * Cell; x <= from.x + reach; x += Cell)
                for (float z = Mathf.Floor((from.z - reach) / Cell) * Cell; z <= from.z + reach; z += Cell)
                    if (cells.TryGetValue(Key(x + 0.01f, z + 0.01f), out var list))
                        foreach (int i in list) if (Flat(At[i] - from) < reach * reach) into.Add(i);
        }

        /// <summary>The nearest point, -1 when none is within 60 metres.</summary>
        public int Nearest(Vector3 from)
        {
            int best = -1;
            float least = 60f * 60f;
            for (int i = 0; i < At.Count; i++) { float d = Flat(At[i] - from); if (d < least) { least = d; best = i; } }
            return best;
        }

        static float Flat(Vector3 d) => d.x * d.x + d.z * d.z;

        /// <summary>Where somebody goes on from a point: rather straight on than back.</summary>
        public int Onward(int here, int from, System.Random dice)
        {
            var next = Next[here];
            if (next.Count == 0) return -1;
            if (next.Count == 1) return next[0];
            var came = from >= 0 ? (At[here] - At[from]).normalized : Vector3.zero;
            float all = 0f;
            foreach (int n in next) all += Wish(here, n, from, came);
            float pick = (float)dice.NextDouble() * all;
            foreach (int n in next) if ((pick -= Wish(here, n, from, came)) <= 0f) return n;
            return next[0];
        }

        float Wish(int here, int n, int from, Vector3 came) =>
            n == from ? 0.02f : from < 0 ? 1f : 0.35f + Mathf.Max(0f, Vector3.Dot(came, (At[n] - At[here]).normalized) + 0.4f);

        /// <summary>The way out: the neighbour that leads furthest from something.</summary>
        public int Away(int here, Vector3 from)
        {
            int best = -1;
            float most = -1f;
            foreach (int n in Next[here]) { float d = Flat(At[n] - from); if (d > most) { most = d; best = n; } }
            return best;
        }

        /// <summary>On a road that runs by, or under a flyover.</summary>
        static bool Taken(MapData map, Vector3 p)
        {
            foreach (var r in map.roads)
            {
                if (!r.built) continue;
                float keep = r.kind == "flyover" ? 8f : r.width * 0.5f + 0.9f;
                if (MapLayout.NearestOnRoad(r, p.x, p.z, keep + 1f, out _, out _) < keep) return true;
            }
            return false;
        }
    }
}
