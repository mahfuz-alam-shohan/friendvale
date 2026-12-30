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

    /// <summary>One car as it is now: what friends' phones tell each other.</summary>
    public struct CarNow
    {
        public Vector3 Place;
        public float Turn;
        public CarLook Look;
        public CarHurt Hurt;
        /// <summary>Seconds since it caught fire, below 0 when it doesn't burn.</summary>
        public float Burning;
    }

    /// <summary>
    /// The cars that stand in the town, from Resources/Cars/parked.json. Only those near the player exist; one that was driven
    /// stays where it was left.
    /// </summary>
    public sealed class CarPark : MonoBehaviour
    {
        const float Near = 150f, Far = 190f;

        public static CarPark Current { get; private set; }
        public readonly List<CarBody> Cars = new List<CarBody>();

        /// <summary>In a friend's world the cars are the friend's: this phone's own ones wait until the player is back, and nothing there is saved here.</summary>
        public bool Guest { get; private set; }

        sealed class Kept { public CarLook Look; public CarHurt Hurt; }
        Kept[] theirs;          // how the cars of a friend's world are, while Guest
        ParkedCar[] home;       // where they stood when the game began
        CarBody borrowed;       // the car the player came home in: the friend's, never saved here

        ParkedCar[] all;
        CarBody[] made;
        Transform player;
        int next;

        void Awake()
        {
            Current = this;
            all = JsonUtility.FromJson<ParkedCars>(Resources.Load<TextAsset>("Cars/parked").text).cars;
            made = new CarBody[all.Length];
            theirs = new Kept[all.Length];
            home = Array.ConvertAll(all, p => new ParkedCar { id = p.id, x = p.x, z = p.z, turn = p.turn });
        }

        void OnDestroy() { Keep(); if (Current == this) Current = null; }
        void OnApplicationPause(bool away) { if (away) Keep(); }

        /// <summary>Saves what is new about the cars that were driven.</summary>
        public void Keep()
        {
            if (Guest) return;
            foreach (var c in Cars) if (c != null && c.Used && c != borrowed) CarLooks.Set(c.Number, c.Car.Look, c.Damage.Hurt);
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
                Away(next);
            }
        }

        CarBody Park(ParkedCar p)
        {
            var kind = CarKinds.Find(p.kind);
            var car = new GameObject(kind.name).AddComponent<Car>();
            car.transform.SetParent(transform, false);
            How(p, out var look, out var hurt);
            car.Show(kind, look);
            var body = CarBody.Make(car);
            body.Number = p.id;
            var at = new Vector3(p.x, MapLayout.HeightAt(p.x, p.z), p.z);
            if (Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out var hit, 6f, CarBody.Ground, QueryTriggerInteraction.Ignore)) at.y = Mathf.Max(at.y, hit.point.y);
            body.Stand(at, p.turn);
            if (hurt != null) body.Damage.Set(hurt);
            Cars.Add(body);
            return body;
        }

        /// <summary>How a car that isn't here is: as a friend's world says, as it was saved, or as it came.</summary>
        void How(ParkedCar p, out CarLook look, out CarHurt hurt)
        {
            var kept = Guest ? theirs[Array.IndexOf(all, p)] : null;
            if (kept != null) { look = kept.Look; hurt = kept.Hurt; return; }
            if (!Guest && CarLooks.Find(p.id, out look, out hurt)) return;
            var kind = CarKinds.Find(p.kind);
            look = new CarLook(string.IsNullOrEmpty(p.finish) ? kind.finish : p.finish, kind.Colour(p.colour), p.dust, 0.35f + 0.6f * Mathf.Repeat(p.id * 0.618f, 1f));
            hurt = null;
        }

        /// <summary>Takes a car off the street; how it is stays known.</summary>
        void Away(int i)
        {
            var body = made[i];
            if (Guest) theirs[i] = new Kept { Look = body.Car.Look, Hurt = body.Damage.Hurt.Copy() };
            else if (body == borrowed) borrowed = null;
            else if (body.Used) CarLooks.Set(body.Number, body.Car.Look, body.Damage.Hurt);
            Cars.Remove(body);
            Destroy(body.gameObject);
            made[i] = null;
        }

        // ---------------------------------------------------------------- together with friends

        int Of(int number) { for (int i = 0; i < all.Length; i++) if (all[i].id == number) return i; return -1; }

        /// <summary>The car with this number, while it is near enough to exist.</summary>
        public CarBody Find(int number) { int i = Of(number); return i < 0 ? null : made[i]; }

        /// <summary>
        /// Into a friend's world, or back from it. Every car goes where that world has it, apart from the one the player sits in.
        /// </summary>
        public void Visit(bool guest)
        {
            if (Guest == guest) return;
            if (guest) Keep();
            var mine = Ride.Current != null ? Ride.Current.In : null;
            Guest = guest;
            for (int i = 0; i < all.Length; i++)
            {
                theirs[i] = null;
                var body = made[i];
                if (body != null && body == mine) { if (!guest) borrowed = body; continue; }
                all[i].x = home[i].x; all[i].z = home[i].z; all[i].turn = home[i].turn;
                if (body == null) continue;
                Cars.Remove(body);
                Destroy(body.gameObject);
                made[i] = null;
            }
        }

        /// <summary>How a car is now, whether it is near or not. False for a number that doesn't exist.</summary>
        public bool Read(int number, out CarNow now)
        {
            now = default;
            int i = Of(number);
            if (i < 0) return false;
            var body = made[i];
            if (body != null)
            {
                now = new CarNow { Place = body.transform.position, Turn = body.transform.eulerAngles.y, Look = body.Car.Look, Hurt = body.Damage.Hurt, Burning = body.Damage.Burning };
                return true;
            }
            var p = all[i];
            How(p, out var look, out var hurt);
            now = new CarNow { Place = new Vector3(p.x, MapLayout.HeightAt(p.x, p.z), p.z), Turn = p.turn, Look = look, Hurt = hurt ?? new CarHurt(), Burning = -1f };
            return true;
        }

        /// <summary>A friend's phone says how a car is. stay: only its look and damage; something else moves it now.</summary>
        public void Put(int number, in CarNow now, bool stay)
        {
            int i = Of(number);
            if (i < 0) return;
            var body = made[i];
            if (body == null)
            {
                Moved(number, now.Place, now.Turn);
                if (Guest) theirs[i] = new Kept { Look = now.Look, Hurt = now.Hurt.Copy() };
                else CarLooks.Set(number, now.Look, now.Hurt);
                return;
            }
            body.Used = true;
            if (body.Car.Look.Pack() != now.Look.Pack())
            {
                bool wheels = (body.Car.Look.rims ?? "") != now.Look.rims;
                body.Car.Wear(now.Look);
                if (wheels) body.Damage.Wheels(now.Look.rims);
            }
            body.Damage.Follow(now.Hurt, now.Burning);
            if (!stay) body.Slide(now.Place, now.Turn);
        }

        /// <summary>A friend drives a car that isn't here: this is where it is, so it is there when the two meet.</summary>
        public void Moved(int number, Vector3 place, float turn)
        {
            int i = Of(number);
            if (i < 0 || made[i] != null) return;
            all[i].x = place.x; all[i].z = place.z; all[i].turn = turn;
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
