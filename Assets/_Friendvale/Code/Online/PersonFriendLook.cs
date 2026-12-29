using Friendvale.People;
using UnityEngine;

namespace Friendvale.Online
{
    /// <summary>
    /// A friend as a real person. They walk, run, jump and sit from what the room says about where they are; their movement is
    /// worked out here on this phone, so it costs no data. Until looks are sent, everybody gets one from their number.
    /// </summary>
    public sealed class PersonFriendLook : FriendLook
    {
        /// <summary>What a friend is doing, in the low four bits of Movement.Action. New ones go at the end.</summary>
        public const byte OnFoot = 0, InTheAir = 1, SittingDown = 2;

        Person person;
        float height;
        bool known;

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
            person.Move(new Vector3(shown.X, shown.Height, shown.Z), shown.Direction * 360f, doing != InTheAir, doing == InTheAir ? rise : 0f, doing == SittingDown);
        }
    }

    /// <summary>Tells the room what the player's body is doing.</summary>
    static class PlayerDoing
    {
        public static byte Now()
        {
            var me = PlayerBody.Current;
            if (me == null || me.Person.Mover == null) return PersonFriendLook.OnFoot;
            return me.Sitting ? PersonFriendLook.SittingDown : me.InTheAir ? PersonFriendLook.InTheAir : PersonFriendLook.OnFoot;
        }
    }
}
