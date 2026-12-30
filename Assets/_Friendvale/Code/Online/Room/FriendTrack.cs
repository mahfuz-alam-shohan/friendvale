using System;

namespace Friendvale.Online
{
    /// <summary>
    /// Turns a friend's few movement messages into smooth movement.
    ///
    /// The friend is shown a moment in the past, so there is usually a known place before and after that moment.
    /// How far in the past follows the connection: a little on a good one, more when messages come late.
    /// If a message is still late, the friend goes on the same way for a moment, then waits. When the truth
    /// arrives and differs, the difference melts away instead of being a jump.
    ///
    /// Only for drawing: nothing shared is worked out from it. It makes no memory after it is created.
    /// </summary>
    public sealed class FriendTrack
    {
        /// <summary>The friend is never shown closer to now than this.</summary>
        public const int LeastDelayMs = 100;
        public const int MostDelayMs = 2000;

        /// <summary>
        /// A friend goes on at full speed for this long without news, and slows to a stop in about as long again.
        /// It allows showing friends this much closer to now.
        /// </summary>
        public const int GoOnMs = 130;

        /// <summary>Further than this, faster than anything drives, is a real jump: the friend was put somewhere else.</summary>
        public const float JumpMetres = 12f;
        const float JumpSpeed = 0.1f; // metres a millisecond

        const int Kept = 32;
        const int FirstStepMs = 100;
        const float MeltMs = 150f;
        const float MeltMsPerMetre = 30f; // a large difference takes longer, so nobody seems to dash
        const float CatchUpMs = 700f;
        const int Peek = 8;
        const int FutureMs = 3000;

        struct Point
        {
            public long T;
            public float X, Z, H, Direction;
            public float Vx, Vz, Vh; // metres per millisecond
            public byte Action;
            public bool Still;
        }

        /// <summary>
        /// The difference between what was shown and what turned out to be true, in one direction.
        /// It melts to nothing like a door closer: no bounce, and no sudden change of speed.
        /// </summary>
        struct Difference
        {
            public float Size;
            float speed; // a millisecond
            float time;

            public void Add(float now, float next)
            {
                Size += now;
                speed += (next - now) / Peek;
                time = MeltMs + MeltMsPerMetre * Math.Abs(Size);
            }

            public void Melt(float ms)
            {
                if (time <= 0f) return;
                float pull = speed + Size / time;
                float left = (float)Math.Exp(-ms / time);
                Size = (Size + pull * ms) * left;
                speed = (speed - pull * ms / time) * left;
            }
        }

        readonly Point[] points = new Point[Kept];
        int first;
        int count;

        long lastNow;
        long meltedAt;
        float delay = 200f;
        float neededDelay = 200f;
        Difference differX, differZ, differH;
        Movement shown;

        public bool HasPlace => count > 0;

        /// <summary>How far in the past the friend is shown now.</summary>
        public float DelayMs => delay;

        /// <summary>Forget everything, for a friend who was away.</summary>
        public void Clear()
        {
            count = 0;
            differX = differZ = differH = default;
            delay = neededDelay = 200f;
        }

        /// <param name="now">World time when the message arrived.</param>
        public void Add(in Movement m, long now)
        {
            if (m.WhenMs > now + FutureMs) return;
            var point = new Point
            {
                T = m.WhenMs, X = m.X, Z = m.Z, H = m.Height, Direction = m.Direction, Action = m.Action, Still = m.Speed <= 0f
            };
            if (count == 0)
            {
                Push(point);
                lastNow = now;
                shown = At(now);
                return;
            }

            ref Point last = ref points[(first + count - 1) % Kept];
            long step = point.T - last.T;
            if (step <= 0) return; // older than what is known
            if (WasMoved(last, point, step))
            {
                count = 0;
                differX = differZ = differH = default;
                Push(point);
                shown = At(now);
                return;
            }

            var before = At(now);
            var beforeNext = At(now + Peek);
            if (last.Still)
            {
                // The friend stood there until just before this message, and did not slide slowly the whole time.
                if (step > FirstStepMs)
                {
                    var stood = last;
                    stood.T = point.T - FirstStepMs;
                    Push(stood);
                }
            }
            else if (last.Action != Movement.Riding) // a passenger sends seldom, and is not shown from this
            {
                // The wait for this message shows how far in the past we have to be.
                float needed = now - last.T - GoOnMs;
                neededDelay = Math.Max(needed, neededDelay + (needed - neededDelay) * 0.05f);
                neededDelay = Math.Max(LeastDelayMs, Math.Min(MostDelayMs, neededDelay));
            }
            Push(point);
            FindSpeeds();

            Melt(now);
            // What is shown must not change at this moment, neither the place nor the speed.
            var after = At(now);
            var afterNext = At(now + Peek);
            differX.Add(before.X - after.X, beforeNext.X - afterNext.X);
            differZ.Add(before.Z - after.Z, beforeNext.Z - afterNext.Z);
            differH.Add(before.Height - after.Height, beforeNext.Height - afterNext.Height);
            float dx = differX.Size, dz = differZ.Size;
            if (dx * dx + dz * dz > JumpMetres * JumpMetres) differX = differZ = differH = default; // too far to slide
        }

