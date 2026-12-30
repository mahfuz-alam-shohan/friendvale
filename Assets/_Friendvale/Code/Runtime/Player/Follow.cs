using System;

namespace Friendvale
{
    /// <summary>
    /// How the walking camera keeps up with the player, in plain numbers so it can be tried without a phone.
    /// Walls bring it in at once, it must never look through one. A trunk or a post that only passes by doesn't move it; one that stays
    /// in the way brings it in softly. Kerbs and steps lift the player in a single frame; the view rises over a few.
    /// </summary>
    public struct Follow
    {
        const float Patience = 0.18f;    // seconds a thin thing may stand in the way
        const float Highest = 1.2f;      // metres in one frame: beyond this the player was put somewhere else

        /// <summary>How far behind the player the camera is.</summary>
        public float Reach;
        float blocked, height, below;
        bool begun;

        public Follow(float reach) { Reach = reach; blocked = height = below = 0f; begun = false; }

        /// <summary>`wall` and `thin`: how far the view is free of each, no more than the camera wants.</summary>
        public float Back(float wall, float thin, float dt)
        {
            blocked = thin < wall && thin < Reach + 0.01f ? blocked + dt : 0f;
            float to = blocked > Patience ? thin : blocked > 0f ? Math.Min(Reach, wall) : wall;
            if (to < Reach) Reach = to + (Reach - to) * (float)Math.Exp(-9f * dt);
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
