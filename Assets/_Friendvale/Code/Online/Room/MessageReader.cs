using System.Text;

namespace Friendvale.Online
{
    /// <summary>Reads one message. Reading past its end gives zeros and sets Broken, and never throws.</summary>
    public struct MessageReader
    {
        readonly byte[] bytes;
        readonly int length;
        int at;

        public MessageReader(byte[] bytes, int length)
        {
            this.bytes = bytes;
            this.length = length;
            at = 0;
            Broken = false;
        }

        public bool Broken { get; private set; }
        public int Left => length - at;

        bool Take(int count, out int from)
        {
            from = at;
            if (Broken || count > length - at)
            {
                Broken = true;
                return false;
            }
            at += count;
            return true;
        }

        public byte Byte()
        {
            return Take(1, out int from) ? bytes[from] : (byte)0;
        }

        public int Short()
        {
            return Take(2, out int from) ? bytes[from] | bytes[from + 1] << 8 : 0;
        }

        public long Time()
        {
            return (long)Number(6);
        }

        public ulong Seed()
        {
            return Number(Wire.SeedBytes);
        }

        ulong Number(int size)
        {
            if (!Take(size, out int from)) return 0;
            ulong value = 0;
            for (int i = size - 1; i >= 0; i--) value = value << 8 | bytes[from + i];
            return value;
        }

        /// <summary>A copy, for things that happen rarely. Null when the message is too short.</summary>
        public byte[] Bytes(int count)
        {
            if (!Take(count, out int from)) return null;
            var copy = new byte[count];
            System.Buffer.BlockCopy(bytes, from, copy, 0, count);
            return copy;
        }

        /// <summary>Makes a new string, so only for things that happen rarely, like joining.</summary>
        public string Text(int count)
        {
            return Take(count, out int from) ? Encoding.UTF8.GetString(bytes, from, count) : "";
        }

        public Movement Move(long nowMs)
        {
            return Take(Movement.Bytes, out int from) ? Movement.Unpack(bytes, from, nowMs) : default;
        }
    }
}
