using System.Collections;
using Friendvale.Cars;
using Friendvale.Places;
using Friendvale.World.Map;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Friendvale.Tests
{
    /// <summary>A day in a car's life, in the real town: it is filled up, washed, crashed, runs dry, is towed and mended.</summary>
    public class PlacesPlayTests
    {
        static WorldStart start;

        static IEnumerator Wait(System.Func<bool> until, float seconds)
        {
            for (float t = 0f; !until() && t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        /// <summary>The player's car: the one from the square, brought along and driven.</summary>
        static IEnumerator Bring(CarBody car, Vector3 to, float turn)
        {
            start.Go(to.x, to.z, 0.3f);
            car.Stand(to + Vector3.up * 0.05f, turn);
            yield return null;
            yield return Wait(() => start.Ready, 30f);
            car.Stand(new Vector3(to.x, Floor(to) + 0.03f, to.z), turn);
            yield return null;
        }

        /// <summary>The place itself brought the car in exactly, whichever way round it came.</summary>
        static void Stands(CarBody car, Vector3 at, Vector3 along, string where)
        {
            var off = car.transform.position - at;
            Assert.Less(new Vector2(off.x, off.z).magnitude, 0.08f, $"Not in {where}: {off:0.00}");
            Assert.Less(Mathf.Abs(off.y), 0.15f, $"Not on the ground of {where}: {off:0.00}");
            Assert.Greater(Mathf.Abs(Vector3.Dot(car.transform.forward, along)), 0.9995f, $"Askew in {where}");
        }

        static float Floor(Vector3 at) => Physics.Raycast(at + Vector3.up * 2f, Vector3.down, out var hit, 5f, CarBody.Ground, QueryTriggerInteraction.Ignore) ? hit.point.y : at.y;

        [UnityTest, Timeout(400000)]
        public IEnumerator Car_IsFilled_Washed_Broken_Towed_AndMended()
        {
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            start = Object.FindFirstObjectByType<WorldStart>();
            yield return Wait(() => start.Ready, 30f);
            for (int i = 0; i < 60; i++) yield return null;
            var places = Friendvale.Places.Places.Current;
            Assert.IsNotNull(places, "The player finds the places for cars");
            Assert.AreEqual(3, places.All.Count, "Garage, car wash and petrol station are on the map");

            var ride = Ride.Current;
            CarBody car = null;
            foreach (var c in CarPark.Current.Cars) if (!c.Car.Kind.electric) { car = c; break; }
            Assert.IsNotNull(car);
            var feet = start.player.GetComponent<CharacterController>();
            feet.enabled = false; start.player.transform.position = CarPark.Door(car, -1) + Vector3.up * 0.1f; feet.enabled = true;
            yield return null; yield return null;
            ride.GetIn(car);
            yield return Wait(() => !ride.Moving, 6f);
            Assert.AreSame(car, ride.In);
            ride.Led = false;

            // The petrol station.
            var petrol = places.Petrol;
            var look = car.Car.Look; look.fuel = 0.30f; look.dust = look.dustTop = 0.9f; car.Car.Wear(look);
            yield return Bring(car, petrol.Yard.TransformPoint(new Vector3(ServicePlaces.Pumps[0] + 2.2f, 0f, -ServicePlaces.Lane - 0.9f)), petrol.Yard.eulerAngles.y - 78f);
            yield return Wait(() => petrol.Inside && Deed.Icon != null, 20f);
            Assert.IsTrue(petrol.Inside, "The shop's inside is there");
            Assert.AreEqual("pump", Deed.Icon, "Somewhere beside a pump the car can be filled");
            Assert.Less(Mathf.Abs(car.transform.position.y - petrol.Yard.position.y), 0.12f, "The car stands on the yard");
            Deed.Press();
            yield return Wait(() => car.Car.Look.fuel > 0.33f, 15f);
            Stands(car, petrol.Yard.TransformPoint(new Vector3(ServicePlaces.Pumps[0], 0f, -ServicePlaces.Lane)), petrol.Yard.right, "the bay");
            yield return Wait(() => car.Car.Look.fuel >= 0.99f, 20f);
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(1f, car.Car.Look.fuel, 0.03f, "Filled up");
            Assert.AreNotEqual("stop", Deed.Icon, "and the hose hangs on its pump again");

            // The wash.
            var wash = places.Wash;
            yield return Bring(car, wash.Home.TransformPoint(new Vector3(-9f, 0f, 0.6f)), wash.Home.eulerAngles.y + 97f);
            yield return Wait(() => wash.Inside && Deed.Icon == "wash", 20f);
            Assert.AreEqual("wash", Deed.Icon, "Before the door the wash can be started");
            Deed.Press();
            yield return null; yield return null;
            Assert.IsTrue(wash.Washing && car.Held);
            yield return Wait(() => Deed.Words == "Washing", 15f);
            Stands(car, wash.Home.position, wash.Home.right, "the middle of the hall");
            float most = 0f;
            for (float t = 0f; wash.Washing && t < 60f; t += Time.unscaledDeltaTime) { most = Mathf.Max(most, Puffs.Count); yield return null; }
            Assert.IsFalse(wash.Washing || car.Held, "The wash comes to an end and lets the car go");
            Assert.Less(car.Car.Look.dust + car.Car.Look.dustTop, 0.02f, "Clean");
            Assert.Greater(most, 30f, "Water and foam were to be seen");
            Debug.Log($"[Friendvale] Washed; {most:0} drops and flakes at most.");

            // Onto the lift, from the yard.
            yield return Bring(car, places.Garage.Home.TransformPoint(new Vector3(ServicePlaces.LiftX - 0.7f, 0f, ServicePlaces.LiftZ - 8f)), places.Garage.Home.eulerAngles.y + 6f);
            yield return Wait(() => places.Garage.Inside && Deed.Icon == "wrench", 20f);
            Assert.AreEqual("wrench", Deed.Icon, "Before the lift the workshop can be opened");
            Deed.Press();
            yield return null; yield return null;
            Assert.IsTrue(car.Held, "It rolls by itself");
            yield return Wait(() => !car.Held, 15f);        // no screen in tests, so nothing opens
            Stands(car, places.Garage.Home.TransformPoint(new Vector3(ServicePlaces.LiftX, 0f, ServicePlaces.LiftZ)), places.Garage.Home.forward, "the lift");

            // A crash at 60 km/h, then no petrol: it stays where it is, and a tow brings it to the lift.
            car.Damage.Set(new CarHurt());
            var hurt = car.Damage.Hurt.Copy();
            hurt.Take(new Vector3(0.4f, 0.55f, car.Car.Model.Box.max.z), new Vector3(0f, 0f, -1f), 17f, 0.6f, car.Car.Model.Box.extents, car.Car.Model.Axles, 0.5f);
            car.Damage.Set(hurt);
            yield return Wait(() => !car.Damage.Busy, 10f);
            Assert.IsNotNull(car.Car.Shaped, "The car has its own bent shape");
            Assert.Greater(car.Damage.Hurt.Part(0), 0.2f);
            look = car.Car.Look; look.fuel = 0f; car.Car.Wear(look);
            var square = MapLayout.Current.town.square;
            yield return Bring(car, new Vector3(square.x, MapLayout.HeightAt(square.x, square.z - 22f), square.z - 22f), 90f);
            for (int i = 0; i < 40; i++) { car.Gas = 1f; yield return new WaitForFixedUpdate(); }
            car.Gas = 0f;
            Assert.IsTrue(car.Damage.Dry && car.Damage.Stuck, "Without petrol it stays");
            yield return Wait(() => Deed.Icon == "tow", 8f);
            Assert.AreEqual("tow", Deed.Icon, "Somebody can be called");
            Deed.Press();
            float dark = 0f;
            for (float t = 0f; t < 60f && (t < 0.5f || places.Towing || places.Dark > 0f); t += Time.unscaledDeltaTime) { dark = Mathf.Max(dark, places.Dark); yield return null; }
            Assert.AreEqual(1f, dark, "The picture went dark");
            Assert.IsNull(ride.In);
            Assert.IsTrue(places.Garage.Has(car), "The car stands on the garage's lift");
            Assert.Greater(car.Car.Look.fuel, 0.2f);
            Assert.Less(Vector3.Distance(start.player.transform.position, car.transform.position), 5f, "and the player beside it");
            yield return Wait(() => Deed.Icon == "wrench", 8f);
            Assert.AreEqual("wrench", Deed.Icon);

            // The garage: up it goes, whole again, new paint and wheels.
            var garage = places.Garage;
            garage.Do();        // no screen in tests: Do finds the car, Enter is what the screen calls
            garage.Enter();
            yield return new WaitForSeconds(2f);
            Assert.Greater(car.transform.position.y - garage.Home.position.y, 0.4f, "It hangs on the lift");
            garage.Repair();
            Assert.Less(garage.Work, 1f);
            yield return Wait(() => garage.Work >= 1f && !car.Damage.Busy, 25f);
            for (int i = 0; i < 5; i++) Assert.AreEqual(0f, garage.Hurt(i), 0.001f, "part " + i);
            garage.ColourNow = 13; Assert.AreEqual(13, garage.ColourNow);
            garage.FinishNow = 1; Assert.AreEqual(1, garage.FinishNow);
            int rim = garage.RimNow == 1 ? 2 : 1;
            garage.RimNow = rim;
            yield return Wait(() => !car.Damage.Busy, 10f);
            yield return null;
            Assert.AreEqual(rim, garage.RimNow); Assert.IsNotNull(car.Car.Shaped?.Rims, "Other wheels");
            garage.Leave();
            for (int i = 0; i < 30; i++) yield return null;
            Assert.IsFalse(car.Held);
            Assert.Less(Mathf.Abs(car.transform.position.y - garage.Home.position.y), 0.12f, "Down again");

            // Far away nothing of it is left.
            start.Go(square.x, square.z, 0.3f);
            yield return null;
            yield return Wait(() => start.Ready, 30f);
            for (int i = 0; i < 30; i++) yield return null;
            Assert.IsFalse(garage.Inside || wash.Inside || petrol.Inside, "Insides are gone when nobody is near");
            PlayerPrefs.DeleteKey("cars.looks");
        }
    }
}
