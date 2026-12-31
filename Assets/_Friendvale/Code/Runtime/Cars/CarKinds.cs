using System;
using UnityEngine;

namespace Friendvale.Cars
{
    /// <summary>One kind of car, from Resources/Cars/kinds.json. Places are metres from the middle of the car on the ground: x right, y up, z forward.</summary>
    [Serializable]
    public sealed class CarKind
    {
        public string id, name, file;
        /// <summary>Its usual paint, one of the finishes.</summary>
        public string finish;
        public float topSpeed = 38f, pull = 3.6f, brake = 9f;    // m/s and m/s²
        /// <summary>Metres on a full tank. Shorter than life, or nobody would ever see a pump.</summary>
        public float range = 30000f;
        /// <summary>It is charged, not filled.</summary>
        public bool electric;
        public string[] colours;
        /// <summary>What it is like to drive.</summary>
        public CarSetup drive;
        /// <summary>Where the hips go, the driver first.</summary>
        public Vector3[] seats;
        /// <summary>For each seat: how far its backrest leans (radians) and how low the roof is.</summary>
        public float[] leans, roofs;

        public Color Colour(int i)
        {
            ColorUtility.TryParseHtmlString(colours[((i % colours.Length) + colours.Length) % colours.Length], out var c);
            return c;
        }
    }

    /// <summary>A kind of paint, from the same file. Matt: a wide soft sheen that mirrors nothing. The smoother, the more of the street it shows.</summary>
    [Serializable]
    public sealed class CarFinish
    {
        public string id;
        /// <summary>0 to 1: how smooth, and how much metal is in the paint.</summary>
        public float smooth = 0.36f, flakes;
    }

    /// <summary>How many metres make a clean car as dusty as it gets, by what it drives on.</summary>
    [Serializable]
    public sealed class CarDusting { public float road = 14000f, earth = 2500f, grass = 1300f; }

    [Serializable]
    public sealed class CarKinds
    {
        public CarKind[] kinds;
        public CarFinish[] finishes;
        /// <summary>The garage's paints, as #RRGGBB.</summary>
        public string[] paints;
        public CarDusting dusting;
        static CarKinds all;

        static CarKinds File => all ??= JsonUtility.FromJson<CarKinds>(Resources.Load<TextAsset>("Cars/kinds").text);
        public static CarKind[] All => File.kinds;
        public static CarFinish[] Finishes => File.finishes;
        public static string[] Paints => File.paints;
        public static Color32 Paint(int i) => ColorUtility.TryParseHtmlString(File.paints[i], out var c) ? c : Color.gray;
        public static CarDusting Dusting => File.dusting ??= new CarDusting();

        /// <summary>A kind of paint by name; the first one when there is none of that name.</summary>
        public static CarFinish Finish(string id)
        {
            foreach (var f in Finishes) if (f.id == id) return f;
            return Finishes[0];
        }

        public static CarKind Find(string id)
        {
            foreach (var k in All) if (k.id == id) return k;
            throw new ArgumentException("No such kind of car: " + id);
        }
    }
}
