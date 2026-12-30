using System.Collections.Generic;
using UnityEngine;

namespace Friendvale
{
    /// <summary>One loaded cell's wild growth: what stands on every square metre (GrassField draws it near the player).</summary>
    public sealed class LandCell : MonoBehaviour
    {
        public const int Side = 128;
        public int cx, cz;
        /// <summary>One byte per square metre: 0 nothing, otherwise a picture of the ground sheet + 1.</summary>
        public byte[] growth;
        /// <summary>Uncut grass at the feet of fences, walls and kerbs, one number a tuft (see Tuft).</summary>
        public uint[] tufts;

        /// <summary>A tuft in one number: where in the cell (1/32 m), how far over the ground (2 cm steps) and how tall (0 to 15).</summary>
        public static uint Tuft(float x, float z, float up, int tall) =>
            (uint)Mathf.Clamp((int)(x * 32f), 0, 4095) | (uint)Mathf.Clamp((int)(z * 32f), 0, 4095) << 12 |
            (uint)Mathf.Clamp(Mathf.RoundToInt(up * 50f), 0, 15) << 24 | (uint)Mathf.Clamp(tall, 0, 15) << 28;

        static readonly Dictionary<int, LandCell> all = new Dictionary<int, LandCell>();
        /// <summary>Goes up whenever a cell comes or goes.</summary>
        public static int Version { get; private set; }

        static int Key(int x, int z) => z * 1000 + x;
        public static LandCell At(int x, int z) => all.TryGetValue(Key(x, z), out var c) ? c : null;

        public void Register() { all[Key(cx, cz)] = this; Version++; }

        void OnEnable() => Register();

        void OnDisable()
        {
            if (At(cx, cz) == this) all.Remove(Key(cx, cz));
            Version++;
        }
    }
}
