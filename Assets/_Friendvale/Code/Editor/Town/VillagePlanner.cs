using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Plots for the villages, worked out from the map data: country houses around a green, fronts towards it.
    /// House slot i of village v keeps the id v * 1000 + i for good, and its look comes from that id.
    /// </summary>
    public static class VillagePlanner
    {
        static readonly HashSet<string> Styles = new HashSet<string> { "meadow" };
        public static bool CanBuild(string style) => Styles.Contains(style);

        static readonly string[] Houses = { "cottage", "stonecottage", "tcottage", "gablefront", "bungalow", "lhouse", "gambrel", "craftsman" };
        static readonly string[] Walls = { "#EFE7D6", "#DCE3DC", "#F0E3C4", "#E4D3C4", "#D7DEE3", "#F2EEE6" };
        static readonly string[] Roofs = { "#C98A6E", "#A9A29A", "#B7A690", "#98A0A6" };
        static readonly string[] Accents = { "#2F5D50", "#8A3B2E", "#2E4E6E", "#6B4A2E", "#4A5B3A" };
        static readonly string[] Fences = { "picket", "hedge", "picket", "wall", "hedge" };

        public static List<PlotData> Plots(MapData map, VillageData v)
        {
            var list = new List<PlotData>();
            const float width = 19f, depth = 27f;
            float ring = Mathf.Max(v.radius * 0.33f, v.houses * (width + 2f) / (2f * Mathf.PI));
            for (int slot = 1; slot <= v.houses; slot++)
            {
                int id = MapLayout.HouseId(v.id, slot);
                float yaw = (slot - 0.5f) * 360f / v.houses;
                PlotData best = null;
                // Turn a little further round, or step back, until the whole plot is clear of roads and neighbours.
                for (int t = 0; t < 40 && best == null; t++)
                {
                    float a = yaw + (t % 8) * 3f * (t % 2 == 0 ? 1f : -1f), r = ring + t / 8 * 4f, rad = a * Mathf.PI / 180f;
                    var p = new PlotData
                    {
                        id = id, building = Houses[(id * 5 + slot * 3) % Houses.Length], x = v.x + Mathf.Sin(rad) * r, z = v.z + Mathf.Cos(rad) * r, yaw = a,
                        width = width, depth = depth, setback = 5.5f + slot % 3, mirror = slot % 2 == 0,
                        wall = Walls[(id * 7) % Walls.Length], roof = Roofs[(id * 3) % Roofs.Length], accent = Accents[(id * 11) % Accents.Length],
                        fence = Fences[id % Fences.Length], drive = "none",
                    };
                    if (Clear(map, p, list)) best = p;
                }
                if (best != null) list.Add(best);
            }
            list.Add(new PlotData { id = MapLayout.HouseId(v.id, 0), building = "green", x = v.x, z = v.z, yaw = 0f, width = 16f, depth = 16f, fence = "none", drive = "none" });
            return list;
        }

        static bool Clear(MapData map, PlotData p, List<PlotData> others)
        {
            for (int i = 0; i <= 4; i++)
            for (int k = 0; k <= 4; k++)
            {
                MapLayout.PlotPoint(p, (i / 4f - 0.5f) * p.width, k / 4f * p.depth, out float x, out float z);
                foreach (var r in map.roads)
                    if (r.built && MapLayout.DistanceToRoad(r, x, z) < r.width * 0.5f + 1.6f) return false;
                foreach (var q in others) if (MapLayout.InPlot(q, x, z, 0.4f)) return false;
            }
            return true;
        }
    }
}
