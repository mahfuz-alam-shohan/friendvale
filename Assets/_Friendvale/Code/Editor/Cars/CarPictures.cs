using System.IO;
using Friendvale.Cars;
using Friendvale.World;
using Friendvale.World.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Pictures of cars in the finished town, in the game's own light, whenever the world is built with pictures. Like the
    /// people's, it listens for the moment the first map cell is saved, so the world builder needs no change for it.
    /// </summary>
    [InitializeOnLoad]
    static class CarPictures
    {
        static bool done;

        static CarPictures()
        {
            EditorSceneManager.sceneSaving += (scene, path) => TryTake(path);
        }

        static void TryTake(string path)
        {
            if (done || !Application.isBatchMode || System.Environment.GetEnvironmentVariable("FRIENDVALE_SKIP_PICTURE") == "1") return;
            if (!path.Replace('\\', '/').Contains("/Cells/") || !File.Exists(Path.Combine(ProjectSetup.OutputDir, "costs.csv"))) return;
            done = true;
            try { Take(); }
            catch (System.Exception e) { Debug.LogError("[Friendvale] No pictures of cars: " + e); }
        }

        static void Take()
        {
            var cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            var mood = Object.FindAnyObjectByType<SkyMood>();
            var trees = Object.FindAnyObjectByType<TreeField>();
            var grass = Object.FindAnyObjectByType<GrassField>();
            var sun = RenderSettings.sun;
            var keep = sun != null ? sun.shadows : LightShadows.None;
            if (sun != null) sun.shadows = LightShadows.None;   // as in the town's pictures: the build server can't draw them
            QualitySettings.SetQualityLevel(1, true);
            Physics.SyncTransforms();
            Car car = null;
            try
            {
                var kind = CarKinds.All[0];
                car = new GameObject("Car") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Car>();
                car.Show(kind, kind.Colour(0));
                car.Main = true;
                var (spot, turn) = Place();
                car.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, turn, 0f));
                car.Steer = 18f;
                void Shot(string name, Vector3 eye, Vector3 at, float fov, TimeOfDay time)
                {
                    cam.fieldOfView = fov;
                    cam.transform.position = car.transform.TransformPoint(eye);
                    cam.transform.LookAt(car.transform.TransformPoint(at));
                    mood.SetTime(time, instant: true);
                    car.Refresh();
                    var still = trees.Still(cam, 1);
                    grass.Still(cam.transform.position, 1);
                    ProjectSetup.Render(cam, name + ".png");
                    Object.DestroyImmediate(still);
                }
                foreach (TimeOfDay time in System.Enum.GetValues(typeof(TimeOfDay)))
                    Shot("car-front-" + time.ToString().ToLowerInvariant(), new Vector3(-3.3f, 1.4f, 5.0f), new Vector3(0f, 0.65f, 0.1f), 36f, time);
                Shot("car-rear", new Vector3(-3.4f, 1.6f, -5.2f), new Vector3(0f, 0.65f, -0.1f), 36f, TimeOfDay.Noon);
                Shot("car-side", new Vector3(-6.6f, 1.2f, 0.2f), new Vector3(0f, 0.7f, 0f), 42f, TimeOfDay.Noon);
                Shot("car-close", new Vector3(-1.9f, 1.1f, 3.7f), new Vector3(-0.35f, 0.6f, 1.6f), 34f, TimeOfDay.Noon);
                Shot("car-inside", new Vector3(-0.36f, 1.2f, -0.42f), new Vector3(-0.1f, 0.92f, 2f), 70f, TimeOfDay.Noon);
                Shot("car-chase", new Vector3(0f, 2.3f, -6.4f), new Vector3(0f, 1.0f, 2f), 58f, TimeOfDay.Noon);
                Debug.Log("[Friendvale] Pictures of cars taken.");
            }
            finally
            {
                if (car != null) Object.DestroyImmediate(car.gameObject);
                grass.EndStill();
                cam.fieldOfView = 58f;
                mood.SetTime(TimeOfDay.Noon, instant: true);
                if (sun != null) sun.shadows = keep;
            }
        }

        /// <summary>A free piece of street beside the town's square: the middle of the lane, looking along it.</summary>
        static (Vector3, float) Place()
        {
            var square = MapLayout.Current.town.square;
            var middle = new Vector3(square.x, 0f, square.z);
            float best = float.MaxValue;
            Vector3 spot = middle;
            float turn = 0f;
            foreach (var road in MapLayout.Current.roads)
            {
                if (!road.built) continue;
                var pts = road.points;
                for (int i = 0; i + 1 < pts.Length; i++)
                {
                    Vector3 a = new Vector3(pts[i].x, 0f, pts[i].z), b = new Vector3(pts[i + 1].x, 0f, pts[i + 1].z);
                    if ((b - a).magnitude < 18f) continue;
                    var m = (a + b) * 0.5f;
                    float d = (m - middle).magnitude;
                    if (d >= best || d < 20f) continue;
                    best = d;
                    var way = (b - a).normalized;
                    spot = m + new Vector3(way.z, 0f, -way.x) * 1.8f;   // traffic keeps right
                    turn = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                }
            }
            spot.y = Physics.Raycast(new Vector3(spot.x, MapLayout.HeightAt(spot.x, spot.z) + 3f, spot.z), Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : MapLayout.HeightAt(spot.x, spot.z);
            return (spot, turn);
        }
    }
}
