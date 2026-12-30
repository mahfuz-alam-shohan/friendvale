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
        static OnlineRoom On() => Room ?? OnlinePlay.TurnOn(new Uri(Server));

        /// <summary>The room keeps trying by itself for ever; after this long the player hears that it doesn't work.</summary>
        const float Patience = 12f;
        float since;
        bool lost;
        string last = "";

        void Start(string code) { lost = false; last = code; since = Time.realtimeSinceStartup; }

        public bool Open => Server.Length > 0;

        public Company State
        {
            get
            {
                if (lost) return Company.CantReach;
                if (Room == null) return Company.Alone;
                if (Room.State == RoomState.Joining && Time.realtimeSinceStartup - since > Patience)
                {
                    // No internet, or the server answers with an error. The player goes on alone.
                    lost = true;
                    Room.Leave();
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
                switch (Room == null ? Refusal.None : Room.WhyNot)
                {
                    case Refusal.None: return "";
                    case Refusal.GameTooOld: return "Please update Friendvale first";
                    case Refusal.GameTooNew: return "Your friends need to update Friendvale first";
                    case Refusal.NoSuchWorld: return "No town has this code";
                    case Refusal.Locked: return "This town is closed to new friends right now";
                    case Refusal.Full: return "This town is full";
                    case Refusal.Removed: return "You can't come back to this town";
                    case Refusal.Replaced: return "You are playing on another phone";
                    default: return "That didn't work. Please try again soon";
                }
            }
        }

        public string Code => Room == null ? "" : Room.Code;
        public bool Owner => Room != null && Room.IsOwner;
        public bool Locked => Room != null && Room.Locked;
        public int Count => Room == null ? 0 : Room.Friends.Count - Blocked;
        public string NameOf(int friend) => Seen(friend).Name;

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
            lost = false;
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
        public void Delete() => Room?.Delete();
    }
}
