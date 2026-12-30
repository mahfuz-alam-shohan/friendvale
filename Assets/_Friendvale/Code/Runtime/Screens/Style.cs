using UnityEngine;

namespace Friendvale
{
    /// <summary>The look "Open air": white and one sun yellow on the town, white sheets cut along the logo's V for everything with more to read.</summary>
    static class Style
    {
        public static readonly Color32 White = new Color32(255, 255, 255, 255), Paper = new Color32(251, 252, 250, 255), Mist = new Color32(232, 238, 233, 255),
            Ink = new Color32(16, 36, 29, 255), Sun = new Color32(255, 208, 58, 255), Green = new Color32(27, 107, 74, 255), Grey = new Color32(93, 111, 103, 255),
            Line = new Color32(201, 212, 206, 255), Friend = new Color32(29, 127, 92, 255), Hurt = new Color32(232, 74, 58, 255);

        /// <summary>
        /// A dark see-through colour. Phones mix colours by light, in which half a cover still looks bright, so covers are
        /// worked out to look as they did in the approved pictures.
        /// </summary>
        public static Color32 Dark(float cover) => new Color32(12, 34, 27, (byte)(255f * (1f - Mathf.Pow(1f - Mathf.Clamp01(cover), 2.2f))));

        public static Color32 Mix(Color32 a, Color32 b, float t) => new Color32(Part(a.r, b.r, t), Part(a.g, b.g, t), Part(a.b, b.b, t), Part(a.a, b.a, t));
        static byte Part(byte a, byte b, float t) => (byte)(a + (b - a) * Mathf.Clamp01(t));

        public static float Soft(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        /// <summary>Quick at first, then settling.</summary>
        public static float Settle(float t) { t = 1f - Mathf.Clamp01(t); return 1f - t * t * t; }

        /// <summary>Space at the sides, clear of round corners and the camera hole.</summary>
        public const float Side = 176f;
    }
}
