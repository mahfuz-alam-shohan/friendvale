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
            if (!friend.Visible) { known = false; return; }
            var shown = friend.Shown;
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
