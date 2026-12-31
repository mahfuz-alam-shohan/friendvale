using System;
using System.Collections;
using Friendvale.People;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Friendvale.Tests
{
    /// <summary>Not a test: makes the short film of the street (Code/Editor/People/StreetFilm.cs) when FRIENDVALE_FILM names one; needs graphics.</summary>
    public sealed class StreetFilmTest
    {
        [UnityTest, Timeout(3000000)]
        public IEnumerator Film()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FRIENDVALE_FILM"))) Assert.Ignore("only when a film is asked for");
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            var start = Object.FindFirstObjectByType<WorldStart>();
            for (float t = 0f; (!start.Ready || PlayerBody.Current == null || !PlayerBody.Current.Person.Dressed) && t < 90f; t += Time.unscaledDeltaTime) yield return null;
            Assert.IsTrue(start.Ready, "World didn't finish loading");
            for (int i = 0; i < 5; i++) yield return null;
            var end = new GameObject("End of the frame").AddComponent<EndOfFrame>();
            // The film's maker lives with the editor's tools, which a test can't name.
            end.gameObject.AddComponent<StartOfFrame>().See = start.player.GetComponent<PlayerController>().cameraTransform.GetComponent<Camera>();
            var maker = Type.GetType("Friendvale.EditorTools.StreetFilm, Friendvale.Editor");
            Assert.IsNotNull(maker, "no film maker");
            var run = (IEnumerator)maker.GetMethod("Run").Invoke(null, new object[] { start.player.gameObject, (Action<Action>)(what => end.Then = what) });
            while (run.MoveNext()) yield return run.Current;
            Object.Destroy(end.gameObject);
        }
    }

    /// <summary>The film draws its pictures itself and then switches the camera off, so that the same street isn't drawn once more for a screen nobody sees.</summary>
    [DefaultExecutionOrder(-32000)]
    public sealed class StartOfFrame : MonoBehaviour
    {
        public Camera See;
        void Update() { if (See != null) See.enabled = true; }
        void OnDestroy() { if (See != null) See.enabled = true; }
    }

    [DefaultExecutionOrder(32000)]
    public sealed class EndOfFrame : MonoBehaviour
    {
        public Action Then;
        void LateUpdate() => Then?.Invoke();
    }
}
