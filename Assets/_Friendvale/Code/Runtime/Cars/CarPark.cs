using System;
using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Cars
{
    [Serializable]
    public sealed class ParkedCar { public int id; public string kind, finish; public int colour; public float x, z, turn, dust; }

    [Serializable]
    sealed class ParkedCars { public ParkedCar[] cars; }

    /// <summary>
    /// The cars that stand in the town, from Resources/Cars/parked.json. Only those near the player exist; one that was driven
    /// stays where it was left.
    /// </summary>
    public sealed class CarPark : MonoBehaviour
    {
        const float Near = 150f, Far = 190f;

        public static CarPark Current { get; private set; }
        public readonly List<CarBody> Cars = new List<CarBody>();

        ParkedCar[] all;
        CarBody[] made;
        Transform player;
        int next;

        void Awake()
        {
            Current = this;
            all = JsonUtility.FromJson<ParkedCars>(Resources.Load<TextAsset>("Cars/parked").text).cars;
            made = new CarBody[all.Length];
        }

        void OnDestroy() { Keep(); if (Current == this) Current = null; }
        void OnApplicationPause(bool away) { if (away) Keep(); }

        /// <summary>Saves what is new about the cars that were driven.</summary>
        public void Keep()
        {
            foreach (var c in Cars) if (c != null && c.Used) CarLooks.Set(c.Number, c.Car.Look, c.Damage.Hurt);
            CarLooks.Save();
        }

        public void Begin(Transform who) => player = who;

        void Update()
        {
            if (player == null || all.Length == 0) return;
            // One look a frame is enough: nobody drives past a hundred metres of cars in that time.
            next = (next + 1) % all.Length;
            var p = all[next];
            var body = made[next];
            float x = p.x - player.position.x, z = p.z - player.position.z, d = x * x + z * z;
            if (body == null)
            {
                if (d < Near * Near) made[next] = Park(p);
            }
            else if (d > Far * Far && !body.Driven)
            {
                p.x = body.transform.position.x; p.z = body.transform.position.z; p.turn = body.transform.eulerAngles.y;
                x = p.x - player.position.x; z = p.z - player.position.z;
                if (x * x + z * z < Far * Far) return;
                if (body.Used) CarLooks.Set(body.Number, body.Car.Look, body.Damage.Hurt);
                Cars.Remove(body);
                Destroy(body.gameObject);
                made[next] = null;
            }
        }

        CarBody Park(ParkedCar p)
        {
            var kind = CarKinds.Find(p.kind);
            var car = new GameObject(kind.name).AddComponent<Car>();
            car.transform.SetParent(transform, false);
            car.Show(kind, CarLooks.Find(p.id, out var own, out var hurt) ? own : new CarLook(string.IsNullOrEmpty(p.finish) ? kind.finish : p.finish, kind.Colour(p.colour), p.dust, 0.35f + 0.6f * Mathf.Repeat(p.id * 0.618f, 1f)));
            var body = CarBody.Make(car);
            body.Number = p.id;
            var at = new Vector3(p.x, MapLayout.HeightAt(p.x, p.z), p.z);
            if (Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out var hit, 6f, CarBody.Ground, QueryTriggerInteraction.Ignore)) at.y = Mathf.Max(at.y, hit.point.y);
            body.Stand(at, p.turn);
            if (hurt != null) body.Damage.Set(hurt);
            Cars.Add(body);
            return body;
        }

        /// <summary>The nearest car whose driver's door is within reach.</summary>
        public CarBody InReach(Vector3 who, float reach)
        {
            CarBody best = null;
            foreach (var c in Cars)
            {
                if (c == null) continue;
                float d = Vector3.Distance(who, c.transform.position);
                if (d > 6f) continue;
                d = Mathf.Min(Vector3.Distance(who, Door(c, -1)), Vector3.Distance(who, Door(c, 1)));
                if (d < reach) { reach = d; best = c; }
            }
            return best;
        }

        /// <summary>Where somebody stands to get in or out; side -1 is the driver's.</summary>
        public static Vector3 Door(CarBody c, int side)
        {
            var seat = c.Car.Kind.seats[0];
            return c.transform.TransformPoint(new Vector3(side * (c.Car.Model.Axles.x + 0.75f), 0f, seat.z + 0.2f));
        }
    }
}
