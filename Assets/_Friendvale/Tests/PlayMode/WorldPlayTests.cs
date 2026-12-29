using System.Collections;
using Friendvale.World.Map;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Friendvale.Tests
{
    public class WorldPlayTests
    {
        [UnityTest]
        public IEnumerator World_StartsOnTheGround_AndLoadsCells()
        {
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            var start = Object.FindFirstObjectByType<WorldStart>();
            Assert.IsNotNull(start, "WorldStart missing");

            float waited = 0f;
            while (!start.Ready && waited < 30f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(start.Ready, "World didn't finish loading in 30 s");
            for (int i = 0; i < 30; i++) yield return null;

            var streamer = Object.FindFirstObjectByType<CellStreamer>();
            Assert.Greater(streamer.LoadedCount, 0, "No cells loaded");
            var p = start.player.transform.position;
            Assert.AreEqual(MapLayout.HeightAt(p.x, p.z), p.y, 0.6f, "Player should stand on the ground");
            Assert.AreEqual(30, Application.targetFrameRate);

            var sky = Object.FindFirstObjectByType<SkyMood>();
            Assert.IsNotNull(sky, "SkyMood missing");
            Assert.AreEqual(Friendvale.World.DayCycle.At(WorldTime.Now).Time, sky.time, "Sky should follow the shared clock");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Flyover_CanBeWalkedOver_AndUnder()
        {
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            var start = Object.FindFirstObjectByType<WorldStart>();
            float waited = 0f;
            while (!start.Ready && waited < 30f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(start.Ready, "World didn't finish loading in 30 s");

            RoadData bridge = null;
            foreach (var r in MapLayout.Current.roads) if (r.built && r.kind == "flyover") bridge = r;
            Assert.IsNotNull(bridge, "No flyover built");
            var top = bridge.points[bridge.points.Length / 2];
            float ground = MapLayout.HeightAt(top.x, top.z);

            yield return Drop(start.player, new Vector3(top.x, ground + top.h + 1f, top.z));
            Assert.AreEqual(ground + top.h, start.player.transform.position.y, 0.5f, "Should stand on the flyover");
            yield return Drop(start.player, new Vector3(top.x, ground + 1f, top.z));
            Assert.AreEqual(ground, start.player.transform.position.y, 0.5f, "Should stand on the street under the flyover");
        }

        static IEnumerator Drop(PlayerController player, Vector3 at)
        {
            var body = player.GetComponent<CharacterController>();
            body.enabled = false;
            player.transform.position = at;
            body.enabled = true;
            float t = 0f;
            while (t < 1.5f) { t += Time.deltaTime; yield return null; }
        }
    }
}
