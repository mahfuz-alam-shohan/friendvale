using System;

namespace Friendvale.Online
{
    /// <summary>
    /// Where a player was at one moment, and how they moved. Packed into 10 bytes to send.
    /// See "Movement" in server/protocol/README.md.
    /// </summary>
    public struct Movement
    {
        public const int Bytes = 10;
        const long WhenRange = 16384;

        /// <summary>When, on the shared clock.</summary>
        public long WhenMs;
        public float X;
        public float Z;
        public float Height;
        /// <summary>The way the player faces: 0 to 1 for a full turn, 0 = along Z, 0.25 = along X.</summary>
        public float Direction;
        /// <summary>Metres a second. 0 only when standing still.</summary>
        public float Speed;
        /// <summary>Actions of somebody in a car. The ones on foot are in PersonFriendLook.</summary>
        public const byte Driving = 7, Riding = 8;

        /// <summary>What the player is doing. 0 = on foot.</summary>
        public byte Action;

        public void Pack(byte[] to, int at)
        {
            uint when = (uint)(((WhenMs % WhenRange) + WhenRange) % WhenRange);
            uint first = when | Whole((X + 1024f) * 64f, 262143) << 14;
            uint second = Whole((Z + 1024f) * 64f, 262143) | Whole((Height + 128f) * 32f, 16383) << 18;
            uint direction = Whole((Direction - (float)Math.Floor(Direction)) * 128f, 128) & 127;
            uint speed = (uint)Math.Min(31, (int)Math.Ceiling(Math.Max(0f, Math.Min(62f, Speed)) / 2f));
            uint last = direction | speed << 7 | (uint)(Action & 15) << 12;
            Put(to, at, first);
            Put(to, at + 4, second);
            to[at + 8] = (byte)last;
            to[at + 9] = (byte)(last >> 8);
        }

        /// <param name="nowMs">World time now. The sent time has only its last 16 seconds; this gives the rest.</param>
        public static Movement Unpack(byte[] from, int at, long nowMs)
        {
            uint first = Get(from, at);
            uint second = Get(from, at + 4);
            int last = from[at + 8] | from[at + 9] << 8;

            // The full time is the one nearest to now.
            long ago = (((nowMs - (first & 16383)) % WhenRange) + WhenRange) % WhenRange;
            if (ago > WhenRange / 2) ago -= WhenRange;

            return new Movement
            {
                WhenMs = nowMs - ago,
                X = (first >> 14) / 64f - 1024f,
                Z = (second & 262143) / 64f - 1024f,
                Height = (second >> 18) / 32f - 128f,
                Direction = (last & 127) / 128f,
                Speed = (last >> 7 & 31) * 2f,
                Action = (byte)(last >> 12)
            };
        }

        static uint Whole(float value, int max)
        {
            if (!(value > 0f)) return 0; // also catches a value that is not a number
            return value >= max ? (uint)max : (uint)(value + 0.5f);
        }

        static void Put(byte[] to, int at, uint value)
        {
            to[at] = (byte)value;
            to[at + 1] = (byte)(value >> 8);
            to[at + 2] = (byte)(value >> 16);
            to[at + 3] = (byte)(value >> 24);
        }

        static uint Get(byte[] from, int at)
        {
            return from[at] | (uint)from[at + 1] << 8 | (uint)from[at + 2] << 16 | (uint)from[at + 3] << 24;
        }
    }
}
