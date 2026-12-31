using System;

namespace Friendvale.Online
{
    /// <summary>
    /// Decides when this phone's own movement is worth sending: 10 times a second in a car, 5 on foot,
    /// a little sooner for a turn, a start or a stop, and never while standing still.
    /// </summary>
    public sealed class MoveSender
    {
        public const int FastMs = 100;
        public const int WalkMs = 200;
        /// <summary>A passenger is shown in their seat, wherever the driver's phone says the car is.</summary>
        public const int RidingMs = 1000;
        const int HalfFrameMs = 17; // at 30 frames a second, so that a frame just before the time counts as on time
        const float FastSpeed = 9f;      // metres a second: faster than anyone runs
        const float StillMetres = 0.03f;
        const float SurpriseMetres = 0.25f;
        const float TurnedBy = 1f / 64f; // of a full turn

        // Where the player was at the start of the last short while, to know the speed.
        float fromX, fromZ, fromH;
        long fromTime;
        float speed, vx, vz;

        Movement sent;
        float sentVx, sentVz;
        bool sentAny;

        /// <summary>Send at the next chance, whatever happened. For a friend who just came.</summary>
        public void SendAgain()
        {
            sentAny = false;
        }

        /// <summary>Call every frame. True when "me" should be sent now; its speed is filled in.</summary>
        public bool ShouldSend(ref Movement me, bool anyoneHere)
        {
            FindSpeed(me);
            me.Speed = speed;
            if (!anyoneHere)
            {
                sentAny = false;
                return false;
            }
            if (sentAny && !IsNews(me)) return false;
            sent = me;
            sentVx = vx;
            sentVz = vz;
            sentAny = true;
            return true;
        }

        bool IsNews(in Movement me)
        {
            long since = me.WhenMs - sent.WhenMs;
            if (since < 0) return true; // the clock was set back
            since += HalfFrameMs;
            if (since < FastMs) return false;

            if (me.Action == Movement.Riding && sent.Action == Movement.Riding && since < RidingMs) return false;

            float turned = me.Direction - sent.Direction;
            turned = Math.Abs(turned - (float)Math.Floor(turned + 0.5f));
            bool still = speed <= 0f;
            if (still != sent.Speed <= 0f || me.Action != sent.Action) return true;
            if (still)
            {
                if (Distance(me, sent.X, sent.Z, sent.Height) > StillMetres) return true;
                return turned > TurnedBy && since >= WalkMs;
            }
            if (since >= (speed > FastSpeed ? FastMs : WalkMs)) return true;

            // Friends' phones let the player go straight on. Send sooner when that is not what happens.
            return Distance(me, sent.X + sentVx * since, sent.Z + sentVz * since, me.Height) > SurpriseMetres;
        }

        void FindSpeed(in Movement me)
        {
            long time = me.WhenMs - fromTime;
            float moved = Distance(me, fromX, fromZ, fromH);
            if (time < 0 || time > 1000)
            {
                speed = vx = vz = 0f;
            }
            else if (time >= 90 || (speed <= 0f && moved > StillMetres && time > 0))
            {
                speed = moved > StillMetres ? moved / time * 1000f : 0f;
                vx = speed > 0f ? (me.X - fromX) / time : 0f;
                vz = speed > 0f ? (me.Z - fromZ) / time : 0f;
            }
            else
            {
                return;
            }
            fromX = me.X;
            fromZ = me.Z;
            fromH = me.Height;
            fromTime = me.WhenMs;
        }

        static float Distance(in Movement a, float x, float z, float height)
        {
            float dx = a.X - x, dz = a.Z - z, dh = a.Height - height;
            return (float)Math.Sqrt(dx * dx + dz * dz + dh * dh);
        }
    }
}
