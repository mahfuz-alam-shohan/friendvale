using UnityEngine;

namespace Friendvale
{
    /// <summary>The player's own place for every button: drag it, make it bigger or smaller, choose how see-through they all are.</summary>
    public sealed partial class Show
    {
        const int KeyWays = 230, KeySize = 232, KeySee = 233, KeyReset = 234, KeyDone = 235, KeyPart = 240;

        bool drivingWay;
        Controls.Part picked;
        int held = -1;
        Vector2 grabbed;

        void OpenButtons()
        {
            drivingWay = false;
            picked = Controls.Part.Jump;
            held = -1;
        }

        void ButtonsDone()
        {
            Controls.Now.Save();
            On = Page.Menu;
            since = 10f;
            Open = Paper.Settings;
            paperGoing = false;
            Opened(Paper.Settings);
        }

        void DrawButtons()
        {
            float come = Style.Soft(since / 0.25f), half = pen.Wide * 0.5f;
            var mine = Controls.Now;
            var frame = Frame;
            pen.Fade = come;
            pen.Box(0f, 0f, pen.Wide, pen.Tall, Style.Dark(0.34f));

            // The one in hand has a yellow edge.
            var ring = mine.At(picked, frame);
            const float edge = 12f;
            pen.Round(ring.X - ring.HalfWide - edge, ring.Y - ring.HalfTall - edge, 2f * (ring.HalfWide + edge), 2f * (ring.HalfTall + edge), ring.Corner + edge, Style.Sun);
            pen.Round(ring.X - ring.HalfWide - 3f, ring.Y - ring.HalfTall - 3f, 2f * (ring.HalfWide + 3f), 2f * (ring.HalfTall + 3f), ring.Corner + 3f, Style.Mix(Style.Green, Style.Grey, 0.5f));
            if (drivingWay) DrawDriving(true); else DrawWalking(true);
            pen.Fade = come;

            // The white strip on top.
            const float tall = 292f;
            float wide = Mathf.Min(1660f, pen.Wide - 2f * frame.Clear), x = half - wide * 0.5f, inner = x + 56f, end = x + wide - 56f;
            pen.Round(x, -40f, wide, tall + 40f, 34f, Style.Paper);
            float at = inner;
            for (int i = 0; i < ways.Length; i++)
            {
                float w = pen.Width(ways[i], 58f, Weight.Strong);
                bool chosen = i == 1 == drivingWay;
                pen.Text(ways[i], at, 96f, 58f, Weight.Strong, chosen ? Style.Ink : Style.Grey);
                if (chosen) pen.Box(at, 114f, w, 12f, Style.Sun);
                if (hand.Tap(KeyWays + i, at - 36f, 10f, w + 72f, 130f) && !chosen) { drivingWay = i == 1; picked = drivingWay ? Controls.Part.Gas : Controls.Part.Jump; held = -1; }
                at += w + 72f;
            }
            float done = pen.Width(words.Done, 58f, Weight.Heavy) + 96f, d = hand.Down(KeyDone);
            pen.Slab(end - done - 40f, 24f, done, 104f, Style.Mix(Style.Sun, Style.White, d * 0.4f));
            pen.Text(words.Done, end - done + 10f, 96f, 58f, Weight.Heavy, Style.Ink);
            bool leave = hand.Tap(KeyDone, end - done - 60f, 10f, done + 120f, 130f);
            float reset = pen.Width(words.Reset, 54f, Weight.Strong), rx = end - done - 110f - reset;
            pen.Text(words.Reset, rx, 95f, 54f, Weight.Strong, mine.Moved ? Style.Mix(Style.Green, Style.Ink, hand.Down(KeyReset)) : Style.Line);
            if (hand.Tap(KeyReset, rx - 36f, 10f, reset + 72f, 130f)) mine.Reset();

            float middle = inner + (end - inner) * 0.47f, room = (end - inner) * 0.47f;
            float size = mine.SizeOf(picked), share = (size - Controls.Smallest) / (Controls.Biggest - Controls.Smallest);
            float now = Knob(KeySize, inner, 214f, words.Size, share, 150f, room - 210f);
            if (now != share) mine.Resize(picked, Mathf.Lerp(Controls.Smallest, Controls.Biggest, now), frame);
            float label = pen.Width(words.SeeThrough, 50f, Weight.Strong) + 60f;
            mine.SeeThrough = Knob(KeySee, middle, 214f, words.SeeThrough, mine.SeeThrough, label, end - middle - label - 40f);

            // Any button can be taken anywhere on it; it goes along with the finger as far as there is room.
            int from = drivingWay ? Controls.Driving : 0, to = drivingWay ? Controls.Count : Controls.Driving;
            for (int i = from; i < to; i++)
            {
                var s = mine.At((Controls.Part)i, frame);
                int finger = hand.Hold(KeyPart + i, s.X - s.HalfWide - 10f, s.Y - s.HalfTall - 10f, 2f * s.HalfWide + 20f, 2f * s.HalfTall + 20f);
                if (finger < 0) { if (held == i) held = -1; continue; }
                if (held >= 0 && held != i) continue;       // one at a time
                var f = hand.Fingers[finger];
                if (held != i) { held = i; picked = (Controls.Part)i; grabbed = new Vector2(s.X - f.At.x, s.Y - f.At.y); }
                mine.Put((Controls.Part)i, f.At.x + grabbed.x, f.At.y + grabbed.y, frame);
            }
            pen.Fade = 1f;
            if (leave) ButtonsDone();
        }

        float Knob(int key, float x, float y, string text, float value, float second, float wide)
        {
            pen.Text(text, x, y + 18f, 50f, Weight.Strong, Style.Ink);
            return Slider(key, x + second, y, wide, value);
        }
    }
}
