using System.Collections.Generic;
using Friendvale.Cars;
using UnityEngine;

namespace Friendvale.Online
{
    /// <summary>
    /// The town's cars are the same cars for everybody in a world. Whoever drives one moves it on their own phone, and here it follows
    /// them. How a car is, its place, paint and damage, is told by the driver's phone, or by the one that did something to a car nobody
    /// drives. Stepped by OnlinePlay between the room and the friends' looks.
    /// </summary>
    sealed class OnlineCars
    {
        const float Meets = 12f;            // a driver is at their car when they are this near; the smooth playback may be behind for a moment
        const float WaitForDriver = 1f;     // or after this long
        const float Coasting = 10f;         // a car whose driver's phone was lost rolls out
        const float Together = 120f;

        sealed class Known
        {
            public byte[] Told;             // as everybody knows it
            public byte[] Heard;            // the last state from the room, to see a new one
            public float ToldAt = -99f;
            public bool Waits;              // to be told, as soon as there is room
            public float DriverSince = -1f, CoastsUntil = -1f;
            public int Driver;
        }

        readonly Known[] cars = new Known[65];
        readonly byte[] bytes = new byte[CarState.Most];
        OnlineRoom room;
        bool inside;                        // this phone's cars are the world's
        string world;
        float mayTell = 6f;                 // how many cars may be told right now: a few at once, then about one a second

        public void Begin(OnlineRoom room)
        {
            this.room = room;
            room.Cars.Known += Arrived;
            room.Cars.SeatLost += Lost;
            Ride.Sits += Sits;
            Ride.Left += Left;
            Ride.SeatFree = Free;
        }

        public void End()
        {
            Leave();
            Ride.Sits -= Sits;
            Ride.Left -= Left;
            Ride.SeatFree = null;
        }

        Known Of(int number) => number < 1 || number >= cars.Length ? null : cars[number] ??= new Known();

        // ---------------------------------------------------------------- seats

        void Sits(CarBody car, int seat) { if (Playing) room.Cars.Sit(car.Number, seat); }

        void Left(CarBody car, int seat)
        {
            if (!Playing) return;
            // Told before the seat is free: afterwards somebody else may already be in it.
            if (seat == 0 && inside && room.Cars.MyCar == car.Number && Of(car.Number) != null)
            {
                if (room.Cars.On) Tell(car.Number, true); else Of(car.Number).Waits = true;     // without a connection: as soon as there is one
            }
            room.Cars.GetOut();
        }

        void Lost() { if (Ride.Current != null) Ride.Current.GetOut(true); }

        bool Playing => room.State == RoomState.Here || room.State == RoomState.ComingBack;

        bool Free(CarBody car, int seat)
        {
            if (!Playing || !inside) return true;
            var it = room.Cars.Find(car.Number);
            return it == null || it.Seats[seat] == 0 || it.Seats[seat] == room.Number || !Here(it.Seats[seat]);
        }

        Friend Player(int number)
        {
            var friends = room.Friends;
            for (int i = 0; i < friends.Count; i++) if (friends[i].Number == number) return friends[i];
            return null;
        }

        bool Here(int number) { var f = Player(number); return f != null && !f.Away; }

        // ---------------------------------------------------------------- arriving and leaving

        void Arrived()
        {
            var park = CarPark.Current;
            if (park == null) { inside = false; return; }       // Step does it as soon as there is a town
            if (inside && world != room.Code) Leave();      // straight from one world into another
            world = room.Code;
            if (!inside) for (int i = 0; i < cars.Length; i++) cars[i] = null;
            park.Visit(!room.IsOwner);
            inside = true;
            // What the owner has done to their cars before is the world's too.
            if (room.IsOwner) foreach (int number in CarLooks.Numbers()) if (Of(number) != null && room.Cars.Find(number)?.State == null) Of(number).Waits = true;
            var ride = Ride.Current;
            if (ride == null || ride.In == null) { if (room.Cars.MyCar != 0) room.Cars.GetOut(); return; }
            if (!Free(ride.In, ride.Seat)) { Lost(); return; }
            if (room.Cars.MyCar != ride.In.Number) room.Cars.Sit(ride.In.Number, ride.Seat);
            if (ride.Seat == 0 && Of(ride.In.Number) != null) Of(ride.In.Number).Waits = true;
        }

        /// <summary>Alone again.</summary>
        public void Leave()
        {
            OnlinePlay.Me = null;
            OnlinePlay.Action = 0;
            Ride.Friends = false;
            if (!inside) return;
            inside = false;
            var park = CarPark.Current;
            if (park == null) return;
            foreach (var c in park.Cars) if (c != null) c.Unfollow(true);
            park.Visit(false);
        }

        // ---------------------------------------------------------------- every frame

        public void Step(float dt)
        {
            var park = CarPark.Current;
            var ride = Ride.Current;
            bool shares = room.Cars.On;
            if (park == null) { inside = false; return; }
            if (shares && !inside) Arrived();
            Ride.Friends = inside && SomebodyHere();
            // On a server that doesn't know cars yet everything stays as it was: a friend sees the player go by without the car.
            bool sits = inside && ride != null && ride.In != null;
            OnlinePlay.Me = sits ? ride.In.transform : null;
            OnlinePlay.Action = !sits ? (byte)0 : ride.Seat == 0 ? Movement.Driving : Movement.Riding;
            if (!inside) return;

            foreach (var it in room.Cars.All)
            {
                var known = Of(it.Number);
                if (known == null) continue;
                Hear(park, ride, it, known);
                Follow(park, ride, it, known, dt);
            }
            mayTell = Mathf.Min(6f, mayTell + dt * 1.2f);
            if (shares) Look(park, ride);
        }

