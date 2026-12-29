using System;
using System.Linq;
using Friendvale.EditorTools;
using Friendvale.People;
using Friendvale.World.Map;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Friendvale.Tests
{
    /// <summary>The screens stay within their share of the phone (docs/speed-budget.md), whole on every shape of phone, and never hang.</summary>
    public sealed class ScreenTests
    {
        Pen pen;
        Hand hand;
        PretendGame game;
        Show show;

        [SetUp]
        public void Open()
        {
            MapLayout.Use(JsonUtility.FromJson<MapData>(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Friendvale/Data/World/map.json").text));
            pen = new Pen(JsonUtility.FromJson<Sheet>(Resources.Load<TextAsset>("Screens/sheet").text));
            hand = new Hand();
            game = new PretendGame();
            show = new Show(pen, hand, game) { CreditLines = Resources.Load<TextAsset>("Screens/credits").text.Split('\n') };
        }

        [TearDown]
        public void Close() => Wheel.Driving = Wheel.CanGetIn = false;

        void Frame(int w = 2412, int h = 1080)
        {
            pen.Begin(w, h);
            hand.Begin(0.033f);
            show.Draw(0.033f);
        }

        void Tap(float x, float y)
        {
            hand.Fingers[0] = new Hand.Finger { Id = 1, At = new Vector2(x, y), From = new Vector2(x, y), Began = true };
            hand.Count = 1;
            Frame();
            hand.Fingers[0].Began = false;
            hand.Fingers[0].Ended = true;
            Frame();
            hand.Count = 0;
            for (int i = 0; i < 40; i++) Frame();
        }

        [Test]
        public void EveryScreenStaysInItsBudget()
        {
            foreach (Show.Page page in Enum.GetValues(typeof(Show.Page)))
            foreach (Show.Paper paper in Enum.GetValues(typeof(Show.Paper)))
            foreach (bool drives in new[] { false, true })
            foreach (var size in new[] { new Vector2Int(2412, 1080), new Vector2Int(1280, 720), new Vector2Int(2048, 1536), new Vector2Int(640, 480) })
            {
                if (page != Show.Page.Menu && page != Show.Page.Play && paper != Show.Paper.None) continue;
                game.Loaded = 0.5f;
                game.Online = true;
                game.With = Company.Here;
                game.Walking = true;
                Wheel.Driving = drives;
                show.Jump(page, paper);
                for (int i = 0; i < 20; i++) Frame(size.x, size.y);
                string name = page + " " + paper + " " + size;
                Assert.Greater(pen.Indices, 0, name);
                Assert.LessOrEqual(pen.PartCount, 6, name);
                Assert.LessOrEqual(pen.Indices / 3, 2000, name);
            }
        }

        [Test]
        public void TheMenuLeadsToPlayAndBack()
        {
            show.Jump(Show.Page.Menu);
            Frame();
            Tap(400f, 430f);
            Assert.AreEqual(Show.Page.Play, show.On);
            Assert.AreEqual(View.Play, game.Asked);
            Assert.IsTrue(show.Free);
            show.Back();
            for (int i = 0; i < 40; i++) Frame();
            Assert.AreEqual(Show.Page.Menu, show.On);
            Assert.AreEqual(View.Menu, game.Asked);
        }

        [Test]
        public void ButtonsDontWalkOrLook()
        {
            show.Jump(Show.Page.Play);
            Frame();
            Assert.IsTrue(show.Covers(300f, 180f), "the round map");
            Assert.IsTrue(show.Covers(2412f - 176f - 54f, 116f), "the menu button");
            Assert.IsFalse(show.Covers(500f, 800f), "where the thumb walks");
            Assert.IsFalse(show.Covers(1500f, 600f), "where the thumb looks around");
            show.Jump(Show.Page.Play, Show.Paper.Settings);
            Assert.IsTrue(show.Covers(500f, 800f), "a sheet is open");
        }

        [Test]
        public void WithoutAServerNothingWaits()
        {
            game.Online = false;
            foreach (var paper in new[] { Show.Paper.Join, Show.Paper.Friends })
            {
                show.Jump(Show.Page.Menu, paper);
                for (int i = 0; i < 60; i++) Frame();
                Assert.IsFalse(show.Busy);
                show.Back();
                for (int i = 0; i < 40; i++) Frame();
                Assert.AreEqual(Show.Paper.None, show.Open);
            }
            Assert.AreEqual("", game.Joined);
        }

        [Test]
        public void LettersAreLetters_NotSolidBoxes()
        {
            string file = System.IO.Path.Combine("Builds", ScreensBuilder.LettersFile);
            if (!System.IO.File.Exists(file)) Assert.Ignore("No new pictures of the screens in this run.");
            float ink = float.Parse(System.IO.File.ReadAllText(file), System.Globalization.CultureInfo.InvariantCulture);
            Assert.IsTrue(ink > 0.2f && ink < 0.85f, "Ink in the word Play on the real menu: " + ink);
        }

        [Test]
        public void WhenTheServerCantBeReached_TheScreensOfferToTryAgain()
        {
            game.Online = true;
            game.With = Company.CantReach;
            show.Jump(Show.Page.Play, Show.Paper.Friends);
            Frame();
            Tap(300f, 368f);
            Assert.AreEqual(1, game.Tries);
            Assert.IsFalse(show.Busy);
            show.Back();
            for (int i = 0; i < 40; i++) Frame();
            Assert.IsTrue(show.Free, "the game goes on alone");
        }

        [Test]
        public void EverythingToWearHasAPicture()
        {
            string all = Resources.Load<TextAsset>("Screens/clothes").text;
            foreach (var h in Wardrobe.Catalog.heads) StringAssert.Contains("\"" + h.id + "\"", all);
            foreach (var t in Wardrobe.Catalog.tops.Concat(Wardrobe.Catalog.bottoms)) StringAssert.Contains("\"" + t.id + "_" + t.sex + "\"", all);
        }

        [Test]
        public void PicturesAndShadersAreThere()
        {
            foreach (string n in new[] { "Shapes", "Picture" })
            {
                var s = Resources.Load<Shader>("Screens/" + n);
                Assert.IsNotNull(s, n);
                Assert.IsFalse(ShaderUtil.ShaderHasError(s), n);
            }
            foreach (string n in new[] { "sheet", "start", "clothes", "map" }) Assert.IsNotNull(Resources.Load<Texture2D>("Screens/" + n), n);
            var sheet = Resources.Load<Texture2D>("Screens/sheet");
            Assert.AreEqual(2048, sheet.width, "the sheet must not be shrunk");
            Assert.AreEqual(1, sheet.mipmapCount);
        }
    }
}
