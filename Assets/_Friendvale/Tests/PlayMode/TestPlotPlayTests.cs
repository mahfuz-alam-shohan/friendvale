using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Friendvale.Tests
{
    public class TestPlotPlayTests
    {
        [UnityTest]
        public IEnumerator TestPlot_LoadsAndRuns_WithoutErrors()
        {
            yield return SceneManager.LoadSceneAsync("TestPlot", LoadSceneMode.Single);
            for (int i = 0; i < 30; i++) yield return null;

            Assert.IsNotNull(Camera.main, "Main camera missing");
            Assert.IsNotNull(Object.FindFirstObjectByType<SkyMood>(), "SkyMood missing");
            Assert.AreEqual(30, Application.targetFrameRate, "Frame rate target should be 30 on 2 GB phones");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
