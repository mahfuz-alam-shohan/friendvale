using System;
using System.Collections.Generic;
using System.Text;
using Friendvale.World;

namespace Friendvale.Online
{
    public enum RoomState
    {
        /// <summary>Playing alone. Nothing is sent.</summary>
        Off,
        /// <summary>On the way into a world. Tries again by itself while there is no internet.</summary>
        Joining,
        Here,
        /// <summary>The connection dropped. The game goes on, and joining again happens by itself.</summary>
        ComingBack,
        /// <summary>The server said no. WhyNot has the reason.</summary>
        Refused
    }

    /// <summary>
    /// This phone's side of a world's room: gets in, stays in, comes back after a drop, keeps the shared clock right,
    /// sends the player's movement and knows the friends. Plain C#, and all of it runs on the game loop:
    /// call Step once per frame. Step makes no memory while nobody joins or leaves.
    /// </summary>
    public sealed class OnlineRoom
    {
        // With friends here the connection is checked often, so a dead one is noticed within about 7 seconds.
        // Alone, only often enough to keep it open. Neither wakes a sleeping room on the server.
        const int CheckMs = 4000;
        const int CheckAloneMs = 30000;
        const int NoAnswerMs = 2500;
        const int NoAnswerAwakeMs = 1200;
        // A connection that says nothing is replaced behind the player's back. Only when that takes longer than this
        // do they hear of it.
        const int SilentMs = 9000;

        const int AskTimeMs = 30000;
        const int AskTimeAloneMs = 300000;
        const int FirstAsks = 4;
        const int FirstAskMs = 700;

        // How long one try may take. Short at first: on a phone a second try mostly works better than a long wait.
        static readonly int[] PatienceMs = { 6000, 9000, 15000 };
        const int WelcomeMs = 8000;
        const int FirstRetryMs = 300;
        const int LastRetryMs = 8000;
        const int LastRetryWatchedMs = 3000; // while the player looks at "joining"
        const int SlowRetryMs = 5000;

        readonly Uri server;
        readonly byte[] key;
        readonly WorldClock clock;
        readonly Func<Uri, byte[], int, ILink> connect;
        readonly Random jitter = new Random();
        readonly MoveSender sender = new MoveSender();
        readonly List<Friend> friends = new List<Friend>();
        readonly HashSet<ulong> blocked = new HashSet<ulong>();
        readonly byte[] inBytes = new byte[WebSocketLink.LargestReceived];
        readonly byte[] outBytes = new byte[Wire.LargestSent];
        readonly long[] askedAt = new long[256];

        ILink link;     // the one in use
        ILink next;     // the one being made, also while the one in use has gone silent
        bool silent;    // the one in use doesn't answer
        string name = "";
        bool everHere;
        bool deleting;
        long now;       // the steady counter
        long worldNow;
        long retryAt;
        int retryMs;
        int tries;
        long pingAt;
        bool pinging;
        int answerMs = NoAnswerMs;
        long nextAskAt;
        int asksLeft;
        byte ask;
        int othersHere;

        /// <param name="server">For example wss://play.example.com</param>
        /// <param name="key">This phone's secret, 16 random bytes, always the same. The server knows the player by it.</param>
        /// <param name="clock">The game's one shared clock.</param>
        /// <param name="connect">Opens a connection: the address, the first message, and how many milliseconds it may take.</param>
        public OnlineRoom(Uri server, byte[] key, WorldClock clock, Func<Uri, byte[], int, ILink> connect)
        {
            if (key == null || key.Length != Wire.KeyBytes) throw new ArgumentException("The key must be 16 bytes.", nameof(key));
            this.server = server;
            this.key = key;
            this.clock = clock;
            this.connect = connect;
            Cars = new SharedCars((bytes, length) =>
            {
                if (link != null) link.Send(bytes, length);
            });
        }

        /// <summary>The cars of this world, and who sits in them.</summary>
        public SharedCars Cars { get; }

        public RoomState State { get; private set; }
        public Refusal WhyNot { get; private set; }

        /// <summary>Why the last try to connect failed. None again as soon as one worked.</summary>
        public Trouble Trouble { get; private set; }

