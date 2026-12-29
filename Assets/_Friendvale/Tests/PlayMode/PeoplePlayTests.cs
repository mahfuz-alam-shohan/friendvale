using System.Collections;
using Friendvale.People;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Friendvale.Tests
{
    public sealed class PeoplePlayTests
    {
        [UnityTest]
        public IEnumerator ThePlayerGetsARealBody()
        {
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            var start = Object.FindFirstObjectByType<WorldStart>();
            float waited = 0f;
            while ((!start.Ready || PlayerBody.Current == null || !PlayerBody.Current.Person.Dressed) && waited < 40f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.IsNotNull(PlayerBody.Current, "no body was added");
            var person = PlayerBody.Current.Person;
            Assert.IsTrue(person.Dressed, "not dressed in 40 s");
            for (int i = 0; i < 30; i++) yield return null;

            foreach (var r in start.player.GetComponentsInChildren<MeshRenderer>()) Assert.IsFalse(r.enabled, "the test shape still shows");
            var feet = person.transform.position;
            Assert.AreEqual(start.player.transform.position.x, feet.x, 0.1f);
            Assert.AreEqual(start.player.transform.position.y, feet.y, 0.25f);

            PlayerBody.Current.Choose(new Look("f", "f01", "green_tee", "sky_jeans"));
            waited = 0f;
            while (person.Mover.Skeleton != Wardrobe.Skeleton("f") && waited < 20f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.AreSame(Wardrobe.Skeleton("f"), person.Mover.Skeleton, "the new look never came");
            PlayerPrefs.DeleteKey("people.look");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
