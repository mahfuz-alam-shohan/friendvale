using System;
using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// All of Friendvale's screens and the way from one to the next. Draw is called once a frame with the thumbs of that frame:
    /// it draws the screen that is open and does what was pressed. Plain C# without Unity's objects.
    /// </summary>
    public sealed partial class Show
    {
        public enum Page { Start, Menu, Play, Map, Buttons }
        public enum Paper { None, Join, Friends, Clothes, Settings, Credits }

        readonly Pen pen;
        readonly Hand hand;
        readonly IGame game;

        public Page On { get; private set; } = Page.Start;
        public Paper Open { get; private set; } = Paper.None;

        float dt, since;            // since this page opened
        float paperShare;           // how far the sheet is in, 0 to 1
        bool paperGoing;

        // The wipe: a green band cut along the V runs over the screen; the view changes while it covers everything.
        const float WipeIn = 0.30f, WipeOut = 0.36f;
        float wipe = -1f;
        bool covered;
        Action atCover;
        Func<bool> uncover;

        public Show(Pen pen, Hand hand, IGame game)
        {
            this.pen = pen;
            this.hand = hand;
            this.game = game;
            MakeWords();
        }

        float Left => Mathf.Max(Style.Side, SafeLeft + 64f);
        float Right => pen.Wide - Mathf.Max(Style.Side, SafeRight + 64f);
        /// <summary>What the camera hole and round corners take away, in design units.</summary>
        public float SafeLeft, SafeRight;
        float Lower => (pen.Tall - 1080f) * 0.5f;
        Controls.Frame Frame => new Controls.Frame(pen.Wide, pen.Tall, SafeLeft, SafeRight);

        /// <summary>Straight to a page, for pictures and tests.</summary>
        public void Jump(Page page, Paper paper = Paper.None)
        {
            On = page;
            Open = paper;
            paperShare = paper == Paper.None ? 0f : 1f;
            paperGoing = false;
            since = 10f;
            wipe = -1f;
            if (page == Page.Buttons) OpenButtons();
            Opened(paper);
        }

        public bool Busy => wipe >= 0f || paperGoing;

        /// <summary>The player can walk: nothing lies over the world but the buttons.</summary>
        public bool Free => On == Page.Play && Open == Paper.None && wipe < 0f;

        /// <summary>Whether a button of the playing screen is at this place, apart from jump and crouch, which the player's code reads itself.</summary>
        public bool Covers(float x, float y)
        {
            if (!Free) return true;
            if (y < 330f && x < Left + 2f * Little + 20f && x > Left - 20f) return true;
            if (y < 190f && x > Right - 270f) return true;
            return Wheel.CanGetIn && Controls.Now.At(Controls.Part.GetIn, Frame).Has(x, y, 14f);
        }

        /// <summary>Where the main buttons of the open page are, in design units from the upper left, for tests.</summary>
        public (string name, float x, float y)[] Places => On == Page.Menu
            ? new[] { ("play", Left + 150f, Lower + 430f), ("join", Left + 150f, Lower + 608f), ("clothes", Left + 150f, Lower + 732f), ("settings", Left + 150f, Lower + 856f) }
            : new[] { ("map", Left + Little, 52f + Little), ("menu", Right - 54f, 116f), ("friends", Right - 194f, 115f) };

        public float TestLeft => Left + 2f * Little + 30f;
        public float TestRight => pen.Wide - Right + 280f;

        public void Draw(float seconds)
        {
            dt = Mathf.Min(seconds, 0.1f);
            Wheel.LetGo();      // the driving buttons say again what is held, if they are shown
            since += dt;
            hand.Open = !Busy;
            game.MakeRoom(Style.Soft(paperShare));
            switch (On)
            {
                case Page.Start: DrawStart(); break;
                case Page.Menu: if (Open == Paper.None || paperShare < 1f) DrawMenu(); break;
                case Page.Play: DrawPlay(); break;
                case Page.Map: DrawMap(); break;
                case Page.Buttons: DrawButtons(); break;
            }
            DrawPaper();
            DrawWipe();
        }

        /// <summary>The phone's back button.</summary>
        public void Back()
        {
            if (Busy || Wheel.Busy) return;
            if (Open == Paper.Credits) Turn(Paper.Settings);
            else if (Open != Paper.None) Close();
            else if (On == Page.Map) On = Page.Play;
            else if (On == Page.Buttons) ButtonsDone();
            else if (On == Page.Play) ToMenu();
        }

        // ---------------------------------------------------------------- from one to the next

        void Wipe(Action change, Func<bool> ready)
        {
            if (wipe >= 0f) return;
            wipe = 0f;
            covered = false;
            atCover = change;
            uncover = ready;
        }

        void ToMenu() => Wipe(() => { On = Page.Menu; Open = Paper.None; paperShare = 0f; since = 0f; game.Go(View.Menu); }, () => game.ViewReady);
        void ToPlay() => Wipe(() => { On = Page.Play; Open = Paper.None; paperShare = 0f; since = 0f; game.Go(View.Play); }, () => game.ViewReady);

        void OpenPaper(Paper paper)
        {
            if (paper == Paper.Clothes)
            {
                // The camera goes to where the player stands, so the wipe covers the change.
                Wipe(() => { Open = paper; paperShare = 1f; Opened(paper); game.Go(View.Clothes); }, () => game.ViewReady);
                return;
            }
            Open = paper;
            paperGoing = false;
            Opened(paper);
        }

        void Turn(Paper paper) { Open = paper; Opened(paper); }

        void Close()
        {
            if (Open == Paper.Clothes) ToMenu();
            else paperGoing = true;
        }

        void DrawWipe()
        {
            if (wipe < 0f) return;
            float lean = pen.Tall * Pen.Slope, way = pen.Wide + lean + 200f;
            if (!covered)
            {
                wipe += dt;
                float front = -lean - 100f + (way + 100f) * Style.Soft(wipe / WipeIn);
                pen.Band(-lean - 200f, front, Style.Green);
                pen.Band(front, front + 90f, Style.Sun);
                if (wipe < WipeIn) return;
                covered = true;
                atCover?.Invoke();
                wipe = 0f;
                return;
            }
            if (wipe == 0f && !uncover()) { pen.Box(0f, 0f, pen.Wide, pen.Tall, Style.Green); return; }
            wipe += dt;
            float back = -lean - 100f + (way + 100f) * Style.Soft(wipe / WipeOut);
            pen.Band(back, pen.Wide + 100f, Style.Green);
            pen.Band(back - 90f, back, Style.Sun);
            if (wipe >= WipeOut) { wipe = -1f; atCover = null; uncover = null; }
        }

        // ---------------------------------------------------------------- the first picture

        float shownLoad;

        void DrawStart()
        {
            // The picture fills the screen whatever its shape.
            const float aspect = 2412f / 1080f;
            float mine = pen.Wide / pen.Tall, cutX = 0f, cutY = 0f;
            if (mine > aspect) cutY = 0.5f * (1f - aspect / mine); else cutX = 0.5f * (1f - mine / aspect);
            pen.Picture(Ink.Start, 0f, 0f, pen.Wide, pen.Tall, 0f, cutX, cutY, 1f - cutX, 1f - cutY, Style.White);
            Logo(pen.Wide * 0.5f - 430f, 80f, 860f, true);

            // The middle line of a road fills up.
            const int dashes = 14;
            const float dash = 46f, gap = 20f, all = dashes * dash + (dashes - 1) * gap;
            float x = (pen.Wide - all) * 0.5f, y = pen.Tall - 96f;
            shownLoad = Mathf.MoveTowards(shownLoad, Mathf.Max(shownLoad, game.Loaded), dt * 0.9f);
            pen.Round(x - 24f, y - 24f, all + 48f, 58f, 8f, Style.Dark(0.62f));
            for (int i = 0; i < dashes; i++)
            {
                float done = Mathf.Clamp01(shownLoad * dashes - i);
                pen.Box(x + i * (dash + gap), y, dash, 10f, new Color32(255, 255, 255, 60));
                if (done > 0f) pen.Box(x + i * (dash + gap), y, dash * done, 10f, Style.Sun);
            }
            if (shownLoad >= 1f && since > 1.2f) ToMenu();
        }

        void Logo(float x, float y, float w, bool shade = false)
        {
            float k = w / 1000f, h = w * 0.452f;
            if (shade) pen.Icon(Sheet.Logo, x + w * 0.5f, y + h * 0.5f + 3f, w, Style.Dark(0.16f));
            pen.Icon(Sheet.Logo, x + w * 0.5f, y + h * 0.5f, w, Style.White);
            pen.Disc(x + 159f * k, y + 250f * k, 34f * k, Style.Sun);
        }

        // ---------------------------------------------------------------- the menu

        const int KeyPlay = 1, KeyJoin = 2, KeyClothes = 3, KeySettings = 4, KeyName = 5, KeyBack = 6;

        void DrawMenu()
        {
            float x = Left, y = Lower;
            // One soft shade under the words, darker where they are; bright grass or a white sky behind them stays readable.
            const int strips = 14;
            const float shade = 1250f;
            var before = Style.Dark(0.80f);
            for (int i = 0; i < strips; i++)
            {
                var next = Style.Dark(0.80f * (1f - Style.Soft((i + 1f) / strips)));
                pen.Run(shade * i / strips, 0f, shade / strips, pen.Tall, before, next);
                before = next;
            }

            float come = Style.Settle((since - 0.10f) / 0.45f);
            Logo(x, y + 84f, 430f);
            float out1 = (1f - come) * -760f, down = hand.Down(KeyPlay);
            pen.ShiftX = out1;
            pen.Slab(-20f, y + 352f, 484f + x, 150f, Style.Mix(Style.Sun, Style.White, down * 0.45f));
            pen.Text(words.Play, x - 4f + down * 10f, y + 464f, 124f, Weight.Heavy, Style.Ink);
            pen.ShiftX = 0f;
            if (hand.Tap(KeyPlay, 0f, y + 340f, x + 540f, 174f)) ToPlay();

            Line(KeyJoin, words.Join, y + 632f, 1, () => OpenPaper(Paper.Join));
            Line(KeyClothes, words.Clothes, y + 756f, 2, () => OpenPaper(Paper.Clothes));
            Line(KeySettings, words.Settings, y + 880f, 3, () => OpenPaper(Paper.Settings));

            string name = game.PlayerName.Length > 0 ? game.PlayerName : words.YourName;
            float w = pen.Width(name, 46f, Weight.Strong) + 150f, left = Right - w;
            pen.Round(left, 62f, w, 108f, 54f, Style.Dark(0.56f + 0.2f * hand.Down(KeyName)));
            pen.Icon("person", left + 62f, 115f, 58f, Style.White);
            pen.Text(name, left + 104f, 131f, 46f, Weight.Strong, Style.White);
            if (hand.Tap(KeyName, left, 50f, w, 132f)) game.AskName();
        }

        void Line(int key, string text, float y, int place, Action open)
        {
            float d = hand.Down(key);
            pen.Fade = Style.Soft((since - 0.18f - place * 0.05f) / 0.25f);
            pen.Text(text, Left + d * 12f, y, 70f, Weight.Strong, Style.Mix(Style.White, Style.Sun, d));
            pen.Fade = 1f;
            if (hand.Tap(key, Left - 40f, y - 86f, 620f, 124f)) open();
        }
    }
}
