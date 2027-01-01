using System;
using UnityEngine;

namespace Friendvale.Online
{
    /// <summary>
    /// Connects the join and friends screens with the online rooms. As long as ServerAddress.Players is empty there is nowhere to play together:
    /// nothing is sent, and the screens say that it isn't open yet.
    /// </summary>
    public sealed class ScreensLink : ITogether
    {
        /// <summary>From ServerAddress; tests may put their own here.</summary>
        public static string Server = ServerAddress.Players;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Use() => Together.Link = new ScreensLink();

        static OnlineRoom Room => OnlinePlay.Room;
        static string Me => Choices.Name.Length > 0 ? Choices.Name : "Guest";

        OnlineRoom On()
        {
            if (Room != null) return Room;
            var room = OnlinePlay.TurnOn(new Uri(Server));
            room.Arrived += () => inWorld = true;
            room.FriendCame += friend => { if (inWorld) coming = friend; };
            room.FriendLeft += friend => { if (inWorld && !friend.Blocked && room.State == RoomState.Here) Tell(friend.Name + Language.Say(" left")); };
            return room;
        }

        const float NewsFor = 4f;
        bool inWorld;       // the friends who were there first are no news
        string news = "";
        float newsUntil;
        RoomState seen;
        Friend coming;      // told once they can be seen, which a blocked player never can

        void Tell(string what) { news = what; newsUntil = Time.realtimeSinceStartup + NewsFor; }

        public string News
        {
            get
            {
                var state = State;
                if (Room == null) return "";
                if (inWorld && state == Company.ComingBack) return Language.Say(NoInternet ? "Your phone has no internet" : "The internet dropped. Coming back...");
                if (Room.State != seen)
                {
                    seen = Room.State;
                    if (inWorld && seen == RoomState.Refused) { inWorld = false; Remembered.NoWorld(); Tell(Why); }
                }
                if (coming != null && coming.Visible) { Tell(coming.Name + Language.Say(" is here")); coming = null; }
                return Time.realtimeSinceStartup < newsUntil ? news : "";
            }
        }

        // The room keeps trying by itself. The player hears that it is slow, then that it doesn't work, and may still be let in
        // after that; only much later it is given up. A phone without any internet is told so right away.
        const float SlowAfter = 5f, Patience = 20f, NoInternetAfter = 1.5f, GiveUpAfter = 60f;
        float since;
        bool lost;
        string last = "";
        string comeBack;    // the world from before the app was ended; null until it was looked up
        bool quietly;       // the player didn't ask for this try, so a no isn't shown

        void Start(string code) { lost = quietly = inWorld = false; comeBack = ""; last = code; since = Time.realtimeSinceStartup; }

        static bool NoInternet => Application.internetReachability == NetworkReachability.NotReachable;

        /// <summary>The app was ended while the player was in a world: go back into it once they walk around.</summary>
        void ComeBack()
        {
            if (comeBack == null) comeBack = Remembered.WorldToComeBackTo();
            if (comeBack.Length == 0 || !Open || Screens.Current == null || !Screens.Walks) return;
            Start(comeBack);
            quietly = true;
            On().Join(last, Me);
        }

        public bool Open => Server.Length > 0;

        public Company State
        {
            get
            {
                if (Room == null || Room.State == RoomState.Off) ComeBack();
                if (lost) return Company.CantReach;
                if (Room == null) return Company.Alone;
                if (quietly)
                {
                    if (Room.State == RoomState.Here) quietly = false;
                    else if (Room.State == RoomState.Refused) { Leave(); return Company.Alone; }
                    else if (Room.State == RoomState.Joining && Time.realtimeSinceStartup - since < GiveUpAfter) return Company.ComingBack;
                }
                float tried = Time.realtimeSinceStartup - since;
                if (Room.State == RoomState.Joining && tried > (NoInternet ? NoInternetAfter : Patience))
                {
                    if (tried > GiveUpAfter)
                    {
                        lost = true; // the player goes on alone
                        lastTrouble = Room.Trouble;
                        Room.Leave();
                    }
                    return Company.CantReach;
                }
                switch (Room.State)
                {
                    case RoomState.Joining: return Company.Joining;
                    case RoomState.Here: return Company.Here;
                    case RoomState.ComingBack: return Company.ComingBack;
                    case RoomState.Refused: return Company.Refused;
                    default: return Company.Alone;
                }
            }
        }

