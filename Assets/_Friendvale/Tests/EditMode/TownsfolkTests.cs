using System.Collections.Generic;
using System.Linq;
using Friendvale.People;
using Friendvale.Townsfolk;
using Friendvale.World.Map;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Friendvale.Tests
{
    /// <summary>The townspeople's ways, words and moves, without anybody walking about yet.</summary>
    public sealed class TownsfolkTests
    {
        static readonly string[] Speakers = { "m1", "m2", "m3", "f1", "f2", "f3" };

        static WalkMap Ways()
        {
            MapLayout.Use(JsonUtility.FromJson<MapData>(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Friendvale/Data/World/map.json").text));
            return new WalkMap(MapLayout.Current);
        }

        [Test]
        public void TheWaysHangTogether_AndNoneRunsAlongARoad()
        {
            var ways = Ways();
            Assert.Greater(ways.At.Count, 400);
            // From the square one can walk to nearly every pavement.
            var town = MapLayout.Current.town;
            var seen = new HashSet<int>();
            var next = new Stack<int>();
            next.Push(ways.Nearest(new Vector3(town.x, 0f, town.z)));
            while (next.Count > 0) { int i = next.Pop(); if (seen.Add(i)) foreach (int j in ways.Next[i]) next.Push(j); }
            Assert.Greater(seen.Count, ways.At.Count * 0.95f, "pavements nobody can reach");
            for (int i = 0; i < ways.At.Count; i++)
            {
                Assert.IsNotEmpty(ways.Next[i], $"a lonely point at {ways.At[i]}");
                foreach (var r in MapLayout.Current.roads)
                    if (r.built) Assert.Greater(MapLayout.NearestOnRoad(r, ways.At[i].x, ways.At[i].z, 20f, out _, out _), r.width * 0.5f, $"{ways.At[i]} is on a road");
                foreach (int j in ways.Next[i]) Assert.Less((ways.At[i] - ways.At[j]).magnitude, 15f, "a step too long");
            }
            // Somebody who walks on and on gets about.
            var dice = new System.Random(3);
            int here = ways.Nearest(new Vector3(town.x, 0f, town.z)), from = -1;
            var been = new HashSet<int>();
            for (int i = 0; i < 600; i++) { been.Add(here); int to = ways.Onward(here, from, dice); (from, here) = (here, to); }
            Assert.Greater(been.Count, 60, "they walk to and fro");
        }

        [Test]
        public void EveryWordHasItsRecording()
        {
            var rows = Resources.Load<TextAsset>("Townsfolk/speech").text.Split('\n').Where(r => r.Trim() != "").Select(r => r.Split(' ')).ToList();
            Assert.Greater(rows.Count, 800);
            float seconds = 0f;
            foreach (var r in rows)
            {
                Assert.IsTrue(System.IO.File.Exists($"Assets/_Friendvale/Art/Sound/Resources/Say/{r[0]}.ogg"), r[0]);
                seconds += float.Parse(r[1], System.Globalization.CultureInfo.InvariantCulture);
            }
            foreach (int i in new[] { 0, 200, 500, rows.Count - 1 })
            {
                var clip = Resources.Load<AudioClip>("Say/" + rows[i][0]);
                Assert.IsNotNull(clip, rows[i][0]);
                Assert.AreEqual(1, clip.channels);
                Assert.AreEqual(AudioClipLoadType.CompressedInMemory, clip.loadType);
                Assert.AreEqual(float.Parse(rows[i][1], System.Globalization.CultureInfo.InvariantCulture), clip.length, 0.1f);
            }
            Debug.Log($"[Friendvale] {rows.Count} recordings of speech, {seconds / 60f:0.0} minutes.");
        }

        [Test]
        public void TalksAreWhole_InBothLanguages()
        {
            var pen = new Pen(JsonUtility.FromJson<Sheet>(Resources.Load<TextAsset>("Screens/sheet").text));
            foreach (int language in new[] { Language.English, Language.Bangla })
            {
                var all = Dialogue.All(language);
                Assert.IsNotEmpty(all, "no talks in language " + language);
                foreach (var d in all)
                {
                    Assert.GreaterOrEqual(d.Turns.Count, 2, d.Name);
                    Assert.AreEqual(d.Fall == null, d.Last == null, d.Name + ": a fall and the words to it come together");
                    if (d.Call) Assert.IsTrue(d.Turns.All(t => t.First), d.Name + ": the other end isn't heard");
                    else Assert.IsTrue(d.Fits(d.VoiceB, d.VoiceA, out bool turned) && (turned || d.VoiceA[0] == d.VoiceB[0]), d.Name);
                    foreach (var t in d.Fall == null ? d.Turns : d.Turns.Concat(new[] { d.Fall, d.Last }))
                    {
                        var clip = Resources.Load<AudioClip>("Say/" + t.Line.Name);
                        Assert.IsNotNull(clip, t.Line.Name);
                        Assert.AreEqual(t.Line.Seconds, clip.length, 0.1f, t.Line.Name);
                        // A Bangla word that isn't on the sheet: tools/menu/bangla.py has to run again.
                        Assert.IsTrue(pen.CanWrite(t.Line.Text, Weight.Strong), t.Line.Text);
                    }
                }
            }
        }

        [Test]
        public void TheStreetsWordsAreWhole_InBothLanguages()
        {
            var pen = new Pen(JsonUtility.FromJson<Sheet>(Resources.Load<TextAsset>("Screens/sheet").text));
            foreach (int language in new[] { Language.English, Language.Bangla })
            {
                var all = Speech.Written(language).ToList();
                Assert.IsNotEmpty(all, "nothing for the street in language " + language);
                foreach (var line in all)
                {
                    var clip = Resources.Load<AudioClip>("Say/" + line.Name);
                    Assert.IsNotNull(clip, line.Name);
                    Assert.AreEqual(line.Seconds, clip.length, 0.1f, line.Name);
                    Assert.IsTrue(pen.CanWrite(line.Text, Weight.Strong), line.Text);
                }
            }
        }

        [Test]
        public void EverySpeakerHasWordsForEverything()
        {
            foreach (string who in Speakers)
                foreach (string what in new[] { "greet", "chat_1", "chat_2", "bump", "near_miss", "crash_seen", "scared", "cower", "provoke", "taunt", "hit", "win", "give_up", "down", "get_up", "death_seen", "call_help", "sad", "last_words", "slip", "mayo_seen", "mayo_me", "phone", "sorry" })
                    Assert.IsNotEmpty(Speech.Of(who, what), $"{who} has nothing to say for {what}");
        }

        [Test]
        public void TheSameWordsDontComeBackSoon()
        {
            var dice = new System.Random(5);
            var said = new List<string>();
            for (int i = 0; i < 12; i++) said.Add(Speech.Pick(i % 2 == 0 ? "m1" : "m2", "greet", dice).Name.Substring(3));
            Assert.AreEqual(said.Count, said.Distinct().Count(), string.Join(", ", said));
        }

        [Test]
        public void TheMouthFollowsTheWords()
        {
            var talk = new Talk();
            float seconds = talk.Say("f1", "chat_1", 1f, new System.Random(1)), widest = 0f;
            for (float t = 0f; t < seconds + 0.2f; t += 0.033f) { talk.Step(0.033f); widest = Mathf.Max(widest, talk.Jaw); }
            Assert.Greater(widest, 0.5f);
            Assert.IsFalse(talk.Now);
            for (int i = 0; i < 10; i++) talk.Step(0.033f);
            Assert.AreEqual(0f, talk.Jaw, 1e-3f);
        }

        [Test]
        public void TheMovesAreThere()
        {
            foreach (string sex in new[] { "m", "f" })
            {
                var moves = Wardrobe.Motions(sex);
                foreach (string m in new[] { "talk_calm", "talk_easy", "talk_tell", "talk_excited", "talk_angry", "talk_rage", "talk_worried", "listen", "listen_angry", "rant_up", "rant_away", "rant_jab", "rant_what", "laugh", "cheer", "phone", "guard", "scared", "weep", "refuse", "shrug", "wave", "back_off", "duck", "fall_back", "slip", "crumple", "get_up_back", "get_up_front" })
                    Assert.IsTrue(moves.Has(m), sex + " " + m);
                foreach (var p in Punch.All) { Assert.IsTrue(moves.Has(p.Move), p.Move); Assert.Greater(moves[p.Move].Land, 0, p.Move + " never lands"); }
            }
        }

        [Test]
        public void AFightLastsAWhile_AndAFastCarIsTheEnd()
        {
            var rules = StreetRules.Now;
            Assert.Greater(1f / rules.playerPunch, 4f, "not down after a few");
            Assert.Less(1f / rules.playerPunch, 16f);
            Assert.Less(rules.Car(4f), 0.5f);
            Assert.GreaterOrEqual(rules.Car(rules.carTakesAll), 1f - 1e-3f);
            foreach (string s in new[] { "punch_1", "punch_2", "punch_3", "mayo_splat_1", "mayo_splat_2", "mayo_splat_3" }) Assert.IsNotNull(Resources.Load<AudioClip>("Sound/" + s), s);
        }
    }
}
