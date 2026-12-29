using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// One or two fingers on something that moves and zooms, such as the map. It knows its fingers by name: when one lifts or
    /// another comes, that frame only starts anew from where they are, so nothing ever jumps.
    /// </summary>
    public sealed class Grip
    {
        public enum Way { Nothing, Moves, Zooms }

        const int Nobody = int.MinValue;
        int first = Nobody, second = Nobody;
        Vector2 middle;
        float apart;

        /// <summary>This frame: how far the finger, or the middle of the two, moved; how many times as far apart; and where the middle is now.</summary>
        public Vector2 Moved { get; private set; }
        public float Times { get; private set; } = 1f;
        public Vector2 Middle => middle;

        public Way Take(Hand hand, int key, bool on = true)
        {
            int a = Nobody, b = Nobody;
            Vector2 at = default, other = default;
            for (int i = 0; on && i < hand.Count; i++)
            {
                var f = hand.Fingers[i];
                if (f.Owner != key || f.Ended) continue;
                if (a == Nobody) { a = f.Id; at = f.At; }
                else if (b == Nobody) { b = f.Id; other = f.At; }
            }
            bool same = a == first && b == second;
            first = a;
            second = b;
            Moved = Vector2.zero;
            Times = 1f;
            if (a == Nobody) return Way.Nothing;
            var now = b == Nobody ? at : (at + other) * 0.5f;
            // Fingers that almost touch would make small slips look like big ones.
            float wide = b == Nobody ? 0f : Mathf.Max((at - other).magnitude, 60f);
            if (same)
            {
                Moved = now - middle;
                if (b != Nobody && apart > 0f) Times = wide / apart;
            }
            middle = now;
            apart = wide;
            return !same ? Way.Nothing : b == Nobody ? Way.Moves : Way.Zooms;
        }
    }
}
