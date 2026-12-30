using System.Collections.Generic;
using Friendvale.EditorTools;
using Friendvale.World.Map;
using NUnit.Framework;
using UnityEngine;

namespace Friendvale.Tests
{
    /// <summary>The town as it is made from the map data: single-floor homes on their own plots, light enough for phones.</summary>
    public class TownTests
    {
        MapData map;
        TownBuilder town;

        [OneTimeSetUp]
        public void Build()
        {
            map = WorldBuilder.LoadMap();
            MapLayout.Use(map);
            town = new TownBuilder(map, TownAssembler.Library());
            town.Build();
        }

        [Test]
        public void Town_HasManyKindsOfHomes()
        {
            var kinds = new HashSet<string>();
            foreach (var p in map.town.plots) if (!p.building.StartsWith("shop_")) kinds.Add(p.building);
            Assert.GreaterOrEqual(kinds.Count, 12);
        }

        [Test]
        public void Homes_HaveOneFloor()
        {
            var lib = TownAssembler.Library();
            foreach (var p in map.town.plots)
                if (p.building != "playground" && p.building != "townhall" && p.building != "school")
                    Assert.Less(lib.Get(p.building).max.y, 8.8f, p.building);
        }

        [Test]
        public void LooseThings_StandInTheirOwnMesh()
        {
            var counts = new Dictionary<string, int>();
            int most = 0;
            foreach (var b in town.blocks.Values)
            {
                most = Mathf.Max(most, b.loose.tri.Count / 3);
                Assert.Less(b.loose.pos.Count, 65536);
                int corner = 0, index = 0;
                foreach (var it in b.items)
                {
                    counts.TryGetValue(it.kind, out int n); counts[it.kind] = n + 1;
                    Assert.AreEqual(corner, it.corner); Assert.AreEqual(index, it.index);
                    corner += it.corners; index += it.indices;
                    for (int i = it.index; i < it.index + it.indices; i++) Assert.IsTrue(b.loose.tri[i] >= it.corner && b.loose.tri[i] < it.corner + it.corners, it.kind);
                }
                Assert.AreEqual(b.loose.pos.Count, corner);
            }
            Debug.Log($"[Friendvale] Loose things: {string.Join(", ", System.Linq.Enumerable.Select(counts, c => c.Value + " " + c.Key))}; most in a block {most} triangles.");
            foreach (var kind in new[] { "bin", "cone", "ball", "sign_stop" }) Assert.IsTrue(counts.ContainsKey(kind), kind);
            foreach (var kind in LooseKinds.All) Assert.IsTrue(TownAssembler.Library().Has(kind.id), kind.id);
        }

        [Test]
        public void WhereStreetsMeet_NoPavementStandsInTheWay()
        {
            int bends = 0;
            foreach (var n in RoadNet.Build(map).nodes)
            {
                if (!n.Junction && !n.Bend) continue;
                var at = n.pos;
                if (n.Bend)
                {
                    // Round a bend the road's middle runs inside the point where the two streets' lines meet.
                    bends++;
                    var in2 = (n.arms[0].dir + n.arms[1].dir).normalized;
                    float along = Vector2.Dot(n.arms[0].dir, in2);
                    at += new Vector3(in2.x, 0f, in2.y) * (n.arms[0].trim * (1f - Mathf.Sqrt(1f - along * along)) / along);
                }
                foreach (var b in town.blocks.Values)
                    foreach (var p in b.streets.pos)
                    {
                        var w = p + b.origin;
                        float dx = w.x - at.x, dz = w.z - at.z;
                        if (dx * dx + dz * dz < 2.5f * 2.5f && w.y - n.pos.y < 3f) Assert.Less(w.y - n.pos.y, 0.1f, $"something stands on the crossing at {n.pos.x:0}, {n.pos.z:0}");
                    }
            }
            Assert.Greater(bends, 0);
        }