        /// <summary>The join code to give to friends. Empty until the world is made.</summary>
        public string Code { get; private set; } = "";
        public WorldSeed Seed { get; private set; }
        public bool Locked { get; private set; }
        public bool IsOwner { get; private set; }
        public int Number { get; private set; }
        public IReadOnlyList<Friend> Friends => friends;

        /// <summary>Arrived in a world, or came back to it. Seed and Code are known.</summary>
        public event Action Arrived;
        /// <summary>World time moved by more than a little: put things at their new place without sliding.</summary>
        public event Action TimeJumped;
        public event Action<Friend> FriendCame;
        public event Action<Friend> FriendLeft;

        /// <summary>Make a new world. This player owns it.</summary>
        public void Make(string playerName)
        {
            Begin("", playerName);
        }

        /// <summary>Join a friend's world. False if this can't be a code, so nothing was tried.</summary>
        public bool Join(string code, string playerName)
        {
            code = (code ?? "").Trim().ToUpperInvariant();
            if (code.Length != Wire.CodeLetters) return false;
            foreach (char c in code)
            {
                if ((c < 'A' || c > 'Z') && (c < '2' || c > '9')) return false;
            }
            Begin(code, playerName);
            return true;
        }

        void Begin(string code, string playerName)
        {
            Leave();
            Code = code;
            name = playerName ?? "";
            State = RoomState.Joining;
            WhyNot = Refusal.None;
            deleting = false;
            Trouble = Trouble.None;
            TryNow();
        }

        /// <summary>Leave the world and play alone. The place is given up at once.</summary>
        public void Leave()
        {
            if (link != null) SendOne(Wire.Leave);
            DropLink();
            DropNext();
            ForgetFriends();
            State = RoomState.Off;
            everHere = false;
            Code = "";
            Locked = false;
            IsOwner = false;
            Number = 0;
        }

        /// <summary>Owner only: nobody new may join a locked world.</summary>
        public void SetLocked(bool locked)
        {
            if (State == RoomState.Here) SendOne(Wire.Lock, locked ? (byte)1 : (byte)0);
        }

        /// <summary>Owner only: the friend must go and can't come back to this world.</summary>
        public void Remove(Friend friend)
        {
            if (State == RoomState.Here) SendOne(Wire.Remove, (byte)friend.Number);
        }

        /// <summary>Owner only: the world is deleted for good, for everyone. Afterwards this player is alone.</summary>
        public void Delete()
        {
            if (State != RoomState.Here || !IsOwner) return;
            deleting = true;
            SendOne(Wire.Delete);
        }

        /// <summary>The marks of the players this phone doesn't want to see, in any world. Keep them for the next time.</summary>
        public ICollection<ulong> Blocked => blocked;

        public void Block(Friend friend)
        {
            friend.Blocked = true;
            if (friend.Mark != 0) blocked.Add(friend.Mark);
        }

        public void Unblock(Friend friend)
        {
            friend.Blocked = false;
            blocked.Remove(friend.Mark);
        }

        /// <summary>The app came back from the background: check the clock and the connection at once.</summary>
        public void Woke()
        {
            TryNow();
            nextAskAt = long.MinValue;
            asksLeft = FirstAsks;
            pingAt = long.MinValue;
            pinging = false;
        }

        /// <summary>
        /// The phone went from Wi-Fi to mobile internet or back, or has internet again. What was open before is mostly dead
        /// then, though nobody says so: make a new connection now, and use the old one until that is ready.
        /// </summary>
        public void InternetChanged()
        {
            DropNext();
            TryNow();
            if (link != null) silent = true;
            pinging = true;
            pingAt = now;
            answerMs = int.MaxValue;
        }

        void TryNow()
        {
            tries = 0;
            retryMs = 0;
            retryAt = long.MinValue;
        }

