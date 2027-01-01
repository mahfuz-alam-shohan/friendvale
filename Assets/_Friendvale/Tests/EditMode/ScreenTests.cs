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
            Controls.Now = new Controls();
            show = new Show(pen, hand, game) { CreditLines = Resources.Load<TextAsset>("Screens/credits").text.Split('\n') };
        }

        [TearDown]
        public void Close() { Deed.Nothing(); Wheel.Driving = Wheel.CanGetIn = Wheel.CanRide = Wheel.Passenger = false; Controls.Now = null; }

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
            Tap(300f, 950f);
            Assert.AreEqual(Show.Page.Play, show.On);
            Assert.AreEqual(View.Play, game.Asked);
            Assert.IsTrue(show.Free);
            show.Back();
            for (int i = 0; i < 40; i++) Frame();
            Assert.AreEqual(Show.Page.Menu, show.On);
            Assert.AreEqual(View.Menu, game.Asked);
        }

        [Test]
        public void TheStartPictureBecomesTheMenu()
        {
            game.Loaded = 0.5f;
            for (int i = 0; i < 90; i++) Frame();
            Assert.AreEqual(Show.Page.Start, show.On);
            Assert.IsNull(game.Asked, "the film needs the world");
            game.Loaded = 1f;
            int n = 0;
            while (show.On == Show.Page.Start && n++ < 200) Frame();
            Assert.AreEqual(View.Menu, game.Asked);
            Assert.AreEqual(Show.Page.Menu, show.On);
            Assert.IsTrue(show.StartShown, "the picture fades over the film");
            Assert.AreEqual(Ink.Start, pen.Parts[0].Ink);
            for (int i = 0; i < 60; i++) Frame();
            Assert.IsFalse(show.StartShown);
            Assert.IsFalse(show.Busy);
            foreach (var p in pen.Parts.Take(pen.PartCount)) Assert.AreNotEqual(Ink.Start, p.Ink);
        }

        [Test]
        public void TheMenusWordsStandApartOnEveryScreen()
        {
            foreach (var size in Phones)
            {
                show.Jump(Show.Page.Menu);
                Frame(size.x, size.y);
                var at = show.Places;
                Assert.AreEqual(4, at.Length);
                for (int i = 0; i < at.Length; i++)
                {
                    Assert.Less(at[i].x, pen.Wide - 100f, size + " " + at[i].name);
                    if (i > 0) Assert.Greater(at[i].x - at[i - 1].x, 170f, size + " " + at[i].name);
                }
            }
        }

        [Test]
        public void TheEveningDriveGoesRoundOnTheRoad()
        {
            var way = new EveningDrive(MapLayout.Current);
            Assert.AreEqual(EveningDrive.FromX, way.Along(way.From).x, 0.1f);
            Assert.AreEqual(882.2f, way.Along(way.From).z, 0.05f);
            Assert.Less((way.Along(way.Lap - 0.01f) - way.Along(0f)).magnitude, 0.1f, "the lap closes");
            for (float s = 0f; s < way.Lap; s += 2f)
            {
                var p = way.Along(s);
                float best = 99f;
                foreach (var road in MapLayout.Current.roads) if (road.built) best = Mathf.Min(best, MapLayout.NearestOnRoad(road, p.x, p.z, 20f, out _, out _) - road.width * 0.5f + 3.5f);
                Assert.Less(best, 2.4f, "off the road at " + p);
                Assert.Less((way.Along(s + 1f) - p).magnitude, 1.15f);
            }
            // It never takes a bend faster than people would, nor stops.
            float at = way.From, speed = 0f, last = 0f;
            for (int i = 1; i < 30 * 200; i++)
            {
                way.Go(ref at, ref speed, i / 30f, 1f / 30f);
                Assert.Less(Mathf.Abs(speed - last), 0.12f);
                last = speed;
                if (i < 200) continue;
                Assert.Greater(speed, 4f);
                Vector3 a = way.Along(at - 3f), b = way.Along(at), c = way.Along(at + 3f);
                float turn = Vector2.Angle(new Vector2(b.x - a.x, b.z - a.z), new Vector2(c.x - b.x, c.z - b.z)) * Mathf.Deg2Rad / 3f;
                Assert.Less(speed * speed * turn, 3.6f, "too fast in the bend at " + b);
            }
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
        public void AFriendCanBeReportedBlockedAndRemoved_AndBroughtBack()
        {
            game.Online = true;
            game.With = Company.Here;
            foreach (bool owner in new[] { false, true })
            {
                game.Owns = owner;
                game.Hidden = 0;
                game.Removed = -1;
                game.Page = "";
                show.Jump(Show.Page.Play, Show.Paper.Friends);
                Frame();
                Tap(640f, 516f);
                Assert.AreEqual((0, -1, ""), (game.Hidden, game.Removed, game.Page), "the first tap only opens the choices");
                Tap(660f, 516f);
                Assert.AreEqual("support#town=KR7M4D&player=Amina", game.Page);
                Tap(840f, 516f);
                Assert.AreEqual(1, game.Hidden);
                Tap(640f, 230f);
                Assert.AreEqual(0, game.Hidden, "unblocked");
                Tap(300f, 628f);
                Tap(990f, 628f);
                Assert.AreEqual(owner ? 1 : -1, game.Removed);
            }
        }

        [Test]
        public void DeletingATownIsAskedTwice()
        {
            game.Online = true;
            game.With = Company.Here;
            show.Jump(Show.Page.Play, Show.Paper.Friends);
            Frame();
            Tap(300f, 970f);
            Assert.AreEqual(0, game.Deletes);
            for (int i = 0; i < 160; i++) Frame();
            Tap(300f, 970f);
            Assert.AreEqual(0, game.Deletes, "too long ago to belong together");
            Tap(300f, 970f);
            Assert.AreEqual(1, game.Deletes);
        }

        [Test]
        public void PrivacyTermsAndCreditsAreInTheSettings_AndTheTermsWherePlayingTogetherBegins()
        {
            foreach (var (x, page) in new[] { (770f, "privacy"), (935f, "terms") })
            {
                show.Jump(Show.Page.Menu, Show.Paper.Settings);
                game.Page = "";
                Frame();
                Tap(x, 992f);
                Assert.AreEqual(page, game.Page);
                Assert.AreEqual(Show.Paper.Settings, show.Open);
            }
            Tap(1090f, 992f);
            Assert.AreEqual(Show.Paper.Credits, show.Open);
            game.Online = true;
            foreach (var (paper, y) in new[] { (Show.Paper.Friends, 490f), (Show.Paper.Join, 1046f) })
            {
                show.Jump(Show.Page.Menu, paper);
                game.Page = "";
                Frame();
                Tap(400f, y);
                Assert.AreEqual("terms", game.Page);
            }
        }

        [Test]
        public void EveryClothesPictureBelongsToItsTabAndItsItem()
        {
            var catalog = Wardrobe.Catalog;
            var closet = game.Closet;
            var used = new System.Collections.Generic.Dictionary<string, string>();
            foreach (var worn in catalog.heads)
            {
                closet.Open(new Look(worn.sex, worn.id, "", ""));
                Assert.AreEqual(worn.id, closet.Worn.Head);
                for (int kind = 0; kind < 3; kind++)
                {
                    var things = closet.Things(kind);
                    Assert.IsTrue(things.Length > 0 && things.Length <= 8, "the sheet shows eight: " + worn.id + " tab " + kind + " has " + things.Length);
                    var own = kind == Closet.Faces ? catalog.heads : kind == Closet.Tops ? catalog.tops : catalog.bottoms;
                    for (int i = 0; i < things.Length; i++)
                    {
                        CollectionAssert.Contains(own, things[i], "in the wrong tab");
                        if (kind != Closet.Faces) Assert.AreEqual(worn.sex, things[i].sex);
                        var p = closet.Picture(kind, i);
                        Assert.IsNotNull(p, things[i].id);
                        Assert.AreEqual(kind == Closet.Faces ? things[i].id : things[i].id + "_" + things[i].sex, p.id);
                        // One picture, one thing.
                        string where = p.u0 + " " + p.v0, thing = kind + things[i].id + things[i].sex;
                        if (used.TryGetValue(where, out string other)) Assert.AreEqual(other, thing); else used[where] = thing;
                        // What is pressed is what is worn, and it is the one marked.
                        var before = closet.Worn;
                        closet.Choose(kind, i);
                        Assert.AreEqual(things[i].id, kind == Closet.Faces ? closet.Worn.Head : kind == Closet.Tops ? closet.Worn.Top : closet.Worn.Bottom);
                        Assert.AreEqual(things[i], closet.Things(kind)[closet.Chosen(kind)]);
                        closet.Open(before);
                    }
                }
            }
            Assert.AreEqual(catalog.heads.Length + catalog.tops.Length + catalog.bottoms.Length, used.Count, "everything can be picked by somebody");
        }

        [Test]
        public void ThePlayerStandsBesideTheClothes()
        {
            foreach (var size in Phones)
            {
                float k = Mathf.Min(size.y / 1080f, size.x / 1800f), wide = size.x / k, tall = size.y / k, lens = tall * 0.5f / Mathf.Tan(ClothesShot.Lens * 0.5f * Mathf.Deg2Rad);
                var to = ClothesShot.Model - ClothesShot.Eye;
                float turn = (Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - ClothesShot.Heading(size.x, size.y)) * Mathf.Deg2Rad, away = Mathf.Sqrt(to.x * to.x + to.z * to.z);
                float x = wide * 0.5f + Mathf.Tan(turn) * lens, half = 0.34f / away * lens;
                ClothesShot.Free(wide, tall, out float sheet);
                Assert.Less(x + half, wide, size + ": the player is cut off on the right");
                Assert.Greater(x - half, sheet, size + ": the player is behind the sheet");
                // The head, seen from 1.7 m looking down a little.
                float head = tall * 0.5f - Mathf.Tan((Mathf.Atan2(1.85f - 1.7f, away) * Mathf.Rad2Deg + ClothesShot.Down) * Mathf.Deg2Rad) * lens;
                Assert.Greater(head, 0f, size + ": the head is cut off");
            }
        }

        static readonly Vector2Int[] Phones = { new Vector2Int(1604, 720), new Vector2Int(2412, 1080), new Vector2Int(1280, 720), new Vector2Int(2048, 1536), new Vector2Int(2640, 1080) };

        [Test]
        public void WhereverButtonsAreDragged_TheyStayWholeApartAndClearOfTheCamera()
        {
            var dice = new System.Random(7);
            foreach (var size in Phones)
            foreach (float hole in new[] { 0f, 95f, 140f })
            {
                float k = Mathf.Min(size.y / 1080f, size.x / 1800f);
                var f = new Controls.Frame(size.x / k, size.y / k, hole, 0f);
                var c = new Controls();
                for (int i = 0; i < 700; i++)
                {
                    if (i > 0)
                    {
                        var part = (Controls.Part)dice.Next(Controls.Count);
                        if (dice.Next(4) == 0) c.Resize(part, 0.5f + 1.3f * (float)dice.NextDouble(), f);
                        else c.Put(part, (float)dice.NextDouble() * f.Wide * 1.2f - 0.1f * f.Wide, (float)dice.NextDouble() * f.Tall * 1.2f - 0.1f * f.Tall, f);
                    }
                    for (int a = 0; a < Controls.Count; a++)
                    {
                        var s = c.At((Controls.Part)a, f);
                        string name = (Controls.Part)a + " on " + size + ", hole " + hole + ", move " + i;
                        Assert.GreaterOrEqual(s.X - s.HalfWide, hole + 15f, name);
                        Assert.LessOrEqual(s.X + s.HalfWide, f.Wide - hole - 15f, name);
                        Assert.GreaterOrEqual(s.Y - s.HalfTall, Controls.Top - 0.1f, name);
                        Assert.LessOrEqual(s.Y + s.HalfTall, f.Tall - Controls.Low + 0.1f, name);
                        for (int b = a + 1; b < Controls.Count; b++)
                            if (a >= Controls.Driving == b >= Controls.Driving) Assert.Greater(Controls.Between(s, c.At((Controls.Part)b, f)), Controls.Gap - 1f, name + " and " + (Controls.Part)b);
                    }
                }
                // What is written down comes back the same; what can't be read gives the usual places.
                var again = Controls.Read(c.Write());
                for (int a = 0; a < Controls.Count; a++) Assert.Less(Mathf.Abs(again.At((Controls.Part)a, f).X - c.At((Controls.Part)a, f).X), 0.3f);
                Assert.IsFalse(Controls.Read("1 0 nonsense").Moved);
                c.Reset();
                Assert.IsFalse(c.Moved);
            }
        }

        [Test]
        public void PlacesKeptBeforeTheFistButton_StayAndMakeRoomForIt()
        {
            var f = new Controls.Frame(2412f, 1080f, 0f, 0f);
            // The crouch button (third) was put where the fist's usual place now is; the horn (eighth of nine) moved 40 to the left.
            var c = Controls.Read("1 0 0 0 1 0 0 1 16 -190 1 0 0 1 0 0 1 0 0 1 0 0 1 -40 0 1 0 0 1");
            Assert.IsTrue(c.Moved);
            Assert.AreEqual(new Controls().At(Controls.Part.Horn, f).X - 40f, c.At(Controls.Part.Horn, f).X, 0.1f);
            Assert.AreEqual(new Controls().At(Controls.Part.Crouch, f).Y - 190f, c.At(Controls.Part.Crouch, f).Y, 0.1f);
            c.Settle(f);
            for (int i = 0; i < Controls.Driving; i++)
                if (i != (int)Controls.Part.Hit) Assert.Greater(Controls.Between(c.At(Controls.Part.Hit, f), c.At((Controls.Part)i, f)), Controls.Gap - 1f, ((Controls.Part)i).ToString());
        }

        [Test]
        public void ButtonsCanBeDraggedFromSettings_AndTheGameFollows()
        {
            show.Jump(Show.Page.Menu, Show.Paper.Settings);
            Frame();
            Tap(300f, 990f);
            Assert.AreEqual(Show.Page.Buttons, show.On);
            var frame = new Controls.Frame(2412f, 1080f, 0f, 0f);
            var was = Controls.Now.At(Controls.Part.Jump, frame);
            Drag(new Vector2(was.X + 30f, was.Y - 20f), new Vector2(was.X - 570f, was.Y - 220f));
            var isNow = Controls.Now.At(Controls.Part.Jump, frame);
            Assert.AreEqual(was.X - 600f, isNow.X, 1f);
            Assert.AreEqual(was.Y - 200f, isNow.Y, 1f);
            show.Back();
            Frame();
            Assert.AreEqual(Show.Page.Menu, show.On);
            Assert.AreEqual(Show.Paper.Settings, show.Open);
            // A door button that was moved takes the thumb where it now is, and no longer where it was.
            var door = Controls.Now.At(Controls.Part.GetIn, frame);
            Controls.Now.Put(Controls.Part.GetIn, 1200f, 500f, frame);
            Wheel.CanGetIn = true;
            show.Jump(Show.Page.Play);
            Frame();
            Assert.IsTrue(show.Covers(1200f, 500f));
            Assert.IsFalse(show.Covers(door.X, door.Y));
        }

        [Test]
        public void RidingAlong_HasItsOwnButton_AndNoPedals()
        {
            Wheel.TakeSeat();
            Wheel.CanGetIn = Wheel.CanRide = true;
            show.Jump(Show.Page.Play);
            for (int i = 0; i < 20; i++) Frame();
            // Somewhere beside the car button there is one that takes a seat, and the two don't share a place.
            int seats = 0, doors = 0;
            for (float y = 400f; y < 760f; y += 60f)
                for (float x = 1600f; x < 2412f; x += 60f)
                {
                    Down(0, 1, x, y); Frame();
                    hand.Fingers[0].Began = false; hand.Fingers[0].Ended = true; Frame();
                    bool seat = Wheel.TakeSeat(), door = Wheel.TakeDoor();
                    hand.Count = 0;
                    Assert.IsFalse(seat && door);
                    if (seat) seats++; if (door) doors++;
                    show.Jump(Show.Page.Play); Frame();
                }
            Assert.Greater(seats, 0, "No way to ride along");
            Assert.Greater(doors, 0, "No way to drive");
            Wheel.CanGetIn = Wheel.CanRide = false;
            Wheel.Driving = Wheel.Passenger = true;
            for (int i = 0; i < 20; i++) Frame();
            var gas = Controls.Now.At(Controls.Part.Gas, new Controls.Frame(2412f, 1080f, 0f, 0f));
            Down(0, 1, gas.X, gas.Y); Frame();
            Assert.AreEqual(0f, Wheel.Gas, "A passenger has no gas pedal");
            hand.Count = 0; Frame();
            Wheel.Driving = Wheel.Passenger = false;
        }

        /// <summary>The steering and the look around take every finger on their half; the button for the pump, the wash or the lift lies on both.</summary>
        [Test]
        public void WhatCanBeDoneHere_IsPressedFromTheDrivingSeat()
        {
            show.Jump(Show.Page.Play);
            foreach (bool drives in new[] { false, true })
            foreach (bool other in new[] { false, true })       // steering on the left, then on the right
            {
                Controls.Now.Reset();
                if (other)
                {
                    var frame = new Controls.Frame(pen.Wide, pen.Tall, 0f, 0f);
                    for (int i = 0; i < 2; i++)
                        foreach (var (part, x, y) in new[] { (Controls.Part.Gas, 400f, 800f), (Controls.Part.Brake, 700f, 850f), (Controls.Part.Steer, pen.Wide - 400f, 850f) })
                            Controls.Now.Put(part, x, y, frame);
                    Assert.Greater(Controls.Now.At(Controls.Part.Steer, frame).X, pen.Wide * 0.5f);
                }
                foreach (float aside in new[] { -120f, 0f, 120f })
                {
                    Wheel.Driving = drives;
                    Deed.Offer("pump", "Fill it up");
                    for (int i = 0; i < 20; i++) Frame();
                    Deed.Take();
                    Tap(pen.Wide * 0.5f + aside, pen.Tall - (drives ? 244f : 138f));
                    Assert.IsTrue(Deed.Take(), $"The button did nothing, {(drives ? "driving" : "on foot")}, steering on the {(other ? "right" : "left")}, {aside} beside its middle");
                    Assert.AreEqual(0f, Wheel.Steer, "It steered");
                    Assert.LessOrEqual(pen.Indices / 3, 2200, "With the button");
                    Deed.Tell("pump", "Park in the bay beside a pump");
                    for (int i = 0; i < 20; i++) Frame();
                    Assert.LessOrEqual(pen.Indices / 3, 2200, "With a hint");
                    Deed.Nothing();
                }
            }
            Controls.Now.Reset();
        }

        [Test]
        public void SteeringOnTheRightLeavesTheLeftForLooking()
        {
            var frame = new Controls.Frame(2412f, 1080f, 0f, 0f);
            Assert.IsTrue(Controls.Now.Put(Controls.Part.Gas, 400f, 800f, frame));
            Assert.IsTrue(Controls.Now.Put(Controls.Part.Brake, 700f, 850f, frame));
            Assert.IsTrue(Controls.Now.Put(Controls.Part.Steer, 1900f, 850f, frame));
            Assert.IsTrue(Controls.Now.Put(Controls.Part.Gas, 400f, 800f, frame));
            Assert.IsTrue(Controls.Now.Put(Controls.Part.Brake, 700f, 850f, frame));
            Wheel.Driving = true;
            show.Jump(Show.Page.Play);
            for (int i = 0; i < 20; i++) Frame();
            Down(0, 1, 1900f, 850f);
            var gas = Controls.Now.At(Controls.Part.Gas, frame);
            Assert.Less(gas.X, 1000f);
            Down(1, 2, gas.X, gas.Y);
            Frame();
            Move(0, 2084f, 850f);
            Frame();
            Assert.AreEqual(1f, Wheel.Steer, 0.01f);
            Assert.AreEqual(1f, Wheel.Gas, 0.01f);
            hand.Count = 0;
            Frame();
            // Two fingers on the other half move the camera and don't turn it.
            Down(0, 3, 300f, 450f);
            Down(1, 4, 700f, 450f);
            Frame();
            Move(0, 200f, 450f);
            Move(1, 800f, 450f);
            Frame();
            Assert.AreEqual(1.5f, Wheel.Pinch, 0.01f);
            Assert.AreEqual(Vector2.zero, Wheel.Look);
            hand.Fingers[1].Ended = true;
            Frame();
            hand.Count = 1;
            Frame();
            Assert.AreEqual(1f, Wheel.Pinch);
            Assert.AreEqual(Vector2.zero, Wheel.Look, "lifting one finger must not turn the view");
            Move(0, 250f, 450f);
            Frame();
            Assert.Greater(Wheel.Look.x, 1f);
        }

        [Test]
        public void TheBigMapZoomsUnderTheFingers_AndNeverJumps()
        {
            show.Jump(Show.Page.Play);
            Frame();
            Tap(300f, 170f);
            Assert.AreEqual(Show.Page.Map, show.On);
            Down(0, 1, 1000f, 500f);
            Frame();
            Down(1, 2, 1400f, 600f);
            Frame();
            var before = show.MapView;
            Vector2 Under(float x, float y) { var v = show.MapView; return new Vector2(v.x + (x - 1206f) / v.z, v.y - (y - 540f) / v.z); }
            Vector2 a = Under(1000f, 500f), b = Under(1400f, 600f);
            for (int i = 1; i <= 10; i++) { Move(0, 1000f - 20f * i, 500f); Move(1, 1400f + 20f * i, 600f); Frame(); }
            Assert.Greater(show.MapView.z, before.z * 1.7f);
            Assert.Less((Under(800f, 500f) - a).magnitude, 25f, "the place under the first finger went along");
            Assert.Less((Under(1600f, 600f) - b).magnitude, 25f, "the place under the second finger went along");
            var still = show.MapView;
            // One lifts: nothing moves in that frame nor in the next.
            hand.Fingers[0].Ended = true;
            Frame();
            hand.Fingers[0] = hand.Fingers[1];
            hand.Count = 1;
            Frame();
            Assert.Less((show.MapView - still).magnitude, 0.01f, "lifting one finger");
            // One lifts and another lands in the same frame.
            hand.Fingers[0] = new Hand.Finger { Id = 9, At = new Vector2(500f, 900f), Began = true };
            Frame();
            Assert.Less((show.MapView - still).magnitude, 0.01f, "another finger");
            Move(0, 500f, 900f);
            Frame();
            Move(0, 500f, 800f);
            Frame();
            Assert.AreEqual(still.y - 100f / still.z, show.MapView.y, 0.5f, "one finger moves it");
            // Far too far both ways: it stops at the whole map and at the closest look.
            for (int i = 0; i < 40; i++) { hand.Count = 0; Down(0, 20 + i, 600f, 500f); Down(1, 80 + i, 1800f, 500f); Frame(); Move(0, 1150f, 500f); Move(1, 1250f, 500f); Frame(); }
            Assert.GreaterOrEqual(show.MapView.z * game.Map.mapSize, 2412f - 1f);
            hand.Count = 0;
            Frame();
            // The buttons on it still work.
            Tap(176f + 54f, 116f);
            Assert.AreEqual(Show.Page.Play, show.On);
        }

        void Down(int slot, int id, float x, float y)
        {
            hand.Fingers[slot] = new Hand.Finger { Id = id, At = new Vector2(x, y), From = new Vector2(x, y), Began = true };
            hand.Count = Mathf.Max(hand.Count, slot + 1);
        }

        void Move(int slot, float x, float y) { hand.Fingers[slot].At = new Vector2(x, y); hand.Fingers[slot].Began = false; }

        void Drag(Vector2 from, Vector2 to)
        {
            Down(0, 1, from.x, from.y);
            Frame();
            for (int i = 1; i <= 20; i++) { var p = Vector2.Lerp(from, to, i / 20f); Move(0, p.x, p.y); Frame(); }
            hand.Fingers[0].Ended = true;
            Frame();
            hand.Count = 0;
            Frame();
        }

        [Test]
        public void TheCameraChoiceStaysInItsReach()
        {
            float was = Choices.Camera;
            try
            {
                Choices.Camera = 0.5f;
                Assert.AreEqual(Choices.UsualCamera, Choices.CameraMetres, 0.001f);
                Choices.PinchCamera(1.3f);
                Assert.AreEqual(5f, Choices.CameraMetres, 0.01f);
                Choices.PinchCamera(1f / 1.3f);
                Assert.AreEqual(6.5f, Choices.CameraMetres, 0.01f);
                for (int i = 0; i < 30; i++) Choices.PinchCamera(0.8f);
                Assert.AreEqual(Choices.FarCamera, Choices.CameraMetres, 0.001f);
                for (int i = 0; i < 30; i++) Choices.PinchCamera(1.4f);
                Assert.AreEqual(Choices.NearCamera, Choices.CameraMetres, 0.001f);
                Choices.PinchCamera(0f);
                Choices.PinchCamera(float.NaN);
                Assert.AreEqual(Choices.NearCamera, Choices.CameraMetres, 0.001f);
            }
            finally { Choices.Camera = was; }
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
