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
        public enum Page { Start, Menu, Play, Map, Buttons, Garage }
        public enum Paper { None, Join, Friends, Clothes, Settings, Credits }

        readonly Pen pen;
        readonly Hand hand;
        readonly IGame game;

        public Page On { get; private set; } = Page.Start;
        public Paper Open { get; private set; } = Paper.None;

        float dt, since;            // since this page opened
        float paperShare;           // how far the sheet is in, 0 to 1
        bool paperGoing;

        // From one view to another the screen goes dark for a moment; the view changes while nothing can be seen.
        const float WipeIn = 0.26f, WipeOut = 0.55f;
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
            glide = page == Page.Start ? 0f : Settled;
            wipe = -1f;
            if (page == Page.Buttons) OpenButtons();
            Opened(paper);
        }

        public bool Busy => wipe >= 0f || paperGoing || On == Page.Menu && glide < 1.5f;

        /// <summary>The start picture still lies over the film, wholly or as it fades.</summary>
        public bool StartShown => On == Page.Start || glide < StillGone;

        /// <summary>The player can walk: nothing lies over the world but the buttons.</summary>
        public bool Free => On == Page.Play && Open == Paper.None && wipe < 0f;

        /// <summary>Whether a button of the playing screen is at this place, apart from jump and crouch, which the player's code reads itself.</summary>
        public bool Covers(float x, float y)
        {
            if (!Free) return true;
            if (y < 330f && x < Left + 2f * Little + 20f && x > Left - 20f) return true;
            if (y < 190f && x > Right - 270f) return true;
            if (OnDeed(x, y)) return true;
            var door = Controls.Now.At(Controls.Part.GetIn, Frame);
            return Wheel.CanGetIn && door.Has(x, y, 14f) || Wheel.CanRide && Beside(door).Has(x, y, 14f);
        }

        /// <summary>Where the main buttons of the open page are, in design units from the upper left, for tests.</summary>
        public (string name, float x, float y)[] Places
        {
            get
            {
                if (On != Page.Menu) return new[] { ("map", Left + Little, 52f + Little), ("menu", Right - 54f, 116f), ("friends", Right - 194f, 115f) };
                Measure();
                float y = pen.Tall - 122f;
                return new[] { ("play", rowAt[0] + rowWide[0] * 0.5f, y), ("join", rowAt[1] + rowWide[1] * 0.5f, y), ("clothes", rowAt[2] + rowWide[2] * 0.5f, y), ("settings", rowAt[3] + rowWide[3] * 0.5f, y) };
            }
        }

        public float TestLeft => Left + 2f * Little + 30f;
        public float TestRight => pen.Wide - Right + 280f;

        public void Draw(float seconds)
        {
            dt = Mathf.Min(seconds, 0.1f);
            Wheel.LetGo();      // the driving buttons say again what is held, if they are shown
            since += dt;
            if (On != Page.Start && glide < Settled) glide += dt;
            hand.Open = !Busy;
            if (written != Language.Now) MakeWords();
            game.MakeRoom(Style.Soft(paperShare));
            switch (On)
            {
                case Page.Start: DrawStart(); break;
                case Page.Menu: if (Open == Paper.None || paperShare < 1f) DrawMenu(); break;
                case Page.Play: DrawPlay(); break;
                case Page.Map: DrawMap(); break;
                case Page.Buttons: DrawButtons(); break;
                case Page.Garage: DrawGarage(); break;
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
            else if (On == Page.Garage) LeaveGarage();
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

        /// <summary>The car goes on the lift, or comes down again, while nothing can be seen.</summary>
        public void EnterGarage() => Wipe(() => { On = Page.Garage; Open = Paper.None; paperShare = 0f; since = 0f; trade = Broken(game.Workshop) > 0.02f ? 3 : 0; game.Go(View.Garage); }, () => game.ViewReady);
        void LeaveGarage() => Wipe(() => { On = Page.Play; since = 0f; game.Go(View.Play); }, () => game.ViewReady);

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
            var dark = Style.Ink;
            if (!covered)
            {
                wipe += dt;
                dark.a = Style.Dark(Style.Soft(wipe / WipeIn)).a;
                pen.Box(0f, 0f, pen.Wide, pen.Tall, dark);
                if (wipe < WipeIn) return;
                covered = true;
                atCover?.Invoke();
                wipe = 0f;
                waits = 0f;
                return;
            }
            if (wipe == 0f && !uncover())
            {
                pen.Box(0f, 0f, pen.Wide, pen.Tall, dark);
                // Only when it takes longer: a light runs along a thin line.
                waits += dt;
                pen.Fade = Style.Soft((waits - 0.5f) / 0.4f);
                if (pen.Fade > 0f)
                {
                    float x = (pen.Wide - LoadWide) * 0.5f, y = pen.Tall - 118f, at = Mathf.Repeat(waits * 0.8f, 1.4f) - 0.4f;
                    pen.Box(x, y, LoadWide, 5f, new Color32(255, 255, 255, 50));
                    float from = Mathf.Clamp01(at), to = Mathf.Clamp01(at + 0.4f);
                    if (to > from) pen.Box(x + LoadWide * from, y, LoadWide * (to - from), 5f, Style.Sun);
                }
                pen.Fade = 1f;
                return;
            }
            wipe += dt;
            dark.a = Style.Dark(1f - Style.Soft(wipe / WipeOut)).a;
            pen.Box(0f, 0f, pen.Wide, pen.Tall, dark);
            if (wipe >= WipeOut) { wipe = -1f; atCover = null; uncover = null; }
        }

        float waits;

        // ---------------------------------------------------------------- the first picture, and how it becomes the menu

        const float LoadWide = 300f, StillGone = 1.0f, Settled = 10f;
        float shownLoad, glide;     // glide: seconds since the start picture let go
        bool asked;

        /// <summary>How much of the way from the start picture's view to the menu's the camera has come after so many seconds.</summary>
        public static float Near(float seconds)
        {
            float t = Mathf.Clamp01((seconds - 0.2f) / 3.6f);
            return t * t * t * (t * (6f * t - 15f) + 10f);
        }

        void DrawStart()
        {
            Still(1f);
            Veil(startVeil, 1f);
            Logo((pen.Wide - 560f) * 0.5f, 150f, 560f, true);

            // The film behind it is made ready while this picture is still shown; then one becomes the other.
            if (!asked && game.Loaded >= 1f && since > 0.4f) { asked = true; game.Go(View.Menu); }
            float to = asked ? game.ViewReady ? 1f : 0.95f : game.Loaded * 0.88f;
            shownLoad = Mathf.MoveTowards(shownLoad, Mathf.Max(shownLoad, to), dt * 0.9f);
            Loading(1f);
            if (shownLoad < 1f || since < 1.2f) return;
            On = Page.Menu;
            Open = Paper.None;
            since = glide = 0f;
        }

        void Loading(float share)
        {
            pen.Fade = share;
            float x = (pen.Wide - LoadWide) * 0.5f, y = pen.Tall - 118f;
            pen.Box(x, y, LoadWide, 5f, new Color32(255, 255, 255, 90));
            if (shownLoad > 0f) pen.Box(x, y, LoadWide * shownLoad, 5f, Style.Sun);
            pen.Fade = 1f;
        }

        /// <summary>The film's first picture. It fills the screen whatever its shape.</summary>
        void Still(float share)
        {
            const float aspect = 2412f / 1080f;
            float mine = pen.Wide / pen.Tall, cutX = 0f, cutY = 0f;
            if (mine > aspect) cutY = 0.5f * (1f - aspect / mine); else cutX = 0.5f * (1f - mine / aspect);
            pen.Fade = share;
            pen.Picture(Ink.Start, 0f, 0f, pen.Wide, pen.Tall, 0f, cutX, cutY, 1f - cutX, 1f - cutY, Style.White);
            pen.Fade = 1f;
        }

        // Soft shade under the words, darkest where they are, nothing where the car is. Rows of how dark, 0 to 1.
        const int Across = 14, DownTo = 16;
        static readonly float[] startVeil = MakeVeil((x, y) => 0.30f * Style.Soft((y - 0.62f) / 0.38f) + 0.16f * Style.Soft((0.5f - y) / 0.5f));
        static readonly float[] menuVeil = MakeVeil((x, y) => 0.78f * Style.Soft((y - 0.55f) / 0.45f) * (1f - 0.55f * Style.Soft((x - 0.55f) / 0.3f))
            + 0.14f * Style.Soft((0.30f - y) / 0.30f) + 0.34f * Style.Soft((x - 0.70f) / 0.2f) * Style.Soft((0.26f - y) / 0.22f));

        static float[] MakeVeil(Func<float, float, float> dark)
        {
            var v = new float[(Across + 1) * (DownTo + 1)];
            for (int j = 0; j <= DownTo; j++) for (int i = 0; i <= Across; i++) v[j * (Across + 1) + i] = dark(i / (float)Across, j / (float)DownTo);
            return v;
        }

        void Veil(float[] a, float share, float[] b = null, float other = 0f)
        {
            float w = pen.Wide / Across, h = pen.Tall / DownTo;
            for (int j = 0; j < DownTo; j++)
                for (int i = 0; i < Across; i++)
                {
                    int k = j * (Across + 1) + i;
                    Color32 one = At(k), two = At(k + 1), three = At(k + Across + 2), four = At(k + Across + 1);
                    if (one.a + two.a + three.a + four.a > 0) pen.Shade(i * w, j * h, w, h, one, two, three, four);
                }

            Color32 At(int k) => Style.Dark(a[k] * share + (b != null ? b[k] * other : 0f));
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
        readonly float[] rowAt = new float[4], rowWide = new float[4];

        /// <summary>Where the four words of the menu's row stand and how wide they are.</summary>
        void Measure()
        {
            rowAt[0] = Left;
            rowWide[0] = 66f + pen.Width(words.Play, 104f, Weight.Heavy);
            float all = 0f;
            for (int i = 1; i < 4; i++) all += rowWide[i] = pen.Width(Word(i), 54f, Weight.Plain);
            // On screens that are nearly square the words stand a little closer.
            float gap = Mathf.Min(84f, (Right - Left - rowWide[0] - all - 110f) / 3f), x = Left + rowWide[0] + 26f + gap;
            for (int i = 1; i < 4; i++) { rowAt[i] = x; x += rowWide[i] + gap; }
        }

        string Word(int i) => i == 0 ? words.Play : i == 1 ? words.Join : i == 2 ? words.Clothes : words.Settings;

        void DrawMenu()
        {
            // The start picture lets go: it fades over the film's same first picture, and its logo goes to the corner.
            if (glide < StillGone) Still(1f - Style.Soft(glide / StillGone));
            float away = 1f - Style.Soft(paperShare), move = Style.Soft((glide - 0.15f) / 1.9f);
            Veil(menuVeil, move * away, startVeil, (1f - move) * away);
            if (glide < 0.4f) Loading(1f - glide / 0.4f);

            pen.Fade = away;
            Logo(Mathf.Lerp((pen.Wide - 560f) * 0.5f, Left, move), Mathf.Lerp(150f, 74f, move), Mathf.Lerp(560f, 300f, move), true);

            Measure();
            float y = pen.Tall - 104f, come = Come(0), down = hand.Down(KeyPlay);
            var warm = Style.Mix(Style.Sun, Style.White, down * 0.55f);
            pen.Fade = come * away;
            pen.Start(Left + 16f, y - 33f + Rise(come), 30f, warm);
            pen.Text(words.Play, Left + 66f, y + Rise(come), 104f, Weight.Heavy, Style.Mix(Style.White, Style.Sun, down));
            pen.Fade = Come(1) * away;
            pen.Box(rowAt[1] - 54f, y - 70f, 3f, 74f, new Color32(255, 255, 255, 70));
            bool open = Open == Paper.None;
            if (hand.Tap(KeyPlay, 0f, y - 140f, rowAt[1] - 54f, 260f) && open) ToPlay();
            for (int i = 1; i < 4; i++)
            {
                float d = hand.Down(KeyPlay + i), now = Come(i), half = (rowAt[2] - rowAt[1] - rowWide[1]) * 0.5f;
                pen.Fade = now * away;
                pen.Text(Word(i), rowAt[i], y + Rise(now), 54f, Weight.Plain, Style.Mix(new Color32(255, 255, 255, 240), Style.Sun, d));
                if (hand.Tap(KeyPlay + i, rowAt[i] - half, y - 120f, rowWide[i] + 2f * half, 240f) && open) OpenPaper(i == 1 ? Paper.Join : i == 2 ? Paper.Clothes : Paper.Settings);
            }

            string name = game.PlayerName.Length > 0 ? game.PlayerName : words.YourName;
            float w = pen.Width(name, 44f, Weight.Plain), press = hand.Down(KeyName);
            var white = Style.Mix(Style.White, Style.Sun, press);
            pen.Fade = Come(2) * away;
            pen.Text(name, Right - w, 132f, 44f, Weight.Plain, white);
            pen.Icon("person", Right - w - 44f, 117f, 50f, white);
            pen.Fade = 1f;
            if (hand.Tap(KeyName, Right - w - 100f, 40f, w + 130f, 150f) && open) game.AskName();
        }

        /// <summary>The words come one after the other while the camera is on its way.</summary>
        float Come(int place) => Style.Soft((glide - 1.0f - place * 0.10f) / 0.6f);
        static float Rise(float come) => (1f - come) * 18f;
    }
}
