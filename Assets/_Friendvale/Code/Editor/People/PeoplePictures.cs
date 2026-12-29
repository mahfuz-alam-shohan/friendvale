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
            EditorSceneManager.sceneSaving += (scene, path) =>
            {
                if (done || !Application.isBatchMode || !path.Contains("/Cells/") || System.Environment.GetEnvironmentVariable("FRIENDVALE_SKIP_PICTURE") == "1") return;
                // The town's own pictures are written just before this moment. Without them there is nothing to draw on.
                if (!File.Exists(Path.Combine(ProjectSetup.OutputDir, "town-square-noon.png"))) return;
                done = true;
                try { Take(); }
                catch (System.Exception e) { Debug.LogException(e); }
            };
        }

        static readonly string[,] Looks =
        {
            { "f", "f01", "green_tee", "sky_jeans" }, { "m", "m03", "blue_shirt", "chinos" }, { "f", "f03", "long_kurta", "olive_trousers" }, { "m", "m02", "panjabi", "white_salwar" },
            { "f", "f04", "zip_hoodie", "black_cargos" }, { "m", "m01", "denim_jacket", "light_jeans" }, { "f", "f02", "pink_blazer", "worn_jeans" }, { "m", "m04", "track_jacket", "blue_jeans" },
        };

        static void Take()
        {
            var cam = Camera.main;
            var mood = Object.FindFirstObjectByType<SkyMood>();
            var trees = Object.FindFirstObjectByType<TreeField>();
            var grass = Object.FindFirstObjectByType<GrassField>();
            if (cam == null || mood == null || trees == null || grass == null) return;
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
