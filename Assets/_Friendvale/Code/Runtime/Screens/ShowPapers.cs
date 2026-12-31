using System;
using UnityEngine;

namespace Friendvale
{
    /// <summary>The white sheets: joining, friends, clothes, settings, credits.</summary>
    public sealed partial class Show
    {
        /// <summary>Where the white sheet's cut edge meets the top of the screen.</summary>
        public const float SheetTop = 1740f;
        const int KeyErase = 10, KeyLetters = 20, KeyTabs = 60, KeyTiles = 70, KeyQuality = 100, KeyFrames = 110, KeyLook = 120, KeyRename = 121, KeyCredits = 122, KeySound = 123, KeyCamera = 124, KeyButtons = 125, KeyMusic = 126, KeyTongue = 130,
            KeySend = 130, KeyLock = 131, KeyLeave = 132, KeyDelete = 133, KeyReport = 134, KeyBlock = 135, KeyRemove = 136, KeyMore = 137, KeyUnblock = 138, KeyFriend = 140, KeyPrivacy = 150, KeyTerms = 151, KeyScroll = 190;

        void Opened(Paper paper)
        {
            if (paper == Paper.Join) { typed = 0; tried = false; }
            if (paper == Paper.Credits) scroll = 0f;
            if (paper != Paper.Friends) return;
            locking = game.Together.Locked ? 0f : 1f;
            chosen = -1;
            first = 0;
            sure = 0f;
        }

        void DrawPaper()
        {
            if (Open == Paper.None) return;
            paperShare = Mathf.MoveTowards(paperShare, paperGoing ? 0f : 1f, dt / 0.30f);
            if (paperGoing && paperShare <= 0f) { Open = Paper.None; paperGoing = false; return; }
            pen.ShiftX = (paperGoing ? Style.Soft(paperShare) - 1f : Style.Settle(paperShare) - 1f) * (SheetTop + 40f);
            float low = SheetTop - pen.Tall * Pen.Slope;
            pen.Slab(-40f, 0f, low + 40f, pen.Tall, Style.Paper);

            string title = Open == Paper.Join ? words.Join : Open == Paper.Friends ? words.Friends : Open == Paper.Clothes ? words.Clothes : Open == Paper.Credits ? words.Credits : words.Settings;
            float x = Left;
            pen.Disc(x + 50f, 112f, 50f, Style.Mix(Style.Mist, Style.Line, hand.Down(KeyBack)));
            pen.Icon("back", x + 48f, 112f, 60f, Style.Ink);
            pen.Text(title, x + 132f, 142f, 88f, Weight.Heavy, Style.Ink);
            bool back = hand.Tap(KeyBack, x - 40f, 30f, 200f, 164f);
            switch (Open)
            {
                case Paper.Join: DrawJoin(x); break;
                case Paper.Friends: DrawFriends(x); break;
                case Paper.Clothes: DrawClothes(x); break;
                case Paper.Settings: DrawSettings(x); break;
                case Paper.Credits: DrawCredits(x); break;
            }
            pen.ShiftX = 0f;
            if (back) Back();
        }

        // ---------------------------------------------------------------- joining

        const string Letters = "BCDFGHJKLMNPQRSTVWXZ23456789";
        static readonly string[] letterTexts = Array.ConvertAll(Letters.ToCharArray(), c => c.ToString());
        readonly int[] code = new int[6];
        int typed;
        bool tried;

