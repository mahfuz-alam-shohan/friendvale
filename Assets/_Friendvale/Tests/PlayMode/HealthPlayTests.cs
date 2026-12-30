using System.Collections;
using Friendvale.People;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Friendvale.Tests
{
    /// <summary>A high fall hurts; with nothing left the picture fades and the player wakes beside a road, able to walk.</summary>
    public class HealthPlayTests
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator Fall_Hurts_AndNothingLeft_WakesSafe()
        {
            PlayerPrefs.DeleteKey("player.health");
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            var start = Object.FindFirstObjectByType<WorldStart>();
            for (float t = 0f; !start.Ready && t < 30f; t += Time.unscaledDeltaTime) yield return null;
            Assert.IsTrue(start.Ready);
            var me = PlayerHealth.Current;
            Assert.IsNotNull(me, "The player has health");
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) yield return null;
            Assert.AreEqual(1f, me.Health.Value, "Standing and starting take nothing");

            start.Go(1012f, 1003f, 9f);
            yield return null;
            while (!start.Ready) yield return null;
            for (float t = 0f; t < 4f && me.Health.Value >= 1f; t += Time.deltaTime) yield return null;
            Debug.Log($"[Friendvale] A fall of 9 m leaves {me.Health.Value:0.00} of the player's health.");
            Assert.Less(me.Health.Value, 0.8f); Assert.Greater(me.Health.Value, 0.2f);

            me.Take(1f);
            Assert.IsTrue(me.Waking);
            float dark = 0f;
            for (float t = 0f; t < 30f && (me.Waking || me.Dark > 0f); t += Time.unscaledDeltaTime) { dark = Mathf.Max(dark, me.Dark); yield return null; }
            Assert.AreEqual(1f, dark, "The picture went dark");
            Assert.AreEqual(0f, me.Dark); Assert.IsFalse(me.Waking);
            Assert.AreEqual(HealthRules.Now.wakesWith, me.Health.Value, 0.05f);
            Assert.IsTrue(start.player.enabled, "and the player can walk again");
            for (float t = 0f; t < 1f; t += Time.deltaTime) yield return null;
            var p = start.player.transform.position;
            Assert.IsTrue(start.player.OnGround);
            Assert.AreEqual(Friendvale.World.Map.MapLayout.HeightAt(p.x, p.z), p.y, 0.5f, "on the ground");
            PlayerPrefs.DeleteKey("player.health");
        }
    }
}
