using System.Collections.Generic;
using System.IO;
using Friendvale.People;
using Friendvale.World;
using Friendvale.World.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Pictures of people in the finished town, in the game's own light, whenever the world is built with pictures.
    /// It listens for the moment the first map cell is saved: everything stands then, and the world builder needs no change for it.
    /// </summary>
    [InitializeOnLoad]
    static class PeoplePictures
    {
        static bool done;

        static PeoplePictures()
        {
            EditorSceneManager.sceneSaving += (scene, path) => TryTake(path);
        }

        internal static void TryTake(string path)
        {
            if (done || !Application.isBatchMode || System.Environment.GetEnvironmentVariable("FRIENDVALE_SKIP_PICTURE") == "1") return;
            if (!path.Replace('\\', '/').Contains("/Cells/")) return;
            // The town's own pictures and costs are written just before this moment. Without them there is nothing to draw on.
            if (!File.Exists(Path.Combine(ProjectSetup.OutputDir, "costs.csv"))) return;
            done = true;
            try { Take(); }
            catch (System.Exception e) { Debug.LogError("[Friendvale] No pictures of people: " + e); }
        }

        /// <summary>The same moment, seen another way, should the event not come.</summary>
        sealed class Saving : AssetModificationProcessor
        {
            static string[] OnWillSaveAssets(string[] paths)
            {
                foreach (string p in paths) TryTake(p);
                return paths;
            }
        }

        static readonly string[,] Looks =
        {
            { "f", "f01", "green_tee", "sky_jeans" }, { "m", "m03", "blue_shirt", "chinos" }, { "f", "f03", "long_kurta", "olive_trousers" }, { "m", "m02", "panjabi", "white_salwar" },
            { "f", "f04", "zip_hoodie", "black_cargos" }, { "m", "m01", "denim_jacket", "light_jeans" }, { "f", "f02", "pink_blazer", "worn_jeans" }, { "m", "m04", "track_jacket", "blue_jeans" },
        };

        static void Take()
        {
            var cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            var mood = Object.FindAnyObjectByType<SkyMood>();
            var trees = Object.FindAnyObjectByType<TreeField>();
            var grass = Object.FindAnyObjectByType<GrassField>();
            if (cam == null || mood == null || trees == null || grass == null)
            {
                Debug.LogError($"[Friendvale] No pictures of people: camera {cam != null}, sky {mood != null}, trees {trees != null}, grass {grass != null}.");
                return;
            }
            var sun = RenderSettings.sun;
            var keep = sun != null ? sun.shadows : LightShadows.None;
            if (sun != null) sun.shadows = LightShadows.None;   // as in the town's pictures: the build server can't draw them
            QualitySettings.SetQualityLevel(1, true);
            Physics.SyncTransforms();
            var square = MapLayout.Current.town.square;
            var middle = new Vector3(square.x, 0f, square.z - square.depth * 0.5f + 13f);
            var people = new List<Person>();
            try
            {
                // Eight people on the square: some stand, some walk, one runs, one jumps.
                for (int i = 0; i < 8; i++)
                {
                    var p = new GameObject("Person " + i) { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Person>();
                    p.Main = true;
                    people.Add(p);
                    p.Wear(new Look(Looks[i, 0], Looks[i, 1], Looks[i, 2], Looks[i, 3]));
                    float turn = 180f + (i * 37 % 50 - 25);
                    var spot = middle + new Vector3((i % 4 - 1.5f) * 1.5f, 0f, i < 4 ? 0f : 1.6f + i % 2 * 0.5f);
                    float speed = i == 1 || i == 6 ? 1.4f : i == 4 ? 4.4f : 0f;
                    Bring(p, spot, turn, speed, i == 7);
                }
                void Shot(string name, Vector3 eye, Vector3 at, float fov, TimeOfDay time)
                {
                    cam.fieldOfView = fov;
                    cam.transform.position = eye + Vector3.up * MapLayout.HeightAt(eye.x, eye.z);
                    cam.transform.LookAt(at + Vector3.up * MapLayout.HeightAt(at.x, at.z));
                    mood.SetTime(time, instant: true);
                    var still = trees.Still(cam, 1);
                    grass.Still(cam.transform.position, 1);
                    ProjectSetup.Render(cam, name + ".png");
                    Object.DestroyImmediate(still);
                }
                foreach (TimeOfDay time in System.Enum.GetValues(typeof(TimeOfDay)))
                    Shot("people-square-" + time.ToString().ToLowerInvariant(), middle + new Vector3(0.6f, 1.6f, -5.6f), middle + new Vector3(0f, 0.95f, 0f), 58f, time);
                Shot("people-faces", middle + new Vector3(-1.4f, 1.62f, -1.9f), middle + new Vector3(-1.4f, 1.5f, 0f), 40f, TimeOfDay.Noon);
                Shot("people-from-behind", middle + new Vector3(2.4f, 2.2f, 6.5f), middle + new Vector3(0.2f, 1.1f, 0f), 58f, TimeOfDay.Noon);
                foreach (var p in people) p.Main = false;
                foreach (var p in people) p.Move(p.transform.position, p.Mover.ShownTurn * Mathf.Rad2Deg, true, 0f, false);
                Shot("people-from-afar", middle + new Vector3(3f, 2.2f, -24f), middle + new Vector3(0f, 1.2f, 0f), 58f, TimeOfDay.Noon);
                Motion(cam, middle, people);
                Debug.Log("[Friendvale] Pictures of people taken.");
            }
            finally
            {
                foreach (var p in people) if (p != null) Object.DestroyImmediate(p.gameObject);
                grass.EndStill();
                cam.fieldOfView = 58f;
                mood.SetTime(TimeOfDay.Noon, instant: true);
                if (sun != null) sun.shadows = keep;
            }
        }

        /// <summary>
        /// The world's own check for flicker, on people: the camera creeps along from three distances and a spot that flashes
        /// for one picture counts. The rows go into costs.csv beside the world's, so the same test holds them.
        /// </summary>
        static void Motion(Camera cam, Vector3 middle, List<Person> people)
        {
            var rows = new List<string>();
            foreach (float far in new[] { 2.5f, 7f, 18f })
            {
                foreach (var p in people)
                {
                    p.Main = far < 4f;
                    p.Move(p.transform.position, p.Mover.ShownTurn * Mathf.Rad2Deg, true, 0f, false);
                }
                var shots = new List<Color32[]>();
                for (int i = 0; i < 6; i++)
                {
                    var eye = middle + new Vector3(0.4f + i * 0.012f, 1.6f, -far + i * 0.03f);
                    cam.transform.position = eye + Vector3.up * MapLayout.HeightAt(eye.x, eye.z);
                    cam.transform.rotation = Quaternion.Euler(4f, 0f, 0f);
                    shots.Add(ProjectSetup.Look(cam, 640, 360));
                }
                float most = 0f;
                int worst = 0;
                for (int i = 1; i < shots.Count - 1; i++)
                {
                    var squares = new int[80 * 45];
                    int n = 0;
                    for (int k = 0; k < 640 * 360; k++)
                    {
                        if (Far(shots[i - 1][k], shots[i][k]) < 40 || Far(shots[i][k], shots[i + 1][k]) < 40 || Far(shots[i - 1][k], shots[i + 1][k]) > 16) continue;
                        n++;
                        squares[k / 640 / 8 * 80 + k % 640 / 8]++;
                    }
                    most = Mathf.Max(most, n * 100f / (640 * 360));
                    foreach (int q in squares) worst = Mathf.Max(worst, q);
                }
                Debug.Log($"[Friendvale] Motion people {far} m: flicker {most:0.000}% of the picture (worst spot {worst} of 64).");
                rows.Add(System.FormattableString.Invariant($"motion,people-{far:0},{most:0.000},{worst},0,0"));
            }
            File.AppendAllLines(Path.Combine(ProjectSetup.OutputDir, "costs.csv"), rows);
        }

        static int Far(Color32 a, Color32 b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));

        /// <summary>Lets somebody move for a while so that they reach the spot in the middle of what they do.</summary>
        static void Bring(Person p, Vector3 spot, float turn, float speed, bool jumps)
        {
            var way = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
            const int frames = 75;
            for (int f = 0; f <= frames; f++)
            {
                var at = spot - way * (speed * (frames - f) / 30f);
                at.y = Ground(at);
                bool air = jumps && f > frames - 7;
                float t = (f - (frames - 7)) / 30f, rise = 3.4f - 12.5f * t;
                if (jumps && f == frames - 11) p.Mover.GetReady();
                if (air) at.y += 3.4f * t - 6.25f * t * t;
                p.Move(at, turn, !air, air ? rise : 0f, false);
            }
        }

        static float Ground(Vector3 at)
        {
            float land = MapLayout.HeightAt(at.x, at.z);
            return Physics.Raycast(new Vector3(at.x, land + 1.2f, at.z), Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : land;
        }
    }
}