        /// <summary>Call once per frame.</summary>
        /// <param name="tickMs">The phone's steady counter now.</param>
        /// <param name="worldMs">World time of this frame.</param>
        /// <param name="me">Where the player is. Time and speed are filled in here.</param>
        public void Step(long tickMs, long worldMs, Movement me)
        {
            now = tickMs;
            worldNow = worldMs;
            if (State == RoomState.Off || State == RoomState.Refused) return;

            if (link != null) UseLink(me);
            if (State != RoomState.Refused && State != RoomState.Off) MakeLink();

            for (int i = 0; i < friends.Count; i++)
            {
                var friend = friends[i];
                if (friend.Track.HasPlace && !friend.Away) friend.Shown = friend.Track.Show(worldNow);
            }
        }

        void UseLink(Movement me)
        {
            var used = link;
            var state = link.State; // before reading, so the last message is never missed
            while (link == used && link.TryReceive(inBytes, out int length, out long at)) Read(length, at);
            if (link != used) return;
            if (state == LinkState.Closed)
            {
                LoseLink();
                return;
            }

            if (now >= nextAskAt) AskTime();
            CheckConnection();

            me.WhenMs = worldNow;
            if (sender.ShouldSend(ref me, othersHere > 0))
            {
                outBytes[0] = Wire.Move;
                me.Pack(outBytes, 1);
                link.Send(outBytes, 1 + Movement.Bytes);
            }
        }

        void CheckConnection()
        {
            long heard = link.HeardAt;
            if (pinging && heard >= pingAt && answerMs != int.MaxValue)
            {
                pinging = false;
                answerMs = NoAnswerMs;
                silent = false;
                if (State == RoomState.ComingBack) State = RoomState.Here;
            }
            if (pinging)
            {
                if (now - pingAt >= answerMs) silent = true;
                if (silent && now - Math.Max(heard, pingAt) >= SilentMs) State = RoomState.ComingBack;
                return;
            }
            bool woke = pingAt == long.MinValue;
            if (!woke && now - Math.Max(heard, pingAt) < (othersHere > 0 ? CheckMs : CheckAloneMs)) return;
            answerMs = woke ? NoAnswerAwakeMs : NoAnswerMs;
            pinging = true;
            pingAt = now;
            link.SendPing();
        }

        /// <summary>Makes a connection when there is none, or none that answers, and changes to it once the room says welcome.</summary>
        void MakeLink()
        {
            if (next == null)
            {
                if ((link != null && !silent) || now < retryAt) return;
                var hello = new byte[Wire.LargestSent];
                Array.Resize(ref hello, WriteHello(hello, WorldData.Version, key, name));
                int patience = PatienceMs[Math.Min(tries, PatienceMs.Length - 1)];
                next = connect(new Uri(server, Code.Length == 0 ? "/v1/new" : "/v1/world/" + Code), hello, patience);
                return;
            }
            var state = next.State;
            if (link != null && !silent && state == LinkState.Connecting)
            {
                // The old one answers after all.
                DropNext();
                TryNow();
                return;
            }
            if (next.TryReceive(inBytes, out int length, out long at))
            {
                DropLink();
                link = next;
                next = null;
                Trouble = Trouble.None;
                Read(length, at);
                return;
            }
            if (state == LinkState.Closed) TryLater(0, next.Trouble);
            else if (state == LinkState.Open && now - next.HelloAt > WelcomeMs) TryLater(0, Trouble.NoWelcome);
        }

        void AskTime()
        {
            ask++;
            askedAt[ask] = now;
            SendOne(Wire.AskTime, ask);
            if (asksLeft > 0) asksLeft--;
            nextAskAt = now + (asksLeft > 0 ? FirstAskMs : othersHere > 0 ? AskTimeMs : AskTimeAloneMs);
        }

        // ---------------------------------------------------------------- what the server says

