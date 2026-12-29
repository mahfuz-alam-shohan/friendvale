using System;
using System.Collections.Generic;

namespace Friendvale.People
{
    /// <summary>
    /// Everything people can be made of, read from Art/People/Resources/People/people.json. A new head, hairstyle or
    /// piece of clothing is a new line there with its files beside it; no code changes. Written by tools/people/parts.py.
    /// </summary>
    [Serializable]
    public sealed class Catalog
    {
        [Serializable]
        public sealed class BoneLine { public string name; public int parent; }

        [Serializable]
        public sealed class RestLine { public string sex; public float[] places; }

        /// <summary>A head with its hair, a top or a bottom.</summary>
        [Serializable]
        public sealed class Item
        {
            public string id, sex, source, sheet;
            public bool hair;
            /// <summary>The skin's colour (linear), so hands and arms can take on the head's.</summary>
            public float[] tone;
            /// <summary>Tops: how low the hem hangs in 32 directions, and how much room there is inside at 10 heights.</summary>
            public float[] hem, room;
            /// <summary>For each lighter version: how far (m) it strays from the full one.</summary>
            public float[] errors;
            /// <summary>When not empty: only these fit with it (a long shirt with its own trousers).</summary>
            public string[] goesWith;
        }

        public BoneLine[] bones;
        public RestLine[] rest;
        public Item[] heads, tops, bottoms;

        public static Item Find(Item[] list, string id, string sex)
        {
            foreach (var i in list) if (i.id == id && i.sex == sex) return i;
            return null;
        }

        public Skeleton MakeSkeleton(string sex)
        {
            var parents = new int[bones.Length];
            for (int i = 0; i < parents.Length; i++) parents[i] = bones[i].parent;
            foreach (var r in rest)
            {
                if (r.sex != sex) continue;
                var places = new Vec[parents.Length];
                for (int i = 0; i < places.Length; i++) places[i] = new Vec(r.places[i * 3], r.places[i * 3 + 1], r.places[i * 3 + 2]);
                return new Skeleton(parents, places);
            }
            throw new ArgumentException("No body of kind " + sex);
        }

        /// <summary>The nearest look that can really be worn: unknown names fall back to the first of the list, and things that only fit together stay together.</summary>
        public Look Fit(Look wish)
        {
            var look = wish;
            if (look.Sex != "m" && look.Sex != "f") look.Sex = "f";
            var head = Find(heads, look.Head, look.Sex) ?? First(heads, look.Sex);
            look.Head = head.id;
            var top = Find(tops, look.Top, look.Sex) ?? First(tops, look.Sex);
            if (!Allows(head.goesWith, top.id)) top = Find(tops, head.goesWith[0], look.Sex);
            look.Top = top.id;
            var bottom = Find(bottoms, look.Bottom, look.Sex) ?? First(bottoms, look.Sex);
            if (!Allows(top.goesWith, bottom.id)) bottom = Find(bottoms, top.goesWith[0], look.Sex);
            look.Bottom = bottom.id;
            return look;
        }

        /// <summary>Everybody gets a look of their own from a number, the same on every phone.</summary>
        public Look FromNumber(int number)
        {
            uint n = (uint)number * 2654435761u;
            string sex = (number & 1) == 0 ? "m" : "f";
            return Fit(new Look { Sex = sex, Head = Pick(heads, sex, (uint)(number >> 1)), Top = Pick(tops, sex, n >> 8), Bottom = Pick(bottoms, sex, n >> 17) });
        }

        static string Pick(Item[] list, string sex, uint n)
        {
            var mine = new List<string>();
            foreach (var i in list) if (i.sex == sex) mine.Add(i.id);
            return mine[(int)(n % (uint)mine.Count)];
        }

        static Item First(Item[] list, string sex)
        {
            foreach (var i in list) if (i.sex == sex) return i;
            throw new InvalidOperationException("The catalog is empty for " + sex);
        }

        static bool Allows(string[] only, string id) => only == null || only.Length == 0 || Array.IndexOf(only, id) >= 0;
    }

    /// <summary>What one person looks like. Small enough to save and to send.</summary>
    [Serializable]
    public struct Look : IEquatable<Look>
    {
        public string Sex, Head, Top, Bottom;

        public Look(string sex, string head, string top, string bottom) { Sex = sex; Head = head; Top = top; Bottom = bottom; }
        public bool Equals(Look o) => Sex == o.Sex && Head == o.Head && Top == o.Top && Bottom == o.Bottom;
        public override bool Equals(object o) => o is Look l && Equals(l);
        public override int GetHashCode() => ToString().GetHashCode();
        public override string ToString() => $"{Sex}/{Head}/{Top}/{Bottom}";

        public static Look Read(string text)
        {
            var p = (text ?? "").Split('/');
            return p.Length == 4 ? new Look(p[0], p[1], p[2], p[3]) : default;
        }
    }
}
