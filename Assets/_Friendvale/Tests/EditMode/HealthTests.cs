using Friendvale.People;
using Friendvale.World.Map;
using NUnit.Framework;
using UnityEngine;

namespace Friendvale.Tests
{
    public class HealthTests
    {
        [Test]
        public void SmallBumps_TakeNothing_HardOnes_TakeMore()
        {
            var r = HealthRules.Now;
            Assert.AreEqual(0f, r.Crash(6f), "22 km/h is a bump");
            Assert.Less(r.Crash(11f), 0.15f, "40 km/h hurts a little");
            float hard = r.Crash(17f);
            Assert.Greater(hard, 0.25f); Assert.Less(hard, 0.6f);
            Assert.AreEqual(1f, r.Crash(30f), 0.001f, "Over 100 km/h into a wall takes everything");
            Assert.AreEqual(0f, r.Fall(8.6f), "A fall of 3 m is a hard landing, no more");
            Assert.Greater(r.Fall(14.5f), 0.3f);
        }

        [Test]
        public void Health_WaitsThenComesBackSlowly()
        {
            var h = new Health();
            Assert.IsFalse(h.Hurt(0.5f));
            for (int i = 0; i < 9; i++) h.Step(1f);
            Assert.AreEqual(0.5f, h.Value, 0.001f, "Not at once");
            for (int i = 0; i < 40; i++) h.Step(1f);
            Assert.Greater(h.Value, 0.7f); Assert.Less(h.Value, 0.8f);
            for (int i = 0; i < 100; i++) h.Step(1f);
            Assert.AreEqual(1f, h.Value);
            Assert.IsTrue(h.Hurt(2f)); Assert.IsTrue(h.Down);
            h.Step(100f);
            Assert.IsTrue(h.Down, "Nobody comes round by waiting; they wake somewhere safe");
            h.Set(0.45f);
            Assert.AreEqual(0.45f, Health.Unpack(h.Packed), 0.005f);
        }

        [Test]
        public void SafePlaces_LieBesideRoads_NeverOnThem()
        {
            var map = Friendvale.EditorTools.WorldBuilder.LoadMap();
            MapLayout.Use(map);
            foreach (var from in new[] { new Vector3(1024f, 0f, 884f), new Vector3(960f, 6f, 884f), new Vector3(1024f, 0f, 1000f), new Vector3(850f, 0f, 905f), new Vector3(1262f, 0f, 1000f), new Vector3(520f, 0f, 700f) })
            {
                var p = PlayerHealth.Safe(from);
                Assert.Less(Vector3.Distance(new Vector3(from.x, 0f, from.z), p), 90f, $"near {from}");
                foreach (var r in map.roads)
                    if (r.built && r.kind != "flyover") Assert.GreaterOrEqual(MapLayout.NearestOnRoad(r, p.x, p.z, 20f, out _, out _), r.width * 0.5f + 0.5f, $"{p} for {from} lies on road {r.id}");
            }
        }
    }
}