        void Read(int length, long at)
        {
            var message = new MessageReader(inBytes, length);
            switch (message.Byte())
            {
                case Wire.Welcome:
                    ReadWelcome(ref message, at);
                    break;
                case Wire.Refused:
                    ReadRefused((Refusal)message.Byte());
                    break;
                case Wire.Player:
                    var friend = ReadPlayer(ref message);
                    if (friend != null && !friend.Away) ComeCloser();
                    break;
                case Wire.Gone:
                    var gone = Find(message.Byte());
                    if (gone != null) Forget(gone);
                    break;
                case Wire.Moves:
                    ReadMoves(ref message);
                    break;
                case Wire.Time:
                    long sentAt = askedAt[message.Byte()];
                    long time = message.Time();
                    if (!message.Broken) SetClock(sentAt, time, at, false);
                    break;
                case Wire.World:
                    Locked = (message.Byte() & 1) != 0;
                    break;
                case Wire.Marks:
                    ReadMarks(ref message);
                    break;
                case Wire.TakenSeats:
                    Cars.ReadSeats(ref message);
                    break;
                case Wire.Cars:
                    Cars.ReadCars(ref message);
                    break;
                // Anything else is from a newer server and not for this game.
            }
            CountOthers();
        }

        void ReadWelcome(ref MessageReader message, long at)
        {
            int number = message.Byte();
            long time = message.Time();
            var seed = new WorldSeed(message.Seed());
            int flags = message.Byte();
            string code = message.Text(Wire.CodeLetters);
            int others = message.Byte();
            if (message.Broken) return;

            Number = number;
            Seed = seed;
            Locked = (flags & 1) != 0;
            IsOwner = (flags & 2) != 0;
            Cars.Welcome(number, (flags & 4) != 0);
            Code = code;
            State = RoomState.Here;
            TryNow();
            SetClock(link.HelloAt, time, at, !everHere);
            everHere = true;
            asksLeft = FirstAsks;
            nextAskAt = now + FirstAskMs;
            pingAt = now;
            pinging = false;
            silent = false;
            answerMs = NoAnswerMs;
            sender.SendAgain();

            foreach (var friend in friends) friend.StillHere = false;
            for (int i = 0; i < others; i++)
            {
                var friend = ReadPlayer(ref message);
                if (friend != null) friend.StillHere = true;
            }
            for (int i = friends.Count - 1; i >= 0; i--)
            {
                if (!friends[i].StillHere) Forget(friends[i]);
            }
            Arrived?.Invoke();
        }

        void ReadRefused(Refusal reason)
        {
            if (reason == Refusal.Replaced && next != null)
            {
                LoseLink(); // by this phone's own new connection, whose welcome is on its way
                return;
            }
            WhyNot = reason;
            if (reason == Refusal.BadMessage || reason == Refusal.TooFast || reason == Refusal.TryLater)
            {
                LoseLink();
                TryLater(SlowRetryMs, Trouble.Busy);
                return;
            }
            if (deleting && reason == Refusal.NoSuchWorld)
            {
                // As asked: the world is gone. Nothing went wrong, so the player is simply alone again.
                DropLink();
                WhyNot = Refusal.None;
                State = RoomState.Off;
                Leave();
                return;
            }
            DropLink();
            DropNext();
            ForgetFriends();
            everHere = false;
            State = RoomState.Refused;
        }

        Friend ReadPlayer(ref MessageReader message)
        {
            int number = message.Byte();
            int flags = message.Byte();
            string friendName = message.Text(message.Byte());
            bool hasMove = (flags & Wire.HasMove) != 0;
            var move = hasMove ? message.Move(worldNow) : default;
            if (message.Broken || number == 0 || number == Number) return null;

            var friend = Find(number);
            bool isNew = friend == null;
            if (isNew)
            {
                friend = new Friend(number);
                friends.Add(friend);
            }
            bool wasAway = friend.Away;
            friend.Name = friendName;
            friend.Away = (flags & Wire.Away) != 0;
            friend.IsOwner = (flags & Wire.Owner) != 0;
            friend.StillHere = true;
            if (friend.Away || wasAway) friend.Track.Clear();
            if (hasMove && !friend.Away)
            {
                // This may be from long ago, and only its last 16 seconds of time are known. It is where the friend stands.
                if (!friend.Track.HasPlace)
                {
                    move.Speed = 0f;
                    move.WhenMs = Math.Min(move.WhenMs, worldNow - 1000);
                }
                friend.Track.Add(move, worldNow);
            }
            if (isNew) FriendCame?.Invoke(friend);
            return friend;
        }

