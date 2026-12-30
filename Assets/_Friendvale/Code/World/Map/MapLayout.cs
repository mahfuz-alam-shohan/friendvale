using System;
using System.Collections.Generic;

namespace Friendvale.World.Map
{
    /// <summary>
    /// Map rules on top of the map data (Data/World/map.json): cells, ground height, distances,
    /// and a check that finds broken data. Plain C#, the same on every phone.
    /// Ground height is a fixed function of position, so a cell always gets the same ground.
    /// </summary>
    public static class MapLayout
    {
        /// <summary>Streaming cell size. Fixed: cell scenes, saves and online play depend on it.</summary>
        public const float CellSize = 128f;
        public const float MapSize = 2048f;
        public const int CellsPerSide = 16;

        public static MapData Current { get; private set; }
        /// <summary>Plots whose yards cars drive on: the ground is made level for them, also at the town's edge.</summary>
        static PlotData[] level = Array.Empty<PlotData>();

        /// <summary>Use this map data from now on (the game and the world builder call it once).</summary>
        public static void Use(MapData data)
        {
            Current = data ?? throw new ArgumentNullException(nameof(data));
            level = new List<PlotData>(ServicePlaces.All(data)).ToArray();
        }

        public static VillageData VillageById(int id)
        {
            foreach (var v in Current.villages) if (v.id == id) return v;
            throw new ArgumentOutOfRangeException(nameof(id), $"No village {id} in the map data");
        }

        public static int HouseId(int villageId, int slot) => villageId * 1000 + slot;

        /// <summary>Tree kinds the world builder can grow. Add new ones at the end.</summary>
        public static readonly string[] TreeSpecies = { "oak", "birch", "pine", "poplar", "maple", "linden", "apple", "bush", "fern" };

        /// <summary>Flower colours the world builder can grow. Add new ones at the end.</summary>
        public static readonly string[] FlowerColors = { "white", "yellow", "purple", "red", "blue" };

        public static int LandKindIndex(string id)
        {
            var kinds = Current.landKinds;
            for (int i = 0; i < kinds.Length; i++) if (kinds[i].id == id) return i;
            return -1;
        }

        /// <summary>
        /// How much each land kind is present at a point, 0 to 1 per kind (index as in landKinds),
        /// adding up to 1. Fills the given array, so nothing is made per call.
        /// </summary>
        public static void LandAt(float x, float z, float[] weights)
        {
            var map = Current;
            Array.Clear(weights, 0, weights.Length);
            float taken = 0f;
            foreach (var a in map.lands)
            {
                float w = AreaWeight(a, x, z);
                if (w <= 0f) continue;
                int k = LandKindIndex(a.kind);
                float add = w * (1f - taken);
                weights[k] += add;
                taken += add;
            }
            weights[LandKindIndex(map.defaultLand)] += 1f - taken;
        }

        /// <summary>How strongly an area covers a point: 1 inside, fading over its wavy edge, 0 outside.</summary>
        public static float AreaWeight(LandArea a, float x, float z)
        {
            float d = Distance(x, z, a.x, a.z);
            if (d > a.radius + a.edge) return 0f;
            float wobble = (ValueNoise(x / 41f, z / 41f, 101 + a.id) - 0.5f) * a.edge * 1.2f;
            float s = (d + wobble - (a.radius - a.edge)) / Math.Max(1f, a.edge);
            if (s <= 0f) return 1f;
            if (s >= 1f) return 0f;
            return 1f - s * s * (3f - 2f * s);
        }

        /// <summary>
        /// Ground height in metres: gentle rolling hills, flat where people live, and level across
        /// every built road (the hill eases into the road's edge, so a road never cuts through grass).
        /// </summary>
        public static float HeightAt(float x, float z)
        {
            const float shoulder = 2.5f, ease = 14f;
            float h = HillAt(x, z);
            float best = 0f, roadHeight = 0f;
            foreach (var road in Current.roads ?? Array.Empty<RoadData>())
            {
                if (!road.built || road.kind == "flyover") continue;
                float near = road.width * 0.5f + shoulder + (road.kind == "street" ? 2f : 0f);
                float d = NearestOnRoad(road, x, z, near + ease, out float px, out float pz);
                float s = 1f - (d - near) / ease;
                if (s <= best) continue;
                best = Math.Min(1f, s);
                roadHeight = HillAt(px, pz);
                if (best >= 1f) break;
            }
            if (best <= 0f) return h;
            best = best * best * (3f - 2f * best);
            return h + (roadHeight - h) * best;
        }

