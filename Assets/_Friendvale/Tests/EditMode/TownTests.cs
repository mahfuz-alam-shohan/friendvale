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
                if (p.building != "playground" && p.building != "townhall" && p.building != "school" && !ServicePlaces.Is(p.building))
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

        [Test]
        public void StreetLamps_LightWhoeverIsNear_AndNeverJump()
        {
            var lamps = new List<Vector2>();
            for (int i = 0; i < 12; i++) lamps.Add(new Vector2(i % 2 * 9f, i * 13f));
            // The very sum the shaders make (FvLampNear), for somebody at this spot while the player stands at that one.
            float At(Vector2 who, float walked)
            {
                StreetLamps.Choose(lamps, new Vector3(3f, 0f, walked), out var x, out var z, out var on);
                float sum = 0f;
                for (int k = 0; k < 4; k++) sum += Mathf.Clamp01(on[k] - ((x[k] - who.x) * (x[k] - who.x) + (z[k] - who.y) * (z[k] - who.y)) * 0.0178f);
                return Mathf.Min(sum, 1f);
            }
            Assert.Greater(At(new Vector2(0f, 26f), 26f), 0.95f, "Right under a lamp");
            Assert.AreEqual(0f, At(new Vector2(40f, 26f), 26f), 1e-4f, "Far from any lamp");
            float last = At(new Vector2(2f, 52f), 0f);
            for (float w = 0.1f; w < 120f; w += 0.1f)
            {
                float now = At(new Vector2(2f, 52f), w);
                Assert.Less(Mathf.Abs(now - last), 0.04f, "Somebody by a lamp flickers while the player walks past");
                last = now;
            }
            StreetLamps.Choose(new List<Vector2>(), Vector3.zero, out _, out _, out var none);
            Assert.AreEqual(Vector4.zero, none, "No lamps, no light");
        }
    }
}
