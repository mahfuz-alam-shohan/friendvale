using Friendvale.Cars;
using UnityEngine;

namespace Friendvale.Online
{
    /// <summary>
    /// One car in 27 bytes and 8 more for each dent: place, look, damage. The server only keeps and passes them on, so this is the only
    /// place that knows what they mean. Packing what was unpacked gives the same bytes again; that is how a phone sees whether
    /// anything is new.
    ///
    ///     0   place (18 bits x, 18 z, 14 height, 14 turn)      22  flat tyres and lost wheels
    ///     8   look (CarLook.Pack)                               23  engine, 24 burnt, 25 new lamps, 26 burning (0: no)
    ///     16  lost sheets, 18 glass, 20 cracks front and rear   27  dents: at (3), into (2), deep, wide, seed
    /// </summary>
    public static class CarState
    {
        public const int Plain = 27, ADent = 8, Most = Plain + CarHurt.MostDents * ADent;
        const float Reach = 3.2f, Widest = 1.2f, Web = 0.45f, PerSecond = 7f;

        public static int Pack(in CarNow now, byte[] to)
        {
            ulong place = Whole((now.Place.x + 1024f) * 64f, 262143) | Whole((now.Place.z + 1024f) * 64f, 262143) << 18
                | Whole((now.Place.y + 128f) * 32f, 16383) << 36 | (Whole(Mathf.Repeat(now.Turn / 360f, 1f) * 16384f, 16384) & 16383) << 50;
            Long(to, 0, place);
            Long(to, 8, now.Look.Pack());
            var h = now.Hurt;
            to[16] = (byte)h.gone; to[17] = (byte)(h.gone >> 8);
            to[18] = (byte)h.panes; to[19] = (byte)(h.panes >> 8);
            to[20] = Crack(h.webFront); to[21] = Crack(h.webRear);
            to[22] = (byte)h.wheels;
            to[23] = Part(h.engine); to[24] = Part(h.burnt);
            to[25] = (byte)(h.newLamps ? 1 : 0);
            to[26] = now.Burning < 0f ? (byte)0 : (byte)(1 + (int)Mathf.Min(254f, now.Burning * PerSecond));
            int at = Plain;
            for (int i = 0; i < h.dents.Length && i < CarHurt.MostDents; i++, at += ADent)
            {
                var d = h.dents[i];
                to[at] = Side(d.at.x / Reach); to[at + 1] = Side(d.at.y / Reach); to[at + 2] = Side(d.at.z / Reach);
                bool upright = Mathf.Abs(Side(Side(d.into.y))) > 0.99f;      // as the other phone will read it, so that packing again gives the same
                to[at + 3] = upright ? (byte)0 : (byte)Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(d.into.x, d.into.z) / (2f * Mathf.PI), 1f) * 256f);
                to[at + 4] = Side(d.into.y);
                to[at + 5] = Part(d.deep); to[at + 6] = Part(d.wide / Widest); to[at + 7] = Part(d.seed);
            }
            return at;
        }

        /// <summary>False when these bytes are no car.</summary>
        public static bool Unpack(byte[] from, out CarNow now)
        {
            now = default;
            if (from == null || from.Length < Plain || (from.Length - Plain) % ADent != 0) return false;
            ulong place = Long(from, 0);
            var h = new CarHurt
            {
                gone = from[16] | from[17] << 8, panes = from[18] | from[19] << 8, webFront = Crack(from[20]), webRear = Crack(from[21]),
                wheels = from[22], engine = from[23] / 255f, burnt = from[24] / 255f, newLamps = (from[25] & 1) != 0,
                dents = new Dent[Mathf.Min(CarHurt.MostDents, (from.Length - Plain) / ADent)]
            };
            for (int i = 0, at = Plain; i < h.dents.Length; i++, at += ADent)
            {
                float turn = from[at + 3] / 256f * 2f * Mathf.PI, up = Side(from[at + 4]), flat = Mathf.Sqrt(Mathf.Max(0f, 1f - up * up));
                h.dents[i] = new Dent
                {
                    at = new Vector3(Side(from[at]), Side(from[at + 1]), Side(from[at + 2])) * Reach,
                    into = new Vector3(Mathf.Sin(turn) * flat, up, Mathf.Cos(turn) * flat),
                    deep = from[at + 5] / 255f, wide = from[at + 6] / 255f * Widest, seed = from[at + 7] / 255f
                };
            }
            now = new CarNow
            {
                Place = new Vector3((place & 262143) / 64f - 1024f, (place >> 36 & 16383) / 32f - 128f, (place >> 18 & 262143) / 64f - 1024f),
                Turn = (place >> 50) / 16384f * 360f,
                Look = CarLook.Unpack(Long(from, 8)),
                Hurt = h,
                Burning = from[26] == 0 ? -1f : (from[26] - 0.5f) / PerSecond
            };
            return true;
        }

        /// <summary>Something broke, was mended, or caught fire. How long it burns by now doesn't count: every phone knows that by itself.</summary>
        public static bool OtherDamage(byte[] a, byte[] b, int length)
        {
            if (a == null || a.Length != length || a[26] == 0 != (b[26] == 0)) return true;
            bool burns = b[26] != 0;
            for (int i = 16; i < length; i++)
            {
                if (i == 26) continue;
                // A fire burns the same way on every phone, and an engine that overheats dies slowly.
                if (burns && (i == 24 || i == 18 || i == 19)) continue;
                if (i == 23 ? Mathf.Abs(a[i] - b[i]) > 20 || a[i] == 255 != (b[i] == 255) : a[i] != b[i]) return true;
            }
            return false;
        }

        /// <summary>New paint or wheels, washed, dusty by now, or filled up. Water dries by itself and doesn't count.</summary>
        public static bool OtherLook(byte[] a, byte[] b)
        {
            if (a == null) return true;
            for (int i = 8; i < 12; i++) if (a[i] != b[i]) return true;
            return Mathf.Abs(a[12] - b[12]) > 12 || Mathf.Abs(a[13] - b[13]) > 12 || Mathf.Abs(a[15] - b[15]) > 6;
        }

        static byte Crack(Vector3 web) => web.sqrMagnitude == 0f ? (byte)0 : (byte)(128 + Mathf.RoundToInt(Mathf.Clamp(web.x / Web, -1f, 1f) * 127f));
        static Vector3 Crack(byte b) => b == 0 ? Vector3.zero : new Vector3((b - 128) / 127f * Web, 1f, 0f);
        static byte Side(float v) => (byte)(128 + Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 127f));
        static float Side(byte b) => (b - 128) / 127f;
        static byte Part(float v) => (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);
        static ulong Whole(float v, int most) => !(v > 0f) ? 0UL : v >= most ? (ulong)most : (ulong)(v + 0.5f);

        static void Long(byte[] to, int at, ulong v) { for (int i = 0; i < 8; i++) to[at + i] = (byte)(v >> 8 * i); }
        static ulong Long(byte[] from, int at) { ulong v = 0; for (int i = 0; i < 8; i++) v |= (ulong)from[at + i] << 8 * i; return v; }
    }
}
