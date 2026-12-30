using System.Collections;
using Friendvale.Cars;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Friendvale.Tests
{
    /// <summary>
    /// Measured test drives of the real car in Unity's physics, on a test track above the world: standing, stopping, a lane change, a bend,
    /// a kerb, a wall, and the town's own cones and signs. Numbers go to the log.
    /// </summary>
    public class CarMotionTests
    {
        const float High = 200f;
        GameObject track;
        CarBody car;

        static IEnumerator World()
        {
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            var start = Object.FindFirstObjectByType<WorldStart>();
            float waited = 0f;
            while (!start.Ready && waited < 30f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(start.Ready, "World didn't finish loading in 30 s");
        }

        GameObject Box(Vector3 middle, Vector3 size, Quaternion turn)
        {
            if (track == null) track = new GameObject("Test track");     // after the world is there: loading it clears what was before
            var go = new GameObject("Track");
            go.transform.SetParent(track.transform, false);
            go.transform.SetPositionAndRotation(middle, turn);
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        void Flat() => Box(new Vector3(1000f, High - 0.5f, 1000f), new Vector3(900f, 1f, 900f), Quaternion.identity);

        void Make(string kind, Vector3 place, float turn)
        {
            var c = new GameObject("Test car").AddComponent<Car>();
            c.Show(CarKinds.Find(kind), Color.gray);
            car = CarBody.Make(c);
            car.Stand(place, turn);
            car.Drive(true);
        }

        [TearDown] public void End()
        {
            if (car != null) Object.Destroy(car.gameObject);
            if (track != null) Object.Destroy(track);
        }

        static float Lean(Transform t) => Mathf.Abs(Mathf.Asin(Mathf.Clamp(t.right.y, -1f, 1f)) * Mathf.Rad2Deg);
        static float Nod(Transform t) => Mathf.Abs(Mathf.Asin(Mathf.Clamp(t.forward.y, -1f, 1f)) * Mathf.Rad2Deg);

        IEnumerator Reach(float speed)
        {
            for (int i = 0; i < 1500 && car.Speed < speed; i++) { car.Gas = 1f; car.Wheel = 0f; yield return new WaitForFixedUpdate(); }
            Assert.GreaterOrEqual(car.Speed, speed - 0.01f, "The car should reach the speed");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator EveryCar_StandsStill_OnFlatAndOnASlope()
        {
            yield return World();
            var tilt = Quaternion.Euler(-8.5f, 0f, 0f);      // 15 percent
            Flat();
            Box(new Vector3(1000f, High + 60f, 1000f) + tilt * Vector3.down * 0.5f, new Vector3(60f, 1f, 60f), tilt);
            foreach (var kind in CarKinds.All)
                foreach (bool slope in new[] { false, true })
                {
                    Make(kind.id, slope ? new Vector3(1000f, High + 60.05f, 1000f) : new Vector3(900f, High + 0.02f, 900f), 0f);
                    if (slope) { car.transform.rotation = tilt; car.Rigid.rotation = tilt; }
                    for (int i = 0; i < 100; i++) yield return new WaitForFixedUpdate();
                    var from = car.Rigid.position; var was = from; var turned = car.Rigid.rotation;
                    float jitter = 0f, twist = 0f;
                    for (int i = 0; i < 150; i++)
                    {
                        yield return new WaitForFixedUpdate();
                        jitter = Mathf.Max(jitter, (car.Rigid.position - was).magnitude);
                        twist = Mathf.Max(twist, Quaternion.Angle(turned, car.Rigid.rotation));
                        was = car.Rigid.position;
                    }
                    float creep = (was - from).magnitude;
                    Debug.Log($"[Friendvale] {kind.id} at rest{(slope ? " on 15 percent" : "")}: creeps {creep * 1000f:0.00} mm in 3 s, moves {jitter * 1000f:0.000} mm a step, turns {twist:0.000} degrees, {car.Touching} wheels.");
                    Assert.AreEqual(4, car.Touching, kind.id);
                    Assert.Less(creep, 0.004f, kind.id + " creeps");
                    Assert.Less(jitter, 0.0005f, kind.id + " trembles");
                    Object.Destroy(car.gameObject);
                    yield return null;
                }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TestDrive_Stop_LaneChange_Bend_AndBack()
        {
            yield return World();
            Flat();
            foreach (var id in new[] { "sedan", "suv", "coupe" })
            {
                // From 100 to nothing.
                Make(id, new Vector3(900f, High + 0.02f, 650f), 0f);
                yield return Reach(27.8f);
                var from = car.Rigid.position;
                float nod = 0f, time = 0f, aside = car.Rigid.position.x;
                car.Gas = 0f; car.Brake = 1f;
                for (; car.Speed > 0.05f && time < 8f; time += Time.fixedDeltaTime) { nod = Mathf.Max(nod, Nod(car.transform)); yield return new WaitForFixedUpdate(); }
                float stop = car.Rigid.position.z - from.z;
                aside = Mathf.Abs(car.Rigid.position.x - aside);
                Debug.Log($"[Friendvale] {id}: 100 to 0 in {stop:0.0} m, {time:0.0} s, nods {nod:0.0} degrees, {aside * 100f:0} cm off its line.");
                Assert.Less(stop, 56f); Assert.Greater(stop, 36f);
                Assert.Less(nod, 4f); Assert.Less(aside, 0.4f);

                // Backwards: the same pedal, after a moment's rest.
                for (int i = 0; i < 125; i++) { car.Brake = 1f; yield return new WaitForFixedUpdate(); }
                Assert.Less(car.Speed, -1f, id + " should go backwards");
                car.Brake = 0f; car.Gas = 0f;
                Object.Destroy(car.gameObject);
                yield return null;

                // A lane to the left at 80, then straight on: hands left, right, middle.
                Make(id, new Vector3(1000f, High + 0.02f, 650f), 0f);
                yield return Reach(22.2f);
                float x0 = car.Rigid.position.x, lean = 0f, slip = 0f;
                int least = 4;
                for (int i = 0; i < 200; i++)
                {
                    float t = i * Time.fixedDeltaTime;
                    car.Wheel = t < 0.7f ? -0.35f : t < 1.4f ? 0.35f : 0f;
                    car.Gas = car.Speed < 22.2f ? 0.5f : 0f;
                    yield return new WaitForFixedUpdate();
                    lean = Mathf.Max(lean, Lean(car.transform)); least = Mathf.Min(least, car.Touching);
                    var v = car.transform.InverseTransformDirection(car.Rigid.linearVelocity);
                    slip = Mathf.Max(slip, Mathf.Abs(Mathf.Atan2(v.x, v.z)) * Mathf.Rad2Deg);
                }
                float moved = x0 - car.Rigid.position.x, off = Mathf.Abs(Mathf.DeltaAngle(0f, car.transform.eulerAngles.y)), swings = Mathf.Abs(car.Rigid.angularVelocity.y);
                Debug.Log($"[Friendvale] {id}: lane change at 80: {moved:0.0} m aside, ends {off:0.0} degrees off, leans {lean:0.0}, slips {slip:0.0} degrees, still turns {swings:0.000} rad/s.");
                Assert.Greater(moved, 1.5f); Assert.Less(moved, 12f);
                Assert.Less(off, 9f); Assert.Less(lean, 7f); Assert.Less(slip, 7f); Assert.Less(swings, 0.03f);
                Assert.AreEqual(4, least, "All wheels stay down");

                // Full lock at 60: it goes round, leans a little and never spins or lifts a wheel.
                lean = slip = 0f; least = 4;
                float turn = 0f, was = car.transform.eulerAngles.y;
                for (int i = 0; i < 300; i++)
                {
                    car.Wheel = 1f; car.Gas = car.Speed < 16.7f ? 0.6f : 0f;
                    yield return new WaitForFixedUpdate();
                    turn += Mathf.DeltaAngle(was, car.transform.eulerAngles.y); was = car.transform.eulerAngles.y;
                    lean = Mathf.Max(lean, Lean(car.transform)); least = Mathf.Min(least, car.Touching);
                    var v = car.transform.InverseTransformDirection(car.Rigid.linearVelocity);
                    slip = Mathf.Max(slip, Mathf.Abs(Mathf.Atan2(v.x, v.z)) * Mathf.Rad2Deg);
                }
                Debug.Log($"[Friendvale] {id}: full lock at 60 for 6 s: {turn:0} degrees round, leans {lean:0.0}, slips {slip:0.0} degrees, at least {least} wheels down, speed {car.Speed * 3.6f:0} km/h.");
                Assert.Greater(turn, 120f); Assert.Less(lean, 7f); Assert.Less(slip, 14f); Assert.GreaterOrEqual(least, 3);
                Object.Destroy(car.gameObject);
                yield return null;
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Kerb_Wall_AndRoof()
        {
            yield return World();
            Flat();
            // Up a kerb and down again, at walking pace, at 30 and slantwise at 40.
            Box(new Vector3(1000f, High + 0.065f, 1000f), new Vector3(200f, 0.13f, 8f), Quaternion.identity);
            foreach (var (speed, slant) in new[] { (2.5f, 0f), (8.3f, 0f), (11f, 55f) })
            {
                var way = Quaternion.Euler(0f, slant, 0f) * Vector3.forward;
                Make("sedan", new Vector3(1000f, High + 0.02f, 1000f) - way * 34f, slant);
                float tilt = 0f, jolt = 0f, was = 0f, high = 0f;
                for (int i = 0; i < 1500 && Vector3.Dot(car.Rigid.position - new Vector3(1000f, High, 1000f), way) < 25f; i++)
                {
                    car.Gas = car.Speed < speed ? 0.6f : 0f;
                    yield return new WaitForFixedUpdate();
                    float up = car.Rigid.linearVelocity.y;
                    jolt = Mathf.Max(jolt, Mathf.Abs(up - was) / Time.fixedDeltaTime / 9.81f); was = up;
                    tilt = Mathf.Max(tilt, Mathf.Max(Lean(car.transform), Nod(car.transform)));
                    high = Mathf.Max(high, car.Rigid.position.y - High);
                }
                float off = Mathf.Abs(Mathf.DeltaAngle(slant, car.transform.eulerAngles.y));
                Debug.Log($"[Friendvale] Kerb at {speed * 3.6f:0} km/h, {slant:0} degrees: tilts {tilt:0.0}, jolts {jolt:0.0} g, highest {high * 100f:0} cm, {off:0.0} degrees off its way.");
                Assert.Greater(Vector3.Dot(car.Rigid.position - new Vector3(1000f, High, 1000f), way), 20f, "The car should get over a kerb");
                Assert.Less(tilt, 9f); Assert.Less(high, 0.45f); Assert.Less(off, 12f);
                Object.Destroy(car.gameObject);
                yield return null;
            }

            // Into a wall at 60: it stops there, bounces back a little and stays on its wheels.
            Box(new Vector3(800f, High + 2f, 1100f), new Vector3(40f, 4f, 0.5f), Quaternion.identity);
            Make("sedan", new Vector3(800f, High + 0.02f, 1040f), 0f);
            float hit = 0f, furthest = 0f, back = 0f, lean = 0f;
            var side = CarSide.Roof;
            car.Hit += c => { if (c.Fast > hit) { hit = c.Fast; side = c.Side; } };
            yield return Reach(16f);
            for (int i = 0; i < 250; i++)
            {
                car.Gas = hit > 0f ? 0f : 0.6f;
                yield return new WaitForFixedUpdate();
                furthest = Mathf.Max(furthest, car.Rigid.position.z); back = Mathf.Min(back, car.Speed); lean = Mathf.Max(lean, Mathf.Max(Lean(car.transform), Nod(car.transform)));
            }
            Debug.Log($"[Friendvale] Wall: hit at {hit * 3.6f:0} km/h, nose {1099.75f - furthest - car.Car.Model.Box.max.z:0.00} m before it, back at {-back:0.0} m/s, tilts {lean:0.0} degrees.");
            Assert.Greater(hit, 12f, "The car should have run into the wall");
            Assert.AreEqual(CarSide.Front, side);
            Assert.Less(furthest + car.Car.Model.Box.max.z, 1100.1f, "Nothing gets through a wall");
            Assert.Greater(back, -5f); Assert.Less(lean, 25f); Assert.Greater(car.transform.up.y, 0.98f);
            Object.Destroy(car.gameObject);
            yield return null;

            // On its roof: after a moment it stands on its wheels.
            Make("hatch", new Vector3(900f, High + 0.02f, 900f), 0f);
            car.Rigid.position = new Vector3(900f, High + 1.9f, 900f);
            car.Rigid.rotation = Quaternion.Euler(0f, 0f, 178f);
            for (int i = 0; i < 400; i++) yield return new WaitForFixedUpdate();
            Assert.Greater(car.transform.up.y, 0.98f, "A car on its roof is put back on its wheels");
            Assert.AreEqual(High, car.transform.position.y, 0.08f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Cones_AndSigns_MoveWhenHit_AndStandAgain()
        {
            yield return World();
            var start = Object.FindFirstObjectByType<WorldStart>();
            start.Go(1000f, 1080.2f, 0f);
            yield return null;
            while (!start.Ready) yield return null;
            for (float t = 0f; t < 1f; t += Time.deltaTime) yield return null;
            int here = 0, awake = 0;
            foreach (var b in Object.FindObjectsByType<LooseBody>(FindObjectsSortMode.None)) { here++; if (!b.Rigid.IsSleeping()) awake++; Assert.IsFalse(b.Moved, b.name + " moved by itself"); }
            Debug.Log($"[Friendvale] Loose things near Garden Street: {here}, awake {awake}.");
            Assert.Greater(here, 6);
            Assert.AreEqual(0, awake, "Untouched things sleep");

            // Through the cones at the roadside.
            var cone = LooseThings.Closest(new Vector3(1044f, 0f, 1083.3f), "cone");
            Assert.IsNotNull(cone);
            var stood = cone.transform.position;
            var ground = Friendvale.World.Map.MapLayout.HeightAt(1012f, stood.z) + 0.06f;
            Make("sedan", new Vector3(1012f, ground, stood.z), 90f);
            start.streamer.target = car.transform;
            float fastest = 0f, highest = 0f;
            for (int i = 0; i < 400 && car.transform.position.x < 1062f; i++)
            {
                fastest = Mathf.Max(fastest, cone.Rigid.linearVelocity.magnitude); highest = Mathf.Max(highest, cone.transform.position.y - stood.y);
                car.Gas = car.Speed < 11f ? 0.7f : 0f;
                car.Wheel = Mathf.Clamp((car.transform.position.z - stood.z) * 0.2f + Mathf.DeltaAngle(90f, car.transform.eulerAngles.y) * -0.05f, -0.5f, 0.5f);
                yield return new WaitForFixedUpdate();
            }
            float after = car.Speed;
            for (int i = 0; i < 400; i++) { car.Gas = 0f; car.Brake = car.Speed > 0.4f ? 0.8f : 0f; yield return new WaitForFixedUpdate(); }
            float flew = Vector3.Distance(cone.transform.position, stood);
            Debug.Log($"[Friendvale] A cone hit at 40 km/h: lies {flew:0.0} m away, flew at up to {fastest * 3.6f:0} km/h and {highest:0.00} m high, asleep {cone.Rigid.IsSleeping()}, the car went on at {after * 3.6f:0} km/h.");
            Assert.IsTrue(cone.Moved);
            Assert.Greater(flew, 2f, "thrown, not driven over"); Assert.Less(flew, 45f); Assert.Less(fastest, 20f); Assert.Less(highest, 2f);
            Assert.Greater(after, 8f, "A cone hardly slows a car");
            Assert.IsTrue(cone.Rigid.IsSleeping(), "It comes to rest");
            Assert.Greater(cone.transform.position.y, stood.y - 0.2f, "It lies on the street, not in it");

            // Far away everything is put back.
            start.Go(1024f, 900f, 0f);
            yield return null;
            while (!start.Ready) yield return null;
            for (float t = 0f; t < 1f; t += Time.deltaTime) yield return null;
            Assert.IsTrue(cone == null, "Out of sight the cone stands where it belongs");
        }
    }
}