        /// <summary>Distance to a road's centre line and the point on it, or a large number beyond `within`.</summary>
        public static float NearestOnRoad(RoadData road, float x, float z, float within, out float px, out float pz)
        {
            float best = within * within;
            px = pz = 0f;
            bool found = false;
            for (int i = 0; i + 1 < road.points.Length; i++)
            {
                var a = road.points[i]; var b = road.points[i + 1];
                if (x < Math.Min(a.x, b.x) - within || x > Math.Max(a.x, b.x) + within ||
                    z < Math.Min(a.z, b.z) - within || z > Math.Max(a.z, b.z) + within) continue;
                float abx = b.x - a.x, abz = b.z - a.z;
                float t = ((x - a.x) * abx + (z - a.z) * abz) / Math.Max(1e-4f, abx * abx + abz * abz);
                t = Math.Max(0f, Math.Min(1f, t));
                float qx = a.x + abx * t, qz = a.z + abz * t;
                float d = (x - qx) * (x - qx) + (z - qz) * (z - qz);
                if (d >= best) continue;
                best = d; px = qx; pz = qz; found = true;
            }
            return found ? (float)Math.Sqrt(best) : float.MaxValue;
        }

        /// <summary>The hills alone, before roads level them.</summary>
        static float HillAt(float x, float z)
        {
            var map = Current;
            var t = map.terrain;
            float h = t.largeHillHeight * ValueNoise(x / t.largeHillSize, z / t.largeHillSize, 11)
                    + t.smallHillHeight * ValueNoise(x / t.smallHillSize, z / t.smallHillSize, 23)
                    + t.baseOffset;
            foreach (var a in map.lands ?? Array.Empty<LandArea>())
            {
                if (a.lift == 0f) continue;
                float d = Distance(x, z, a.x, a.z) / Math.Max(1f, a.radius + a.edge);
                if (d < 1f) h += a.lift * (1f - d * d) * (1f - d * d);
            }
            float flat = Flatness(x, z, map.town.x, map.town.z, map.town.radius, t.flattenBlend);
            foreach (var v in map.villages) flat = Math.Max(flat, Flatness(x, z, v.x, v.z, v.radius, t.flattenBlend));
            if (flat < 1f) foreach (var p in level) flat = Math.Max(flat, LevelYard(p, x, z, t.flattenBlend));
            return h * (1f - flat);
        }

        /// <summary>1 on the plot and 2 m round it, easing out like the town's own edge.</summary>
        static float LevelYard(PlotData p, float x, float z, float blend)
        {
            float reach = (p.width + p.depth) * 0.5f + blend + 2f;
            if (Math.Abs(x - p.x) > reach || Math.Abs(z - p.z) > reach) return 0f;
            double a = p.yaw * Math.PI / 180.0;
            float sin = (float)Math.Sin(a), cos = (float)Math.Cos(a), dx = x - p.x, dz = z - p.z;
            float u = Math.Max(0f, Math.Abs(dx * cos - dz * sin) - p.width * 0.5f), v = dx * sin + dz * cos;
            v = Math.Max(0f, Math.Max(-v, v - p.depth));
            float s = ((float)Math.Sqrt(u * u + v * v) - 2f) / blend;
            if (s <= 0f) return 1f;
            if (s >= 1f) return 0f;
            return 1f - s * s * (3f - 2f * s);
        }

        static float Flatness(float x, float z, float cx, float cz, float radius, float blend)
        {
            float dx = x - cx, dz = z - cz;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            float s = (d - radius) / blend;
            if (s <= 0f) return 1f;
            if (s >= 1f) return 0f;
            return 1f - s * s * (3f - 2f * s);
        }

        /// <summary>Smooth value noise from whole-number hashing: identical on every chip.</summary>
        static float ValueNoise(float x, float z, int salt)
        {
            int xi = (int)Math.Floor(x), zi = (int)Math.Floor(z);
            float fx = x - xi, fz = z - zi;
            float u = fx * fx * (3f - 2f * fx), v = fz * fz * (3f - 2f * fz);
            float a = Hash01(xi, zi, salt), b = Hash01(xi + 1, zi, salt);
            float c = Hash01(xi, zi + 1, salt), d = Hash01(xi + 1, zi + 1, salt);
            float ab = a + (b - a) * u, cd = c + (d - c) * u;
            return ab + (cd - ab) * v;
        }

