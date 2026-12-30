using System.Collections.Generic;
using System.Linq;
using Friendvale.Sound;
using Friendvale.World;
using Friendvale.World.Map;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Friendvale.Tests
{
    /// <summary>The music and the sounds with a place, by their plain sums and the files they need. How it sounds, only ears can tell.</summary>
    public sealed class SoundTests
    {
        sealed class Player : IDeck
        {
            public string Playing { get; private set; } = "";
            public float Left { get; private set; }
            public readonly List<string> Played = new List<string>();
            public bool Round;
            public float Fall;
            public void Play(string name, float loud, float rise, float fall, bool round)
            {
                Playing = name; Left = 90f; Round = round; Played.Add(name);
                Assert.Greater(rise, 1f, "music comes softly");
            }
            public void Stop(float fall) { Playing = ""; Fall = fall; }
            public void Step(float dt) { Left -= dt; if (Left <= 0f && !Round) Playing = ""; }
        }

        Player player;
        Tunes tunes;

        [SetUp] public void SetUp() { player = new Player(); tunes = new Tunes(player, () => 0.5f); Tunes.Hush = false; }
        [TearDown] public void TearDown() => Tunes.Hush = false;

        float Run(Place place, float seconds)
        {
            float heard = 0f;
            for (float t = 0f; t < seconds; t += 0.1f) { tunes.Step(place, 0.1f); player.Step(0.1f); if (player.Playing != "") heard += 0.1f; }
            return heard / seconds;
        }

        [Test]
        public void TheSongIsForTheStartAndTheMenu()
        {
            Run(Place.Menu, 400f);
            Assert.AreEqual(1, player.Played.Count, "it goes round by itself and never starts anew");
            Assert.AreEqual(Tunes.Song, player.Playing);
            Assert.IsTrue(player.Round);
            tunes.Step(Place.Streets, 0.1f);
            Assert.AreEqual("", player.Playing);
            Assert.Greater(player.Fall, 2f, "it leaves softly when the game begins");
            Run(Place.Streets, 15f);
            Assert.AreEqual("", player.Playing, "first the world is heard");
        }

        [Test]
        public void ATuneComesNowAndThen()
        {
            Run(Place.Menu, 1f);
            float share = Run(Place.Streets, 3000f);
            Assert.Greater(share, 0.2f);
            Assert.Less(share, 0.5f, "more quiet than music");
            Assert.IsTrue(player.Played.Skip(1).All(p => p == Tunes.Town));
        }

        [Test]
        public void AnotherPlaceBringsItsOwnTune_ButNotAtOnce()
        {
            Run(Place.Streets, 30f);
            Assert.AreEqual(Tunes.Town, player.Playing);
            Run(Place.Woods, 3f);
            Run(Place.Streets, 3f);
            Assert.AreEqual(1, player.Played.Count, "a few steps over the edge change nothing");
            Run(Place.Woods, 10f);
            Assert.AreEqual(Tunes.Wood, player.Playing);
            Run(Place.Between, 200f);
            Assert.AreEqual("", player.Playing, "it may end, and the evening brings no new one");
        }

        [Test]
        public void ARadioHasTheWordAlone()
        {
            Run(Place.Streets, 30f);
            Tunes.Hush = true;
            Run(Place.Streets, 600f);
            Assert.AreEqual("", player.Playing);
            Assert.AreEqual(1, player.Played.Count);
            Tunes.Hush = false;
            Run(Place.Streets, 300f);
            Assert.Greater(player.Played.Count, 1);
        }

        [Test]
        public void EveryTimeAndPlaceHasItsMusic()
        {
            Assert.AreEqual(Place.Streets, Tunes.At(TimeOfDay.Morning, 0f, true));
            Assert.AreEqual(Place.Woods, Tunes.At(TimeOfDay.Noon, 0f, false));
            Assert.AreEqual(Place.Between, Tunes.At(TimeOfDay.Evening, 0.2f, true));
            Assert.AreEqual(Place.Night, Tunes.At(TimeOfDay.Evening, 0.8f, true));
            Assert.AreEqual(Place.Night, Tunes.At(TimeOfDay.Night, 0f, false));
        }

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
        public void MusicIsStreamed()
        {
            foreach (var name in new[] { Tunes.Song, Tunes.Town, Tunes.Wood, Tunes.Night })
            {
                var clip = Resources.Load<AudioClip>("Music/" + name);
                Assert.IsNotNull(clip, name);
                Assert.AreEqual(AudioClipLoadType.Streaming, clip.loadType, name);
                Assert.AreEqual(2, clip.channels, name);
                Assert.IsTrue(clip.loadInBackground, name);
                Assert.Greater(clip.length, 80f, name);
            }
            foreach (var name in new[] { "songbird_1", "songbird_2", "songbird_3", "chimes_1", "chimes_2" })
                Assert.IsNotNull(Resources.Load<AudioClip>("Sound/" + name), name);
        }
    }
}
