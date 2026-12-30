using Friendvale.Cars;
using Friendvale.People;
using UnityEngine;

namespace Friendvale.Online
{
    /// <summary>
    /// A friend as a real person. They walk, run, jump, climb and sit from what the room says about where they are; their movement is
    /// worked out here on this phone, so it costs no data. Until looks are sent, everybody gets one from their number.
    /// </summary>
    public sealed class PersonFriendLook : FriendLook
    {
        /// <summary>What a friend is doing, in the low four bits of Movement.Action. New ones go at the end.</summary>
        public const byte OnFoot = 0, InTheAir = 1, SittingDown = 2, Crouched = 3, OnALadder = 4, GettingOnto = 5, OnAnEdge = 6;

        Person person;
        float height;
        bool known;
        int before;

        CarBody car;            // the car this friend sits in, or is getting into or out of
        int seat;
        float inside;           // 0 beside it, 1 in the seat
        CarBody opened;         // whose door this friend has open
        int side;
        float door;
        const float DoorTime = 0.4f, SeatTime = 0.85f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Use() => OnlinePlay.MakeLook = Make;

        public static FriendLook Make(Friend friend)
        {
            var look = new GameObject("Friend " + friend.Number).AddComponent<PersonFriendLook>();
            DontDestroyOnLoad(look.gameObject);
            var body = new GameObject("Person");
            body.transform.SetParent(look.transform, false);
            look.person = body.AddComponent<Person>();
            look.person.Wear(Wardrobe.Catalog.FromNumber(friend.Number));
            return look;
        }

        public override void Show(Friend friend)
        {
            // Only the drawing is switched off for a friend who is away: getting dressed goes on.
            person.Hidden = !friend.Visible;
            if (!friend.Visible) { known = false; car = null; Shut(true); return; }
            var shown = friend.Shown;
            if (InACar(friend, shown)) { known = false; return; }
            transform.SetPositionAndRotation(new Vector3(shown.X, shown.Height, shown.Z), Quaternion.Euler(0f, shown.Direction * 360f, 0f));
            int doing = shown.Action & 15;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f), rise = known ? Mathf.Clamp((shown.Height - height) / dt, -20f, 20f) : 0f;
            height = shown.Height;
            known = true;
            var place = new Vector3(shown.X, shown.Height, shown.Z);
            float turn = shown.Direction * 360f;
            var mover = person.Mover;
            if (mover != null)
            {
                // The climb is looked for and played here too; it ends where the friend stands.
                if (doing == GettingOnto && before != GettingOnto && !mover.Busy)
                {
                    var ahead = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
                    if (Edge.Find(place, ahead, out var edge)) mover.ClimbOnto(edge.Place, edge.Turn, edge.Height, place.y);
                }
                if (mover.Story != null && doing == GettingOnto)
                {
                    var on = mover.ShownPlace;
                    place = new Vector3(on.X, on.Y, on.Z);
                    turn = mover.ShownTurn * Mathf.Rad2Deg;
                }
            }
            before = doing;
            var ladder = doing == OnALadder ? Ladder.At(place) : null;
            person.OnLadder = ladder != null ? place.y - ladder.transform.position.y : (float?)null;
            if (ladder != null) { place = ladder.transform.position; turn = ladder.transform.eulerAngles.y; }
            person.Crouching = doing == Crouched;
            person.Balancing = doing == OnAnEdge;
            person.Move(place, turn, doing != InTheAir, doing == InTheAir ? rise : 0f, doing == SittingDown);
        }

        // ---------------------------------------------------------------- cars

        /// <summary>Opens the door, gets in, rides along and gets out, all worked out here from who sits where. True while that is what shows.</summary>
        bool InACar(Friend friend, in Movement shown)
        {
            float dt = Time.deltaTime;
            CarBody wants = null;
            int at = 0;
            bool rides = (shown.Action & 15) == Movement.Driving || (shown.Action & 15) == Movement.Riding;
            if (rides)
            {
                var shared = OnlinePlay.Room?.Cars.CarOf(friend.Number, out at);
                if (shared != null && CarPark.Current != null) wants = CarPark.Current.Find(shared.Number);
                if (wants == null || at >= wants.Car.Kind.seats.Length)
                {
                    // Their car is too far away to be here, or they aren't in one yet as far as the server says.
                    car = null;
                    Shut(true);
                    person.Hidden = shared != null || !known;
                    if (person.Hidden) return true;
                    wants = null;
                    rides = false;
                }
            }
            if (car == null && wants == null) { Shut(false); return false; }
            if (wants != null && (wants != car || at != seat))
            {
                // Seen on foot just before, beside a car that stands: they get in. Otherwise they already sit there.
                bool walks = car == null && known && Mathf.Abs(wants.Speed) < 2f && (transform.position - wants.transform.position).sqrMagnitude < 36f && person.Dressed;
                Shut(true);
                car = wants;
                seat = at;
                inside = walks ? 0f : 1f;
                person.Board(car.transform);
                if (walks) { opened = car; side = (seat & 1) == 0 ? -1 : 1; door = 0f; }
            }
            var body = car.transform;
            transform.SetPositionAndRotation(body.position, body.rotation);     // the name over them, and where the ones on foot begin
            if (wants != null)
            {
                if (inside < 1f)
                {
                    if (door < 1f) Swing(1f, dt);
                    else inside = Mathf.Min(1f, inside + dt / SeatTime);
                }
                else Shut(false);
            }
            else
            {
                // Out again, to where they stand by now. Out of a car that rolls, or with nobody near it, at once.
                bool slowly = Mathf.Abs(car.Speed) < 3f && (body.position - new Vector3(shown.X, body.position.y, shown.Z)).sqrMagnitude < 36f;
                if (opened == null) { opened = car; float x = body.InverseTransformPoint(new Vector3(shown.X, shown.Height, shown.Z)).x; side = x < -0.5f || x < 0.5f && (seat & 1) == 0 ? -1 : 1; door = 0f; }
                person.WillStand(body.InverseTransformPoint(new Vector3(shown.X, shown.Height, shown.Z)));
                if (!slowly) inside = 0f;
                else if (door < 1f) Swing(1f, dt);
                else inside -= dt / SeatTime;
                if (inside <= 0f) { car = null; return false; }
            }
            car.Car.Hold(person, seat, Mathf.Clamp01(inside));
            return true;
        }

        void Swing(float to, float dt)
        {
            door = Mathf.MoveTowards(door, to, dt / DoorTime);
            if (opened == null) return;
            if (side < 0) opened.Car.LeftDoor = door; else opened.Car.RightDoor = door;
        }

        void Shut(bool atOnce)
        {
            if (opened == null) { opened = null; return; }
            Swing(0f, atOnce ? 99f : Time.deltaTime);
            if (door <= 0f) opened = null;
        }

        void OnDestroy() => Shut(true);
    }

    /// <summary>Tells the room what the player's body is doing.</summary>
    static class PlayerDoing
    {
        public static byte Now()
        {
            var me = PlayerBody.Current;
            if (me == null || me.Person.Mover == null) return PersonFriendLook.OnFoot;
            return me.Climbing ? PersonFriendLook.GettingOnto
                : me.OnLadder ? PersonFriendLook.OnALadder
                : me.Sitting ? PersonFriendLook.SittingDown
                : me.InTheAir ? PersonFriendLook.InTheAir
                : me.Crouching ? PersonFriendLook.Crouched
                : me.Balancing ? PersonFriendLook.OnAnEdge
                : PersonFriendLook.OnFoot;
        }
    }
}
