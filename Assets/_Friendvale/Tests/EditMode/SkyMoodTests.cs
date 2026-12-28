using Friendvale.World;
using NUnit.Framework;
using UnityEngine;

namespace Friendvale.Tests
{
    public class SkyMoodTests
    {
        static float ApplyAndReadAmbient(TimeOfDay t)
        {
            var go = new GameObject("SkyMoodTest");
            try
            {
                var mood = go.AddComponent<SkyMood>();
                mood.SetTime(t, instant: true);
                // Coefficient 0 of each color channel is the average ambient light.
                var p = RenderSettings.ambientProbe;
                return (p[0, 0] + p[1, 0] + p[2, 0]) / 3f;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [TestCase(TimeOfDay.Morning)]
        [TestCase(TimeOfDay.Noon)]
        [TestCase(TimeOfDay.Evening)]
        public void Daytimes_AreBright(TimeOfDay t)
        {
            Assert.Greater(ApplyAndReadAmbient(t), 0.3f, "Day means day: no dark vibe");
            Assert.IsTrue(RenderSettings.fog);
        }

        [Test]
        public void Night_IsDarkerThanDay_ButNeverPitchBlack()
        {
            float night = ApplyAndReadAmbient(TimeOfDay.Night);
            float noon = ApplyAndReadAmbient(TimeOfDay.Noon);
            Assert.Less(night, noon, "Night means night");
            Assert.Greater(night, 0.12f, "Night is moonlit, never pitch black");
        }

        [Test]
        public void EveryTimeOfDay_HasItsOwnMood()
        {
            var seen = new System.Collections.Generic.HashSet<Color>();
            foreach (TimeOfDay t in System.Enum.GetValues(typeof(TimeOfDay)))
            {
                Assert.IsTrue(seen.Add(SkyMood.MoodFor(t).skyColor), $"{t} repeats another time's sky");
            }
        }
    }
}
