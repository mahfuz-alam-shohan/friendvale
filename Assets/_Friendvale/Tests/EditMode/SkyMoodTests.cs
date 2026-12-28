using NUnit.Framework;
using UnityEngine;

namespace Friendvale.Tests
{
    public class SkyMoodTests
    {
        [Test]
        public void Apply_SetsBrightAmbientLight_WithoutBaking()
        {
            var go = new GameObject("SkyMoodTest");
            try
            {
                var mood = go.AddComponent<SkyMood>();
                mood.skyLight = new Color(0.8f, 0.85f, 1f);
                mood.horizonLight = new Color(0.7f, 0.75f, 0.7f);
                mood.groundLight = new Color(0.45f, 0.5f, 0.4f);
                mood.Apply();
                // Coefficient 0 of the red channel is the average ambient light; day must not be dark.
                Assert.Greater(RenderSettings.ambientProbe[0, 0], 0.3f);
                Assert.IsTrue(RenderSettings.fog);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
