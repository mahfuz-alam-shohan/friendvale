using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Friendvale.Sound;
using Friendvale.Townsfolk;
using Friendvale.World;
using Friendvale.World.Map;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// A short film of the running game: people in the square act by themselves; only who stands where and that two of them fall out is
    /// set. Pictures "film/0000.jpg" and "film/sound.txt" with all that the game's own sound code asks for; tools/sound/film.py mixes
    /// that, since the build server has no loudspeaker. Started by the test StreetFilmTest when FRIENDVALE_FILM is 1.
    /// </summary>
    public static class StreetFilm
    {
        const int Rate = 30, Wide = 960, High = 540;
        const float Quarrels = 7.5f, Lasts = 25f;

        /// <summary>late: runs what it is given at the very end of every frame, when everything has moved and is ready to be drawn.</summary>
        public static IEnumerator Run(GameObject player, Action<Action> late)
        {
            var c = CultureInfo.InvariantCulture;
            string folder = Path.Combine(ProjectSetup.OutputDir, "film");
            Directory.CreateDirectory(folder);
            var crowd = Crowd.Current;
            var walks = player.GetComponent<PlayerController>();
            var cam = walks.cameraTransform.GetComponent<Camera>();
            var mood = Object.FindFirstObjectByType<SkyMood>();
            var sun = RenderSettings.sun;
            sun.shadows = LightShadows.None;        // the build server can't draw them; SunPictures works them out
            QualitySettings.SetQualityLevel(1, true);
            var square = MapLayout.Current.town.square;
            var middle = new Vector3(square.x, 0f, square.z - square.depth * 0.5f + 13f);
            middle.y = MapLayout.HeightAt(middle.x, middle.z);
            Vector3 On(float x, float y, float z) => middle + new Vector3(x, y, z);

            // The player stands behind the camera; people know they are there.
            var feet = player.GetComponent<CharacterController>();
            feet.enabled = false;
            player.transform.position = On(1.2f, 0.15f, -7.5f);
            feet.enabled = true;
            walks.HasCamera = false;
            void Eye(float t)
            {
                // Slowly closer; a little to the side when the first fist flies.
                float near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 9f, t)), round = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 14f, t));
                cam.fieldOfView = 46f;
                cam.nearClipPlane = 0.15f;
                cam.transform.position = On(0.5f + 0.7f * round, 1.65f, Mathf.Lerp(-5.6f, -4.3f, near));
                cam.transform.LookAt(On(0.05f, 1.02f, 0f));
            }
            Eye(0f);
            crowd.Clear();
            yield return null;
            Object.FindFirstObjectByType<GrassField>().FillNow(cam.transform.position);
            for (int i = 0; i < 90; i++) yield return null;
            Object.FindFirstObjectByType<TownFar>().LookAll(cam.transform.position);

            Citizen One(float x, float z, int number, float turn)
            {
                var p = On(x, 0f, z);
                var one = crowd.Put(p, crowd.Map.Nearest(p), number, turn);
                if (one == null) Debug.LogError($"[Friendvale] No room for the film at {x}, {z}.");
                return one;
            }
            crowd.Begin(21);
            Citizen a = One(-0.75f, 0.1f, 3, 90f), b = One(0.75f, 0.1f, 8, 270f), d = One(-2.3f, 3.2f, 14, 120f), e = One(-1.1f, 3.8f, 27, 250f), f = One(3.4f, 4.5f, 35, 200f), g = One(5.5f, 1.8f, 41, 270f);
            var all = new List<Citizen> { a, b, d, e, f, g };
            if (all.Contains(null)) yield break;
            for (float t = 0f; t < 60f && all.Exists(p => !p.Body.Dressed); t += Time.unscaledDeltaTime) yield return null;
            a.Hot = b.Hot = 0.95f; a.Brave = 0.95f; b.Brave = 0.9f; b.Health = 0.62f; d.Kind = 0.9f; d.Brave = 0.35f; e.Brave = 0.15f; f.Brave = 0.2f;

            var log = new StringBuilder();
            var stage = new GameObject("Sound of the film").AddComponent<SoundStage>();
            stage.enabled = false;      // stepped here, by the film's own time
            int picture = -1;
            string Name(AudioClip clip)
            {
                string path = AssetDatabase.GetAssetPath(clip);
                int at = path.IndexOf("Resources/", StringComparison.Ordinal);
                return at < 0 ? clip.name : Path.ChangeExtension(path.Substring(at + 10), null);
            }
            SoundStage.Started = (s, clip, loud) => log.AppendFormat(c, "start;{0};{1};{2};{3:0.0000};{4:0.000};{5:0.000}\n", Mathf.Max(0, picture), Array.IndexOf(stage.GetComponents<AudioSource>(), s), Name(clip), loud * s.volume, s.panStereo, s.pitch);
            Time.captureFramerate = Rate;
            SunPictures.Begin(cam, Object.FindFirstObjectByType<TreeField>(), Object.FindFirstObjectByType<GrassField>(), Object.FindFirstObjectByType<TownFar>());
            mood.SetTime(TimeOfDay.Noon, true);
            a.Chats(b);
            d.Chats(e);
            var did = new HashSet<string>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            string wrong = null;
            bool quarrelled = false;
            try
            {
                late(() =>
                {
                    if (picture < 0 || wrong != null) return;
                    try
                    {
                        stage.Step(1f / Rate, false);
                        var voices = stage.GetComponents<AudioSource>();
                        for (int v = 0; v < voices.Length; v++)
                            if (voices[v].volume > 0f && voices[v].clip != null)
                                log.AppendFormat(c, "voice;{0};{1};{2};{3:0.0000};{4:0.000};{5:0.000}\n", picture, v, Name(voices[v].clip), voices[v].volume, voices[v].panStereo, voices[v].pitch);
                        var tex = SunPictures.Draw(Wide, High, cam.transform.position, true);
                        File.WriteAllBytes(Path.Combine(folder, $"{picture:0000}.jpg"), tex.EncodeToJPG(92));
                        Object.DestroyImmediate(tex);
                    }
                    catch (Exception x) { wrong = x.ToString(); }
                });
                for (picture = 0; picture < Lasts * Rate && wrong == null; picture++)
                {
                    float t = picture / (float)Rate;
                    Eye(t);
                    if (!quarrelled && t > Quarrels && a.Does == Citizen.Doing.Chat && b.Does == Citizen.Doing.Chat) { quarrelled = true; a.Quarrel(b); }
                    foreach (var p in all) if (p != null) did.Add($"{all.IndexOf(p)}{p.Does}");
                    yield return null;
                }
            }
            finally
            {
                late(null);
                Time.captureFramerate = 0;
                SoundStage.Started = null;
                SunPictures.End();
                File.WriteAllText(Path.Combine(folder, "sound.txt"), log.ToString());
                Object.Destroy(stage.gameObject);
                walks.HasCamera = true;
            }
            if (wrong != null) Debug.LogError("[Friendvale] The film stopped: " + wrong);
            Debug.Log($"[Friendvale] Film: {picture} pictures in {watch.Elapsed.TotalSeconds:0} s, words {crowd.Words}, blows {crowd.Blows}, deaths {crowd.Deaths}; {string.Join(" ", did)}.");
        }
    }
}
