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

        public bool Open => Server.Length > 0;

        public Company State
        {
            get
            {
                if (Room == null) return Company.Alone;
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
        public int Count => Room == null ? 0 : Room.Friends.Count;
        public string NameOf(int friend) => Room.Friends[friend].Name;

        public Vector3 HeadOf(int friend)
        {
            var at = Room.Friends[friend].Shown;
            return new Vector3(at.X, at.Height + 1.85f, at.Z);
        }

        public void Make() { if (Open) On().Make(Me); }
        public bool Join(string code) => Open && On().Join(code, Me);
        public void Leave() => Room?.Leave();
        public void Lock(bool on) => Room?.SetLocked(on);
        public void Remove(int friend) => Room?.Remove(Room.Friends[friend]);
    }
}
