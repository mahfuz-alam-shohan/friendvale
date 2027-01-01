using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// Where the player's own buttons are, how big and how see-through. The screens draw them from here and the walking code reads
    /// its thumbs from here, so a button always works where it is seen. Places are in design units from the clear part's side and
    /// from the lower edge, so they stay near the same thumb on every shape of phone.
    /// </summary>
    public sealed class Controls
    {
        public enum Part { Stick, Jump, Crouch, GetIn, Hit, Steer, Gas, Brake, Horn, GetOut }
        public const int Count = 10, Driving = (int)Part.Steer;      // the parts from here on are for driving

        /// <summary>A box with round corners, or a disc when it is all corner. x, y is its middle, down from the upper left.</summary>
        public struct Spot
        {
            public float X, Y, HalfWide, HalfTall, Corner, Size;
            public bool Has(float x, float y, float margin) => Apart(x - X, y - Y, HalfWide - Corner, HalfTall - Corner) <= Corner + margin;
        }

        /// <summary>One screen: its size and how much of its left and right the camera hole or round corners take.</summary>
        public readonly struct Frame
        {
            public readonly float Wide, Tall, Left, Right, Clear;
            public Frame(float wide, float tall, float safeLeft, float safeRight)
            {
                Wide = wide; Tall = tall;
                Left = Mathf.Max(Style.Side, safeLeft + 64f);
                Right = wide - Mathf.Max(Style.Side, safeRight + 64f);
                // The phone can be held either way round, so both sides keep clear of the hole.
                Clear = Mathf.Max(60f, Mathf.Max(safeLeft, safeRight)) + 16f;
            }
        }

        public const float Smallest = 0.75f, Biggest = 1.5f, Top = 330f, Low = 24f, Gap = 14f;

        struct Kind { public bool OnLeft; public float X, Y, HalfWide, HalfTall, Corner; }
        static Kind Disc(bool left, float x, float y, float r) => new Kind { OnLeft = left, X = x, Y = y, HalfWide = r, HalfTall = r, Corner = r };

        // From the side (to the middle of the screen) and from the lower edge.
        static readonly Kind[] Usual =
        {
            Disc(true, 254f, 280f, 156f), Disc(false, 146f, 258f, 102f), Disc(false, 368f, 162f, 70f), Disc(false, 74f, 512f, 74f), Disc(false, 352f, 352f, 84f),
            new Kind { OnLeft = true, X = 254f, Y = 230f, HalfWide = 220f, HalfTall = 74f, Corner = 74f },
            new Kind { X = 123f, Y = 254f, HalfWide = 103f, HalfTall = 158f, Corner = 40f }, new Kind { X = 381f, Y = 200f, HalfWide = 115f, HalfTall = 104f, Corner = 40f },
            Disc(false, 638f, 162f, 62f), Disc(false, 74f, 530f, 62f)
        };

        static Controls now;
        /// <summary>The player's own.</summary>
        public static Controls Now { get => now ??= Read(PlayerPrefs.GetString(Key, "")); set => now = value; }
        const string Key = "set.buttons";

        // How far each part stands from its usual place, and its size.
        readonly float[] x = new float[Count], y = new float[Count], size = new float[Count];
        float see;

        /// <summary>0 as usual, 1 hardly there.</summary>
        public float SeeThrough { get => see; set => see = Mathf.Clamp01(value); }
        public float Cover => 1f - 0.75f * see;

        public Controls() => Reset();

        public void Reset()
        {
            for (int i = 0; i < Count; i++) { x[i] = y[i] = 0f; size[i] = 1f; }
            see = 0f;
        }

        public bool Moved
        {
            get
            {
                for (int i = 0; i < Count; i++) if (x[i] != 0f || y[i] != 0f || size[i] != 1f) return true;
                return see != 0f;
            }
        }

        public float SizeOf(Part part) => size[(int)part];

        public Spot At(Part part, in Frame f)
        {
            int i = (int)part;
            var s = Shape(i, size[i]);
            var k = Usual[i];
            Keep(ref s, (k.OnLeft ? f.Left + k.X : f.Right - k.X) + x[i], f.Tall - k.Y + y[i], f);
            return s;
        }

        static Spot Shape(int i, float size) => new Spot { HalfWide = Usual[i].HalfWide * size, HalfTall = Usual[i].HalfTall * size, Corner = Usual[i].Corner * size, Size = size };

        /// <summary>Whole on the screen, clear of the camera hole, below the map and the menu buttons.</summary>
        static void Keep(ref Spot s, float px, float py, in Frame f)
        {
            s.X = Mathf.Clamp(px, f.Clear + s.HalfWide, f.Wide - f.Clear - s.HalfWide);
            s.Y = Mathf.Clamp(py, Top + s.HalfTall, f.Tall - Low - s.HalfTall);
        }

        /// <summary>Moves a part to a place, or as near to it as the others and the edges allow. False when there was no room at all.</summary>
        public bool Put(Part part, float px, float py, in Frame f) => Try(part, px, py, size[(int)part], f);

        bool squeeze;

        /// <summary>Places written before the button to hit came: something may lie where it goes, so it looks for room beside.</summary>
        public void Settle(in Frame f)
        {
            if (!squeeze) return;
            squeeze = false;
            var s = At(Part.Hit, f);
            for (int i = 0; i < 24; i++)
                if (Try(Part.Hit, s.X - (i % 6) * 170f, s.Y - (i / 6) * 150f, 1f, f)) return;
        }

        /// <summary>Makes a part bigger or smaller, no bigger than there is room for.</summary>
        public void Resize(Part part, float want, in Frame f)
        {
            want = Mathf.Clamp(want, Smallest, Biggest);
            var s = At(part, f);
            float from = size[(int)part];
            for (int i = 0; i <= 12; i++)
                if (Try(part, s.X, s.Y, Mathf.Lerp(want, from, i / 12f), f)) return;
        }

        bool Try(Part part, float px, float py, float big, in Frame f)
        {
            int me = (int)part;
            var s = Shape(me, big);
            Keep(ref s, px, py, f);
            bool drives = me >= Driving;
            // Out of the way of each one it touches, a few times over, since one may push it onto the next.
            for (int round = 0; round < 8; round++)
            {
                bool free = true;
                for (int i = drives ? Driving : 0; i < (drives ? Count : Driving); i++)
                {
                    if (i == me) continue;
                    var o = At((Part)i, f);
                    if (!Push(ref s, o)) continue;
                    free = false;
                    Keep(ref s, s.X, s.Y, f);
                }
                if (!free) continue;
                var k = Usual[me];
                size[me] = big;
                x[me] = s.X - (k.OnLeft ? f.Left + k.X : f.Right - k.X);
                y[me] = s.Y - (f.Tall - k.Y);
                return true;
            }
            return false;
        }

        static float Apart(float dx, float dy, float wide, float tall)
        {
            float a = Mathf.Max(0f, Mathf.Abs(dx) - wide), b = Mathf.Max(0f, Mathf.Abs(dy) - tall);
            return Mathf.Sqrt(a * a + b * b);
        }

        /// <summary>How much room lies between two parts; below 0 they lie on each other.</summary>
        public static float Between(in Spot a, in Spot b) =>
            Apart(a.X - b.X, a.Y - b.Y, a.HalfWide - a.Corner + b.HalfWide - b.Corner, a.HalfTall - a.Corner + b.HalfTall - b.Corner) - a.Corner - b.Corner;

        static bool Push(ref Spot s, in Spot o)
        {
            float dx = s.X - o.X, dy = s.Y - o.Y, wide = s.HalfWide - s.Corner + o.HalfWide - o.Corner, tall = s.HalfTall - s.Corner + o.HalfTall - o.Corner, need = s.Corner + o.Corner + Gap;
            float a = Mathf.Max(0f, Mathf.Abs(dx) - wide), b = Mathf.Max(0f, Mathf.Abs(dy) - tall), d = Mathf.Sqrt(a * a + b * b);
            if (d >= need - 0.01f) return false;
            float sx = dx < 0f ? -1f : 1f, sy = dy < 0f ? -1f : 1f;
            if (d > 0.5f) { s.X = o.X + sx * (Mathf.Abs(dx) + a / d * (need - d)); s.Y = o.Y + sy * (Mathf.Abs(dy) + b / d * (need - d)); }
            // Right on top of it: out the shorter way.
            else if (wide - Mathf.Abs(dx) < tall - Mathf.Abs(dy)) s.X = o.X + sx * (wide + need);
            else s.Y = o.Y + sy * (tall + need);
            return true;
        }

        // ---------------------------------------------------------------- kept on the phone

        public void Save()
        {
            PlayerPrefs.SetString(Key, Moved ? Write() : "");
            PlayerPrefs.Save();
        }

        public string Write()
        {
            var t = new StringBuilder("2 ").Append(see.ToString("0.###", CultureInfo.InvariantCulture));
            for (int i = 0; i < Count; i++)
                foreach (float v in new[] { x[i], y[i], size[i] }) t.Append(' ').Append(v.ToString("0.###", CultureInfo.InvariantCulture));
            return t.ToString();
        }

        /// <summary>Anything that can't be read gives the usual places.</summary>
        public static Controls Read(string text)
        {
            var c = new Controls();
            var p = (text ?? "").Split(' ');
            // Written before there was a button to hit: the same without it.
            bool old = p[0] == "1";
            int parts = old ? Count - 1 : Count;
            if (p.Length != 2 + parts * 3 || !old && p[0] != "2") return c;
            var v = new float[p.Length - 1];
            for (int i = 0; i < v.Length; i++)
                if (!float.TryParse(p[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]) || float.IsNaN(v[i]) || Mathf.Abs(v[i]) > 9999f) return c;
            c.SeeThrough = v[0];
            for (int k = 0; k < parts; k++)
            {
                int i = old && k >= (int)Part.Hit ? k + 1 : k;
                c.x[i] = v[1 + k * 3]; c.y[i] = v[2 + k * 3]; c.size[i] = Mathf.Clamp(v[3 + k * 3], Smallest, Biggest);
            }
            c.squeeze = old;
            return c;
        }
    }
}
