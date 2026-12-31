using System;

namespace Friendvale
{
    /// <summary>
    /// How the walking camera keeps up with the player, in plain numbers so it can be tried without a phone.
    /// A wall that comes near the view brings it in softly, so that little is left when it is reached; then at once, the view must never be
    /// behind one. A post that only passes by doesn't move it; one that stays in the way brings it in softly. Trees never do, they thin out
    /// (Foliage.shader, Thin). Kerbs and steps lift the player in a single frame; the view rises over a few.
    /// </summary>
    public struct Follow
    {
        const float Patience = 0.18f;    // seconds a thin thing may stand in the way
        const float Highest = 1.2f;      // metres in one frame: beyond this the player was put somewhere else

        /// <summary>How far behind the player the camera is.</summary>
        public float Reach;
        float blocked, height, below, right, left;
        bool begun;

        public Follow(float reach) { Reach = reach; blocked = height = below = right = left = 0f; begun = false; }

        /// <summary>
        /// How far to stay with what stands beside the view: nothing at the edge of what is watched, all of it when the view gets there, and an even way
        /// in between, so a wall is met without a leap. The faster the view turns or the player goes, the wider it watches.
        /// `free`: how far it is free so many degrees to the right (minus: to the left) of the view, no more than `want`. `wall`: the same straight back.
        /// </summary>
        public float Beside(Func<float, float> free, float want, float wall, float turn, float pace, float dt)
        {
            right = Widen(right, turn, pace, dt);
            left = Widen(left, -turn, pace, dt);
            return Math.Min(OneSide(free, want, wall, right), OneSide(free, want, wall, -left));
        }

        static float Widen(float now, float turn, float pace, float dt)
        {
            float to = Math.Min(80f, 40f + 9f * pace + 0.35f * Math.Max(0f, turn));
            return now <= 0f ? to : to + (now - to) * (float)Math.Exp(-dt / (to > now ? 0.05f : 0.4f));
        }

        static float OneSide(Func<float, float> free, float want, float wall, float wide)
        {
            const int Looks = 6;
            float best = want, before = wall, here = free(wide / Looks);
            for (int i = 1; i < Looks; i++)
            {
                float next = free(wide * (i + 1) / Looks);
                bool edge = before > here + 1f;
                if (!(edge && next > here + 1f))    // free on both sides of it: a post, it only passes by
                {
                    best = Math.Min(best, here + (want - here) * i / Looks);
                    if (edge)
                    {
                        // The wall begins somewhere between two looks: find where, or the view would go in steps.
                        float open = i - 1, shut = i, there = here, middle = (before + here) * 0.5f;
                        for (int k = 0; k < 4; k++)
                        {
                            float at = (open + shut) * 0.5f, f = free(wide * at / Looks);
                            if (f < middle) { shut = at; there = f; } else open = at;
                        }
                        best = Math.Min(best, there + (want - there) * shut / Looks);
                    }
                }
                before = here;
                here = next;
            }
            return best;
        }

        /// <summary>`wall` and `thin`: how far the view is free of each, no more than the camera wants. `beside`: where a wall next to it would have it.</summary>
        public float Back(float wall, float thin, float beside, float dt)
        {
            blocked = thin < wall && thin < Reach + 0.01f ? blocked + dt : 0f;
            bool post = blocked > Patience;
            float to = post ? thin : blocked > 0f ? Math.Min(Reach, wall) : wall;
            post &= thin < beside;
            to = Math.Min(to, beside);
            // A post is come around slowly; the way in beside a wall is even already and only needs its corners rounded.
            if (to < Reach) Reach = to + (Reach - to) * (float)Math.Exp((post ? -14f : -40f) * dt);
            else Reach = Math.Min(to, Reach + 7f * dt);
            return Reach = Math.Min(Reach, wall);
        }

        /// <summary>The height to look from, for a player standing at `y`. The same pace as the body's own (Person.Move).</summary>
        public float Up(float y, bool onGround, float dt)
        {
            float step = y - height;
            height = y;
            if (!begun || Math.Abs(step) > Highest) { begun = true; return y - (below = 0f); }
            if (onGround) below += step;
            below *= (float)Math.Exp(-16f * dt);
            return y - below;
        }
    }
}
