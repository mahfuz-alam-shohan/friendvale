using UnityEngine;

namespace Friendvale
{
    public enum Noise { Water, Brush, Motor, Fire }

    /// <summary>What hums, splashes and crackles in the world this frame. Whoever does it says so each frame; the sound's side listens (Sound/PlaceSound) and neither knows the other.</summary>
    public static class Noises
    {
        public static readonly float[] Loud = new float[4];
        public static readonly Vector3[] At = new Vector3[4];
        /// <summary>One short sound at a place: a clip's name and how loud.</summary>
        public static event System.Action<string, Vector3, float> Once;

        /// <summary>The loudest of a kind is the one that is heard.</summary>
        public static void Make(Noise kind, Vector3 at, float loud)
        {
            if (loud <= Loud[(int)kind]) return;
            Loud[(int)kind] = loud; At[(int)kind] = at;
        }

        public static void Say(string clip, Vector3 at, float loud) => Once?.Invoke(clip, at, loud);
    }
}