        void DrawJoin(float x)
        {
            var together = game.Together;
            string say = !together.Open ? words.NotOpen
                : tried && together.State == Company.Joining ? Or(together.Why, words.Joining)
                : tried && together.State == Company.CantReach ? (together.Why.Length > 0 ? together.Why + words.TapAfter : words.TapAgain)
                : tried && together.State == Company.Refused ? together.Why : words.TypeCode;
            bool news = say != words.TypeCode;
            if (news) pen.Slab(x, 192f, pen.Width(say, 42f, Weight.Strong) + 44f, 72f, Style.Sun);
            pen.Text(say, news ? x + 24f : x, 243f, 42f, news ? Weight.Strong : Weight.Plain, news ? Style.Ink : Style.Grey);

            if (tried && together.Open && together.State == Company.CantReach && hand.Tap(KeySend, x, 170f, 1080f, 116f)) together.Again();

            for (int i = 0; i < 6; i++)
            {
                float at = x + i * 158f;
                pen.Round(at, 292f, 138f, 158f, 14f, Style.Mist);
                if (i < typed) pen.Text(letterTexts[code[i]], at + 69f, 408f, 116f, Weight.Heavy, Style.Ink, 0.5f);
                else if (i == typed) pen.Box(at + 28f, 414f, 82f, 12f, Style.Sun);
            }
            pen.Icon("erase", x + 6 * 158f + 62f, 370f, 92f, Style.Mix(Style.Ink, Style.Grey, hand.Down(KeyErase)));
            if (hand.Tap(KeyErase, x + 6 * 158f - 10f, 290f, 150f, 162f) && typed > 0) { typed--; Forget(); }

            for (int i = 0; i < Letters.Length; i++)
            {
                float at = x + i % 7 * 150f + 68f, y = 560f + i / 7 * 128f, d = hand.Down(KeyLetters + i);
                if (d > 0f) pen.Disc(at, y, 58f, Style.Mix(new Color32(255, 208, 58, 0), Style.Sun, d));
                pen.Text(letterTexts[i], at, y + 26f, 74f, Weight.Strong, Style.Ink, 0.5f);
                if (!hand.Tap(KeyLetters + i, at - 75f, y - 64f, 150f, 128f) || typed >= 6) continue;
                code[typed++] = i;
                if (typed < 6) continue;
                tried = true;
                if (together.Open)
                {
                    var letters = new char[6];
                    for (int k = 0; k < 6; k++) letters[k] = Letters[code[k]];
                    together.Join(new string(letters));
                }
            }
            if (together.Open) Accept(x, 1054f, 32f);
            if (tried && together.Open && together.State == Company.Here && !Busy) { tried = false; ToPlay(); }
        }

        static string Or(string say, string otherwise) => say.Length > 0 ? say : otherwise;

        /// <summary>Said wherever playing with friends begins; a tap opens the terms.</summary>
        void Accept(float x, float y, float size)
        {
            float wide = pen.Text(words.Accept, x, y, size, Weight.Plain, Style.Mix(Style.Grey, Style.Ink, hand.Down(KeyTerms)));
            pen.Box(x, y + size * 0.22f, wide, 2f, Style.Line);
            if (hand.Tap(KeyTerms, x - 20f, y - size * 1.25f, wide + 40f, size * 2.2f)) game.OpenPage("terms");
        }

        void Forget()
        {
            if (!tried) return;
            tried = false;
            if (game.Together.Open) game.Together.Leave();
        }

        // ---------------------------------------------------------------- friends

        string codeSeen = "", codeText = "";
        float locking, sure;
        int first, chosen = -1;         // the first friend on this page, and the one whose choices are open
        string chosenName = "";