        bool SomebodyHere()
        {
            var friends = room.Friends;
            for (int i = 0; i < friends.Count; i++) if (!friends[i].Away) return true;
            return false;
        }

        /// <summary>A friend's phone told how a car is.</summary>
        void Hear(CarPark park, Ride ride, SharedCar it, Known known)
        {
            if (it.State == null || it.State == known.Heard) return;
            known.Heard = it.State;
            if (known.Waits && !(it.Seats[0] != room.Number && Here(it.Seats[0]))) return;
            if (ride != null && ride.Own != null && ride.Own.Number == it.Number) return;     // it is this phone that knows
            if (!CarState.Unpack(it.State, out var now)) return;
            var body = park.Find(it.Number);
            park.Put(it.Number, now, body != null && (body.Followed || Here(it.Seats[0])));
            known.Told = (byte[])it.State.Clone();
            known.CoastsUntil = -1f;
        }

        /// <summary>A car that a friend drives goes where they go.</summary>
        void Follow(CarPark park, Ride ride, SharedCar it, Known known, float dt)
        {
            var body = park.Find(it.Number);
            var driver = it.Seats[0] == 0 || it.Seats[0] == room.Number ? null : Player(it.Seats[0]);
            var shown = driver != null ? driver.Shown : default;
            bool drives = driver != null && !driver.Away && shown.Action == Movement.Driving;
            if (!drives)
            {
                known.DriverSince = -1f;
                if (body != null && body.Followed)
                {
                    bool dropped = driver == null || driver.Away;
                    body.Unfollow(dropped);
                    if (dropped) known.CoastsUntil = Time.time + Coasting;
                }
                return;
            }
            var place = new Vector3(shown.X, shown.Height, shown.Z);
            float turn = shown.Direction * 360f;
            if (body == null) { park.Moved(it.Number, place, turn); return; }
            if (body.Driven) return;
            if (!body.Followed)
            {
                if (known.DriverSince < 0f || known.Driver != driver.Number) { known.DriverSince = Time.time; known.Driver = driver.Number; }
                if ((place - body.transform.position).sqrMagnitude > Meets * Meets && Time.time - known.DriverSince < WaitForDriver) return;
            }
            body.Follow(place, turn, dt);
        }

        // ---------------------------------------------------------------- telling

        void Look(CarPark park, Ride ride)
        {
            if (mayTell < 1f) return;
            for (int n = 1; n < cars.Length; n++)
            {
                if (cars[n] == null || !cars[n].Waits) continue;
                var it = room.Cars.Find(n);
                if ((it == null || it.Seats[0] == room.Number || !Here(it.Seats[0])) && Tell(n, false)) return;
                cars[n].Waits = false;
            }

            var own = ride != null ? ride.Own : null;
            foreach (var body in park.Cars)
            {
                if (body == null || body.Followed || body.Sliding || Of(body.Number) == null) continue;
                var it = room.Cars.Find(body.Number);
                if (body != own && it != null && it.Seats[0] != 0 && Here(it.Seats[0])) continue;     // theirs to tell
                var known = Of(body.Number);
                park.Read(body.Number, out var now);
                int length = CarState.Pack(now, bytes);
                if (known.Told == null) { known.Told = Copy(length); if (body != own) continue; }        // as it always stood there
                float since = Time.time - known.ToldAt;
                if (since < 0.35f) continue;
                CarState.Unpack(known.Told, out var told);
                float moved = Vector3.Distance(told.Place, now.Place);
                bool tell;
                if (CarState.OtherDamage(known.Told, bytes, length)) tell = now.Burning < 0f || body == own || known.Told[26] == 0;
                else if (CarState.OtherLook(known.Told, bytes)) tell = since > 4f;
                else if (body == own) tell = since > 20f && moved > 5f;       // where it is, the driver's own movement says
                else
                {
                    bool rests = body.Rigid.isKinematic;
                    float turned = Mathf.Abs(Mathf.DeltaAngle(told.Turn, now.Turn));
                    tell = !body.Held && (rests ? moved > 0.15f || turned > 3f : moved > 0.3f && since > 0.5f) && MineToMove(park, own, body, known);
                }
                if (tell && Tell(body.Number, false)) return;
            }
        }

        /// <summary>Who tells where a car went that nobody drives: whoever pushed it. After a driver was lost, one of those near it.</summary>
        bool MineToMove(CarPark park, CarBody own, CarBody body, Known known)
        {
            var here = body.transform.position;
            if (known.CoastsUntil > 0f)
            {
                if (Time.time > known.CoastsUntil + 5f) known.CoastsUntil = -1f;
                foreach (var f in room.Friends)
                    if (!f.Away && f.Number < room.Number && Flat(here.x - f.Shown.X, here.z - f.Shown.Z) < Together) return false;
                return true;
            }
            float mine = own != null ? Vector3.Distance(own.transform.position, here) : 25f;
            foreach (var c in park.Cars) if (c != null && c.Followed && Vector3.Distance(c.transform.position, here) < mine) return false;
            return true;
        }

        static float Flat(float x, float z) => Mathf.Sqrt(x * x + z * z);

        byte[] Copy(int length)
        {
            var c = new byte[length];
            System.Buffer.BlockCopy(bytes, 0, c, 0, length);
            return c;
        }

        bool Tell(int number, bool now)
        {
            var known = Of(number);
            var park = CarPark.Current;
            if (known == null || park == null || !now && mayTell < 1f || !park.Read(number, out var car)) return false;
            int length = CarState.Pack(car, bytes);
            room.Cars.Tell(number, bytes, length);
            known.Heard = room.Cars.Find(number)?.State;
            known.Told = Copy(length);
            known.ToldAt = Time.time;
            known.Waits = false;
            mayTell -= 1f;
            return true;
        }
    }
}
