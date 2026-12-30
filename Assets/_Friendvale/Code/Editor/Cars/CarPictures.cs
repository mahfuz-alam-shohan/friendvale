using System.Collections.Generic;
using System.IO;
using Friendvale.Cars;
using Friendvale.People;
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
            var town = Object.FindAnyObjectByType<TownFar>();   // near blocks in full, the raised far ones away, as in the game
            var sun = RenderSettings.sun;
            var keep = sun != null ? sun.shadows : LightShadows.None;
            if (sun != null) sun.shadows = LightShadows.None;   // as in the town's pictures: the build server can't draw them
            QualitySettings.SetQualityLevel(1, true);
            Physics.SyncTransforms();
            Car car = null;
            Person driver = null, friend = null;
            var row = new List<Car>();
            try
            {
                var kind = CarKinds.All[0];
                car = new GameObject("Car") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Car>();
                car.Show(kind, kind.Colour(0));
                car.Main = true;
                var (spot, turn) = Place();
                car.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, turn, 0f));
                car.Steer = 18f;
                if (Physics.Raycast(spot + Vector3.up * 3f, Vector3.down, out var under, 8f)) Debug.Log($"[Friendvale] Under the car: {under.collider.name} at {under.point.y:0.00}, the map says {MapLayout.HeightAt(spot.x, spot.z):0.00}.");
                void Shot(string name, Vector3 eye, Vector3 at, float fov, TimeOfDay time)
                {
                    cam.fieldOfView = fov;
                    cam.transform.position = car.transform.TransformPoint(eye);
                    cam.transform.LookAt(car.transform.TransformPoint(at));
                    mood.SetTime(time, instant: true);
                    if (town != null) town.LookAll(cam.transform.position);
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
                // Dust after a long drive, the same with the doors washed by shallow water, and wet all over.
                var own = car.Look;
                var dusty = new CarLook("matt", kind.Colour(3), 1f);
                var view = (eye: new Vector3(-3.3f, 1.4f, 5.0f), at: new Vector3(0f, 0.65f, 0.1f));
                car.Wear(dusty); Shot("car-dusty", view.eye, view.at, 36f, TimeOfDay.Noon);
                car.Water(0.55f, 1f); Shot("car-washed-low", view.eye, view.at, 36f, TimeOfDay.Noon);
                car.Water(3f, 1f); Shot("car-wet", view.eye, view.at, 36f, TimeOfDay.Noon);
                car.Wear(own);
                car.LeftDoor = 1f;
                Shot("car-door", new Vector3(-3.6f, 1.6f, -2.6f), new Vector3(-0.5f, 0.75f, 0.2f), 40f, TimeOfDay.Noon);
                // Somebody at the wheel and a friend beside them.
                driver = Somebody(new Look("m", "m03", "red_henley", "indigo_jeans"));
                friend = Somebody(new Look("f", "f04", "green_tee", "sky_jeans"));
                car.Hold(driver, 0); car.Hold(friend, 1);
                Shot("car-door-driver", new Vector3(-3.4f, 1.55f, -0.6f), new Vector3(-0.5f, 0.85f, 0f), 40f, TimeOfDay.Noon);
                car.LeftDoor = 0f;
                Shot("car-driver", new Vector3(-1.9f, 1.5f, 3.4f), new Vector3(-0.1f, 0.95f, 0.1f), 34f, TimeOfDay.Noon);
                // Every seat taken, as when friends ride along.
                var behind = new List<Person>();
                if (kind.seats.Length > 3)
                {
                    behind.Add(Somebody(new Look("f", "f01", "green_tee", "sky_jeans")));
                    behind.Add(Somebody(new Look("m", "m01", "red_henley", "indigo_jeans")));
                    car.Hold(behind[0], 2); car.Hold(behind[1], 3);
                    Shot("car-friends", new Vector3(0.5f, 1.7f, 4.1f), new Vector3(0f, 0.95f, -0.3f), 27f, TimeOfDay.Noon);
                    Shot("car-friends-side", new Vector3(-3.6f, 1.45f, -0.5f), new Vector3(0f, 0.95f, -0.3f), 40f, TimeOfDay.Noon);
                }
                foreach (var p in behind) Object.DestroyImmediate(p.gameObject);
                Friends(car, driver, friend, Shot);
                Shot("car-chase", new Vector3(0f, 2.3f, -6.4f), new Vector3(0f, 1.0f, 2f), 58f, TimeOfDay.Noon);
                driver.Hidden = friend.Hidden = true;
                float near = cam.nearClipPlane; cam.nearClipPlane = 0.06f;
                Shot("car-inside", new Vector3(-0.36f, 1.12f, -0.42f), new Vector3(-0.1f, 0.92f, 2f), 70f, TimeOfDay.Noon);
                cam.nearClipPlane = near;
                // All kinds side by side on the square.
                var square = MapLayout.Current.town.square;
                Vector3 On(float x, float z) { var p = new Vector3(square.x + x, 0f, square.z - square.depth * 0.5f + z); p.y = Ground(p); return p; }
                car.gameObject.SetActive(false);
                car.transform.SetPositionAndRotation(On(0f, 14f), Quaternion.Euler(0f, 180f, 0f));
                for (int i = 0; i < CarKinds.All.Length; i++)
                {
                    var c = new GameObject("Car " + i) { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Car>();
                    row.Add(c);
                    c.Show(CarKinds.All[i], CarKinds.All[i].Colour(0), i == 4 ? "satin" : i == 2 ? "plain" : null);
                    c.Main = true;
                    c.transform.SetPositionAndRotation(On((i - 2.5f) * 3.1f, 14f), Quaternion.Euler(0f, 205f, 0f));
                    c.Refresh();
                }
                Shot("car-kinds", new Vector3(1.5f, 2.6f, 14f), new Vector3(0f, 0.4f, 0f), 50f, TimeOfDay.Noon);
                Shot("car-kinds-evening", new Vector3(-6f, 1.7f, 11f), new Vector3(0f, 0.6f, 0f), 50f, TimeOfDay.Evening);
                Motion(cam, town, row, On(0f, 14f));
                // The road workers' cones on Garden Street, a car coming.
                var at = new Vector3(1030f, 0f, 1080.2f); at.y = Ground(at) + 0.04f;
                car.gameObject.SetActive(true);
                car.LeftDoor = 0f;
                car.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 90f, 0f));
                Shot("car-cones", new Vector3(-7.5f, 1.7f, 12f), new Vector3(-1.5f, 0.5f, 5f), 46f, TimeOfDay.Noon);
                car.gameObject.SetActive(false);
                PlacePictures.Take(cam, mood, trees, grass, town);
                Debug.Log("[Friendvale] Pictures of cars taken.");
            }
            finally
            {
                foreach (var c in row) if (c != null) Object.DestroyImmediate(c.gameObject);
                foreach (var p in new[] { driver, friend }) if (p != null) Object.DestroyImmediate(p.gameObject);
                if (car != null) Object.DestroyImmediate(car.gameObject);
                grass.EndStill();
                cam.fieldOfView = 58f;
                mood.SetTime(TimeOfDay.Noon, instant: true);
                if (sun != null) sun.shadows = keep;
            }
        }

        /// <summary>A friend and the player with one car, from where the game's own camera is, and the two of them close up.</summary>
        static void Friends(Car car, Person friend, Person me, System.Action<string, Vector3, Vector3, float, TimeOfDay> shot)
        {
            var box = car.Model.Box;
            // The friend waits at the wheel, the player comes to the free door: the moment the seat button shows.
            Stand(me, new Vector3(box.max.x + 0.75f, 0f, -0.6f), -75f);
            shot("car-friend-waits", new Vector3(4.6f, 2.5f, -3.9f), new Vector3(0.4f, 1.0f, 0.3f), 58f, TimeOfDay.Noon);
            // Both beside the car.
            Stand(friend, new Vector3(box.max.x + 0.6f, 0f, 0.7f), 120f);
            shot("car-friend-beside", new Vector3(4.9f, 2.0f, -2.6f), new Vector3(0.7f, 1.0f, 0.2f), 50f, TimeOfDay.Noon);
            // Side by side, close enough to see both.
            car.Hold(friend, 0); car.Hold(me, 1);
            shot("car-two-front", new Vector3(0.2f, 1.42f, 3.5f), new Vector3(0f, 1.08f, -0.2f), 26f, TimeOfDay.Noon);
            shot("car-two-side", new Vector3(1.75f, 1.45f, 2.7f), new Vector3(0f, 1.05f, -0.25f), 30f, TimeOfDay.Noon);
            // What the passenger sees: the game's camera behind the car (Ride.LateUpdate), 11 degrees down.
            float back = box.size.z * 0.5f + 3.9f;
            var middle = new Vector3(0f, box.max.y * 0.82f, 0f);
            var way = Quaternion.Euler(11f, 0f, 0f) * Vector3.back;
            shot("car-passenger-sees", middle + way * back, middle, 58f, TimeOfDay.Noon);

            void Stand(Person p, Vector3 at, float turn)
            {
                var place = car.transform.TransformPoint(at);
                place.y = Ground(place);
                for (int i = 0; i < 30; i++) p.Move(place, car.transform.eulerAngles.y + turn, true, 0f, false);
            }
        }

        /// <summary>Kinds of paint to choose from: one car in each, by day and in the evening, and all cars in matt. Not part of the usual pictures.</summary>
        internal static void Finishes(Camera cam)
        {
            var mood = Object.FindAnyObjectByType<SkyMood>();
            var trees = Object.FindAnyObjectByType<TreeField>();
            var grass = Object.FindAnyObjectByType<GrassField>();
            var town = Object.FindAnyObjectByType<TownFar>();
            if (RenderSettings.sun != null) RenderSettings.sun.shadows = LightShadows.None;
            QualitySettings.SetQualityLevel(2, true);
            Physics.SyncTransforms();
            void Shot(string name, Transform of, Vector3 eye, Vector3 at, float fov, TimeOfDay time)
            {
                cam.fieldOfView = fov;
                cam.transform.position = of.TransformPoint(eye);
                cam.transform.LookAt(of.TransformPoint(at));
                mood.SetTime(time, instant: true);
                if (town != null) town.LookAll(cam.transform.position);
                var still = trees.Still(cam, 2);
                grass.Still(cam.transform.position, 2);
                ProjectSetup.Render(cam, name + ".png");
                Object.DestroyImmediate(still);
            }
            var (spot, turn) = Place();
            var kind = CarKinds.Find("coupe");
            bool first = true;
            foreach (var finish in CarKinds.Finishes)
            {
                var car = new GameObject("Car").AddComponent<Car>();
                car.Show(kind, kind.Colour(0), finish.id);
                car.Main = true;
                car.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, turn, 0f));
                car.Steer = 14f;
                foreach (var time in new[] { TimeOfDay.Noon, TimeOfDay.Evening })
                {
                    mood.SetTime(time, instant: true);
                    car.Refresh();
                    if (first) Shot("finish-first", car.transform, new Vector3(-2.4f, 1.2f, 3.7f), new Vector3(-0.3f, 0.6f, 0.7f), 40f, time);
                    first = false;
                    string t = time.ToString().ToLowerInvariant();
                    Shot($"finish-{finish.id}-{t}", car.transform, new Vector3(-2.4f, 1.2f, 3.7f), new Vector3(-0.3f, 0.6f, 0.7f), 40f, time);
                    Shot($"finish-{finish.id}-{t}-rear", car.transform, new Vector3(-3.0f, 1.45f, -4.4f), new Vector3(-0.1f, 0.6f, -0.2f), 36f, time);
                }
                Object.DestroyImmediate(car.gameObject);
            }
            string[] matt = { "#34506B", "#45484B", "#8A3024", "#A99F8A", "#3B5C50", "#5E1A24" };
            var square = MapLayout.Current.town.square;
            var middle = new GameObject("Middle").transform;
            var m = new Vector3(square.x, 0f, square.z - square.depth * 0.5f + 14f);
            m.y = Ground(m);
            middle.SetPositionAndRotation(m, Quaternion.Euler(0f, 180f, 0f));
            for (int i = 0; i < CarKinds.All.Length; i++)
            {
                ColorUtility.TryParseHtmlString(matt[i], out var colour);
                var car = new GameObject("Car " + i).AddComponent<Car>();
                car.Show(CarKinds.All[i], colour, "matt");
                car.Main = true;
                var p = new Vector3(m.x + (i - 2.5f) * 2.9f, 0f, m.z + (i % 2) * 0.6f);
                p.y = Ground(p);
                car.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, 205f, 0f));
                car.Refresh();
            }
            Shot("finish-row-noon", middle, new Vector3(3.5f, 2.3f, 10.5f), new Vector3(0.2f, 0.5f, 0f), 56f, TimeOfDay.Noon);
            Shot("finish-row-evening", middle, new Vector3(3.5f, 2.3f, 10.5f), new Vector3(0.2f, 0.5f, 0f), 56f, TimeOfDay.Evening);
        }

        /// <summary>
        /// The world's own check for flicker, on cars: the camera creeps past them at three distances and a spot that flashes for
        /// one picture counts. The rows go into costs.csv beside the world's, so the same test holds them.
        /// </summary>
        static void Motion(Camera cam, TownFar town, List<Car> cars, Vector3 middle)
        {
            var rows = new List<string>();
            cam.fieldOfView = 58f;
            foreach (float far in new[] { 5f, 14f, 34f })
            {
                var shots = new List<Color32[]>();
                foreach (var c in cars) c.Main = false;
                for (int i = 0; i < 6; i++)
                {
                    // Less than a pixel a step, like the world's own walk: a thin line that slides a whole pixel is movement, not flicker.
                    var eye = middle + new Vector3(0.6f + i * Mathf.Min(0.02f, far * 0.0012f), 0f, -far + i * Mathf.Min(0.05f, far * 0.003f));
                    eye.y = middle.y + 1.7f;
                    cam.transform.SetPositionAndRotation(eye, Quaternion.Euler(5f, 0f, 0f));
                    if (town != null) town.LookAll(eye);
                    foreach (var c in cars) c.Refresh();
                    shots.Add(ProjectSetup.Look(cam, 640, 360));
                }
                float most = 0f;
                int worst = 0;
                for (int i = 1; i < shots.Count - 1; i++)
                {
                    var squares = new int[80 * 45];
                    int n = 0;
                    var where = (Color32[])shots[i].Clone();
                    for (int k = 0; k < 640 * 360; k++)
                    {
                        if (Apart(shots[i - 1][k], shots[i][k]) < 40 || Apart(shots[i][k], shots[i + 1][k]) < 40 || Apart(shots[i - 1][k], shots[i + 1][k]) > 16) continue;
                        n++;
                        where[k] = new Color32(255, 0, 255, 255);
                        squares[k / 640 / 8 * 80 + k % 640 / 8]++;
                    }
                    // Too much: a picture that shows where, in pink, so the cause is quickly found.
                    if (n * 100f / (640 * 360) > Mathf.Max(most, 0.15f))
                    {
                        var seen = new Texture2D(640, 360, TextureFormat.RGBA32, false);
                        seen.SetPixels32(where);
                        File.WriteAllBytes(Path.Combine(ProjectSetup.OutputDir, $"flash-cars-{far:0}.png"), seen.EncodeToPNG());
                        Object.DestroyImmediate(seen);
                    }
                    most = Mathf.Max(most, n * 100f / (640 * 360));
                    foreach (int q in squares) worst = Mathf.Max(worst, q);
                }
                Debug.Log($"[Friendvale] Motion cars {far} m: flicker {most:0.000}% of the picture (worst spot {worst} of 64).");
                rows.Add(System.FormattableString.Invariant($"motion,cars-{far:0},{most:0.000},{worst},0,0"));
            }
            File.AppendAllLines(Path.Combine(ProjectSetup.OutputDir, "costs.csv"), rows);
        }

        static int Apart(Color32 a, Color32 b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));

        internal static Person Somebody(Look look)
        {
            var p = new GameObject("Person") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Person>();
            p.Main = true;
            p.Wear(look);
            return p;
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
            spot.y = Ground(spot);
            return (spot, turn);
        }

        internal static float Ground(Vector3 at)
        {
            float land = MapLayout.HeightAt(at.x, at.z);
            // The land lies a little lower under streets and squares; their own surface is what counts.
            return Physics.Raycast(new Vector3(at.x, land + 1.2f, at.z), Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) ? Mathf.Max(land, hit.point.y) : land;
        }
    }
}