        void DrawFriends(float x)
        {
            var t = game.Together;
            if (!t.Open)
            {
                pen.Slab(x, 250f, pen.Width(words.NotOpen, 56f, Weight.Strong) + 48f, 96f, Style.Sun);
                pen.Text(words.NotOpen, x + 26f, 318f, 56f, Weight.Strong, Style.Ink);
                pen.Text(words.NotOpenMore, x, 430f, 44f, Weight.Plain, Style.Grey);
                return;
            }
            if (t.State == Company.Alone || t.State == Company.Refused)
            {
                pen.Text(t.State == Company.Refused ? t.Why : words.NobodyYet, x, 256f, 42f, Weight.Plain, Style.Grey);
                if (Button(KeySend, x, 310f, words.MakeCode, null)) t.Make();
                Accept(x, 500f, 38f);
                return;
            }
            if (t.State == Company.CantReach)
            {
                pen.Text(Or(t.Why, words.CantReach), x, 256f, 42f, Weight.Plain, Style.Grey);
                if (Button(KeySend, x, 310f, words.TryAgain, null)) t.Again();
                return;
            }
            pen.Text(t.State == Company.Joining ? Or(t.Why, words.Joining) : t.State == Company.ComingBack ? words.ComingBack : words.YourCode, x, 246f, 42f, Weight.Plain, Style.Grey);
            if (t.Code.Length == 0) return;
            if (codeSeen != t.Code) { codeSeen = t.Code; codeText = t.Code.Length == 6 ? t.Code.Substring(0, 3) + " " + t.Code.Substring(3) : t.Code; }
            float wide = pen.Text(codeText, x - 4f, 378f, 150f, Weight.Heavy, Style.Ink);
            if (Button(KeySend, x + wide + 40f, 268f, words.Send, "share")) game.Send(words.Invite + t.Code);

            float y = 478f;
            int page = t.Owner ? 3 : 4;
            if (first >= t.Count) first = 0;
            if (t.State == Company.Here)
            {
                if (t.Blocked > 0)
                {
                    float says = pen.Text(words.Unblock, x + 400f, 246f, 42f, Weight.Strong, Style.Mix(Style.Green, Style.Ink, hand.Down(KeyUnblock)));
                    pen.Text(Number(t.Blocked), x + 412f + says, 246f, 42f, Weight.Strong, Style.Grey);
                    if (hand.Tap(KeyUnblock, x + 370f, 186f, says + 90f, 80f)) t.Unblock();
                }
                if (t.Count > page)
                {
                    pen.Text(words.More, x + 800f, 246f, 42f, Weight.Strong, Style.Mix(Style.Green, Style.Ink, hand.Down(KeyMore)));
                    if (hand.Tap(KeyMore, x + 750f, 186f, 230f, 80f)) { first = first + page < t.Count ? first + page : 0; chosen = -1; }
                }
            }
            // Somebody came or went: the choices must not end up at another friend.
            if (chosen >= 0 && (chosen >= t.Count || t.NameOf(chosen) != chosenName)) chosen = -1;
            int show = Mathf.Min(t.Count - first, page), count = t.Count;
            for (int row = 0; row < show && t.Count == count; row++, y += 112f)
            {
                int i = first + row;
                pen.Box(x, y - 24f, 960f, 3f, Style.Mist);
                pen.Disc(x + 16f, y + 38f, 14f, t.Away(i) ? Style.Grey : Style.Friend);
                pen.Text(t.NameOf(i), x + 56f, y + 56f, 58f, Weight.Strong, Style.Ink);
                bool open = i == chosen;
                if (hand.Tap(KeyFriend + row, x - 20f, y - 20f, open ? 420f : 1000f, 110f)) { chosen = open ? -1 : i; chosenName = t.NameOf(i); }
                if (!open)
                {
                    var at = t.HeadOf(i);
                    pen.Text(t.Away(i) ? words.FriendAway : PlaceAt(at.x, at.z), x + 420f, y + 54f, 44f, Weight.Plain, Style.Grey);
                    for (int dot = 0; dot < 3; dot++) pen.Disc(x + 902f + dot * 22f, y + 38f, 6f, Style.Grey);
                    continue;
                }
                float next = x + 420f;
                if (Choice(KeyReport, ref next, y, words.Report)) game.OpenPage("support#town=" + t.Code + "&player=" + Uri.EscapeDataString(t.NameOf(i)));
                if (Choice(KeyBlock, ref next, y, words.Block)) { chosen = -1; t.Block(i); }
                else if (t.Owner && Choice(KeyRemove, ref next, y, words.Remove)) { chosen = -1; t.Remove(i); }
            }
            if (show == 0) { pen.Text(words.NobodyYet, x, y + 40f, 40f, Weight.Plain, Style.Grey); y += 112f; }
            pen.Box(x, y - 24f, 960f, 3f, Style.Mist);
            if (t.Owner)
            {
                locking = Mathf.MoveTowards(locking, t.Locked ? 0f : 1f, dt * 7f);
                pen.Text(words.NewFriends, x, y + 58f, 50f, Weight.Strong, Style.Ink);
                pen.Round(x + 830f, y + 6f, 130f, 70f, 35f, Style.Mix(Style.Line, Style.Green, locking));
                pen.Disc(x + 865f + 60f * Style.Soft(locking), y + 41f, 27f, Style.White);
                if (hand.Tap(KeyLock, x, y - 16f, 980f, 116f)) t.Lock(!t.Locked);
                y += 112f;
                pen.Box(x, y - 24f, 960f, 3f, Style.Mist);
                // It can't be undone, so it is asked twice.
                sure = Mathf.Max(0f, sure - dt);
                if (sure > 0f) pen.Slab(x - 24f, y - 2f, pen.Width(words.DeleteSure, 46f, Weight.Strong) + 72f, 84f, Style.Sun);
                pen.Text(sure > 0f ? words.DeleteSure : words.Delete, x, y + 56f, 46f, sure > 0f ? Weight.Strong : Weight.Plain, sure > 0f ? Style.Ink : Style.Mix(Style.Grey, Style.Ink, hand.Down(KeyDelete)));
                if (hand.Tap(KeyDelete, x, y - 10f, 760f, 110f) && t.State == Company.Here)
                {
                    if (sure > 0f) { sure = 0f; t.Delete(); }
                    else sure = 5f;
                }
            }
            else
            {
                pen.Text(words.Leave, x, y + 58f, 50f, Weight.Strong, Style.Mix(Style.Ink, Style.Grey, hand.Down(KeyLeave)));
                if (hand.Tap(KeyLeave, x, y - 16f, 600f, 116f)) t.Leave();
            }
        }

