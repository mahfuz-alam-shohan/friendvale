using System;
using System.Collections.Generic;
using Friendvale.People;

namespace Friendvale
{
    /// <summary>
    /// What hangs in the clothes screen: faces, and the tops and trousers that go with the face that is worn, each with its own
    /// picture. The game and the pictures of the screens use the same one, so what the tests check is what players see.
    /// </summary>
    public sealed class Closet
    {
        public const int Faces = 0, Tops = 1, Trousers = 2;

        [Serializable] sealed class Pictures { public Spot[] pictures; }
        /// <summary>Where one picture is on the sheet, 0 to 1 from its upper left.</summary>
        [Serializable] public sealed class Spot { public string id; public float u0, v0, u1, v1; }

        readonly Catalog catalog;
        readonly Dictionary<string, Spot> spots = new Dictionary<string, Spot>();
        Catalog.Item[] tops, bottoms;
        string head;

        public Look Worn { get; private set; }

        public Closet(Catalog catalog, string pictures)
        {
            this.catalog = catalog;
            foreach (var p in UnityEngine.JsonUtility.FromJson<Pictures>(pictures).pictures) spots.Add(p.id, p);
        }

        /// <summary>Starts from what somebody wears.</summary>
        public void Open(Look look)
        {
            Worn = catalog.Fit(look);
            Sort();
        }

        static bool Goes(Catalog.Item with, Catalog.Item thing) => with?.goesWith == null || with.goesWith.Length == 0 || Array.IndexOf(with.goesWith, thing.id) >= 0;

        void Sort()
        {
            string now = Worn.Sex + Worn.Head;
            if (head == now) return;
            // What goes with this head: some hair covers more than a jacket leaves free.
            head = now;
            var wears = Catalog.Find(catalog.heads, Worn.Head, Worn.Sex);
            tops = Array.FindAll(catalog.tops, t => t.sex == Worn.Sex && Goes(wears, t));
            bottoms = Array.FindAll(catalog.bottoms, b => b.sex == Worn.Sex && Array.Exists(tops, t => Goes(t, b)));
        }

        public Catalog.Item[] Things(int kind) => kind == Faces ? catalog.heads : kind == Tops ? tops : bottoms;

        public int Chosen(int kind)
        {
            var things = Things(kind);
            string id = kind == Faces ? Worn.Head : kind == Tops ? Worn.Top : Worn.Bottom;
            for (int i = 0; i < things.Length; i++) if (things[i].id == id && things[i].sex == Worn.Sex) return i;
            return -1;
        }

        public Look Choose(int kind, int which)
        {
            var look = Worn;
            var thing = Things(kind)[which];
            if (kind == Faces) { look.Head = thing.id; look.Sex = thing.sex; }
            else if (kind == Tops) look.Top = thing.id;
            else
            {
                // Trousers that don't go with a long shirt: the shirt changes, not what was just picked.
                look.Bottom = thing.id;
                if (!Goes(Array.Find(tops, t => t.id == look.Top), thing)) look.Top = Array.Find(tops, t => Goes(t, thing)).id;
            }
            Worn = catalog.Fit(look);
            Sort();
            return Worn;
        }

        /// <summary>The name of a thing's picture: faces by their own name, clothes with whose body they fit, because some names come twice.</summary>
        public static string PictureName(int kind, Catalog.Item thing) => kind == Faces ? thing.id : thing.id + "_" + thing.sex;

        public Spot Picture(int kind, int which) => spots.TryGetValue(PictureName(kind, Things(kind)[which]), out var spot) ? spot : null;
    }
}
