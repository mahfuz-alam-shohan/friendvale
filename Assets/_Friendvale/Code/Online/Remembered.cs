using System;
using System.IO;
using UnityEngine;

namespace Friendvale.Online
{
    /// <summary>What this phone remembers about playing online: its secret, and the world the player was in.</summary>
    static class Remembered
    {
        const string KeyName = "online.key", WorldName = "online.world", WhenName = "online.when";

        /// <summary>Phones may end the app while it is out of sight, for example while the code is sent to a friend. Coming back
        /// within this time brings the player back into the same world.</summary>
        static readonly TimeSpan ComeBackWithin = TimeSpan.FromMinutes(30);

        /// <summary>
        /// This phone's secret, made once. The server knows the player by it, so it is never shown or logged.
        /// Accounts will take its place later.
        ///
        /// On Android it is kept where backups don't look. A new phone gets a copy of the old one's settings, and with the
        /// same secret on both, the server would take two phones for one player and send one of them away each time.
        /// </summary>
        public static byte[] Key()
        {
            string file = File();
            string text = null;
            try
            {
                if (file == null) text = PlayerPrefs.GetString(KeyName, "");
                else if (System.IO.File.Exists(file)) text = System.IO.File.ReadAllText(file);
                var saved = Convert.FromBase64String(text ?? "");
                if (saved.Length == Wire.KeyBytes) return saved;
            }
            catch (Exception e) when (e is FormatException || e is IOException || e is UnauthorizedAccessException)
            {
                // broken: make a new one
            }
            var key = new byte[Wire.KeyBytes];
            using (var random = System.Security.Cryptography.RandomNumberGenerator.Create()) random.GetBytes(key);
            text = Convert.ToBase64String(key);
            try
            {
                if (file != null)
                {
                    System.IO.File.WriteAllText(file, text);
                    PlayerPrefs.DeleteKey(KeyName);
                    return key;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Friendvale] Online: this phone can't keep who it is: " + e.GetType().Name);
                return key;
            }
            PlayerPrefs.SetString(KeyName, text);
            PlayerPrefs.Save();
            return key;
        }

        /// <summary>Where the secret is kept, or null for the ordinary settings.</summary>
        static string File()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var folder = activity.Call<AndroidJavaObject>("getNoBackupFilesDir");
                return Path.Combine(folder.Call<string>("getAbsolutePath"), KeyName);
            }
            catch (Exception)
            {
                return null;
            }
#else
            return null;
#endif
        }

        /// <summary>The player is in this world now.</summary>
        public static void World(string code)
        {
            PlayerPrefs.SetString(WorldName, code);
            PlayerPrefs.SetString(WhenName, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString());
            PlayerPrefs.Save();
        }

        /// <summary>The player left, or can't go there again.</summary>
        public static void NoWorld()
        {
            if (!PlayerPrefs.HasKey(WorldName)) return;
            PlayerPrefs.DeleteKey(WorldName);
            PlayerPrefs.DeleteKey(WhenName);
            PlayerPrefs.Save();
        }

        /// <summary>The world to come back to after the app was ended, or nothing.</summary>
        public static string WorldToComeBackTo()
        {
            string code = PlayerPrefs.GetString(WorldName, "");
            if (code.Length == 0) return "";
            long.TryParse(PlayerPrefs.GetString(WhenName, "0"), out long when);
            long ago = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - when;
            return ago >= 0 && ago <= ComeBackWithin.TotalSeconds ? code : "";
        }
    }
}
