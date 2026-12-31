using System.Globalization;
using System.IO;
using System.Text;
using Friendvale.People;
using Friendvale.Sound;
using Friendvale.World;
using Friendvale.World.Map;
using UnityEditor;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// A short film of people in the finished town, drawn picture by picture ("film-0000.jpg", 30 a second), with the list of sounds
    /// for tools/sound/film.py ("film-sound.txt"). Up to a small group on the square, round behind them, the fountain, along with somebody who walks,
    /// then a street at night. Only when asked: "film" on the Unity check, which then hands over the film and does nothing else.
    /// </summary>
    static class PeopleFilm
    {
        internal static bool Asked => System.Environment.GetEnvironmentVariable("FRIENDVALE_FILM") == "1";

        const float Each = 1f / 30f;
        const int W = 1280, H = 720;
        static readonly int WindId = Shader.PropertyToID("_FvWindClock");

        static Camera cam;
        static SkyMood sky;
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
                Debug.Log($"[Friendvale] Film of people: {picture} pictures.");
            }
            catch (System.Exception e) { Debug.LogError("[Friendvale] No film of people: " + e); }
            EditorApplication.Exit(code);
        }

        static void Film()
        {
            cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            sky = Object.FindAnyObjectByType<SkyMood>();
            var town = Object.FindAnyObjectByType<TownFar>();
            // What the town's own pictures do first.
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

            var square = MapLayout.Current.town.square;
            var middle = new Vector3(square.x, 0f, square.z - square.depth * 0.5f + 13f);
            cam.transform.position = middle + new Vector3(0f, 2f, -7.6f);
            Begin(town, TimeOfDay.Noon, middle, 11f);
            Object.DestroyImmediate(SunPictures.Draw(W, H, cam.transform.position));     // the first drawing of all warms up
            Group(middle);
            Fountain();
            Along(middle + new Vector3(0f, 0f, -9f), 0f, 1.35f, 4.5f, 3.1f, 14f, new Look("f", "f03", "leather_jacket", "dark_jeans"));

            var street = new Vector3(966.25f, 0f, 972f);
            cam.transform.position = street + new Vector3(0f, 2f, -4f);
            Begin(town, TimeOfDay.Night, street + Vector3.forward * 5f, 12f);
            Along(street, 0f, 1.45f, 8.5f, 4.6f, -10f, new Look("m", "m01", "denim_jacket", "light_jeans"));
            File.WriteAllText(Path.Combine(ProjectSetup.OutputDir, "film-sound.txt"), log.ToString());
        }

        static void Begin(TownFar town, TimeOfDay time, Vector3 place, float reach)
        {
            sky.SetTime(time, true);
            town.LookAll(cam.transform.position);
            PeoplePictures.FindGround(place, reach);
            // The sounds of the hour before have faded by the time the picture comes.
            quiet = true;
            for (int i = 0; i < 450; i++) stage.Step(Each, false);
            quiet = false;
        }

        /// <summary>Up to four people who stand about, a moment before them, then round to their backs.</summary>
        static void Group(Vector3 middle)
        {
            var looks = new[] { new Look("m", "m03", "blue_shirt", "chinos"), new Look("f", "f03", "leather_jacket", "dark_jeans"), new Look("f", "f02", "pink_blazer", "worn_jeans"), new Look("m", "m04", "track_jacket", "blue_jeans") };
            var x = new[] { -1.15f, -0.38f, 0.42f, 1.18f };
            var z = new[] { -0.12f, 0.1f, 0.05f, -0.15f };
            var turn = new[] { 158f, 172f, 188f, 203f };
            var notices = new[] { 3.9f, 4.4f, 3.4f, 4.1f };      // metres from which each looks up, as in the game: within 4.5
            var people = new Person[4];
            var at = new Vector3[4];
            float floor = PeoplePictures.Ground(middle);
            cam.transform.position = middle + new Vector3(0f, floor + 1.62f, -7.4f);
            for (int i = 0; i < 4; i++)
            {
                people[i] = New(looks[i]);
                at[i] = middle + new Vector3(x[i], 0f, z[i]);
                at[i].y = PeoplePictures.Ground(at[i]);
                for (int f = 0; f < 200 + i * 130; f++) people[i].Move(at[i], turn[i], true, 0f, false);
            }
            const float walk = 5f, stay = 2.6f, round = 6.4f, end = 1.2f;
            int frames = Mathf.RoundToInt((walk + stay + round + end) / Each);
            for (int f = 0; f < frames; f++)
            {
                float t = f * Each;
                float near = Ease(t / walk), way = Ease((t - walk - stay) / round) * 168f * Mathf.Deg2Rad;
                // From straight ahead to 1.9 m before them, then an oval round their right-hand side.
                var eye = new Vector3(Mathf.Sin(way) * 2.75f, 1.62f + Mathf.Sin(t * 6.9f) * 0.012f * Moves(t, walk, stay, round), -Mathf.Cos(way) * 1.95f - (1f - near) * 5.45f);
                var to = new Vector3(Mathf.Sin(t * 0.9f) * 0.25f * near, Mathf.Lerp(1.3f, 1.5f, near), 0f);
                cam.transform.position = middle + eye + Vector3.up * floor;
                cam.transform.LookAt(middle + to + Vector3.up * floor);
                for (int i = 0; i < 4; i++)
                {
                    float far = Vector3.Distance(cam.transform.position, at[i] + Vector3.up * 1.6f);
                    people[i].Move(at[i], turn[i], true, 0f, false, far < notices[i] ? cam.transform.position : (Vector3?)null);
                }
                Shoot();
            }
            foreach (var p in people) Object.DestroyImmediate(p.gameObject);
        }

        /// <summary>Towards the fountain, a little round it.</summary>
        static void Fountain()
        {
            var water = GameObject.Find("Fountain water");
            if (water == null) { Debug.LogError("[Friendvale] No water in the fountain."); return; }
            const int frames = 120;
            for (int f = 0; f < frames; f++)
            {
                float t = f / (float)frames, a = Mathf.Lerp(-0.35f, 0.3f, t), far = Mathf.Lerp(8.6f, 6.2f, t);
                cam.transform.position = water.transform.position + new Vector3(Mathf.Sin(a) * far, 1.75f, -Mathf.Cos(a) * far);
                cam.transform.LookAt(water.transform.position + Vector3.up * 1.55f);
                Shoot();
            }
        }

        static float Moves(float t, float walk, float stay, float round) => t < walk ? Mathf.Sin(Mathf.PI * t / walk) : t < walk + stay ? 0f : Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - walk - stay) / round));

        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * t * (t * (t * 6f - 15f) + 10f); }

        /// <summary>Behind somebody who walks, as the game's own view: a little above, turning slowly.</summary>
        static void Along(Vector3 from, float turn, float pace, float seconds, float back, float swing, Look look)
        {
            var p = New(look);
            var steps = new Steps(stage);
            var ahead = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
            PeoplePictures.Bring(p, from, turn, pace, false);
            int frames = Mathf.RoundToInt(seconds / Each);
            for (int f = 0; f < frames; f++)
            {
                var at = from + ahead * (pace * Each * (f + 1));
                at.y = PeoplePictures.Ground(at);
                p.Move(at, turn, true, 0f, false);
                var way = Quaternion.Euler(9f, turn + swing * Mathf.Cos(Mathf.PI * f / frames), 0f);
                cam.transform.SetPositionAndRotation(at + Vector3.up * 1.45f - way * Vector3.forward * back, way);
                steps.Step(p.Mover, false, false);
                Shoot();
            }
            Object.DestroyImmediate(p.gameObject);
        }

        static Person New(Look look)
        {
            var p = new GameObject("Somebody in the film") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Person>();
            p.Main = true;
            p.Wear(look);
            return p;
        }

        static void Shoot()
        {
            var lamps = Object.FindObjectsByType<StreetLamps>(FindObjectsInactive.Exclude);
            float night = Shader.GetGlobalVector("_FvNight").x;
            Shader.SetGlobalVector("_FvLampAt", new Vector4(0f, -9999f, 0f, 1f)); Shader.SetGlobalVector("_FvLampLight", StreetLamps.Colour * night);
            StreetLamps.Light(lamps, cam.transform.position + cam.transform.forward * 4f, night);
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
