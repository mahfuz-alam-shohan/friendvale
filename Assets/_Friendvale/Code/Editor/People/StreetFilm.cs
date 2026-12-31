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
    /// A short film of the running game: first the player walks up to two people talking and bumps into one, seen as in play; then two others fall
    /// out. Who stands where, the player's steps and the quarrel are set, the rest people do by themselves. Pictures "film/0000.jpg" and "film/sound.txt" with all that the game's own sound code asks for; tools/sound/film.py mixes
    /// that, since the build server has no loudspeaker. Started by the test StreetFilmTest when FRIENDVALE_FILM is 1.
    /// </summary>
    public static class StreetFilm
    {
        const int Rate = 30, Wide = 960, High = 540;
        const float Walks = 10.5f, Quarrels = 4.5f, Lasts = 24f;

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

            var feet = player.GetComponent<CharacterController>();
            void Stand(float x, float z)
            {
                feet.enabled = false;
                player.transform.SetPositionAndRotation(On(x, 0.15f, z), Quaternion.identity);
                feet.enabled = true;
                walks.Face(0f);
            }
            float fov = cam.fieldOfView;
            void Eye(float t)
            {
                // Slowly closer; a little to the side when the first fist flies.
                float near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 6f, t)), round = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 11f, t));
                cam.fieldOfView = 46f;
                cam.nearClipPlane = 0.15f;
                cam.transform.position = On(0.5f + 0.7f * round, 1.65f, Mathf.Lerp(-5.6f, -4.3f, near));
                cam.transform.LookAt(On(0.05f, 1.02f, 0f));
            }
            Stand(-2f, -9.4f);
            walks.HasCamera = true;
            walks.Led = true;
            walks.LedMove = Vector2.zero;
            crowd.Clear();
            yield return null;
            Object.FindFirstObjectByType<GrassField>().FillNow(cam.transform.position);
            for (int i = 0; i < 90; i++) yield return null;
            Object.FindFirstObjectByType<TownFar>().LookAll(cam.transform.position);

            var all = new List<Citizen>();
            Citizen One(float x, float z, int number, float turn)
            {
                var p = On(x, 0f, z);
                var one = crowd.Put(p, crowd.Map.Nearest(p), number, turn);
                if (one == null) Debug.LogError($"[Friendvale] No room for the film at {x}, {z}.");
                else all.Add(one);
                return one;
            }
            IEnumerator Dress()
            {
                for (float t = 0f; t < 60f && all.Exists(p => !p.Body.Dressed); t += Time.unscaledDeltaTime) yield return null;
            }
            crowd.Begin(21);
            Citizen d = One(-1.95f, -3.2f, 14, 90f), e = One(-0.55f, -3.2f, 27, 270f), g = One(-3.3f, -4.6f, 41, 160f), f = One(2.6f, 1.5f, 35, 200f), a = One(0.9f, 4f, 3, 90f), b = One(2.3f, 4f, 8, 270f);
            if (all.Count < 6) yield break;
            d.Chats(e);
            a.Chats(b);
            for (var w = Dress(); w.MoveNext();) yield return null;

            var log = new StringBuilder();
            var stage = new GameObject("Sound of the film").AddComponent<SoundStage>();
            stage.enabled = false;      // stepped here, by the film's own time
            int picture = -1;
            bool rolls = false;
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
            var did = new HashSet<string>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            string wrong = null;
            bool quarrelled = false;
            // One shot: "each" is told the time in it, just before every picture.
            IEnumerator Shot(float lasts, Action<float> each)
            {
                rolls = true;
                for (int n = 0; n < lasts * Rate && wrong == null; n++)
                {
                    picture++;
                    each(n / (float)Rate);
                    foreach (var p in all) if (p != null) did.Add($"{all.IndexOf(p)}{p.Does}");
                    yield return null;
                }
                rolls = false;
            }
            try
            {
                late(() =>
                {
                    if (!rolls || wrong != null) return;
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
                // Walks up, bumps into the one with their back in the way, waits for what they say, bumps again, goes round.
                float met = -1f;
                for (var s = Shot(Walks, t =>
                {
                    if (met < 0f && Vector3.Distance(player.transform.position, d.Place) < 0.72f) met = t;
                    float after = met < 0f ? -1f : t - met;
                    walks.LedMove = t < 0.4f ? Vector2.zero : after < 0.1f ? new Vector2(0f, 0.55f) : after < 2.6f ? Vector2.zero : after < 3.1f ? new Vector2(0f, 0.55f)
                        : after < 4.4f ? Vector2.zero : after < 5.2f ? new Vector2(-0.55f, 0.1f) : new Vector2(0f, 0.6f);
                }); s.MoveNext();) yield return null;
                did.Add("|");

                walks.LedMove = Vector2.zero;
                walks.HasCamera = false;
                Stand(1.2f, -7.5f);
                crowd.Clear();
                all.Clear();
                Eye(0f);
                yield return null;
                a = One(-0.75f, 0.1f, 3, 90f); b = One(0.75f, 0.1f, 8, 270f); d = One(-2.3f, 3.2f, 14, 120f); e = One(-1.1f, 3.8f, 27, 250f); f = One(3.4f, 4.5f, 35, 200f); g = One(5.5f, 1.8f, 41, 270f);
                if (all.Count < 6) yield break;
                a.Hot = b.Hot = 0.95f; a.Brave = 0.95f; b.Brave = 0.9f; b.Health = 0.62f; d.Kind = 0.9f; d.Brave = 0.35f; e.Brave = 0.15f; f.Brave = 0.2f;
                a.Chats(b);
                d.Chats(e);
                for (var w = Dress(); w.MoveNext();) yield return null;
                Object.FindFirstObjectByType<TownFar>().LookAll(cam.transform.position);
                for (var s = Shot(Lasts, t =>
                {
                    Eye(t);
                    if (!quarrelled && t > Quarrels && a.Does == Citizen.Doing.Chat && b.Does == Citizen.Doing.Chat) { quarrelled = true; a.Quarrel(b); }
                }); s.MoveNext();) yield return null;
            }
            finally
            {
                late(null);
                Time.captureFramerate = 0;
                SoundStage.Started = null;
                SunPictures.End();
                File.WriteAllText(Path.Combine(folder, "sound.txt"), log.ToString());
                Object.Destroy(stage.gameObject);
                walks.Led = false;
                walks.HasCamera = true;
                cam.fieldOfView = fov;
            }
            if (wrong != null) Debug.LogError("[Friendvale] The film stopped: " + wrong);
            Debug.Log($"[Friendvale] Film: {picture + 1} pictures in {watch.Elapsed.TotalSeconds:0} s, words {crowd.Words}, blows {crowd.Blows}, deaths {crowd.Deaths}; {string.Join(" ", did)}.");
        }
    }
}
