using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Friendvale.Tests
{
    public class TreeShadowTests
    {
        const float Range = 35f;   // Medium's shadow distance

        /// <summary>Walks past trees at every time of day: as long as part of a tree's shadow is in the picture, it is drawn.</summary>
        [Test]
        public void WalkingPastATree_KeepsItsShadow([Values] Friendvale.World.TimeOfDay time)
        {
            var set = AssetDatabase.LoadAssetAtPath<PlantSet>("Assets/_Friendvale/Art/World/Plants/Plants.asset");
            Assert.IsNotNull(set, "No plants made");
            // The sun of the sky photos stands lower than the set angles: 15 degrees in the morning and evening.
            var angles = SkyMood.MoodFor(time).sunAngles;
            if (time == Friendvale.World.TimeOfDay.Morning || time == Friendvale.World.TimeOfDay.Evening) angles.x = 14f;
            var toSun = -(Quaternion.Euler(angles) * Vector3.forward);
            var go = new GameObject("walk", typeof(Camera));
            try
            {
                var cam = go.GetComponent<Camera>();
                cam.fieldOfView = 58f; cam.aspect = 2.2f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 800f;
                var field = go.AddComponent<TreeField>();
                field.plants = set;
                field.casters = new List<int>();
                int seen = 0;
                for (int i = 0; i < set.at.Length; i += set.at.Length / 12)
                {
                    if (set.small[set.shape[i]]) continue;
                    var foot = set.at[i];
                    float h = set.height[set.shape[i]] * set.size[i];
                    for (int way = 0; way < 360; way += 90)
                    {
                        var ahead = Quaternion.Euler(0f, way + 20f, 0f) * Vector3.forward;
                        var beside = Quaternion.Euler(0f, way + 110f, 0f) * Vector3.forward * 3f;
                        for (float s = -12f; s <= 24f; s += 1.5f)
                        {
                            go.transform.SetPositionAndRotation(foot + beside + ahead * s + Vector3.up * 2.4f, Quaternion.LookRotation(ahead + Vector3.down * 0.15f));
                            if (!ShadowInPicture(cam, foot, h, toSun)) continue;
                            seen++;
                            field.Pick(cam, 1, true, toSun, Range);
                            Assert.IsTrue(field.casters.Contains(i), $"{set.shapeNames[set.shape[i]]} at {foot} lost its shadow {s} m past it, looking {way + 20}, at {time}");
                        }
                    }
                }
                Assert.Greater(seen, 100, "The walk should pass many shadows");
            }
            finally { Object.DestroyImmediate(go); }
        }

        static bool ShadowInPicture(Camera cam, Vector3 foot, float height, Vector3 toSun)
        {
            // The trunk from foot to top, and the crown a quarter of the height to each side.
            var side = Vector3.Cross(toSun, Vector3.up).normalized * (height * 0.25f);
            for (float f = 0f; f <= 1f; f += 0.1f)
            for (int w = f > 0.4f && f < 0.9f ? -1 : 0; w <= (f > 0.4f && f < 0.9f ? 1 : 0); w++)
            {
                var at = foot + side * w + Vector3.up * (height * f) - toSun * (height * f / toSun.y);
                var p = cam.WorldToViewportPoint(at);
                if (p.z > 0.3f && p.x > 0f && p.x < 1f && p.y > 0f && p.y < 1f && Vector3.Distance(at, cam.transform.position) < Range) return true;
            }
            return false;
        }
    }
}