        /// <summary>Where to draw the friend. Ask once per frame, with this frame's world time.</summary>
        public Movement Show(long now)
        {
            if (count == 0) return default;
            float passed = Math.Max(0, Math.Min(1000, now - lastNow));
            lastNow = now;

            // Move towards the needed delay slowly: the friend only seems to walk a little faster or slower.
            float change = (neededDelay - delay) * Math.Min(1f, passed / CatchUpMs);
            delay += Math.Max(-0.15f * passed, Math.Min(0.25f * passed, change));

            var was = shown;
            shown = At(now);
            Melt(now);
            shown.X += differX.Size;
            shown.Z += differZ.Size;
            shown.Height += differH.Size;
            if (passed > 0f)
            {
                // The speed that is seen, so that feet match the ground.
                float dx = shown.X - was.X, dz = shown.Z - was.Z;
                float seen = (float)Math.Sqrt(dx * dx + dz * dz) / passed * 1000f;
                shown.Speed = seen < 0.05f ? 0f : seen;
            }
            else
            {
                shown.Speed = was.Speed;
            }
            return shown;
        }

        static bool WasMoved(in Point from, in Point to, long step)
        {
            float dx = to.X - from.X, dz = to.Z - from.Z, dh = to.H - from.H;
            float distance = (float)Math.Sqrt(dx * dx + dz * dz + dh * dh);
            // Someone who stood still sends nothing, so all of the way was made in the last step.
            return distance > JumpMetres && distance > JumpSpeed * (from.Still ? FirstStepMs : step);
        }

        void Melt(long now)
        {
            float passed = Math.Max(0, Math.Min(1000, now - meltedAt));
            meltedAt = now;
            differX.Melt(passed);
            differZ.Melt(passed);
            differH.Melt(passed);
        }

        void Push(in Point point)
        {
            if (count == Kept)
            {
                first = (first + 1) % Kept;
                count--;
            }
            points[(first + count) % Kept] = point;
            count++;
        }

        /// <summary>Works out the speed at the newest two points, the only ones a new point can change.</summary>
        void FindSpeeds()
        {
            for (int i = Math.Max(0, count - 2); i < count; i++)
            {
                ref Point p = ref points[(first + i) % Kept];
                ref Point from = ref points[(first + Math.Max(0, i - 1)) % Kept];
                ref Point to = ref points[(first + Math.Min(count - 1, i + 1)) % Kept];
                float time = to.T - from.T;
                if (p.Still || time <= 0f)
                {
                    p.Vx = p.Vz = p.Vh = 0f;
                    continue;
                }
                p.Vx = (to.X - from.X) / time;
                p.Vz = (to.Z - from.Z) / time;
                p.Vh = (to.H - from.H) / time;
            }
        }

        Movement At(long now)
        {
            float back = delay;
            int i = count - 1;
            float since = now - points[(first + i) % Kept].T - back;
            while (i > 0 && since < 0f)
            {
                i--;
                since = now - points[(first + i) % Kept].T - back;
            }
            ref Point a = ref points[(first + i) % Kept];

            if (i == count - 1)
            {
                // No news yet: go on, slower and slower.
                float on = a.Still ? 0f : Math.Max(0f, since);
                if (on > GoOnMs) on = GoOnMs * (2f - (float)Math.Exp(1f - on / GoOnMs));
                return Place(a, a.X + a.Vx * on, a.Z + a.Vz * on, a.H + a.Vh * on, a.Direction);
            }
            if (since <= 0f) return Place(a, a.X, a.Z, a.H, a.Direction);

            ref Point b = ref points[(first + i + 1) % Kept];
            float time = b.T - a.T;
            float t = Math.Min(1f, since / time);

            // A curve through both places that also keeps the speed at each, so corners are round.
            float t2 = t * t, t3 = t2 * t;
            float atA = 2f * t3 - 3f * t2 + 1f;
            float atB = 1f - atA;
            float speedA = (t3 - 2f * t2 + t) * time;
            float speedB = (t3 - t2) * time;

            float turn = b.Direction - a.Direction;
            turn -= (float)Math.Floor(turn + 0.5f); // the short way round
            float direction = a.Direction + turn * t;
            return Place(
                a,
                atA * a.X + atB * b.X + speedA * a.Vx + speedB * b.Vx,
                atA * a.Z + atB * b.Z + speedA * a.Vz + speedB * b.Vz,
                atA * a.H + atB * b.H + speedA * a.Vh + speedB * b.Vh,
                direction - (float)Math.Floor(direction));
        }

        static Movement Place(in Point from, float x, float z, float height, float direction)
        {
            return new Movement { WhenMs = from.T, X = x, Z = z, Height = height, Direction = direction, Action = from.Action };
        }
    }
}