        /// <summary>One of the words behind a friend's name.</summary>
        bool Choice(int key, ref float x, float y, string text)
        {
            float w = pen.Text(text, x, y + 54f, 46f, Weight.Strong, Style.Mix(Style.Green, Style.Ink, hand.Down(key)));
            bool tapped = hand.Tap(key, x - 22f, y - 20f, w + 44f, 110f);
            x += w + 44f;
            return tapped;
        }

        /// <summary>A yellow button cut along the V.</summary>
        bool Button(int key, float x, float y, string text, string icon)
        {
            float w = pen.Width(text, 58f, Weight.Heavy) + (icon != null ? 170f : 96f), d = hand.Down(key);
            pen.Slab(x, y, w, 116f, Style.Mix(Style.Sun, Style.White, d * 0.4f));
            if (icon != null) pen.Icon(icon, x + 72f, y + 56f, 62f, Style.Ink);
            pen.Text(text, x + (icon != null ? 122f : 48f), y + 77f, 58f, Weight.Heavy, Style.Ink);
            return hand.Tap(key, x, y - 10f, w + 58f, 136f);
        }

        // ---------------------------------------------------------------- clothes

        int kind = 1;

        void DrawClothes(float x)
        {
            float at = x;
            for (int i = 0; i < kinds.Length; i++)
            {
                float w = pen.Width(kinds[i], 58f, Weight.Strong);
                pen.Text(kinds[i], at, 264f, 58f, Weight.Strong, i == kind ? Style.Ink : Style.Grey);
                if (i == kind) pen.Box(at, 284f, w, 12f, Style.Sun);
                if (hand.Tap(KeyTabs + i, at - 38f, 194f, w + 76f, 124f)) kind = i;
                at += w + 76f;
            }
            const float wide = 242f, tall = 306f, gap = 16f;
            int count = Mathf.Min(game.Choices(kind), 8), chosen = game.Chosen(kind);
            for (int i = 0; i < count; i++)
            {
                float tx = x + i % 4 * (wide + gap), ty = 342f + i / 4 * (tall + gap), d = hand.Down(KeyTiles + i) * 5f;
                pen.Round(tx + d, ty + d, wide - 2f * d, tall - 2f * d, 16f, i == chosen ? Style.Sun : Style.Mist);
                if (hand.Tap(KeyTiles + i, tx, ty, wide, tall) && i != chosen) game.Choose(kind, i);
            }
            for (int i = 0; i < count; i++)
            {
                float tx = x + i % 4 * (wide + gap), ty = 342f + i / 4 * (tall + gap), d = hand.Down(KeyTiles + i) * 5f;
                if (game.ClothesPicture(kind, i, out float u0, out float v0, out float u1, out float v1))
                    pen.Picture(Ink.Clothes, tx + d, ty + d, wide - 2f * d, tall - 2f * d, 16f, u0, v0, u1, v1, Style.White);
            }
        }

