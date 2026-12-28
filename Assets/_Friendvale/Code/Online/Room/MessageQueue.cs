using System;

namespace Friendvale.Online
{
    /// <summary>
    /// Messages on their way from one thread to another, in one fixed block of memory.
    /// Adding and taking make no memory, and hold the lock only while copying.
    /// </summary>
    public sealed class MessageQueue
    {
        const int Header = 2 + 8; // length and time

        readonly byte[] ring;
        readonly object gate = new object();
        int first;
        int used;

        public MessageQueue(int bytes)
        {
            ring = new byte[bytes];
        }

        public bool HalfFull { get { lock (gate) return used > ring.Length / 2; } }

        /// <summary>False if there is no room for it.</summary>
        public bool TryAdd(byte[] message, int length, long tickMs)
        {
            if (length <= 0 || length > ushort.MaxValue) return false;
            lock (gate)
            {
                if (ring.Length - used < Header + length) return false;
                Put((byte)length);
                Put((byte)(length >> 8));
                for (int i = 0; i < 8; i++) Put((byte)(tickMs >> (i * 8)));

                int at = (first + used) % ring.Length;
                int beforeEnd = Math.Min(length, ring.Length - at);
                Buffer.BlockCopy(message, 0, ring, at, beforeEnd);
                Buffer.BlockCopy(message, beforeEnd, ring, 0, length - beforeEnd);
                used += length;
                return true;
            }
        }

        public bool TryTake(byte[] into, out int length, out long tickMs)
        {
            length = 0;
            tickMs = 0;
            lock (gate)
            {
                if (used == 0) return false;
                length = Take() | Take() << 8;
                for (int i = 0; i < 8; i++) tickMs |= (long)Take() << (i * 8);

                int beforeEnd = Math.Min(length, ring.Length - first);
                Buffer.BlockCopy(ring, first, into, 0, beforeEnd);
                Buffer.BlockCopy(ring, 0, into, beforeEnd, length - beforeEnd);
                first = (first + length) % ring.Length;
                used -= length;
                return true;
            }
        }

        void Put(byte value)
        {
            ring[(first + used) % ring.Length] = value;
            used++;
        }

        byte Take()
        {
            byte value = ring[first];
            first = (first + 1) % ring.Length;
            used--;
            return value;
        }
    }
}
