using System;
using System.Globalization;
using System.IO;
using System.Text;
using Friendvale.Sound;
using Friendvale.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Films what a player has on the phone at the petrol station, the car wash and the garage: the running game with its own camera, and the
    /// screens over it. Driven by the test PlacesFromTheStreetTests when FRIENDVALE_FILM is "places". Pictures go to "film/0000.jpg" and all that
    /// the game's own sound code asks for to "film/sound.txt"; tools/sound/film.py mixes that, since the build server has no loudspeaker.
    /// </summary>
    public static class ServiceFilm
    {
        const int Rate = 30, W = 1440, H = 648;       // as long as a phone is today

        static readonly StringBuilder log = new StringBuilder();
        static string folder;
        static Camera cam;
        static SoundStage stage;
        static RenderTexture whole;
        static int picture;
        static bool rolls, failed;
        static System.Diagnostics.Stopwatch watch;

        /// <summary>Before the game begins: the screens are laid out for a phone.</summary>
        public static void Phone() => Screens.Pretend = new Vector2Int(W, H);

        public static void Begin(GameObject player)
        {
            var c = CultureInfo.InvariantCulture;
            folder = Path.Combine(ProjectSetup.OutputDir, "film");
            Directory.CreateDirectory(folder);
            log.Clear();
            picture = 0; rolls = failed = false;
            watch = System.Diagnostics.Stopwatch.StartNew();
            cam = player.GetComponent<PlayerController>().cameraTransform.GetComponent<Camera>();
            RenderSettings.sun.shadows = LightShadows.None;        // the build server can't draw them; SunPictures works them out
            QualitySettings.SetQualityLevel(1, true);
            var mood = Object.FindFirstObjectByType<SkyMood>();
            mood.followWorldClock = false;      // drawing takes half an hour, and it would get dark meanwhile
            mood.SetTime(TimeOfDay.Noon, true);
            stage = new GameObject("Sound of the film").AddComponent<SoundStage>();
            stage.enabled = false;      // stepped here, by the film's own time
            SoundStage.Started = (s, clip, loud) =>
            {
                if (rolls) log.AppendFormat(c, "start;{0};{1};{2};{3:0.0000};{4:0.000};{5:0.000}\n", picture, Array.IndexOf(stage.GetComponents<AudioSource>(), s), Name(clip), loud * s.volume, s.panStereo, s.pitch);
            };
            whole = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            SunPictures.Begin(cam, Object.FindFirstObjectByType<TreeField>(), Object.FindFirstObjectByType<GrassField>(), Object.FindFirstObjectByType<TownFar>());
            Time.captureFramerate = Rate;
        }

        static string Name(AudioClip clip)
        {
            string path = AssetDatabase.GetAssetPath(clip);
            int at = path.IndexOf("Resources/", StringComparison.Ordinal);
            return at < 0 ? clip.name : Path.ChangeExtension(path.Substring(at + 10), null);
        }

        /// <summary>The camera runs, or what happens is left out.</summary>
        public static void Roll(bool on)
        {
            if (on && !rolls) Debug.Log($"[Friendvale] Film rolls at picture {picture}, {picture / (float)Rate:0.0} s, after {watch.Elapsed.TotalMinutes:0.0} min.");
            rolls = on;
        }

        /// <summary>After a jump across the town: grass and houses as they are here.</summary>
        public static void Settle()
        {
            Object.FindFirstObjectByType<GrassField>().FillNow(cam.transform.position);
            Object.FindFirstObjectByType<TownFar>().LookAll(cam.transform.position);
        }

        /// <summary>The camera is off between two pictures, so that nothing is drawn for a screen nobody sees.</summary>
        public static void Opens() { if (cam != null) cam.enabled = true; }

        public static void Picture()
        {
            if (failed || stage == null) return;
            try
            {
                stage.Step(1f / Rate, false);
                if (rolls)
                {
                    var c = CultureInfo.InvariantCulture;
                    var voices = stage.GetComponents<AudioSource>();
                    for (int v = 0; v < voices.Length; v++)
                        if (voices[v].volume > 0f && voices[v].clip != null)
                            log.AppendFormat(c, "voice;{0};{1};{2};{3:0.0000};{4:0.000};{5:0.000}\n", picture, v, Name(voices[v].clip), voices[v].volume, voices[v].panStereo, voices[v].pitch);
                    var tex = SunPictures.Draw(W, H, cam.transform.position, true);
                    Graphics.Blit(tex, whole);
                    Screens.Current.Paint(whole);
                    RenderTexture.active = whole;
                    tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(folder, $"{picture:0000}.jpg"), tex.EncodeToJPG(92));
                    Object.DestroyImmediate(tex);
                    picture++;
                    if (picture % 150 == 0) File.WriteAllText(Path.Combine(folder, "sound.txt"), log.ToString());      // a film that runs out of time has its sound too
                }
                cam.enabled = false;
            }
            catch (Exception e) { failed = true; Debug.LogError("[Friendvale] No film of places: " + e); }
        }

        public static void End()
        {
            Screens.Pretend = default;
            Time.captureFramerate = 0;
            SoundStage.Started = null;
            if (cam != null) cam.enabled = true;
            if (folder != null) File.WriteAllText(Path.Combine(folder, "sound.txt"), log.ToString());
            SunPictures.End();
            if (stage != null) Object.Destroy(stage.gameObject);
            if (whole != null) whole.Release();
            stage = null;
            Debug.Log($"[Friendvale] Film of places: {picture} pictures in {watch?.Elapsed.TotalMinutes ?? 0:0.0} min.");
        }
    }
}
