using UnityEngine;

namespace Friendvale
{
    /// <summary>What the player chose in the settings, kept on the phone.</summary>
    public static class Choices
    {
        const string NameKey = "player.name", QualityKey = "set.picture", FramesKey = "set.frames", LookKey = "set.look", SoundKey = "set.sound";
        public const int LongestName = 14;

        public static string Name
        {
            get => PlayerPrefs.GetString(NameKey, "");
            set { PlayerPrefs.SetString(NameKey, value); PlayerPrefs.Save(); }
        }

        public static int Quality
        {
            get => QualitySettings.GetQualityLevel();
            set { QualitySettings.SetQualityLevel(value, true); PlayerPrefs.SetInt(QualityKey, value); PlayerPrefs.Save(); }
        }

        public static int Frames
        {
            get => Application.targetFrameRate;
            set { Application.targetFrameRate = value; PlayerPrefs.SetInt(FramesKey, value); PlayerPrefs.Save(); }
        }

        /// <summary>0 slow, 0.5 usual, 1 quick.</summary>
        public static float Look
        {
            get => PlayerPrefs.GetFloat(LookKey, 0.5f);
            set => PlayerPrefs.SetFloat(LookKey, value);
        }

        /// <summary>How loud the game is, 0 to 1.</summary>
        public static float Sound
        {
            get => sound ??= PlayerPrefs.GetFloat(SoundKey, 1f);
            set { sound = value; PlayerPrefs.SetFloat(SoundKey, value); }
        }
        static float? sound;

        /// <summary>How many times the usual speed a swipe turns the view.</summary>
        public static float LookTimes { get { float v = Look; return v < 0.5f ? Mathf.Lerp(0.4f, 1f, v * 2f) : Mathf.Lerp(1f, 2.2f, v * 2f - 1f); } }

        public static void Apply()
        {
            if (PlayerPrefs.HasKey(QualityKey)) QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt(QualityKey), 0, QualitySettings.names.Length - 1), true);
            if (PlayerPrefs.HasKey(FramesKey)) Application.targetFrameRate = PlayerPrefs.GetInt(FramesKey) >= 60 ? 60 : 30;
        }
    }
}
