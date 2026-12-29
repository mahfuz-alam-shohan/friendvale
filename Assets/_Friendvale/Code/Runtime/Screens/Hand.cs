using System.Collections.Generic;
using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// The thumbs on the screens. A button is asked for while it is drawn: Tap is true in the frame in which a finger that went
    /// down on it lifts again on it. Places are in design units.
    /// </summary>
    public sealed class Hand
    {
        public struct Finger { public int Id; public Vector2 At, From; public bool Began, Ended; public int Owner; }

        public const int Most = 10;
        public readonly Finger[] Fingers = new Finger[Most];
        public int Count;
        /// <summary>How many buttons were pressed since the start; the sound listens to it.</summary>
        public static int Taps;

        /// <summary>False while screens change, so that nothing is pressed by mistake.</summary>
        public bool Open = true;

        readonly Dictionary<int, float> pressed = new Dictionary<int, float>();
        float step;

        /// <summary>After this frame's fingers are filled in.</summary>
        public void Begin(float dt) => step = dt;

        /// <summary>Whether a finger belongs to a button (and so doesn't walk or look around).</summary>
        public bool Owns(int id)
        {
            for (int i = 0; i < Count; i++) if (Fingers[i].Id == id) return Fingers[i].Owner != 0;
            return false;
        }

        public bool Tap(int key, float x, float y, float w, float h)
        {
            bool tapped = false, on = false;
            for (int i = 0; i < Count; i++)
            {
                bool inside = Fingers[i].At.x >= x && Fingers[i].At.x <= x + w && Fingers[i].At.y >= y && Fingers[i].At.y <= y + h;
                if (Open && Fingers[i].Began && inside && Fingers[i].Owner == 0) Fingers[i].Owner = key;
                if (Fingers[i].Owner != key) continue;
                on |= inside && !Fingers[i].Ended;
                tapped |= inside && Fingers[i].Ended && Open;
            }
            Settle(key, on);
            if (tapped) Taps++;
            return tapped;
        }

        /// <summary>A finger that went down here and is still held, wherever it is now; -1 when there is none.</summary>
        public int Hold(int key, float x, float y, float w, float h)
        {
            int found = -1;
            for (int i = 0; i < Count; i++)
            {
                bool inside = Fingers[i].At.x >= x && Fingers[i].At.x <= x + w && Fingers[i].At.y >= y && Fingers[i].At.y <= y + h;
                if (Open && Fingers[i].Began && inside && Fingers[i].Owner == 0) Fingers[i].Owner = key;
                if (Fingers[i].Owner == key && !Fingers[i].Ended) found = i;
            }
            Settle(key, found >= 0);
            return found;
        }

        void Settle(int key, bool on)
        {
            pressed.TryGetValue(key, out float now);
            pressed[key] = Mathf.MoveTowards(now, on ? 1f : 0f, step * (on ? 18f : 7f));
        }

        /// <summary>How far down a button looks, 0 to 1.</summary>
        public float Down(int key) => pressed.TryGetValue(key, out float d) ? d : 0f;
    }
}
