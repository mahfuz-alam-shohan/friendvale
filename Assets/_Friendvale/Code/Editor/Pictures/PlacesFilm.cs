using System.Globalization;
using System.IO;
using System.Text;
using Friendvale.Sound;
using Friendvale.World;
using Friendvale.World.Map;
using UnityEditor;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// A slow walk through the places that cost the phone most: homes, square, village and oak wood, with their own sounds. For work that must
    /// not change the picture. Started like the film of people ("film" on the Unity check) while `Wanted` is true.
    /// </summary>
    static class PlacesFilm
    {
        internal static readonly bool Wanted = true;

        const float Each = 1f / 30f, Seconds = 5f, Pace = 1.2f;
        const int W = 1280, H = 720;
        static readonly int WindId = Shader.PropertyToID("_FvWindClock");

        static Camera cam;
        static TownFar town;
        static SoundStage stage;
        static readonly StringBuilder log = new StringBuilder();
        static int picture;
        static bool quiet;

        /// <summary>Films, then ends the editor: nothing else of this run is wanted.</summary>
        internal static void Take()
        {
            int code = 1;
            try
            {
                Film();
                code = picture > 0 ? 0 : 1;
                Debug.Log($"[Friendvale] Film of places: {picture} pictures.");
            }
            catch (System.Exception e) { Debug.LogError("[Friendvale] No film of places: " + e); }
            EditorApplication.Exit(code);
        }

        static void Film()
        {
            var map = MapLayout.Current;
            cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            town = Object.FindAnyObjectByType<TownFar>();
            RenderSettings.sun.shadows = LightShadows.None;     // SunPictures works them out
            Object.FindAnyObjectByType<FarWorld>().Refresh();
            town.Take(Object.FindObjectsByType<TownBlock>(FindObjectsSortMode.None));
            QualitySettings.SetQualityLevel(1, true);
            Physics.SyncTransforms();
            Random.InitState(11);
            var c = CultureInfo.InvariantCulture;
            stage = new GameObject("Sound of the film") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<SoundStage>();
            Deck.AtOnce = true;
            SoundStage.Started = (s, clip, loud) =>
            {
                if (!quiet) log.AppendFormat(c, "start;{0};{1};{2};{3:0.0000};{4:0.000};{5:0.000}\n", picture, System.Array.IndexOf(stage.GetComponents<AudioSource>(), s), clip.name, loud * s.volume, s.panStereo, s.pitch);
            };
            cam.fieldOfView = 58f;
            cam.nearClipPlane = 0.15f;
            SunPictures.Begin(cam, Object.FindAnyObjectByType<TreeField>(), Object.FindAnyObjectByType<GrassField>(), town);
            stage.Open();
            Object.FindAnyObjectByType<SkyMood>().SetTime(TimeOfDay.Noon, true);

            Walk(new Vector3(890f, 1.7f, 1155f), new Vector3(1000f, 2f, 1166f));
            Walk(new Vector3(1024f, 1.7f, 982f), new Vector3(1024f, 4f, 1040f));
            foreach (var v in map.villages)
                if (v.built) { Walk(new Vector3(v.x - 16f, 1.7f, v.z - 13f), new Vector3(v.x + 14f, 2.5f, v.z + 26f)); break; }
            foreach (var w in map.lands)
                if (w.kind == "oakwood") { Walk(new Vector3(w.x, 1.7f, w.z), new Vector3(w.x + 24f, 2.4f, w.z + 28f)); break; }
            File.WriteAllText(Path.Combine(ProjectSetup.OutputDir, "film-sound.txt"), log.ToString());
        }

        /// <summary>Ahead at a stroll; heights are above the ground.</summary>
        static void Walk(Vector3 from, Vector3 to)
        {
            to.y += MapLayout.HeightAt(to.x, to.z);
            var ahead = to - from;
            ahead.y = 0f;
            ahead.Normalize();
            void Stand(float t)
            {
                var at = from + ahead * (Pace * t);
                at.y = MapLayout.HeightAt(at.x, at.z) + from.y + Mathf.Sin(t * 6.9f) * 0.012f;
                cam.transform.position = at;
                cam.transform.LookAt(to);
            }
            Stand(0f);
            town.LookAll(cam.transform.position);
            // The sounds of the place before have faded by the time the picture comes.
            quiet = true;
            for (int i = 0; i < 450; i++) stage.Step(Each, false);
            quiet = false;
            Object.DestroyImmediate(SunPictures.Draw(W, H, cam.transform.position));     // the first drawing warms up
            for (int f = 0; f < Mathf.RoundToInt(Seconds / Each); f++) { Stand(f * Each); Shoot(); }
        }

        static void Shoot()
        {
            // The wind goes by the film's time, not by how long a picture takes to draw.
            Shader.SetGlobalVector(WindId, new Vector4(picture * Each, 1f, 0f, 0f));
            stage.Step(Each, false);
            var voices = stage.GetComponents<AudioSource>();
            for (int v = 0; v < voices.Length; v++)
                if (voices[v].volume > 0f && voices[v].clip != null)
                    log.AppendFormat(CultureInfo.InvariantCulture, "voice;{0};{1};{2};{3:0.0000};{4:0.000};{5:0.000}\n", picture, v, voices[v].clip.name, voices[v].volume, voices[v].panStereo, voices[v].pitch);
            var tex = SunPictures.Draw(W, H, cam.transform.position);
            File.WriteAllBytes(Path.Combine(ProjectSetup.OutputDir, $"film-{picture:0000}.jpg"), tex.EncodeToJPG(95));
            Object.DestroyImmediate(tex);
            picture++;
        }
    }
}
