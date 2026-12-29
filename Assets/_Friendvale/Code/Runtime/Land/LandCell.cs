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
