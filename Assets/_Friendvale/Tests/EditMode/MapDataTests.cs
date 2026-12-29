using System.Collections.Generic;
using Friendvale.EditorTools;
using Friendvale.World;
using Friendvale.World.Map;
using NUnit.Framework;

namespace Friendvale.Tests
{
    /// <summary>Catches broken map data before it reaches a phone (docs/map/README.md).</summary>
    public class MapDataTests
    {
        MapData map;

        [SetUp]
        public void Load()
        {
            map = WorldBuilder.LoadMap(); // also runs MapLayout.Validate and fails on any problem
            MapLayout.Use(map);
        }

        [Test]
        public void MapData_HasNoProblems()
        {
            CollectionAssert.IsEmpty(MapLayout.Validate(map));
        }

        [Test]
        public void Places_HaveOneNameEach_ForStoriesToPointTo()
        {
            var names = new HashSet<string>();
            foreach (var p in MapPlaces.All(map)) Assert.IsTrue(names.Add(p.name), p.name + " is there twice");
            foreach (string name in new[] { "town", "town/square", "town/school", "village/2", "road/1", "land/1" })
                Assert.IsTrue(MapPlaces.Find(map, name, out _), name + " is missing");
        }

        [Test]
        public void MapData_VersionMatchesTheGame()
        {
            Assert.AreEqual(WorldData.Version, map.dataVersion);
        }

        [Test]
        public void HouseIds_AreUniqueAcrossTheWholeMap()
        {
            var ids = new HashSet<int>();
            foreach (var v in map.villages)
                for (int slot = 1; slot <= v.houses; slot++)
                    Assert.IsTrue(ids.Add(MapLayout.HouseId(v.id, slot)), $"house id repeats in village {v.id}");
        }

        [Test]
        public void EveryBuiltVillage_HasAStyleThatCanBeBuilt()
        {
            foreach (var v in map.villages)
                if (v.built) Assert.IsTrue(VillagePlanner.CanBuild(v.style), $"{v.name}: style '{v.style}' isn't made yet");
        }

        [Test]
        public void Ground_IsTheSameEveryTime_AndFlatInTown()
        {
            Assert.AreEqual(MapLayout.HeightAt(812.5f, 870.25f), MapLayout.HeightAt(812.5f, 870.25f));
            Assert.AreEqual(0f, MapLayout.HeightAt(map.town.x, map.town.z), 1e-4f);
            foreach (var v in map.villages) Assert.AreEqual(0f, MapLayout.HeightAt(v.x, v.z), 1e-4f, v.name);
        }

        [Test]
        public void Validate_CatchesBrokenData()
        {
            var broken = WorldBuilder.LoadMap();
            broken.villages[1].id = broken.villages[0].id;      // repeated id
            broken.roads[0].points = new Point[1];              // road with one point
            broken.villages[2].x = -50f;                        // off the map
            var problems = MapLayout.Validate(broken);
            Assert.GreaterOrEqual(problems.Count, 3, string.Join("; ", problems));
        }
    }
}
