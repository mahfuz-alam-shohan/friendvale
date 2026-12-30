using System.Collections;
using Friendvale.People;
using Friendvale.World.Map;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Friendvale.Tests
{
    /// <summary>The way a player goes: the first picture, the menu, clothes, playing, the map and back.</summary>
    public sealed class ScreensPlayTests
    {
        [TearDown]
        public void Close()
        {
            Screens.Always = false;
            if (Screens.Current != null) Object.DestroyImmediate(Screens.Current.gameObject);
        }

        static IEnumerator Until(System.Func<bool> done, float seconds, string what)
        {
            float waited = 0f;
            while (!done() && waited < seconds) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(done(), what);
        }

        [UnityTest]
        public IEnumerator FromTheFirstPictureToPlayingAndBack()
        {
            Screens.Always = true;
            // The way the scene comes must not matter: the app's own first scene doesn't arrive like one that a script loads.
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            Assert.IsNotNull(Screens.Current, "the screens didn't start");
            var show = Screens.Current.Show;
            var player = Object.FindAnyObjectByType<WorldStart>().player;
            Assert.AreEqual(Show.Page.Start, show.On);

            yield return Until(() => show.On == Show.Page.Menu && !show.Busy, 90f, "the menu never came");
            Assert.IsTrue(SceneStage.Active);
            Assert.IsFalse(player.enabled, "the player waits while the menu is open");
            int ride = 0;
            foreach (var p in Object.FindObjectsByType<Person>(FindObjectsSortMode.None)) if (p.name == "Somebody in the menu") { ride++; Assert.IsTrue(p.Dressed); }
            Assert.AreEqual(2, ride);
            // The car drives, on the road, and the camera goes with it.
            var car = GameObject.Find("Car in the menu").transform;
            var from = car.position;
            float waited = 0f;
            while (waited < 3f) { waited += Mathf.Min(Time.deltaTime, 0.1f); yield return null; }
            Assert.Greater(Vector3.Distance(from, car.position), 6f, "the car stands still");
            Assert.Less(Vector3.Distance(car.position, Camera.main.transform.position), 13f, "the camera lost the car");
            Assert.Greater(car.position.y - MapLayout.HeightAt(car.position.x, car.position.z), 2f, "the film begins up on the flyover");

            void Press(string name) { foreach (var p in show.Places) if (p.name == name) { Screens.Current.Press(p.x, p.y); return; } Assert.Fail("no button " + name); }
            Press("clothes");
            yield return Until(() => show.Open == Show.Paper.Clothes && !show.Busy, 40f, "the clothes never came");
            Screens.Current.Choose(1, 0);
            yield return null;
            show.Back();
            yield return Until(() => show.Open == Show.Paper.None && show.On == Show.Page.Menu && !show.Busy, 40f, "no way back from the clothes");

            Press("play");
            yield return Until(() => show.Free, 40f, "playing never started");
            yield return null;
            Assert.IsFalse(SceneStage.Active);
            Assert.IsTrue(player.enabled && player.HasCamera, "the player can't move");
            foreach (var p in Object.FindObjectsByType<Person>(FindObjectsSortMode.None)) Assert.AreNotEqual("Somebody in the menu", p.name);
            Assert.IsNull(GameObject.Find("Car in the menu"));

            Press("map");
            yield return Until(() => show.On == Show.Page.Map, 10f, "the map never opened");
            for (int i = 0; i < 5; i++) yield return null;
            show.Back();
            Assert.IsTrue(show.Free);
            show.Back();
            yield return Until(() => show.On == Show.Page.Menu && !show.Busy, 40f, "no way back to the menu");
            PlayerPrefs.DeleteKey("people.look");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