        [Test]
        public void PowerLines_StayOverHeads_AndEndWhereTheyBelong()
        {
            Assert.Greater(town.wires.Count, 10);
            foreach (var w in town.wires)
            {
                for (int i = 0; i <= 10; i++)
                {
                    float t = i / 10f;
                    var p = Vector3.Lerp(w.a, w.b, t) + Vector3.down * (4f * w.sag * t * (1f - t));
                    Assert.Greater(p.y - MapLayout.HeightAt(p.x, p.z), 2.4f, $"a wire at {p.x:0}, {p.z:0} hangs into the way");
                }
                Assert.Less((w.b - w.a).magnitude, 46f, "a wire jumps over something");
            }
        }

        [Test]
        public void OnlyTheLivedInStreet_HasWornLawns()
        {
            int worn = 0, kept = 0;
            foreach (var p in map.town.plots)
            {
                if (p.building == "playground") continue;
                float most = 0f; bool any = false;
                for (float along = -0.4f; along <= 0.4f; along += 0.1f)
                    for (float back = 1f; back < p.depth - 1f; back += 1.5f)
                    {
                        MapLayout.PlotPoint(p, along * p.width, back, out float x, out float z);
                        if (!town.Worn(x, z, out float rough, out float dry)) continue;
                        any = true; most = Mathf.Max(most, dry);
                        Assert.LessOrEqual(rough, 0.49f, "a lawn stays more lawn than meadow");
                    }
                if (any && most > 0.1f) worn++; else if (!any) kept++;
            }
            Assert.Greater(worn, 6); Assert.Greater(kept, 20);
        }

        [Test]
        public void EveryPlot_IsLightEnough()
        {
            foreach (var p in town.plots)
            {
                Assert.Less(p.near.tri.Count / 3, 16000, $"plot {p.data.id} near");
                Assert.Less(p.far.tri.Count / 3, 5000, $"plot {p.data.id} far");
            }
        }

        [Test]
        public void Villages_PlaceEveryHouse()
        {
            foreach (var v in map.villages)
                if (v.built) Assert.AreEqual(v.houses + 1, VillagePlanner.Plots(map, v).Count, v.name + ": houses and the green");
        }

        [Test]
        public void Flyover_LeavesRoomForTheStreetBelow()
        {
            foreach (var r in map.roads)
            {
                if (!r.built || r.kind != "flyover") continue;
                float top = 0f;
                foreach (var p in r.points) top = Mathf.Max(top, p.h);
                Assert.Greater(top, 5.5f, "Cars and people pass under it");
                for (int i = 0; i + 1 < r.points.Length; i++)
                {
                    float run = MapLayout.Distance(r.points[i].x, r.points[i].z, r.points[i + 1].x, r.points[i + 1].z);
                    Assert.Less(Mathf.Abs(r.points[i + 1].h - r.points[i].h) / run, 0.12f, "Ramps must be easy to walk and drive");
                }
            }
        }

        [Test]
        public void Ground_IsCutIntoFewTriangles_AndFollowsTheHills()
        {
            var flat = new LandMesher(128);
            var h = new float[129 * 129]; var care = new float[129 * 129];
            for (int i = 0; i < h.Length; i++) care[i] = 1f;
            Assert.AreEqual(2, flat.Cut(h, care, 0.1f).tris.Count / 3, "Flat ground needs two triangles");
            for (int z = 0; z < 129; z++) for (int x = 0; x < 129; x++) h[z * 129 + x] = MapLayout.HeightAt(1536f + x, 1152f + z);
            var cut = flat.Cut(h, care, 0.14f);
            Assert.Less(cut.tris.Count / 3, 9000);
            for (int i = 0; i < cut.tris.Count; i += 3)
            {
                Vector3 P(int k) { int g = cut.points[cut.tris[k]]; return new Vector3(g % 129, 0f, g / 129); }
                Assert.Greater(Vector3.Cross(P(i + 1) - P(i), P(i + 2) - P(i)).y, 0f, "Every piece of ground faces up");
            }
        }
    }
}
