using System;
using UnityEngine;

namespace Friendvale.Cars
{
    /// <summary>One kind of car, from Resources/Cars/kinds.json. Places are metres from the middle of the car on the ground: x right, y up, z forward.</summary>
    [Serializable]
    public sealed class CarKind
    {
        public string id, name, file;
        public float topSpeed = 38f, pull = 3.6f, brake = 9f;    // m/s and m/s²
        public string[] colours;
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

    [Serializable]
    public sealed class CarKinds
    {
        public CarKind[] kinds;
        static CarKinds all;

        public static CarKind[] All => (all ??= JsonUtility.FromJson<CarKinds>(Resources.Load<TextAsset>("Cars/kinds").text)).kinds;

        public static CarKind Find(string id)
        {
            foreach (var k in All) if (k.id == id) return k;
            throw new ArgumentException("No such kind of car: " + id);
        }
    }
}