        // ---------------------------------------------------------------- settings

        void DrawSettings(float x)
        {
            const float second = 470f;
            // Beside the heading, each in its own letters, so that whoever can't read the one finds the other.
            int t = Pick(KeyTongue, x + 130f, 122f, "", tongues, Language.Now, second);
            if (t >= 0) game.Tongue = t;
            pen.Text(words.YourName, x, 262f, 54f, Weight.Strong, Style.Ink);
            string name = game.PlayerName;
            float w = pen.Text(name, x + second, 262f, 54f, Weight.Strong, Style.Ink);
            pen.Icon("pen", x + second + (name.Length > 0 ? w + 52f : 20f), 242f, 56f, Style.Grey);
            if (hand.Tap(KeyRename, x, 184f, 1000f, 110f)) game.AskName();

            int q = Pick(KeyQuality, x, 352f, words.Picture, qualities, game.Quality, second);
            if (q >= 0) game.Quality = q;
            int f = Pick(KeyFrames, x, 464f, words.Smoothness, frames, game.Frames >= 60 ? 1 : 0, second);
            if (f >= 0) game.Frames = f == 1 ? 60 : 30;

            float look = Slide(KeyLook, x, 570f, words.LookSpeed, game.LookSpeed, second), far = Slide(KeyCamera, x, 676f, words.Camera, game.CameraFar, second),
                loud = Slide(KeySound, x, 782f, words.Sound, game.Loudness, second), song = Slide(KeyMusic, x, 888f, words.Music, game.MusicLoudness, second);
            if (look != game.LookSpeed) game.LookSpeed = look;
            if (far != game.CameraFar) game.CameraFar = far;
            if (loud != game.Loudness) game.Loudness = loud;
            if (song != game.MusicLoudness) game.MusicLoudness = song;

            float d = hand.Down(KeyButtons), wide = pen.Width(words.MoveButtons, 54f, Weight.Strong);
            pen.Text(words.MoveButtons, x + d * 8f, 1006f, 54f, Weight.Strong, Style.Mix(Style.Green, Style.Ink, d));
            pen.Icon("back", x + wide + 42f + d * 8f, 988f, 46f, Style.Mix(Style.Green, Style.Ink, d), Mathf.PI);
            if (hand.Tap(KeyButtons, x - 40f, 942f, wide + 130f, 124f)) { On = Page.Buttons; Open = Paper.None; paperShare = 0f; since = 0f; OpenButtons(); return; }
            // From the right, so that they end where the sheet does.
            float at = x + 990f;
            bool credit = Quiet(KeyCredits, ref at, words.Credits), terms = Quiet(KeyTerms, ref at, words.Terms), privacy = Quiet(KeyPrivacy, ref at, words.Privacy);
            if (credit) Turn(Paper.Credits);
            if (terms) game.OpenPage("terms");
            if (privacy) game.OpenPage("privacy");
        }

