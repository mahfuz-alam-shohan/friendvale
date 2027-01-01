using UnityEngine;

namespace Friendvale
{
    /// <summary>What people nearby say, written at the foot of the screen: white for the one, yellow for the one who answers.</summary>
    public sealed partial class Show
    {
        const float CaptionSize = 50f, CaptionStep = 62f;
        // The last text and where it breaks, so that nothing is made while a line stands there.
        readonly string[] captionOf = new string[Captions.Most], captionOne = new string[Captions.Most], captionTwo = new string[Captions.Most];

        internal void DrawCaptions()
        {
            // Above the button or the hint of a place while one of them shows.
            bool over = Deed.Icon != null || hint != null && hintSeen > 0f;
            float y = pen.Tall - (!over ? 46f : rideShare > 0.5f ? 326f : 220f), most = Mathf.Min(1180f, pen.Wide - 760f);     // clear of the stick and the buttons
            for (int i = Captions.Count - 1; i >= 0; i--)
            {
                string text = Captions.TextOf(i);
                if (!ReferenceEquals(captionOf[i], text)) Break(i, text, most);
                var c = Captions.Second(i) ? Style.Sun : Style.White;
                if (captionTwo[i] != null) { Line(captionTwo[i]); y -= CaptionStep; }
                Line(captionOne[i]);
                y -= CaptionStep + 10f;

                void Line(string s) => pen.Outlined(s, pen.Wide * 0.5f, y, CaptionSize, Weight.Strong, c, Style.Dark(0.85f), 0.5f);
            }
        }

        /// <summary>Two lines of about the same length when one is too long.</summary>
        void Break(int i, string text, float most)
        {
            captionOf[i] = text;
            captionOne[i] = text;
            captionTwo[i] = null;
            float all = pen.Width(text, CaptionSize, Weight.Strong), best = float.MaxValue;
            if (all <= most) return;
            for (int at = text.IndexOf(' '); at > 0; at = text.IndexOf(' ', at + 1))
            {
                string one = text.Substring(0, at);
                float off = Mathf.Abs(pen.Width(one, CaptionSize, Weight.Strong) - all * 0.5f);
                if (off >= best) break;
                best = off;
                captionOne[i] = one;
                captionTwo[i] = text.Substring(at + 1);
            }
        }
    }
}