        static float Hash01(int x, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263 + salt * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>Cell index of a map position (clamped to the map).</summary>
        public static void CellOf(float x, float z, out int cx, out int cz)
        {
            cx = Math.Max(0, Math.Min(CellsPerSide - 1, (int)Math.Floor(x / CellSize)));
            cz = Math.Max(0, Math.Min(CellsPerSide - 1, (int)Math.Floor(z / CellSize)));
        }

        public static string CellSceneName(int cx, int cz) => $"Cell_{cx:00}_{cz:00}";

        public static float Distance(float x1, float z1, float x2, float z2)
        {
            float dx = x1 - x2, dz = z1 - z2;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Distance from a point to a road's centre line.</summary>
        public static float DistanceToRoad(RoadData road, float x, float z)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < road.points.Length; i++)
            {
                var a = road.points[i]; var b = road.points[i + 1];
                float abx = b.x - a.x, abz = b.z - a.z;
                float t = ((x - a.x) * abx + (z - a.z) * abz) / Math.Max(1e-4f, abx * abx + abz * abz);
                t = Math.Max(0f, Math.Min(1f, t));
                best = Math.Min(best, Distance(a.x + abx * t, a.z + abz * t, x, z));
            }
            return best;
        }

        /// <summary>Everything wrong with a map file, in plain words. Empty means the map is fine.</summary>
        public static List<string> Validate(MapData map)
        {
            var problems = new List<string>();
            if (map == null) { problems.Add("Map data is missing"); return problems; }
            if (map.dataVersion != WorldData.Version)
                problems.Add($"dataVersion {map.dataVersion} differs from WorldData.Version {WorldData.Version}");
            if (Math.Abs(map.cellSize - CellSize) > 0.001f) problems.Add($"cellSize must be {CellSize}");
            if (Math.Abs(map.mapSize - MapSize) > 0.001f) problems.Add($"mapSize must be {MapSize}");
            if (map.terrain == null) problems.Add("terrain settings missing");
            else if (map.terrain.largeHillSize <= 0f || map.terrain.smallHillSize <= 0f || map.terrain.flattenBlend <= 0f)
                problems.Add("terrain sizes must be above 0");
            if (map.town == null) problems.Add("town missing");
            else if (!Inside(map.town.x, map.town.z)) problems.Add("town is outside the map");

            var ids = new HashSet<int>();
            var names = new HashSet<string>();
            foreach (var v in map.villages ?? Array.Empty<VillageData>())
            {
                if (v.id <= 0) problems.Add($"village '{v.name}' needs an id above 0");
                if (!ids.Add(v.id)) problems.Add($"village id {v.id} is used twice");
                if (string.IsNullOrWhiteSpace(v.name) || !names.Add(v.name)) problems.Add($"village {v.id} needs its own name");
                if (!Inside(v.x, v.z)) problems.Add($"village {v.id} is outside the map");
                if (v.houses < 1 || v.houses > 999) problems.Add($"village {v.id} needs 1 to 999 house slots");
                if (v.radius < 30f) problems.Add($"village {v.id} radius is too small");
                if (map.town != null && Distance(v.x, v.z, map.town.x, map.town.z) < map.town.radius + v.radius)
                    problems.Add($"village {v.id} overlaps the town");
                foreach (var w in map.villages)
                    if (w.id > v.id && Distance(v.x, v.z, w.x, w.z) < v.radius + w.radius)
                        problems.Add($"villages {v.id} and {w.id} overlap");
            }

            var roadIds = new HashSet<int>();
            foreach (var r in map.roads ?? Array.Empty<RoadData>())
            {
                if (!roadIds.Add(r.id)) problems.Add($"road id {r.id} is used twice");
                if (r.kind != "main" && r.kind != "lane" && r.kind != "street" && r.kind != "flyover") problems.Add($"road {r.id} has unknown kind '{r.kind}'");
                if (r.width < 2f || r.width > 14f) problems.Add($"road {r.id} width should be 2 to 14 m");
                if (r.points == null || r.points.Length < 2) { problems.Add($"road {r.id} needs at least 2 points"); continue; }
                foreach (var p in r.points)
                {
                    if (!Inside(p.x, p.z)) problems.Add($"road {r.id} goes outside the map");
                    if (p.h != 0f && r.kind != "flyover") problems.Add($"road {r.id}: only a flyover can leave the ground");
                }
                if (r.kind == "flyover" && (r.points[0].h != 0f || r.points[r.points.Length - 1].h != 0f)) problems.Add($"flyover {r.id} must start and end on the ground");
            }
            CheckPlots(map, problems);

            var kindIds = new HashSet<string>();
            foreach (var k in map.landKinds ?? Array.Empty<LandKind>())
            {
                if (string.IsNullOrWhiteSpace(k.id) || !kindIds.Add(k.id)) problems.Add($"land kind '{k.id}' needs its own id");
                if (k.ground == null || k.ground.grass + k.ground.dry + k.ground.forest + k.ground.rock <= 0f)
                    problems.Add($"land kind '{k.id}' needs some ground");
                foreach (var t in k.trees ?? Array.Empty<TreeGrowth>())
                {
                    if (Array.IndexOf(TreeSpecies, t.species) < 0) problems.Add($"land kind '{k.id}' has unknown tree '{t.species}'");
                    if (t.perHectare < 0f || t.perHectare > 400f) problems.Add($"land kind '{k.id}': {t.species} per hectare should be 0 to 400");
                }
                foreach (var f in k.flowers ?? Array.Empty<FlowerGrowth>())
                    if (Array.IndexOf(FlowerColors, f.color) < 0) problems.Add($"land kind '{k.id}' has unknown flower colour '{f.color}'");
                if (k.grass < 0f || k.grass > 1f) problems.Add($"land kind '{k.id}' grass should be 0 to 1");
            }
            if (!kindIds.Contains(map.defaultLand ?? "")) problems.Add($"defaultLand '{map.defaultLand}' is not a land kind");
            var areaIds = new HashSet<int>();
            foreach (var a in map.lands ?? Array.Empty<LandArea>())
            {
                if (a.id <= 0 || !areaIds.Add(a.id)) problems.Add($"land area {a.id} needs its own id above 0");
                if (!kindIds.Contains(a.kind ?? "")) problems.Add($"land area {a.id} has unknown kind '{a.kind}'");
                if (!Inside(a.x, a.z)) problems.Add($"land area {a.id} is outside the map");
                if (a.radius < 10f || a.edge < 0f || a.edge > a.radius) problems.Add($"land area {a.id} needs radius 10 m or more and an edge no bigger than its radius");
                if (Math.Abs(a.lift) > 40f) problems.Add($"land area {a.id} lift should be within 40 m");
            }

            var landmarkIds = new HashSet<int>();
            foreach (var l in map.landmarks ?? Array.Empty<LandmarkData>())
            {
                if (!landmarkIds.Add(l.id)) problems.Add($"landmark id {l.id} is used twice");
                if (!Inside(l.x, l.z)) problems.Add($"landmark {l.id} is outside the map");
            }
            return problems;
        }

