using System.Collections;
using Friendvale.Cars;
using Friendvale.World.Map;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Friendvale.Tests
{
    /// <summary>Real drives in the real town: over the flyover, under it, in and out of a car.</summary>
    public class CarPlayTests
    {
        static IEnumerator World()
        {
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            var start = Object.FindFirstObjectByType<WorldStart>();
            float waited = 0f;
            while (!start.Ready && waited < 30f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(start.Ready, "World didn't finish loading in 30 s");
        }

        static CarBody Make(string kind, Vector3 place, float turn)
        {
            var car = new GameObject("Test car").AddComponent<Car>();
            car.Show(CarKinds.Find(kind), Color.gray);
            var body = CarBody.Make(car);
            body.Stand(place, turn);
            return body;
        }

        /// <summary>Steers for a point ahead on the line and keeps a speed, as a careful driver would.</summary>
        static IEnumerator Follow(CarBody car, Vector3[] line, float speed, System.Action each)
        {
            int next = 1;
            float time = 0f;
            while (next < line.Length && time < 60f)
            {
                var p = car.transform.position;
                float ahead = 5f + Mathf.Abs(car.Speed) * 0.5f;
                while (next < line.Length && Flat(line[next] - p) < ahead) next++;
                if (next >= line.Length) break;
                var to = car.transform.InverseTransformPoint(line[next]);
                float bend = Mathf.Atan2(2f * 3f * to.x, to.x * to.x + to.z * to.z) * Mathf.Rad2Deg;
                car.Wheel = Mathf.Clamp(bend / CarBody.MostSteer(Mathf.Abs(car.Speed), 3f), -1f, 1f);
                car.Gas = car.Speed < speed ? 0.8f : 0f;
                car.Brake = car.Speed > speed + 2f ? 0.4f : 0f;
                each?.Invoke();
                yield return new WaitForFixedUpdate();
                time += Time.fixedDeltaTime;
            }
            Assert.Less(time, 60f, $"The car never arrived: it stands at {car.transform.position}, speed {car.Speed}");
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        [UnityTest, Timeout(180000)]
        public IEnumerator Car_DrivesOverTheFlyover_AndUnderIt()
        {
            yield return World();
            var start = Object.FindFirstObjectByType<WorldStart>();
            RoadData bridge = null;
            foreach (var r in MapLayout.Current.roads) if (r.built && r.kind == "flyover") bridge = r;
            var pts = bridge.points;
            start.Go(pts[0].x - 8f, pts[0].z, 0f);
            yield return null;
            while (!start.Ready) yield return null;

            // Over it, on the right-hand lane.
            var line = new Vector3[pts.Length];
            for (int i = 0; i < pts.Length; i++) line[i] = new Vector3(pts[i].x, pts[i].h, pts[i].z - 1.8f);
            var car = Make("sedan", new Vector3(pts[0].x - 14f, MapLayout.HeightAt(pts[0].x - 14f, pts[0].z) + 0.02f, pts[0].z - 1.8f), 90f);
            start.streamer.target = car.transform;
            car.Drive(true);
            float highest = 0f, tilt = 0f, steepest = 0f;
            yield return Follow(car, line, 14f, () =>
            {
                var p = car.transform.position;
                highest = Mathf.Max(highest, p.y - MapLayout.HeightAt(p.x, p.z));
                tilt = Mathf.Max(tilt, Mathf.Abs(Mathf.Asin(car.transform.right.y) * Mathf.Rad2Deg));
                steepest = Mathf.Max(steepest, Mathf.Abs(Mathf.Asin(car.transform.forward.y) * Mathf.Rad2Deg));
            });
            float top = 0f;
            foreach (var p in pts) top = Mathf.Max(top, p.h);
            Debug.Log($"[Friendvale] Flyover drive: highest {highest:0.00} m of {top:0.00}, leans {tilt:0.0} degrees, slope {steepest:0.0} degrees.");
            Assert.AreEqual(top, highest, 0.35f, "The car should cross the top of the flyover");
            Assert.Less(tilt, 6f, "The car leaned too far");

            // Stops, and stands still.
            car.Gas = 0f; car.Wheel = 0f;
            for (int i = 0; i < 200; i++) { car.Brake = car.Speed > 0.4f ? 1f : 0f; yield return new WaitForFixedUpdate(); }
            Assert.Less(Mathf.Abs(car.Speed), 0.15f, "The car should stand still");

            // Under it, along Main Street.
            float mx = pts[pts.Length / 2].x + 1.8f, z0 = pts[0].z - 40f;
            start.Go(mx - 4f, z0, 0f);
            yield return null;
            while (!start.Ready) yield return null;
            start.streamer.target = car.transform;
            car.Stand(new Vector3(mx, MapLayout.HeightAt(mx, z0) + 0.02f, z0), 0f);
            var under = new Vector3[17];
            for (int i = 0; i < under.Length; i++) under[i] = new Vector3(mx, 0f, z0 + i * 5f);
            highest = 0f;
            float lowest = 1f;
            yield return Follow(car, under, 12f, () =>
            {
                var p = car.transform.position;
                highest = Mathf.Max(highest, p.y - MapLayout.HeightAt(p.x, p.z));
                lowest = Mathf.Min(lowest, p.y - MapLayout.HeightAt(p.x, p.z));
            });
            Debug.Log($"[Friendvale] Drive on the street: {lowest:0.00} to {highest:0.00} m beside the map's height.");
            Assert.Greater(lowest, -0.12f, "The wheels should stand on the street, not in it");
            Assert.Less(highest, 0.5f, "The car should pass under the flyover on the street");
            Object.Destroy(car.gameObject);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Player_GetsIn_Drives_AndGetsOut()
        {
            yield return World();
            var start = Object.FindFirstObjectByType<WorldStart>();
            for (int i = 0; i < 120; i++) yield return null;
            Assert.IsNotNull(CarPark.Current, "No cars in the town");
            Assert.Greater(CarPark.Current.Cars.Count, 3, "Cars should stand near the square");
            var ride = Ride.Current;
            CarBody near = null;
            float best = float.MaxValue;
            foreach (var c in CarPark.Current.Cars)
            {
                float d = Vector3.Distance(c.transform.position, start.player.transform.position);
                if (d < best) { best = d; near = c; }
            }
            var feet = start.player.GetComponent<CharacterController>();
            feet.enabled = false;
            start.player.transform.position = CarPark.Door(near, -1) + Vector3.up * 0.1f;
            feet.enabled = true;
            yield return null; yield return null;
            Assert.AreSame(near, ride.Beside, "The button should show beside the car");
            ride.GetIn(near);
            for (float t = 0f; ride.Moving && t < 5f; t += Time.deltaTime) yield return null;
            Assert.IsFalse(ride.Moving, "Getting in should take a second");
            Assert.AreEqual(0f, near.Car.LeftDoor, "The door is shut again");
            var body = Friendvale.People.PlayerBody.Current;
            Assert.IsTrue(body.Away && !body.Person.Hidden, "The player's body sits in the car");
            Assert.Less(Vector3.Distance(body.Person.transform.position, near.transform.position), 0.1f, "The body goes with the car");
            ride.Led = true;
            var from = near.transform.position;
            for (int i = 0; i < 100; i++) { near.Gas = 0.7f; yield return new WaitForFixedUpdate(); }
            Assert.Greater(Vector3.Distance(from, near.transform.position), 2f, "The car should have moved");
            Assert.Less(Vector3.Distance(start.player.transform.position, near.transform.position), 3f, "The player goes along");
            // The camera at 30 pictures a second, through a bend: it turns evenly and never nods with the springs.
            Time.captureFramerate = 30;
            var eye = Camera.main.transform;
            float jerk = 0f, nod = 0f, was = 0f; var last = eye.rotation;
            for (int i = 0; i < 90; i++)
            {
                near.Gas = near.Speed < 9f ? 0.6f : 0.1f; near.Wheel = i < 30 ? 0f : i < 60 ? 0.35f : 0f;
                yield return null;
                float turned = Mathf.DeltaAngle(last.eulerAngles.y, eye.eulerAngles.y);
                if (i > 3) { jerk = Mathf.Max(jerk, Mathf.Abs(turned - was)); nod = Mathf.Max(nod, Mathf.Abs(Mathf.DeltaAngle(last.eulerAngles.x, eye.eulerAngles.x))); }
                was = turned; last = eye.rotation;
            }
            Time.captureFramerate = 0;
            near.Wheel = 0f;
            Debug.Log($"[Friendvale] Driving camera at 30 a second: its turning changes by {jerk:0.00} degrees a picture at most, nods {nod:0.00}.");
            Assert.Less(jerk, 0.9f, "The camera swings without a jerk");
            Assert.Less(nod, 0.5f, "The camera keeps bumps out of the picture");
            near.Gas = 0f;
            for (int i = 0; i < 150; i++) { near.Brake = near.Speed > 0.4f ? 1f : 0f; yield return new WaitForFixedUpdate(); }
            ride.Led = false;
            ride.GetOut();
            for (float t = 0f; ride.Moving && t < 5f; t += Time.deltaTime) yield return null;
            yield return null;
            Assert.IsNull(ride.In);
            Assert.IsFalse(body.Away, "The body walks by itself again");
            Assert.IsTrue(start.player.enabled && start.player.HasCamera, "The player walks again");
            var p = start.player.transform.position;
            Assert.Greater(Vector3.Distance(p, near.transform.position), 1f, "The player stands beside the car");
            for (int i = 0; i < 100; i++) yield return new WaitForFixedUpdate();
            Assert.IsTrue(near.Rigid.isKinematic, "A car left alone is parked and costs nothing");
        }

        /// <summary>A scene drives a car along its own line: the same drive every time, on its wheels.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Scene_DrivesACar_AlongALine()
        {
            yield return World();
            var car = new GameObject("Scene car").AddComponent<Car>();
            car.Show(CarKinds.Find("coupe"), Color.red);
            var drive = new CarScene(car, new[] { new Vector3(1035f, 0f, 967.8f), new Vector3(1000f, 0f, 967.8f), new Vector3(975f, 0f, 967.8f), new Vector3(961.8f, 0f, 985f), new Vector3(961.8f, 0f, 1020f) });
            float time = 0f;
            while (!drive.Arrived && time < 40f) { drive.Step(9f, 1f / 30f); time += 1f / 30f; }
            Assert.IsTrue(drive.Arrived);
            Assert.Greater(car.transform.up.y, 0.98f);
            Assert.AreEqual(MapLayout.HeightAt(car.transform.position.x, car.transform.position.z), car.transform.position.y, 0.4f);
            Object.Destroy(car.gameObject);
        }
    }
}
