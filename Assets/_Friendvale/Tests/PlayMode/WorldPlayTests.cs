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

            var lamps = Object.FindObjectsByType<StreetLamps>(FindObjectsSortMode.None);
            Assert.Greater(lamps.Length, 0, "No street lamps in the town square's cells");
            foreach (var l in lamps) Assert.Less(l.Reach, MapLayout.CellSize * 0.72f, $"{l.name}: a lamp lights far outside its own cell");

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

        /// <summary>A story scene takes the camera to a village the player has never been near, and gives everything back.</summary>
        [UnityTest]
        public IEnumerator SceneCamera_CanGoAnywhere_AndComesBack()
        {
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            var start = Object.FindFirstObjectByType<WorldStart>();
            float waited = 0f;
            while (!start.Ready && waited < 30f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(start.Ready, "World didn't finish loading in 30 s");
            yield return null;

            VillageData there = null;
            foreach (var v in MapLayout.Current.villages) if (v.built) there = v;
            var cam = Camera.main;
            var home = start.player.transform.position;
            var sky = Object.FindFirstObjectByType<SkyMood>();
            var stage = new GameObject("stage").AddComponent<SceneStage>();
            var eye = new Vector3(there.x, MapLayout.HeightAt(there.x, there.z) + 3f, there.z);
            yield return stage.Prepare(eye);
            MapLayout.CellOf(eye.x, eye.z, out int cx, out int cz);
            Assert.IsNotNull(LandCell.At(cx, cz), "The place should be loaded before the cut");
            stage.Take();
            stage.HoldTime(Friendvale.World.TimeOfDay.Night, true);
            stage.CutTo(eye, Quaternion.identity, 25f);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.Less(Vector3.Distance(cam.transform.position, eye), 0.01f, "Nobody else may move the scene's camera");
            Assert.AreEqual(Friendvale.World.TimeOfDay.Night, sky.time);
            Assert.IsNotNull(LandCell.At(cx, cz), "The place must stay loaded");

            stage.GiveBack();
            for (int i = 0; i < 5; i++) yield return null;
            Assert.Less(Vector3.Distance(cam.transform.position, home), 12f, "The camera should be back with the player");
            Assert.AreEqual(Friendvale.World.DayCycle.At(WorldTime.Now).Time, sky.time);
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
