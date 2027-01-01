using System.Collections.Generic;
using Friendvale.Sound;
using Friendvale.World;
using Friendvale.World.Map;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Friendvale.Tests
{
    /// <summary>The sounds with a place, by their plain sums and the files they need. How it sounds, only ears can tell.</summary>
    public sealed class SoundTests
    {
        [Test]
        public void AFewPorchesHaveChimes()
        {
            MapLayout.Use(JsonUtility.FromJson<MapData>(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Friendvale/Data/World/map.json").text));
            var found = new List<Vector3>();
            Spots.FindPorches(MapLayout.Current, found);
            Assert.Greater(found.Count, 3);
            Assert.Less(found.Count, 12);
            Assert.AreEqual(1f, Spots.Share(2f, 32f), 1e-4f);
            Assert.AreEqual(0f, Spots.Share(33f, 32f), 1e-4f);
            for (float d = 0f; d < 40f; d += 1f) Assert.GreaterOrEqual(Spots.Share(d, 32f), Spots.Share(d + 1f, 32f));
        }

        [Test]
        public void NoSongIsInTheApp()
        {
            // The owner: no background songs, only in a car's radio or none. The files wait outside the app.
            Assert.IsEmpty(Resources.LoadAll<AudioClip>("Music"));
            foreach (var name in new[] { "take_the_long_way_home", "sunny_town", "woods_in_the_morning", "quiet_night" })
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Friendvale/Art/Sound/Later/Music/" + name + ".ogg"), name);
        }

        [Test]
        public void TheBirdAndTheChimesAreThere()
        {
            foreach (var name in new[] { "songbird_1", "songbird_2", "songbird_3", "chimes_1", "chimes_2" })
                Assert.IsNotNull(Resources.Load<AudioClip>("Sound/" + name), name);
        }
    }
}
