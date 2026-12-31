using System;
using System.Collections.Generic;

namespace Friendvale
{
    public enum Weight { Heavy, Strong, Plain }

    /// <summary>
    /// Where every letter and icon lies on the one sheet the screens are drawn from (Art/Screens/Resources/Screens/sheet.png).
    /// Made by tools/menu/sheet.js. The sheet holds distances to the edge, so everything is sharp at any size.
    /// </summary>
    [Serializable]
    public sealed class Sheet
    {
        public const string Disc = "disc", Logo = "logo";

        [Serializable] public sealed class Spot { public int x, y; }

        [Serializable]
        public sealed class Glyph
        {
            public int c, x, y, w, h, ox, oy;
            public float a;
        }

        /// <summary>A Bangla word: its letters join and move round each other, so tools/menu/bangla.py has worked out which shapes (glyphs with codes of their own) stand where.</summary>
        [Serializable]
        public sealed class Word
        {
            public string t;
            public int[] c;
            public float[] x, y;
            public float a;
        }

        [Serializable] public sealed class Two { public int a, b; public float k; }

        [Serializable]
        public sealed class Face
        {
            public string name;
            public float size;
            public Glyph[] glyphs;
            public Two[] pairs;
            public Word[] words;

            Word[] byHash;
            Dictionary<int, Glyph> byLetter;
            Dictionary<int, float> byPair;

            public Glyph Find(int letter)
            {
                if (byLetter == null)
                {
                    var made = new Dictionary<int, Glyph>(glyphs.Length);
                    foreach (var g in glyphs) made[g.c] = g;
                    byLetter = made;
                }
                return byLetter.TryGetValue(letter, out var found) ? found : null;
            }

            /// <summary>The word that stands in `text` from `from` to before `to`, or null. Makes no memory.</summary>
            public Word FindWord(string text, int from, int to)
            {
                if (words == null || words.Length == 0) return null;
                if (byHash == null)
                {
                    int size = 16;
                    while (size < words.Length * 2) size *= 2;
                    var made = new Word[size];
                    foreach (var w in words)
                    {
                        int at = Hash(w.t, 0, w.t.Length) & size - 1;
                        while (made[at] != null) at = at + 1 & size - 1;
                        made[at] = w;
                    }
                    byHash = made;
                }
                for (int at = Hash(text, from, to) & byHash.Length - 1; byHash[at] != null; at = at + 1 & byHash.Length - 1)
                    if (byHash[at].t.Length == to - from && string.CompareOrdinal(byHash[at].t, 0, text, from, to - from) == 0) return byHash[at];
                return null;
            }

            static int Hash(string s, int from, int to)
            {
                int h = 17;
                for (int i = from; i < to; i++) h = unchecked(h * 31 + s[i]);
                return h ^ h >> 11;
            }

            public float Pair(int a, int b)
            {
                if (a == 0) return 0f;
                if (byPair == null)
                {
                    byPair = new Dictionary<int, float>(pairs.Length);
                    foreach (var p in pairs) byPair[p.a << 16 | p.b] = p.k;
                }
                return byPair.TryGetValue(a << 16 | b, out float k) ? k : 0f;
            }
        }

        [Serializable]
        public sealed class Icon
        {
            public string name;
            public int x, y, w, h;
            public float iw, ih;
        }

        public int w, h;
        public float spread;
        public Spot full;
        public Face[] faces;
        public Icon[] icons;

        Dictionary<string, Icon> byName;

        public Icon IconOf(string name)
        {
            if (byName == null)
            {
                byName = new Dictionary<string, Icon>(icons.Length);
                foreach (var i in icons) byName[i.name] = i;
            }
            return byName[name];
        }
    }
}
