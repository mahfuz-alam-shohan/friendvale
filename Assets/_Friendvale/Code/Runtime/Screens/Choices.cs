using UnityEngine;

namespace Friendvale
{
    /// <summary>What the player chose in the settings, kept on the phone.</summary>
    public static class Choices
    {
        const string NameKey = "player.name", QualityKey = "set.picture", FramesKey = "set.frames", LookKey = "set.look", SoundKey = "set.sound", MusicKey = "set.music", CameraKey = "set.camera", LanguageKey = "set.language";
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

        /// <summary>How loud the music is, 0 to 1, whatever the other sounds are.</summary>
        public static float Music
        {
            get => music ??= PlayerPrefs.GetFloat(MusicKey, 1f);
            set { music = value; PlayerPrefs.SetFloat(MusicKey, value); }
        }
        static float? music;

        /// <summary>How far the camera stays behind the player: 0 near, 0.5 usual, 1 far.</summary>
        public static float Camera
        {
            get => camera ??= Mathf.Clamp01(PlayerPrefs.GetFloat(CameraKey, 0.5f));
            set { camera = Mathf.Clamp01(value); PlayerPrefs.SetFloat(CameraKey, camera.Value); }
        }
        static float? camera;

        public const float NearCamera = 3f, UsualCamera = 6.5f, FarCamera = 11f;
        /// <summary>The same in metres on foot.</summary>
        public static float CameraMetres { get { float v = Camera; return v < 0.5f ? Mathf.Lerp(NearCamera, UsualCamera, v * 2f) : Mathf.Lerp(UsualCamera, FarCamera, v * 2f - 1f); } }

        /// <summary>Two fingers moved apart or together: `times` as far apart brings the camera that much nearer.</summary>
        public static void PinchCamera(float times)
        {
            if (!(times > 0.01f)) return;
            float m = Mathf.Clamp(CameraMetres / times, NearCamera, FarCamera);
            Camera = m < UsualCamera ? 0.5f * (m - NearCamera) / (UsualCamera - NearCamera) : 0.5f + 0.5f * (m - UsualCamera) / (FarCamera - UsualCamera);
        }

        /// <summary>How many times the usual speed a swipe turns the view.</summary>
        public static float LookTimes { get { float v = Look; return v < 0.5f ? Mathf.Lerp(0.4f, 1f, v * 2f) : Mathf.Lerp(1f, 2.2f, v * 2f - 1f); } }

        /// <summary>The language of everything said and written (Language). English until something else is chosen, while not every word is there in both.</summary>
        public static int Tongue
        {
            get => Language.Now;
            set { Language.Now = value; PlayerPrefs.SetInt(LanguageKey, value); PlayerPrefs.Save(); }
        }

        public static void Apply()
        {
            Language.Now = Mathf.Clamp(PlayerPrefs.GetInt(LanguageKey, Language.English), 0, 1);
            if (PlayerPrefs.HasKey(QualityKey)) QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt(QualityKey), 0, QualitySettings.names.Length - 1), true);
            if (PlayerPrefs.HasKey(FramesKey)) Application.targetFrameRate = PlayerPrefs.GetInt(FramesKey) >= 60 ? 60 : 30;
        }
    }
}