        bool Quiet(int key, ref float right, string text)
        {
            float w = pen.Width(text, 40f, Weight.Plain);
            right -= w;
            pen.Text(text, right, 1006f, 40f, Weight.Plain, Style.Mix(Style.Grey, Style.Ink, hand.Down(key)));
            bool tapped = hand.Tap(key, right - 20f, 942f, w + 40f, 124f);
            right -= 40f;
            return tapped;
        }

        /// <summary>A line with a knob to slide; gives back where the knob is, 0 to 1. A value nobody touches is given back as it was.</summary>
        float Slide(int key, float x, float y, string text, float value, float second)
        {
            pen.Text(text, x, y + 20f, 54f, Weight.Strong, Style.Ink);
            return Slider(key, x + second, y, 470f, value);
        }

        float Slider(int key, float from, float y, float wide, float value)
        {
            float at = Mathf.Clamp01(value);
            int held = hand.Hold(key, from - 60f, y - 53f, wide + 120f, 106f);
            if (held >= 0) value = at = Mathf.Clamp01((hand.Fingers[held].At.x - pen.ShiftX - from) / wide);
            pen.Round(from, y - 6f, wide, 12f, 6f, Style.Line);
            pen.Round(from, y - 6f, Mathf.Max(12f, wide * at), 12f, 6f, Style.Green);
            pen.Disc(from + wide * at, y, 40f + 5f * hand.Down(key), Style.Line);
            pen.Disc(from + wide * at, y, 36f + 5f * hand.Down(key), Style.White);
            return value;
        }

        int Pick(int key, float x, float y, string name, string[] choices, int chosen, float second)
        {
            pen.Text(name, x, y + 20f, 54f, Weight.Strong, Style.Ink);
            float at = x + second;
            int picked = -1;
            for (int i = 0; i < choices.Length; i++)
            {
                float w = pen.Width(choices[i], 50f, Weight.Strong);
                if (i == chosen) pen.Slab(at - 34f, y - 50f, w + 44f, 100f, Style.Sun);
                pen.Text(choices[i], at, y + 18f, 50f, Weight.Strong, i == chosen ? Style.Ink : Style.Grey);
                if (hand.Tap(key + i, at - 50f, y - 56f, w + 100f, 112f) && i != chosen) picked = i;
                at += w + 112f;
            }
            return picked;
        }

        // ---------------------------------------------------------------- credits

        float scroll, scrollFrom, scrollAt;
        string[] credits = Array.Empty<string>();
        bool[] creditHeads = Array.Empty<bool>();

        /// <summary>Set by the game: one line each, a line starting with "# " is a heading.</summary>
        public string[] CreditLines
        {
            set
            {
                creditHeads = Array.ConvertAll(value, l => l.StartsWith("# "));
                credits = Array.ConvertAll(value, l => l.StartsWith("# ") ? l.Substring(2) : l);
            }
        }

        void DrawCredits(float x)
        {
            float all = credits.Length * 52f + 120f, seen = pen.Tall - 220f, most = Mathf.Max(0f, all - seen);
            int held = hand.Hold(KeyScroll, x, 200f, 1100f, seen);
            if (held >= 0)
            {
                if (hand.Fingers[held].Began) { scrollFrom = hand.Fingers[held].At.y; scrollAt = scroll; }
                scroll = Mathf.Clamp(scrollAt + scrollFrom - hand.Fingers[held].At.y, 0f, most);
            }
            float y = 270f - scroll;
            for (int i = 0; i < credits.Length; i++)
            {
                bool head = creditHeads[i];
                // Lines fade before they would touch the heading.
                pen.Fade = Mathf.Clamp01((y - 200f) / 40f);
                if (pen.Fade > 0f && y < pen.Tall + 40f)
                {
                    if (head) pen.Text(credits[i], x, y, 44f, Weight.Strong, Style.Ink);
                    else pen.Text(credits[i], x, y, 36f, Weight.Plain, Style.Grey);
                }
                y += 52f;
            }
            pen.Fade = 1f;
        }
    }
}