        void ReadMoves(ref MessageReader message)
        {
            while (message.Left >= 1 + Movement.Bytes)
            {
                var friend = Find(message.Byte());
                var move = message.Move(worldNow);
                if (friend != null && !friend.Away) friend.Track.Add(move, worldNow);
            }
        }

        void ReadMarks(ref MessageReader message)
        {
            while (message.Left >= 1 + Wire.MarkBytes)
            {
                var friend = Find(message.Byte());
                ulong mark = message.Seed();
                if (friend == null) continue;
                friend.Mark = mark;
                friend.Blocked = blocked.Contains(mark);
            }
        }

        void SetClock(long sentAt, long time, long at, bool atOnce)
        {
            if (clock.AddServerTime(sentAt, time, at, atOnce) != ClockChange.Jumped) return;
            worldNow = clock.Now(now);
            foreach (var friend in friends) friend.Track.Clear();
            sender.SendAgain();
            TimeJumped?.Invoke();
        }

        /// <summary>Someone came. They need to see this player at once, and both clocks must be right.</summary>
        void ComeCloser()
        {
            sender.SendAgain();
            nextAskAt = Math.Min(nextAskAt, now + AskTimeMs);
            if (othersHere > 0) return;
            nextAskAt = now;
            asksLeft = 2;
        }

        void CountOthers()
        {
            othersHere = 0;
            for (int i = 0; i < friends.Count; i++)
            {
                if (!friends[i].Away) othersHere++;
            }
        }

        // ---------------------------------------------------------------- small things

        void LoseLink()
        {
            DropLink();
            if (State == RoomState.Here) State = RoomState.ComingBack;
            retryAt = Math.Max(retryAt, now + jitter.Next(400)); // not all phones at once when the server starts again
        }

        void TryLater(int atLeastMs, Trouble why)
        {
            DropNext();
            Trouble = why;
            tries++;
            int most = State == RoomState.Joining ? LastRetryWatchedMs : LastRetryMs;
            retryMs = Math.Max(atLeastMs, retryMs == 0 ? FirstRetryMs : Math.Min(most, retryMs * 2));
            // Not all phones at the same moment after the server stopped.
            retryAt = now + retryMs / 2 + jitter.Next(retryMs);
        }

        void DropLink()
        {
            link?.Dispose();
            link = null;
            silent = false;
            pinging = false;
        }

        void DropNext()
        {
            next?.Dispose();
            next = null;
        }

        Friend Find(int number)
        {
            for (int i = 0; i < friends.Count; i++)
            {
                if (friends[i].Number == number) return friends[i];
            }
            return null;
        }

        void Forget(Friend friend)
        {
            friends.Remove(friend);
            FriendLeft?.Invoke(friend);
        }

        void ForgetFriends()
        {
            for (int i = friends.Count - 1; i >= 0; i--) Forget(friends[i]);
            Cars.Forget();
            othersHere = 0;
        }

        void SendOne(byte type)
        {
            outBytes[0] = type;
            link.Send(outBytes, 1);
        }

        void SendOne(byte type, byte value)
        {
            outBytes[0] = type;
            outBytes[1] = value;
            link.Send(outBytes, 2);
        }

        internal static int WriteHello(byte[] to, int worldData, byte[] key, string name)
        {
            to[0] = Wire.Hello;
            to[1] = Wire.Protocol;
            to[2] = (byte)worldData;
            to[3] = (byte)(worldData >> 8);
            Buffer.BlockCopy(key, 0, to, 4, Wire.KeyBytes);
            int at = 4 + Wire.KeyBytes;
            var text = Encoding.UTF8.GetBytes(Cut(name));
            to[at] = (byte)text.Length;
            Buffer.BlockCopy(text, 0, to, at + 1, text.Length);
            return at + 1 + text.Length;
        }

        /// <summary>The name, no longer than the server takes, without cutting an emoji in two.</summary>
        static string Cut(string name)
        {
            int letters = 0;
            for (int i = 0; i < name.Length; i++)
            {
                if (char.IsLowSurrogate(name[i])) continue;
                if (letters++ == Wire.MaxNameLetters) return name.Substring(0, i);
            }
            return name;
        }
    }
}
