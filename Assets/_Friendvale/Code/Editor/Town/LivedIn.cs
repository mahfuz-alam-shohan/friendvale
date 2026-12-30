using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;
using Paints = Friendvale.EditorTools.ModelLibrary.Paints;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// What years of living leave on a street and its homes: a road that was dug up and mended, drains and covers, power
    /// lines to every house, trodden ways across the grass, fence panels put back by hand, shoots growing out of a
    /// clipped hedge. Only on the roads listed in the map's town.lived, and on the plots that face them.
    /// </summary>
    public sealed partial class TownBuilder
    {
        /// <summary>One hanging wire: its two ends and how far its middle sags.</summary>
        public struct Wire { public Vector3 a, b; public float sag; }
        public readonly List<Wire> wires = new List<Wire>();

        static readonly Color32 Tar = new Color32(158, 158, 162, 255);
        static readonly Color32 Mended = new Color32(194, 194, 198, 255);
        static readonly Color32 Seal = new Color32(112, 112, 116, 255);
        static readonly Color32 Iron2 = new Color32(120, 116, 110, 255);

        bool Lived(RoadData r) => map.town.lived != null && System.Array.IndexOf(map.town.lived, r.id) >= 0;

        readonly Dictionary<int, bool> livedPlots = new Dictionary<int, bool>();

        /// <summary>Does this plot's front face a lived-in street?</summary>
        bool Lived(PlotData d)
        {
            if (livedPlots.TryGetValue(d.id, out bool yes)) return yes;
            foreach (var r in map.roads)
                if (!yes && r.built && Lived(r)) yes = MapLayout.NearestOnRoad(r, d.x, d.z, r.width * 0.5f + StreetMesher.WalkEnd + 1.5f, out _, out _) < r.width * 0.5f + StreetMesher.WalkEnd + 1f;
            return livedPlots[d.id] = yes;
        }

        // ---------------------------------------------------------------- the road

        void LiveOn(RoadNet.Edge e)
        {
            float a = e.trimFrom + 8f, b = e.Length - e.trimTo - 8f;
            int seed = e.road.id * 977;
            Vector3 On(float s, float x, float up) { var d = e.Dir(s); return e.At(s) + new Vector3(d.z, 0f, -d.x) * x + Vector3.up * up; }
            // Faces lie flat on the road's own, so they follow it and stay a little above.
            void Lay(float s0, float s1, float x0, float x1, Surface what, Color32 paint, float shade, float up = 0.016f)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / 4f));
                for (int i = 0; i < n; i++)
                {
                    float p = Mathf.Lerp(s0, s1, i / (float)n), q = Mathf.Lerp(s0, s1, (i + 1) / (float)n);
                    BlockAt(On((p + q) * 0.5f, 0f, 0f)).streets.Face(On(p, x0, up), On(p, x1, up), On(q, x1, up), On(q, x0, up), Vector3.up, what, paint, 0f, shade, shade, shade, shade);
                }
            }

            float half = e.Half;
            // A mended place: laid by hand, so no edge runs straight, and closed all round with a bead of tar that has crept outwards.
            void Mend(float s0, float s1, float x0, float x1, Color32 paint, int id)
            {
                float Out(int i, int salt) => (Roll(id * 211 + i, salt) - 0.5f) * 0.075f + 0.015f * Mathf.Sin(i * 0.5f + id);
                int n = Mathf.Max(2, Mathf.CeilToInt((s1 - s0) / 0.55f));
                Vector3 Edge(int i, bool right, float more)
                {
                    float t = Mathf.Lerp(s0, s1, i / (float)n) + (i == 0 ? -more : i == n ? more : 0f);
                    float x = right ? Mathf.Min(half - 0.12f, x1 + Out(i, 13)) + more : Mathf.Max(-half + 0.12f, x0 + Out(i, 14)) - more;
                    return On(t + (i == 0 || i == n ? Out(right ? 1 : 0, 15 + (i == 0 ? 0 : 1)) : 0f), x, more > 0f ? 0.013f : 0.018f);
                }
                for (int i = 0; i < n; i++)
                {
                    var m = BlockAt(On(Mathf.Lerp(s0, s1, (i + 0.5f) / n), 0f, 0f)).streets;
                    m.Face(Edge(i, false, 0f), Edge(i, true, 0f), Edge(i + 1, true, 0f), Edge(i + 1, false, 0f), Vector3.up, Surface.Asphalt, paint, 0f, 1f, 1f, 1f, 1f);
                    float bead = 0.018f + 0.022f * Roll(id * 223 + i, 17), next = i + 1 == n ? 0.03f : 0.018f + 0.022f * Roll(id * 223 + i + 1, 17);
                    foreach (bool right in new[] { false, true })
                        m.Face(Edge(i, right, 0f), Edge(i, right, bead), Edge(i + 1, right, next), Edge(i + 1, right, 0f), Vector3.up, Surface.Asphalt, Seal, 0f, 1f, 1f, 1f, 1f);
                }
                foreach (int i in new[] { 0, n })
                    BlockAt(On(i == 0 ? s0 : s1, 0f, 0f)).streets.Face(Edge(i, false, 0f), Edge(i, true, 0f), Edge(i, true, 0.03f), Edge(i, false, 0.03f), Vector3.up, Surface.Asphalt, Seal, 0f, 1f, 1f, 1f, 1f);
            }

            // Dug up and mended: long trenches along one side, squares where a pipe was reached.
            int k = 0;
            for (float s = a + 5f * Roll(seed, 1); s < b - 14f; k++)
            {
                float side = Roll(seed + k, 2) < 0.5f ? -1f : 1f, roll = Roll(seed + k, 3);
                if (roll < 0.45f)
                {
                    float len = 7f + 9f * Roll(seed + k, 4), x = side * (0.9f + 1.4f * Roll(seed + k, 5)), w = 0.42f + 0.25f * Roll(seed + k, 6);
                    Mend(s, s + len, x - w, x + w, Roll(seed + k, 7) < 0.6f ? Tar : Mended, seed + k);
                    s += len;
                }
                else
                {
                    float len = 1.2f + 1.6f * Roll(seed + k, 4), x = side * (1f + 1.2f * Roll(seed + k, 5)), w = 0.6f + 0.6f * Roll(seed + k, 6);
                    Mend(s, s + len, x - w, x + w, Roll(seed + k, 7) < 0.4f ? Tar : Mended, seed + k);
                    s += len;
                }
                s += 9f + 13f * Roll(seed + k, 8);
            }
            // Covers over the pipes, and drains in the gutter, where the road falls to the kerb.
            for (float s = a + 11f; s < b; s += 31f)
            {
                Cover(BlockAt(On(s, 0f, 0f)).streets, On(s, -1.35f, 0f), e.Dir(s), 0.33f);
                foreach (float side in new[] { -1f, 1f })
                {
                    float at = s + (side > 0f ? 9f : 4f);
                    if (at > b || NearGate(On(at, side * (half + 1f), 0f), 4f)) continue;
                    Lay(at, at + 0.52f, side > 0f ? half - 0.36f : -half + 0.03f, side > 0f ? half - 0.03f : -half + 0.36f, Surface.Metal, Iron2, 0.42f, 0.02f);
                }
            }
            Lines(e, a, b);
        }

        /// <summary>A round iron cover with a dark gap about it.</summary>
        static void Cover(MeshBatch m, Vector3 at, Vector3 along, float r)
        {
            const int n = 12;
            int c = m.Corner(at + Vector3.up * 0.02f, Vector3.up, Surface.Metal, Iron2, 0f, 0.75f);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                m.Corner(at + new Vector3(Mathf.Cos(a) * r, 0.02f, Mathf.Sin(a) * r), Vector3.up, Surface.Metal, Iron2, 0f, 0.75f);
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                m.tri.Add(c); m.tri.Add(c + 1 + j); m.tri.Add(c + 1 + i);
                // The gap has corners of its own, or its shade would creep over the lid.
                int o = m.pos.Count;
                foreach (var (ring, z) in new[] { (r, i), (r, j), (r + 0.045f, j), (r + 0.045f, i) })
                {
                    float a = z * Mathf.PI * 2f / n;
                    m.Corner(at + new Vector3(Mathf.Cos(a) * ring, 0.019f, Mathf.Sin(a) * ring), Vector3.up, Surface.Asphalt, MeshBatch.White, 0f, 0.3f);
                }
                m.tri.Add(o); m.tri.Add(o + 1); m.tri.Add(o + 2); m.tri.Add(o); m.tri.Add(o + 2); m.tri.Add(o + 3);
            }
        }

        // ---------------------------------------------------------------- poles and wires

        const float PoleTop = 7.05f;

        /// <summary>Wooden poles along one side with three wires between them, and one wire from the nearest pole to every house.</summary>
        void Lines(RoadNet.Edge e, float a, float b)
        {
            if (!lib.Has("power_pole")) return;
            var poles = new List<(Vector3 at, Vector3 across)>();
            // In the grass by the kerb, half way between two street trees; trees and lamps stand every eleven metres there.
            float first = e.trimFrom + 7f;
            int n = Mathf.Max(1, Mathf.FloorToInt((b - first) / 33f));
            for (int i = 0; i <= n; i++)
            {
                // A pole steps aside for a drive or a path.
                foreach (float move in new[] { 0f, 1.8f, -1.8f, 11f, -11f, 3f, -3f })
                {
                    float t = first + i * 33f + move;
                    if (t < e.trimFrom + 5f || t > e.Length - e.trimTo - 5f) continue;
                    var d = e.Dir(t);
                    var across = new Vector3(d.z, 0f, -d.x);
                    var p = e.At(t) - across * (e.Half + StreetMesher.KerbTop + 0.62f) + Vector3.up * StreetMesher.WalkHeight;
                    if (NearGate(p, 5.2f) || UnderDeck(p)) continue;
                    Piece("power_pole", p, YawTo(across), new Paints { wall = Faded(new Color32(196, 170, 142, 255), i + e.road.id * 31, 7), roof = MeshBatch.White, accent = Iron }, true);
                    // Bare earth round its foot, and the grass that no mower reaches there.
                    Footings.Disc(BlockAt(p).near, p, Rise(e, t), 0.2f, 0.52f, 1.1f, Surface.Lawn, 0.3f, 0.9f, (int)(p.x * 7f + p.z * 3f));
                    for (int g = 0; g < 7; g++)
                    {
                        float turn = g * 0.9f + t, out1 = 0.2f + 0.16f * Roll((int)(p.x * 5f) + g, 78);
                        Tuft(p.x + Mathf.Cos(turn) * out1, p.z + Mathf.Sin(turn) * out1, p.y - Ground(p.x, p.z), 5);
                    }
                    poles.Add((p, across));
                    break;
                }
            }
            for (int i = 0; i + 1 < poles.Count; i++)
                foreach (float x in new[] { -0.85f, 0.32f, 0.85f })
                    wires.Add(new Wire { a = poles[i].at + poles[i].across * x + Vector3.up * PoleTop, b = poles[i + 1].at + poles[i + 1].across * x + Vector3.up * PoleTop, sag = 0.55f + 0.12f * x });
            if (poles.Count == 0) return;
            foreach (var d in map.town.plots)
            {
                if (!Lived(d) || !lib.Has(d.building) || d.building == "playground") continue;
                var m = lib.Get(d.building);
                // To the eaves nearest the street, off the middle.
                float along = (Roll(d.id, 61) < 0.5f ? -1f : 1f) * (m.max.x - m.min.x) * 0.30f;
                var to = World(d, along, d.setback + 0.9f, 3.0f);
                var from = poles[0];
                foreach (var p in poles) if ((p.at - to).sqrMagnitude < (from.at - to).sqrMagnitude) from = p;
                if ((from.at - to).magnitude > 40f) continue;
                wires.Add(new Wire { a = from.at + Vector3.up * (PoleTop - 0.75f), b = to, sag = 0.5f });
            }
        }

        // ---------------------------------------------------------------- the plots

        /// <summary>One home was painted last summer, the next has waited ten years for it: paler and greyer walls, a roof that turns green, a front door that lost its colour.</summary>
        static Paints Years(Paints p, PlotData d)
        {
            float tired = Mathf.Clamp01(Roll(d.id, 60) * 2.2f - 0.8f);
            Color32 Old(Color32 c, Color32 to, float much) => Color32.Lerp(c, to, much * tired);
            p.wall = Old(p.wall, new Color32(214, 207, 192, 255), 0.62f);
            p.roof = Old(p.roof, new Color32(152, 160, 112, 255), 0.62f);
            p.accent = Old(p.accent, new Color32(150, 146, 134, 255), 0.6f);
            return p;
        }

        /// <summary>A trodden way over the grass: short pieces, some worn bare, some only thin.</summary>
        void Trod(PlotData d, Vector2 a, Vector2 b, float wide)
        {
            float len = (b - a).magnitude;
            var dir = (b - a) / Mathf.Max(0.01f, len);
            var side = new Vector2(-dir.y, dir.x);
            float bend = (Roll(d.id, 81) - 0.5f) * 0.16f * len;
            for (float s = 0f; s < len; s += 0.45f)
            {
                float t = s / len, w = Mathf.Sin(t * Mathf.PI) * bend + 0.12f * Mathf.Sin(s * 1.7f + d.id);
                var q = a + dir * s + side * w;
                MapLayout.PlotPoint(d, q.x, q.y, out float x, out float z);
                feet.Round(x, z, wide * 0.5f, 0.66f + 0.34f * Roll(d.id * 71 + (int)(s * 20f), 82), wide * 1.25f, 0f, 0f);
            }
        }

        /// <summary>The ways people really take: round the side of the house, across the corner to the street, out to what stands on the lawn.</summary>
        void Tread(PlotData d, float hx, float x0, float x1, float z0, float z1, float driveSide, float lawnThing)
        {
            float hw = d.width * 0.5f, side = driveSide != 0f ? driveSide : Roll(d.id, 83) < 0.5f ? -1f : 1f;
            float by = side > 0f ? Mathf.Min(hw - 1f, x1 + 1.1f) : Mathf.Max(-hw + 1f, x0 - 1.1f);
            Trod(d, new Vector2(by, z0 - 0.5f), new Vector2(by, z1 + 0.8f), 0.42f);
            Trod(d, new Vector2(by, z1 + 0.8f), new Vector2(lawnThing, d.depth - 6.4f), 0.36f);
            Trod(d, new Vector2(by, z0 - 0.5f), new Vector2(hx, d.setback * 0.45f), 0.32f);
        }

        static readonly string[] Cloth = { "#7D94A8", "#B7604F", "#C9A25B", "#6F8A6A", "#9A7C93", "#4F6E8C" };

        /// <summary>What people put down and never put away: a ladder against the wall, firewood under the eaves, crates by the drive, pots by the step, boards left from a repair.</summary>
        void LeftAbout(Plot p, float x0, float x1, float z0, float z1, float driveSide, float hx)
        {
            var d = p.data;
            float hw = d.width * 0.5f;
            var wood = new Paints { wall = Faded(new Color32(206, 186, 160, 255), d.id, 101), roof = new Color32(196, 112, 78, 255), accent = Iron };
            var grey = new Paints { wall = Faded(new Color32(176, 168, 156, 255), d.id, 102), roof = new Color32(182, 104, 76, 255), accent = Iron };
            float busy = driveSide != 0f ? driveSide : 1f, wall = busy > 0f ? x1 + 0.3f : x0 - 0.3f;       // the side they work on
            bool Room(float along) => Mathf.Abs(along) < hw - 0.5f;
            void Lie(string what, float along, float back, float yaw, Paints paints) { if (lib.Has(what) && Room(along) && back < d.depth - 1f) Put(p, what, along, back, yaw, paints); }
            float turn = busy > 0f ? -90f : 90f;                                                           // facing away from that wall
            if (Roll(d.id, 103) < 0.55f) Lie("firewood", wall + busy * 0.30f, Mathf.Lerp(z0, z1, 0.72f), turn, wood);
            if (Roll(d.id, 104) < 0.40f) Lie("ladder", wall + busy * 0.02f, Mathf.Lerp(z0, z1, 0.34f), turn, grey);
            if (Roll(d.id, 105) < 0.60f) Lie("crates", wall + busy * 0.42f, z1 - 0.4f + 1.1f * Roll(d.id, 106), 90f + 24f * Roll(d.id, 107), wood);
            if (Roll(d.id, 108) < 0.65f) Lie("pots", Mathf.Lerp(x0, x1, 0.22f + 0.5f * Roll(d.id, 109)), z1 + 0.75f, 360f * Roll(d.id, 110), wood);
            if (Roll(d.id, 111) < 0.45f) Lie("timber", Mathf.Lerp(x0, x1, 0.3f + 0.4f * Roll(d.id, 112)), z1 + 1.1f + 0.5f * Roll(d.id, 113), 6f - 12f * Roll(d.id, 114), grey);
            if (Roll(d.id, 115) < 0.35f) Lie("crates", hx + (Roll(d.id, 116) - 0.5f) * 5f, d.setback - 1.9f, 60f * Roll(d.id, 117), grey);
        }

        /// <summary>Washing out to dry behind the house.</summary>
        void Washing(Plot p, float x0, float x1, float behind)
        {
            var d = p.data;
            if (!lib.Has("washing") || d.depth - behind < 6f || Roll(d.id, 91) > 0.62f) return;
            float along = Mathf.Lerp(x0, x1, 0.3f + 0.4f * Roll(d.id, 92)), back = behind + 3f;
            var paints = new Paints { wall = new Color32(214, 196, 176, 255), roof = ModelLibrary.Hex(Cloth[Hash(d.id, 93) % Cloth.Length]), accent = ModelLibrary.Hex(Cloth[Hash(d.id, 94) % Cloth.Length]) };
            Put(p, "washing", along, back, (Roll(d.id, 95) - 0.5f) * 24f, paints);
            Trod(d, new Vector2(along, behind + 0.4f), new Vector2(along + 0.6f, back), 0.4f);
        }

        /// <summary>One lawn in three was last mown weeks ago: the grass stands up in clumps all over it. The others keep a few by the fence.</summary>
        void Unmown(PlotData d)
        {
            DriveEdges(d);
            bool long_ = Roll(d.id, 96) < 0.34f;
            float hw = d.width * 0.5f;
            for (int k = 0; k < (long_ ? 44 : 9); k++)
            {
                float along = (Roll(d.id * 113 + k, 97) * 2f - 1f) * (hw - 0.9f), back = 1f + Roll(d.id * 127 + k, 98) * (d.depth - 2f);
                if (!long_ && Mathf.Abs(along) < hw - 2.6f) along = Mathf.Sign(along) * (hw - 0.6f - 1.6f * Roll(d.id * 109 + k, 95));
                // Taller in the middle of a clump, thinner and lower towards its rim.
                int n = 4 + Hash(d.id * 131 + k, 99) % (long_ ? 7 : 4);
                float wide = 0.35f + 0.65f * Roll(d.id * 137 + k, 94);
                for (int i = 0; i < n; i++)
                {
                    float r = Mathf.Sqrt((i + 0.3f) / n), turn = i * 2.4f + k;
                    MapLayout.PlotPoint(d, along + Mathf.Cos(turn) * r * wide * 1.4f, back + Mathf.Sin(turn) * r * wide, out float x, out float z);
                    if (!Bare(x, z, 0.15f)) Tuft(x, z, 0f, Mathf.Max(1, Mathf.RoundToInt((long_ ? 4.6f : 3.2f) * (1.1f - 0.75f * r))));
                }
            }
        }

        /// <summary>A soft random number that changes over `size` metres.</summary>
        static float Patchy(float x, float z, float size, int salt)
        {
            x /= size; z /= size;
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z);
            float u = x - xi, v = z - zi;
            u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
            float At(int a, int b) => Roll(a * 7919 + b * 104729, salt);
            return Mathf.Lerp(Mathf.Lerp(At(xi, zi), At(xi + 1, zi), u), Mathf.Lerp(At(xi, zi + 1), At(xi + 1, zi + 1), u), v);
        }

        /// <summary>
        /// How a lived-in home's lawn has fared here. rough: coarser grass that came up in it; dry: yellowed by the sun.
        /// Every home keeps its lawn in its own way, and the one not mown lately has most of both.
        /// </summary>
        public bool Worn(float x, float z, out float rough, out float dry)
        {
            rough = dry = 0f;
            foreach (var d in map.town.plots)
            {
                float reach = d.width + d.depth;
                if (Mathf.Abs(x - d.x) > reach || Mathf.Abs(z - d.z) > reach || d.building == "playground" || !Lived(d)) continue;
                float a = d.yaw * Mathf.PI / 180f, dx = x - d.x, dz = z - d.z;
                float along = dx * Mathf.Cos(a) - dz * Mathf.Sin(a), back = dx * Mathf.Sin(a) + dz * Mathf.Cos(a);
                if (Mathf.Abs(along) > d.width * 0.5f || Mathf.Abs(back) > d.depth) continue;
                float care = Roll(d.id, 96) < 0.34f ? 1f : 0.35f + 0.4f * Roll(d.id, 86);
                float small = 0.65f * Patchy(x, z, 2.6f, 87) + 0.35f * Patchy(x, z, 1.1f, 88), big = 0.7f * Patchy(x, z, 7f, 89) + 0.3f * Patchy(x, z, 2.1f, 90);
                rough = 0.49f * Mathf.Clamp01((small - 0.78f + 0.46f * care) * 4f);
                dry = 0.95f * care * Mathf.Clamp01((big - 0.44f) * 5f);
                return true;
            }
            return false;
        }

        /// <summary>Grass leans over the edge of a drive nobody trims, here and there and never on the wheels' way.</summary>
        void DriveEdges(PlotData d)
        {
            if (!DriveOf(d, out float along, out float half)) return;
            for (int k = 0; k < 64; k++)
            {
                if (Roll(d.id * 149 + k, 77) > 0.46f) continue;
                float side = k % 2 == 0 ? -1f : 1f, back = 0.6f + k * 0.5f * (d.setback + 1f) / 32f;
                MapLayout.PlotPoint(d, along + side * (half + 0.06f + 0.1f * Roll(d.id * 151 + k, 76)), back, out float x, out float z);
                if (!Bare(x, z, 0f)) Tuft(x, z, 0f, 1 + Hash(d.id * 157 + k, 75) % 3);
            }
        }

        /// <summary>Young shoots that stand out of a clipped hedge, so it is no green box.</summary>
        void Shoots(PlotData d, Vector2 at, int k)
        {
            if (Roll(d.id * 37 + k, 84) > 0.42f) return;
            Grow("shrub", World(d, at.x, at.y), 0.72f + 0.28f * Roll(d.id * 41 + k, 85), d.id * 4 + (k & 1));
        }
    }
}
