using System;
using System.Collections.Generic;
using System.Reflection;
using Friendvale.World.Map;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Friendvale.Tests
{
    /// <summary>Everything the screens say is there in Bangla, with its letters on the sheet.</summary>
    public sealed class LanguageTests
    {
        int before;
        [SetUp] public void Open() { before = Language.Now; Language.Learn(Resources.Load<TextAsset>("Screens/words_bn").text); }
        [TearDown] public void Close() => Language.Now = before;

        [Test]
        public void EveryScreenWord_IsThereInBangla()
        {
            var pen = new Pen(JsonUtility.FromJson<Sheet>(Resources.Load<TextAsset>("Screens/sheet").text));
            var missing = new List<string>();
            void Check(string english)
            {
                Language.Now = Language.Bangla;
                string said = Language.Say(english);
                if (said == english || !pen.CanWrite(said, Weight.Strong) || !pen.CanWrite(said, Weight.Heavy) || !pen.CanWrite(said, Weight.Plain)) missing.Add(english);
            }
            Language.Now = Language.English;
            var type = typeof(Show).GetNestedType("Words", BindingFlags.NonPublic);
            var words = Activator.CreateInstance(type, true);
            var all = new List<string>();
            foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance)) all.Add((string)f.GetValue(words));
            Assert.Greater(all.Count, 60);
            var map = JsonUtility.FromJson<MapData>(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Friendvale/Data/World/map.json").text);
            all.Add(map.town.name);
            foreach (var v in map.villages) if (v.built) all.Add(v.name);
            foreach (var m in map.landmarks) if (m.built) all.Add(m.name);
            foreach (var l in map.lands) all.Add(l.name);
            foreach (var r in map.roads) if (r.built && r.kind != "flyover" && !string.IsNullOrEmpty(r.name)) all.Add(r.name);
            // What a car's place tells and offers.
            all.AddRange(new[] { "Rolling in", "Stop here", "Park in the bay beside a pump", "Park in the bay by the charger", "Line up with the door at the side", "Drive onto the lift",
                "The tank is full", "The battery is full", "All clean. Drive on out", "Mend it at the garage first", "Come by car to fill it up", "Come by car to have it washed",
                "Come by car for paint, wheels and repairs", "Fill it up", "Charge it", "Start the wash", "Open the workshop" });
            foreach (string s in all) Check(s);
            Assert.IsEmpty(missing, "without Bangla, or its letters (run tools/menu/bangla.py): " + string.Join(" | ", missing));
        }

        [Test]
        public void SpacesAroundWordsStay()
        {
            Language.Now = Language.Bangla;
            StringAssert.StartsWith(" ", Language.Say(" is here"));
            Assert.AreEqual("Zzz", Language.Say("Zzz"), "what nobody translated stays English");
            Language.Now = Language.English;
            Assert.AreEqual("Play", Language.Say("Play"));
        }
    }
}
