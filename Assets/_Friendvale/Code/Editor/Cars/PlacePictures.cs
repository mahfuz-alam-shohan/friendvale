using Friendvale.Cars;
using Friendvale.People;
using Friendvale.Places;
using Friendvale.World;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>Pictures of garage, car wash and petrol station in the finished town, inside and out, and of cars that crashed. CarPictures takes them after its own.</summary>
    static class PlacePictures
    {
        static Camera cam;
        static SkyMood mood;

        internal static void Take(Camera main, SkyMood sky, TreeField trees, GrassField grass, TownFar town)
        {
            cam = main; mood = sky;
            var places = Friendvale.Places.Places.Still();
            CarBody car = null, other = null;
            Person me = null;
            float near = cam.nearClipPlane;
            SunPictures.Begin(cam, trees, grass, town);
            try
            {
                mood.SetTime(TimeOfDay.Noon, instant: true);
                if (places.Garage == null || places.Wash == null || places.Petrol == null) { Debug.LogError("[Friendvale] A place for cars is missing on the map."); return; }
                car = Make("coupe", "#9C2A25", "satin");
                other = Make("sedan", "#1A2D4E", "matt");
                other.gameObject.SetActive(false);

                // From the street, by day and at night.
                var garage = places.Garage; var wash = places.Wash; var petrol = places.Petrol;
                garage.Still(car, 29f);
                Shot("place-garage", garage.Home, new Vector3(-9f, 1.9f, -17f), new Vector3(0.5f, 1.6f, 0f), 50f);
                Shot("place-garage-in", garage.Home, new Vector3(5.8f, 1.7f, -4.3f), new Vector3(-2.2f, 1.0f, 0.8f), 62f);
                garage.Camera(cam, 0f, 2400f, 1080f);
                SunPictures.Take("place-garage-lift");

                // The same car after a fast crash into a wall, and what the garage makes of it.
                var hurt = new CarHurt();
                var model = car.Car.Model;
                hurt.Take(new Vector3(-0.35f, 0.55f, model.Box.max.z), new Vector3(0.1f, 0f, -1f), 17f, 0.7f, model.Box.extents, model.Axles, 0.4f);
                Bend(car.Car, hurt);
                garage.Camera(cam, 0f, 2400f, 1080f);
                SunPictures.Take("place-garage-repair");
                Shot("crash-front", car.transform, new Vector3(-2.3f, 0.9f, 4.2f), new Vector3(-0.1f, 0.35f, 1.2f), 44f);
                car.Stand(new Vector3(1030f, CarPictures.Ground(new Vector3(1030f, 0f, 1080.2f)) + 0.02f, 1080.2f), 90f);
                Shot("crash-street", car.transform, new Vector3(-2.6f, 1.3f, 4.9f), new Vector3(0f, 0.55f, 0.8f), 42f);
                var side = new CarHurt();
                side.Take(new Vector3(model.Axles.x, 0.6f, 0.3f), new Vector3(-1f, 0f, 0.1f), 14f, 0.5f, model.Box.extents, model.Axles, 0.6f);
                Bend(car.Car, side);
                Shot("crash-side", car.transform, new Vector3(4.6f, 1.4f, 1.9f), new Vector3(0.3f, 0.55f, 0f), 42f);
                hurt.Take(new Vector3(0.4f, 0.6f, model.Box.max.z), new Vector3(-0.1f, 0f, -1f), 27f, 0.8f, model.Box.extents, model.Axles, 0.5f);
                hurt.burnt = 1f;
                Bend(car.Car, hurt);
                Shot("crash-burnt", car.transform, new Vector3(-3.1f, 1.5f, 4.6f), new Vector3(0f, 0.55f, 0.6f), 42f);
                car.gameObject.SetActive(false);

                // The wash: before it, under the brushes, and by hand.
                other.gameObject.SetActive(true);
                other.Car.Wear(new CarLook("matt", new Color32(26, 45, 78, 255), 1f));
                wash.Still(other, 9.6f);
                Puffs.Forward(0.2f, cam);
                Shot("place-wash", wash.Home, new Vector3(-13f, 1.9f, -15f), new Vector3(0f, 1.6f, 0f), 50f);
                Shot("place-wash-in", wash.Home, new Vector3(-6.2f, 1.7f, -1.6f), new Vector3(0.6f, 0.95f, 0.1f), 62f, true);
                Puffs.Clear();
                Shot("place-wash-yard", wash.Yard, new Vector3(-6.5f, 1.8f, -6.5f), new Vector3(0f, 1.2f, 0f), 52f);

                // The pumps and the shop.
                petrol.Still(other);
                Shot("place-petrol", petrol.Yard, new Vector3(-13.5f, 1.9f, -10.5f), new Vector3(0.5f, 1.9f, 2f), 56f);
                Shot("place-petrol-fill", petrol.Yard, new Vector3(-6.4f, 1.55f, -4.6f), new Vector3(-2.6f, 0.95f, -0.9f), 46f);
                me = CarPictures.Somebody(new Look("f", "f04", "green_tee", "sky_jeans"));
                me.transform.SetPositionAndRotation(petrol.Home.TransformPoint(new Vector3(0.6f, 0.02f, -1.4f)), petrol.Home.rotation * Quaternion.Euler(0f, 150f, 0f));
                places.Shade(me.transform.position, me.transform.eulerAngles.y);
                Shot("place-shop", petrol.Home, new Vector3(-3.4f, 1.6f, -2.4f), new Vector3(1.8f, 1.1f, 1.0f), 66f);
                mood.SetTime(TimeOfDay.Night, instant: true);
                places.Light(petrol.Yard.position);
                Shot("place-petrol-night", petrol.Yard, new Vector3(-13.5f, 1.9f, -10.5f), new Vector3(0.5f, 1.9f, 2f), 56f);
                Shot("place-shop-night", petrol.Home, new Vector3(-3.4f, 1.6f, -2.4f), new Vector3(1.8f, 1.1f, 1.0f), 66f);
                places.Light(garage.Home.position);
                Shot("place-garage-night", garage.Home, new Vector3(-9f, 1.9f, -17f), new Vector3(0.5f, 1.6f, 0f), 50f);
                petrol.HangUp();
                Debug.Log("[Friendvale] Pictures of the places taken.");
            }
            catch (System.Exception e) { Debug.LogError("[Friendvale] No pictures of the places: " + e); }
            finally
            {
                SunPictures.End();
                Puffs.Clear();
                cam.nearClipPlane = near;
                foreach (var c in new[] { car, other }) if (c != null) Object.DestroyImmediate(c.gameObject);
                if (me != null) Object.DestroyImmediate(me.gameObject);
                places.End();
                mood.SetTime(TimeOfDay.Noon, instant: true);
            }
        }

        static CarBody Make(string kind, string colour, string finish)
        {
            ColorUtility.TryParseHtmlString(colour, out var c);
            var car = new GameObject("Car " + kind) { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Car>();
            car.Show(CarKinds.Find(kind), c, finish);
            car.Main = true;
            var b = CarBody.Make(car);
            car.Refresh();
            return b;
        }

        /// <summary>The bent shape at once.</summary>
        static void Bend(Car car, CarHurt hurt)
        {
            var making = CarShape.Begin(car.Kind, hurt, null);
            CarShape done;
            while ((done = making.Ready()) == null) System.Threading.Thread.Sleep(2);
            car.Burnt = hurt.burnt;
            var flat = Vector4.zero;
            for (int i = 0; i < 4; i++) if (hurt.Flat(i)) flat[i] = 0.93f;
            car.Flat = flat;
            car.Shape(done);
            if (hurt.burnt > 0f) car.Soot(hurt.burnt);
            car.Refresh();
        }

        static void Shot(string name, Transform of, Vector3 eye, Vector3 at, float fov, bool wet = false)
        {
            cam.fieldOfView = fov;
            cam.transform.position = of.TransformPoint(eye);
            cam.transform.LookAt(of.TransformPoint(at));
            if (wet) Puffs.Forward(0.05f, cam);
            SunPictures.Take(name);
        }
    }
}
