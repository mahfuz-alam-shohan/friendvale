using System;
using System.Collections.Generic;
using Friendvale.World;
using UnityEngine;

namespace Friendvale.Online
{
    /// <summary>
    /// Online play inside the game. It is switched off, and does nothing at all, until TurnOn is called.
    ///
    ///     OnlinePlay.TurnOn(new Uri("wss://..."));
    ///     OnlinePlay.Room.Make("Rana");              // then show OnlinePlay.Room.Code to the player
    ///     OnlinePlay.Room.Join("BCD234", "Mitu");
    ///
    /// The rest is in OnlineRoom. How friends look is in FriendLook, and easy to replace.
    /// </summary>
    [DefaultExecutionOrder(1000)] // after the player has moved
    [AddComponentMenu("")]
    public sealed class OnlinePlay : MonoBehaviour
    {
        const string BlockedName = "online.blocked";

        static OnlinePlay instance;

        /// <summary>Null while online play is switched off.</summary>
        public static OnlineRoom Room => instance == null ? null : instance.room;

        /// <summary>What friends see moving. The player on foot when this is not set; a car can set itself here.</summary>
        public static Transform Me { get; set; }

        /// <summary>What the player is doing, for friends to see. 0 = on foot.</summary>
        public static byte Action { get; set; }

        /// <summary>Makes the look of a friend who comes. Replace it when there are real characters.</summary>
        public static Func<Friend, FriendLook> MakeLook { get; set; } = SimpleFriendLook.Make;

        OnlineRoom room;
        readonly OnlineCars cars = new OnlineCars();
        readonly Dictionary<Friend, FriendLook> looks = new Dictionary<Friend, FriendLook>();
        WorldSeed seedAlone;
        bool usesWorldSeed;
        PlayerController player;
        float nextSearch;

        /// <summary>Switch online play on. Nothing is sent until the player makes or joins a world.</summary>
        public static OnlineRoom TurnOn(Uri server)
        {
            TurnOff();
            var holder = new GameObject("Online Play") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(holder);
            instance = holder.AddComponent<OnlinePlay>();
            instance.Begin(server);
            return instance.room;
        }

        /// <summary>Leave the world and switch online play off.</summary>
        public static void TurnOff()
        {
            if (instance == null) return;
            instance.room.Leave();
            Destroy(instance.gameObject);
            instance = null;
        }

        void Begin(Uri server)
        {
            seedAlone = WorldTime.Seed;
            internet = Application.internetReachability;
            room = new OnlineRoom(server, Remembered.Key(), WorldTime.Clock, (address, hello, patience) => new WebSocketLink(address, hello, patience, () => WorldTime.Tick));
            LoadBlocked();
            cars.Begin(room);
            room.Arrived += () =>
            {
                WorldTime.Seed = room.Seed;
                usesWorldSeed = true;
                Remembered.World(room.Code);
            };
            room.TimeJumped += WorldTime.NewFrame;
            room.FriendCame += friend => looks.Add(friend, MakeLook(friend));
            room.FriendLeft += friend =>
            {
                if (looks.TryGetValue(friend, out var look) && look != null) Destroy(look.gameObject);
                looks.Remove(friend);
            };
        }

        void OnDestroy()
        {
            cars.End();
            room.Leave();
            BackToOwnSeed();
            foreach (var look in looks.Values)
            {
                if (look != null) Destroy(look.gameObject);
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused) room?.Woke();
            else if (room != null && (room.State == RoomState.Here || room.State == RoomState.ComingBack)) Remembered.World(room.Code);
        }

        NetworkReachability internet;
        float nextLook;

        /// <summary>Notices when the phone goes from Wi-Fi to mobile internet, back, or gets internet again.</summary>
        void LookAtInternet()
        {
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 0.5f;
            var before = internet;
            internet = Application.internetReachability;
            if (internet != before && internet != NetworkReachability.NotReachable) room.InternetChanged();
        }

        void Update()
        {
            if (room.State == RoomState.Off || room.State == RoomState.Refused)
            {
                BackToOwnSeed();
                cars.Leave();
                return;
            }
            LookAtInternet();
            var me = Me;
            if (me == null) me = FindPlayer();
            var movement = new Movement { Action = Action != 0 ? Action : PlayerDoing.Now() };
            if (me != null)
            {
                var place = me.position;
                movement.X = place.x;
                movement.Z = place.z;
                movement.Height = place.y;
                movement.Direction = me.eulerAngles.y / 360f;
            }
            room.Step(WorldTime.Tick, WorldTime.Now, movement);
            cars.Step(Time.deltaTime);
            foreach (var pair in looks) pair.Value.Show(pair.Key);
        }

        void BackToOwnSeed()
        {
            if (!usesWorldSeed) return;
            usesWorldSeed = false;
            WorldTime.Seed = seedAlone;
        }

        Transform FindPlayer()
        {
            if (player == null && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                player = FindAnyObjectByType<PlayerController>();
            }
            return player == null ? null : player.transform;
        }

        /// <summary>Hide a friend, now and in every world, until Unblock.</summary>
        public static void Block(Friend friend, bool on)
        {
            if (instance == null) return;
            if (on) instance.room.Block(friend); else instance.room.Unblock(friend);
            var marks = new List<string>();
            foreach (ulong mark in instance.room.Blocked) marks.Add(mark.ToString("x16"));
            PlayerPrefs.SetString(BlockedName, string.Join(" ", marks));
            PlayerPrefs.Save();
        }

        void LoadBlocked()
        {
            foreach (var word in PlayerPrefs.GetString(BlockedName, "").Split(' '))
            {
                if (ulong.TryParse(word, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out ulong mark)) room.Blocked.Add(mark);
            }
        }
    }
}