        static void CheckPlots(MapData map, List<string> problems)
        {
            var plots = map.town?.plots ?? Array.Empty<PlotData>();
            var ids = new HashSet<int>();
            foreach (var p in plots)
            {
                if (p.id <= 0 || !ids.Add(p.id)) problems.Add($"plot {p.id} needs its own id above 0");
                if (string.IsNullOrWhiteSpace(p.building)) problems.Add($"plot {p.id} needs a building");
                if (p.width < 10f || p.depth < 10f) problems.Add($"plot {p.id} is too small");
                // Its corners and middle must stay clear of roads and other plots.
                for (int i = 0; i <= 4; i++)
                for (int k = 0; k <= 4; k++)
                {
                    PlotPoint(p, (i / 4f - 0.5f) * (p.width - 0.4f), k / 4f * (p.depth - 0.4f) + 0.2f, out float x, out float z);
                    foreach (var r in map.roads ?? Array.Empty<RoadData>())
                        if (r.built && r.points != null && r.points.Length > 1 && DistanceToRoad(r, x, z) < r.width * 0.5f + (r.kind == "street" ? 3.6f : 1f))
                        { problems.Add($"plot {p.id} lies on road {r.id}"); goto next; }
                    foreach (var q in plots)
                        if (q.id > p.id && InPlot(q, x, z, -0.1f)) { problems.Add($"plots {p.id} and {q.id} overlap"); goto next; }
                }
                next:;
            }
        }

        /// <summary>A point of a plot in map metres: `along` its front edge (0 is the middle), `back` from it.</summary>
        public static void PlotPoint(PlotData p, float along, float back, out float x, out float z)
        {
            double a = p.yaw * Math.PI / 180.0;
            float sin = (float)Math.Sin(a), cos = (float)Math.Cos(a);
            x = p.x + along * cos + back * sin;
            z = p.z - along * sin + back * cos;
        }

        public static bool InPlot(PlotData p, float x, float z, float margin)
        {
            double a = p.yaw * Math.PI / 180.0;
            float sin = (float)Math.Sin(a), cos = (float)Math.Cos(a), dx = x - p.x, dz = z - p.z;
            float along = dx * cos - dz * sin, back = dx * sin + dz * cos;
            return Math.Abs(along) < p.width * 0.5f + margin && back > -margin && back < p.depth + margin;
        }

        static bool Inside(float x, float z) => x >= 0f && z >= 0f && x <= MapSize && z <= MapSize;
    }
}
