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

        /// <summary>Use this map data from now on (the game and the world builder call it once).</summary>
        public static void Use(MapData data)
        {
            Current = data ?? throw new ArgumentNullException(nameof(data));
        }

        public static VillageData VillageById(int id)
        {
            foreach (var v in Current.villages) if (v.id == id) return v;
            throw new ArgumentOutOfRangeException(nameof(id), $"No village {id} in the map data");
        }

        public static int HouseId(int villageId, int slot) => villageId * 1000 + slot;

        /// <summary>Ground height in metres: gentle rolling hills, flat where people live.</summary>
        public static float HeightAt(float x, float z)
        {
            var map = Current;
            var t = map.terrain;
            float h = t.largeHillHeight * ValueNoise(x / t.largeHillSize, z / t.largeHillSize, 11)
                    + t.smallHillHeight * ValueNoise(x / t.smallHillSize, z / t.smallHillSize, 23)
                    + t.baseOffset;
            float flat = Flatness(x, z, map.town.x, map.town.z, map.town.radius, t.flattenBlend);
            foreach (var v in map.villages) flat = Math.Max(flat, Flatness(x, z, v.x, v.z, v.radius, t.flattenBlend));
            return h * (1f - flat);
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
                if (r.kind != "main" && r.kind != "lane" && r.kind != "street") problems.Add($"road {r.id} has unknown kind '{r.kind}'");
                if (r.width < 2f || r.width > 14f) problems.Add($"road {r.id} width should be 2 to 14 m");
                if (r.points == null || r.points.Length < 2) { problems.Add($"road {r.id} needs at least 2 points"); continue; }
                foreach (var p in r.points) if (!Inside(p.x, p.z)) problems.Add($"road {r.id} goes outside the map");
            }

            var landmarkIds = new HashSet<int>();
            foreach (var l in map.landmarks ?? Array.Empty<LandmarkData>())
            {
                if (!landmarkIds.Add(l.id)) problems.Add($"landmark id {l.id} is used twice");
                if (!Inside(l.x, l.z)) problems.Add($"landmark {l.id} is outside the map");
            }
            return problems;
        }

        static bool Inside(float x, float z) => x >= 0f && z >= 0f && x <= MapSize && z <= MapSize;
    }
}
