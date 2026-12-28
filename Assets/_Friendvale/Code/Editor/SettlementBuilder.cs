using System;
using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;
using static Friendvale.EditorTools.BuildingKit;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Lays out the town and villages from the map data using BuildingKit pieces.
    /// Each village style ("meadow", "lake", ...) is one layout method; adding a style means adding
    /// one method to the table below. House slot i of village v always gets id v * 1000 + i, and its
    /// look comes from a hash of that id, so it stays the same across rebuilds.
    /// </summary>
    public static class SettlementBuilder
    {
        /// Places a finished object in the world (the world builder moves it into its cell).
        public static Action<GameObject> place;

        static readonly string[] Walls = { "WallCream", "WallWhite", "WallOchre", "WallRose", "WallSage", "Brick" };
        static readonly string[] Roofs = { "RoofRed", "RoofBrown", "RoofSlate" };

        static readonly Dictionary<string, Action<VillageData>> Styles = new Dictionary<string, Action<VillageData>>
        {
            { "meadow", MeadowVillage },
        };

        public static bool CanBuild(string style) => Styles.ContainsKey(style);

        public static void BuildVillage(VillageData village)
        {
            if (!Styles.TryGetValue(village.style, out var build))
            {
                throw new Exception($"Village {village.id} ({village.name}) is marked built, but style '{village.style}' isn't made yet");
            }
            build(village);
        }

        // ---------------------------------------------------------------- town

        public static void BuildTown(TownData town)
        {
            var center = new Vector3(town.x, 0f, town.z);
            float half = town.plazaSize / 2f;

            place(Slab("Plaza", new Vector3(town.x, Ground(town.x, town.z) + 0.05f, town.z), new Vector3(town.plazaSize, 0.1f, town.plazaSize), 0f, Mat("Cobble")));
            place(Fountain(center));

            // Four buildings on each side of the plaza, fronts facing in; the middle stays open for a street.
            int slot = 0;
            float[] offsets = { -half + 6f, -half + 20f, half - 20f, half - 6f };
            for (int side = 0; side < 4; side++)
            {
                float yaw = side * 90f;
                var outward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                var along = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
                foreach (float o in offsets)
                {
                    slot++;
                    int h = Hash(slot, 7);
                    var spec = new HouseSpec { width = 12.5f, depth = 10f, floors = 2 + h % 2, wall = Walls[h % Walls.Length], roof = Roofs[(h / 7) % Roofs.Length] };
                    var pos = center + outward * (half + 2f + spec.depth / 2f) + along * o;
                    place(House($"Town house {slot}", pos, yaw, spec));
                }
            }

            // Houses along each street that leaves the town (from the map's built street roads).
            foreach (var road in MapLayout.Current.roads)
            {
                if (!road.built || road.kind != "street") continue;
                var a = new Vector3(road.points[0].x, 0f, road.points[0].z);
                var b = new Vector3(road.points[road.points.Length - 1].x, 0f, road.points[road.points.Length - 1].z);
                var dir = (b - a).normalized;
                var side = Vector3.Cross(Vector3.up, dir);
                for (float s = 18f; s < Vector3.Distance(a, b) - 6f; s += 20f)
                for (int k = -1; k <= 1; k += 2)
                {
                    slot++;
                    int h = Hash(slot, 13);
                    var spec = new HouseSpec { width = 10f, depth = 9f, floors = 2, wall = Walls[h % Walls.Length], roof = Roofs[(h / 5) % Roofs.Length] };
                    var pos = a + dir * s + side * k * (road.width / 2f + 2f + spec.depth / 2f);
                    // Front faces the street.
                    float yaw = Quaternion.LookRotation(side * k).eulerAngles.y;
                    place(House($"Town house {slot}", pos, yaw, spec));
                }
            }

            // Plaza trees, lamps and benches in the four corners.
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0f, 45f + i * 90f, 0f);
                place(MakeTree(center + q * Vector3.forward * (half * 0.72f), 1.1f, i));
                place(Lamp(center + q * Vector3.forward * (half * 0.42f)));
                place(Bench(center + q * Vector3.forward * (half * 0.55f), 45f + i * 90f));
            }
        }

        static bool NearRoad(Vector3 p, float margin)
        {
            foreach (var road in MapLayout.Current.roads)
            {
                if (road.built && MapLayout.DistanceToRoad(road, p.x, p.z) < margin + road.width / 2f) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- village styles

        /// Meadow village: cottages around a green with a well, fenced gardens, fields outside.
        static void MeadowVillage(VillageData v)
        {
            var c = new Vector3(v.x, 0f, v.z);
            place(Well(c + new Vector3(9f, 0f, 9f)));
            place(MakeTree(c + new Vector3(-10f, 0f, -10f), 1.5f, v.id * 1000));

            for (int slot = 1; slot <= v.houses; slot++)
            {
                int id = MapLayout.HouseId(v.id, slot);
                int h = Hash(id, 3);
                float ang = 22.5f + (slot - 1) * (360f / v.houses);
                float r = v.radius * 0.42f + (h % 7);
                var dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                var pos = c + dir * r;
                // Keep gardens clear of roads: turn the slot a little until it is.
                for (int tries = 0; tries < 6 && NearRoad(pos, 13f); tries++)
                {
                    ang += 6f;
                    dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                    pos = c + dir * r;
                }
                var spec = new HouseSpec
                {
                    width = 8.5f + (h % 3), depth = 7f, floors = h % 4 == 0 ? 2 : 1,
                    wall = Walls[h % (Walls.Length - 1)], roof = Roofs[(h / 3) % Roofs.Length],
                };
                float yaw = Quaternion.LookRotation(dir).eulerAngles.y; // front faces the green
                place(House($"House {id}", pos, yaw, spec));
                place(Fence($"Garden {id}", pos, yaw, spec.width + 7f, spec.depth + 9f, 2f));
                place(MakeTree(pos + dir * 9f + Quaternion.Euler(0f, 90f, 0f) * dir * 6f, 0.9f + (h % 3) * 0.1f, h));
            }

            for (int i = 0; i < 4; i++)
            {
                float ang = 45f + i * 90f;
                var dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                var pos = c + dir * (v.radius * 0.85f);
                place(Slab($"Field {v.id}-{i + 1}", new Vector3(pos.x, Ground(pos.x, pos.z) + 0.04f, pos.z), new Vector3(30f, 0.06f, 22f), ang, Mat("Field")));
            }
        }
    }
}