        public string Why
        {
            get
            {
                if (Room == null) return "";
                if (lost || Room.State == RoomState.Joining || Room.State == RoomState.ComingBack) return WhyNotYet(lost ? lastTrouble : Room.Trouble);
                if (Room.State != RoomState.Refused) return "";
                switch (Room.WhyNot)
                {
                    case Refusal.GameTooOld: return Language.Say("Please update Friendvale first");
                    case Refusal.GameTooNew: return Language.Say("Your friends need to update Friendvale first");
                    case Refusal.NoSuchWorld: return Language.Say("No town has this code");
                    case Refusal.Locked: return Language.Say("This town is closed to new friends right now");
                    case Refusal.Full: return Language.Say("This town is full");
                    case Refusal.Removed: return Language.Say("You can't come back to this town");
                    case Refusal.Replaced: return Language.Say("You are playing on another phone");
                    default: return Language.Say("That didn't work. Please try again soon");
                }
            }
        }

        Trouble lastTrouble;

        string WhyNotYet(Trouble trouble)
        {
            if (NoInternet) return Language.Say("Your phone has no internet");
            if (!lost && Time.realtimeSinceStartup - since < SlowAfter) return "";
            switch (trouble)
            {
                case Trouble.NotSafe: return Language.Say("Check the date and time of your phone");
                case Trouble.Busy: return Language.Say("Too many tries. Please wait a minute");
                // The number tells us what happened when a player sends a picture of it.
                case Trouble.None: return Language.Say(lost ? "The server can't be reached right now" : "Slow internet. Still trying...");
                default: return Language.Say("The server can't be reached right now") + " (" + (int)trouble + ")";
            }
        }

        public string Code => Room == null ? "" : Room.Code;
        public bool Owner => Room != null && Room.IsOwner;
        public bool Locked => Room != null && Room.Locked;
        public int Count => Room == null ? 0 : Room.Friends.Count - Blocked;
        public string NameOf(int friend) => Seen(friend).Name;
        public bool Away(int friend) => !Seen(friend).Visible;

        public int Blocked
        {
            get
            {
                int n = 0;
                if (Room != null) for (int i = 0; i < Room.Friends.Count; i++) if (Room.Friends[i].Blocked) n++;
                return n;
            }
        }

        /// <summary>The screens count only the friends who aren't blocked.</summary>
        static Friend Seen(int friend)
        {
            for (int i = 0; i < Room.Friends.Count; i++)
                if (!Room.Friends[i].Blocked && friend-- == 0) return Room.Friends[i];
            throw new ArgumentOutOfRangeException(nameof(friend));
        }

        public Vector3 HeadOf(int friend)
        {
            var at = Seen(friend).Shown;
            return new Vector3(at.X, at.Height + 1.85f, at.Z);
        }

        public void Make()
        {
            if (!Open) return;
            Start("");
            On().Make(Me);
        }

        public bool Join(string code)
        {
            if (!Open) return false;
            Start(code);
            return On().Join(code, Me);
        }

        public void Again() { if (last.Length == 0) Make(); else Join(last); }

        public void Leave()
        {
            lost = quietly = inWorld = false;
            comeBack = "";
            Remembered.NoWorld();
            Room?.Leave();
        }
        public void Lock(bool on) => Room?.SetLocked(on);
        public void Remove(int friend) => Room?.Remove(Seen(friend));
        public void Block(int friend) => OnlinePlay.Block(Seen(friend), true);
        public void Unblock()
        {
            if (Room == null) return;
            for (int i = 0; i < Room.Friends.Count; i++) if (Room.Friends[i].Blocked) OnlinePlay.Block(Room.Friends[i], false);
        }
        public void Delete()
        {
            Remembered.NoWorld();
            Room?.Delete();
        }
    }
}
