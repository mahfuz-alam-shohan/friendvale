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
        float blocked, height, below;
        bool begun;

        public Follow(float reach) { Reach = reach; blocked = height = below = 0f; begun = false; }

        /// <summary>How far to stay when a wall is this near beside the view. `inner`, `outer`: how far it is free some 15 and 25 degrees to that side.</summary>
        public static float Beside(float want, float inner, float outer) =>
            Math.Min(want + (Math.Min(inner, want) - want) * 0.9f, want + (Math.Min(outer, want) - want) * 0.4f);

        /// <summary>`wall` and `thin`: how far the view is free of each, no more than the camera wants. `beside`: where a wall next to it would have it.</summary>
        public float Back(float wall, float thin, float beside, float dt)
        {
            blocked = thin < wall && thin < Reach + 0.01f ? blocked + dt : 0f;
            float to = blocked > Patience ? thin : blocked > 0f ? Math.Min(Reach, wall) : wall;
            to = Math.Min(to, beside);
            if (to < Reach) Reach = to + (Reach - to) * (float)Math.Exp(-14f * dt);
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
