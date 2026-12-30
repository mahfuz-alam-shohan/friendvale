using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Friendvale.Online;
using Friendvale.World;
using NUnit.Framework;

namespace Friendvale.Tests
{
    /// <summary>The phone's side of a room, with a pretend server that says what each test wants.</summary>
    public class OnlineRoomTests
    {
        const long ServerStart = 1766930400000;

        sealed class PretendLink : ILink
        {
            public readonly Uri Address;
            public readonly List<byte[]> Sent = new List<byte[]>();
            public readonly MessageQueue Inbox = new MessageQueue(8000);
            public readonly OnlineRoomTests Test;
            public int Pings;
            public bool Answers = true;
            public bool Ended;

            public PretendLink(OnlineRoomTests test, Uri address, byte[] hello)
            {
                Test = test;
                Address = address;
                Sent.Add(hello);
            }

            LinkState state;
            public LinkState State
            {
                get => state;
                set
                {
                    state = value;
                    if (value == LinkState.Open) HelloAt = HeardAt = Test.tick;
                }
            }
            public Trouble Trouble { get; set; }
            public long HelloAt { get; private set; }
            public long HeardAt { get; private set; }

            public bool TryReceive(byte[] into, out int length, out long tickMs)
            {
                return Inbox.TryTake(into, out length, out tickMs);
            }

            public void Send(byte[] bytes, int length)
            {
                // Movement is only counted, so that the test for no memory measures the room and not this.
                if (bytes[0] == Wire.Move) Test.moves++;
                else Sent.Add(bytes.Take(length).ToArray());
            }

            public void SendPing()
            {
                Pings++;
                if (Answers) HeardAt = Test.tick;
            }

            public void Say(params byte[] message)
            {
                HeardAt = Test.tick;
                Assert.IsTrue(Inbox.TryAdd(message, message.Length, Test.tick));
            }

            public void Dispose()
            {
                Ended = true;
            }

            public int Count(byte type)
            {
                return Sent.Count(m => m[0] == type);
            }
        }

        long tick;
        int moves;
        WorldClock clock;
        OnlineRoom room;
        List<PretendLink> links;
        List<string> events;

        PretendLink Link => links[links.Count - 1];

        [SetUp]
        public void SetUp()
        {
            tick = 1000;
            moves = 0;
            links = new List<PretendLink>();
            events = new List<string>();
            clock = new WorldClock(tick, ServerStart - 60000); // the phone's own clock is a minute wrong
            room = new OnlineRoom(new Uri("ws://test"), Enumerable.Repeat((byte)7, 16).ToArray(), clock, (address, hello, patience) =>
            {
                links.Add(new PretendLink(this, address, hello));
                return Link;
            });
            room.Arrived += () => events.Add("arrived");
            room.TimeJumped += () => events.Add("time jumped");
            room.FriendCame += f => events.Add("came " + f.Name);
            room.FriendLeft += f => events.Add("left " + f.Name);
        }

        void Pass(int ms, float speed = 0f)
        {
            for (long end = tick + ms; tick < end;)
            {
                tick += 33;
                room.Step(tick, clock.Now(tick), new Movement { X = tick / 1000f * speed });
            }
        }

        static byte[] Player(int number, string name, int flags = 0, float x = 0f)
        {
            var bytes = new List<byte> { (byte)number, (byte)flags, (byte)Encoding.UTF8.GetByteCount(name) };
            bytes.AddRange(Encoding.UTF8.GetBytes(name));
            if ((flags & Wire.HasMove) != 0) bytes.AddRange(Packed(x, 0f, ServerStart));
            return bytes.ToArray();
        }

        static byte[] Packed(float x, float speed, long when)
        {
            var bytes = new byte[Movement.Bytes];
            new Movement { WhenMs = when, X = x, Speed = speed }.Pack(bytes, 0);
            return bytes;
        }

        byte[] Time => BitConverter.GetBytes(ServerStart + tick).Take(6).ToArray();

        byte[] Welcome(int number, int flags, params byte[][] others)
        {
            var bytes = new List<byte> { Wire.Welcome, (byte)number };
            bytes.AddRange(Time);
            bytes.AddRange(BitConverter.GetBytes(0xFEDCBA9876543210UL));
            bytes.Add((byte)flags);
            bytes.AddRange(Encoding.ASCII.GetBytes("BCD234"));
            bytes.Add((byte)others.Length);
            foreach (var other in others) bytes.AddRange(other);
            return bytes.ToArray();
        }

        static byte[] With(byte type, byte[] rest)
        {
            return new[] { type }.Concat(rest).ToArray();
        }

        void Arrive(params byte[][] others) => ArriveWith(0, others);

        void ArriveWith(int flags, params byte[][] others)
        {
            Assert.IsTrue(room.Join("bcd234", "Mitu"));
            Pass(33);
            Link.State = LinkState.Open;
            Pass(33);
            Link.Say(Welcome(3, flags, others));
            Pass(33);
            Assert.AreEqual(RoomState.Here, room.State);
        }

        [Test]
        public void SwitchedOff_DoesNothing()
        {
            Pass(10000);
            Assert.AreEqual(RoomState.Off, room.State);
            Assert.IsEmpty(links);
        }

        [Test]
        public void MakingAWorld_GivesCodeAndSeed_AndSetsTheClock()
        {
            room.Make("Rana");
            Pass(33);
            Assert.AreEqual("/v1/new", Link.Address.AbsolutePath);
            Link.State = LinkState.Open;
            Pass(33);
            Assert.AreEqual(1, Link.Count(Wire.Hello));
            Link.Say(Welcome(1, 2));
            Pass(33);
            Assert.AreEqual((RoomState.Here, "BCD234", true, 0xFEDCBA9876543210UL), (room.State, room.Code, room.IsOwner, room.Seed.Value));
            Assert.AreEqual(ServerStart + tick, clock.Now(tick), 40);
            CollectionAssert.AreEqual(new[] { "time jumped", "arrived" }, events);
        }

        [Test]
        public void ThingsThatCannotBeACode_AreNotTried()
        {
            foreach (var bad in new[] { null, "", "BCD23", "BCD2345", "BC/234", "BCD 23", "বাংলা!" }) Assert.IsFalse(room.Join(bad, "Mitu"));
            Pass(1000);
            Assert.IsEmpty(links);
            Assert.IsTrue(room.Join(" bcd234 ", "Mitu"));
            Pass(33);
            Assert.AreEqual("/v1/world/BCD234", Link.Address.AbsolutePath);
        }

        [Test]
        public void Alone_SendsNoMovement_AndAlmostNothingElse()
        {
            Arrive();
            Pass(3600000, 6f);
            Assert.AreEqual(0, moves);
            Assert.That(Link.Count(Wire.AskTime), Is.InRange(10, 17));
            Assert.That(Link.Pings, Is.InRange(100, 125));
        }

        [Test]
        public void WhenAFriendComes_TheyGetThisPlayersPlaceAtOnce()
        {
            Arrive();
            Pass(5000);
            Link.Say(With(Wire.Player, Player(1, "Rana", Wire.Owner)));
            Pass(66);
            Assert.AreEqual(1, moves);
            Pass(60000);
            Assert.AreEqual(1, moves, "standing still sends nothing");
            Pass(10000, 6f);
            Assert.That(moves, Is.InRange(47, 60));
            CollectionAssert.Contains(events, "came Rana");
        }

        [Test]
        public void Friends_MoveAndGoAway_AndLeave()
        {
            Arrive(Player(1, "Rana", Wire.HasMove, 50f), Player(2, "Noor", Wire.Away));
            var rana = room.Friends[0];
            Assert.IsTrue(rana.Visible);
            Assert.AreEqual(50f, rana.Shown.X);
            Assert.IsFalse(room.Friends[1].Visible);

            for (int i = 0; i < 20; i++)
            {
                Link.Say(With(Wire.Moves, With(1, Packed(50f + i, 10f, clock.Now(tick) - 60))));
                Pass(99);
            }
            Assert.That(rana.Shown.X, Is.InRange(66f, 69.5f));
            Assert.AreEqual(10f, rana.Shown.Speed, 0.5f);

            Link.Say(With(Wire.Player, Player(1, "Rana", Wire.Away)));
            Pass(33);
            Assert.IsFalse(rana.Visible);
            Link.Say(Wire.Gone, 1, 0);
            Link.Say(Wire.Gone, 77, 0);
            Pass(33);
            Assert.AreEqual(1, room.Friends.Count);
            CollectionAssert.Contains(events, "left Rana");
        }

        [Test]
        public void ADrop_IsRepaired_WithTheSameFriends()
        {
            Arrive(Player(1, "Rana"), Player(2, "Noor"));
            var rana = room.Friends[0];
            Link.State = LinkState.Closed;
            Pass(33);
            Assert.AreEqual(RoomState.ComingBack, room.State);
            Assert.AreEqual(2, room.Friends.Count);
            Pass(1500);
            Assert.AreEqual(2, links.Count);
            Assert.AreEqual("/v1/world/BCD234", Link.Address.AbsolutePath);
            Link.State = LinkState.Open;
            Pass(33);
            Link.Say(Welcome(3, 0, Player(1, "Rana"), Player(4, "Tuli")));
            Pass(33);
            Assert.AreEqual(RoomState.Here, room.State);
            CollectionAssert.AreEqual(new[] { "Rana", "Tuli" }, room.Friends.Select(f => f.Name));
            Assert.AreSame(rana, room.Friends[0]);
            Assert.AreEqual(1, events.Count(e => e == "time jumped"), "coming back must not make time jump");
        }

        [Test]
        public void NoInternet_TriesAgain_LessAndLessOften()
        {
            room.Join("BCD234", "Mitu");
            for (int i = 0; i < 60000; i += 33)
            {
                Pass(33);
                if (links.Count == 0) continue;
                Link.Trouble = Trouble.NoName;
                Link.State = LinkState.Closed;
            }
            Assert.AreEqual((RoomState.Joining, Trouble.NoName), (room.State, room.Trouble));
            Assert.That(links.Count, Is.InRange(15, 40), "the player looks at it, so try often");

            Arrive();
            int before = links.Count;
            for (int i = 0; i < 60000; i += 33)
            {
                Link.State = LinkState.Closed;
                Pass(33);
            }
            Assert.AreEqual(RoomState.ComingBack, room.State);
            Assert.That(links.Count - before, Is.InRange(6, 16));
            Assert.IsTrue(links.Take(links.Count - 1).All(l => l.Ended));
        }

        [Test]
        public void ASilentConnection_IsReplaced_BeforeThePlayerNotices()
        {
            Arrive(Player(1, "Rana"));
            Pass(30000);
            Assert.AreEqual(1, links.Count);
            var old = Link;
            old.Answers = false;
            Pass(7000);
            Assert.AreEqual((RoomState.Here, 2, false), (room.State, links.Count, old.Ended), "the old one stays until the new one is ready");
            Link.State = LinkState.Open;
            Pass(99);
            Assert.IsFalse(old.Ended);
            old.Say(Wire.Refused, (byte)Refusal.Replaced, 1, 1, 0);
            old.State = LinkState.Closed;
            Pass(33);
            Link.Say(Welcome(3, 0, Player(1, "Rana")));
            Pass(33);
            Assert.AreEqual((RoomState.Here, 1, true), (room.State, room.Friends.Count, old.Ended));
            Pass(60000);
            Assert.AreEqual((RoomState.Here, 2), (room.State, links.Count));
            Assert.AreEqual(1, events.Count(e => e == "came Rana"));
        }

        [Test]
        public void ASilentConnection_ThatAnswersAfterAll_IsKept()
        {
            Arrive(Player(1, "Rana"));
            var old = Link;
            old.Answers = false;
            Pass(7000);
            Assert.AreEqual(2, links.Count);
            var spare = Link;
            old.Say(Wire.World, 0);
            Pass(66);
            Assert.AreEqual((RoomState.Here, false, true), (room.State, old.Ended, spare.Ended));
        }

        [Test]
        public void WhenNothingGetsThrough_ThePlayerHearsOfIt()
        {
            Arrive(Player(1, "Rana"));
            Link.Answers = false;
            Pass(17000);
            Assert.AreEqual((RoomState.ComingBack, 1), (room.State, room.Friends.Count));
        }

        [Test]
        public void AnotherInternet_MakesANewConnectionAtOnce_AndKeepsTheOldOneSoLong()
        {
            Arrive(Player(1, "Rana"));
            var old = Link;
            room.InternetChanged();
            Pass(33);
            Assert.AreEqual((2, false, RoomState.Here), (links.Count, old.Ended, room.State));
            old.Say(Wire.World, 0);
            Pass(33);
            Assert.IsFalse(Link.Ended, "the old way may still work for a moment, but not for long");
            Link.State = LinkState.Open;
            Link.Say(Welcome(3, 0, Player(1, "Rana")));
            Pass(33);
            Assert.AreEqual((RoomState.Here, true, 2), (room.State, old.Ended, links.Count));
        }

        [Test]
        public void ARoomThatSaysNothing_IsTriedAgain()
        {
            room.Join("BCD234", "Mitu");
            Pass(33);
            Link.State = LinkState.Open;
            Pass(10000);
            Assert.AreEqual((2, Trouble.NoWelcome, RoomState.Joining), (links.Count, room.Trouble, room.State));
        }

        [Test]
        public void AfterTheAppSlept_TheClockAndConnectionAreCheckedAtOnce()
        {
            Arrive();
            Pass(20000);
            int asks = Link.Count(Wire.AskTime), pings = Link.Pings;
            room.Woke();
            Pass(33);
            Assert.AreEqual((asks + 1, pings + 1), (Link.Count(Wire.AskTime), Link.Pings));
        }

        [Test]
        public void TheClock_FollowsTheServersAnswers()
        {
            Arrive();
            Pass(700);
            for (int i = 0; i < 4; i++)
            {
                var ask = Link.Sent.Last();
                if (ask[0] == Wire.AskTime) Link.Say(new[] { Wire.Time, ask[1] }.Concat(Time).ToArray());
                Pass(700);
            }
            Assert.AreEqual(ServerStart + tick, clock.Now(tick), 40);
        }

        [Test]
        public void ANo_EndsIt_AndSaysWhy()
        {
            foreach (Refusal reason in new[] { Refusal.GameTooOld, Refusal.GameTooNew, Refusal.NoSuchWorld, Refusal.Locked, Refusal.Full, Refusal.Removed, Refusal.Replaced })
            {
                Arrive(Player(1, "Rana"));
                Link.Say(Wire.Refused, (byte)reason, 1, 1, 0);
                Link.State = LinkState.Closed;
                int before = links.Count;
                Pass(60000);
                Assert.AreEqual((RoomState.Refused, reason, 0, before), (room.State, room.WhyNot, room.Friends.Count, links.Count));
            }
        }

        [Test]
        public void ANoThatPasses_IsTriedAgainSlowly()
        {
            Arrive();
            Link.Say(Wire.Refused, (byte)Refusal.TooFast, 1, 1, 0);
            Pass(2000);
            Assert.AreEqual((RoomState.ComingBack, 1), (room.State, links.Count));
            Pass(6000);
            Assert.AreEqual(2, links.Count);
        }

        [Test]
        public void Leaving_TellsTheServer_AndForgetsEverything()
        {
            Arrive(Player(1, "Rana"));
            room.Leave();
            Assert.AreEqual(1, Link.Count(Wire.Leave));
            Assert.AreEqual((RoomState.Off, "", 0), (room.State, room.Code, room.Friends.Count));
            Pass(60000);
            Assert.AreEqual(1, links.Count);
        }

        [Test]
        public void TheOwner_CanLockAndRemove()
        {
            Arrive(Player(1, "Rana"));
            room.SetLocked(true);
            room.Remove(room.Friends[0]);
            CollectionAssert.AreEqual(new byte[] { Wire.Lock, 1 }, Link.Sent[Link.Sent.Count - 2]);
            CollectionAssert.AreEqual(new byte[] { Wire.Remove, 1 }, Link.Sent[Link.Sent.Count - 1]);
            Link.Say(Wire.World, 1);
            Pass(33);
            Assert.IsTrue(room.Locked);
        }

        static byte[] Marks(params (int number, ulong mark)[] list)
        {
            var bytes = new List<byte> { Wire.Marks };
            foreach (var (number, mark) in list)
            {
                bytes.Add((byte)number);
                bytes.AddRange(BitConverter.GetBytes(mark));
            }
            return bytes.ToArray();
        }

        [Test]
        public void ABlockedPlayer_IsNotSeen_HereNorInAnotherWorld()
        {
            Arrive(Player(1, "Rana", Wire.HasMove, 50f), Player(2, "Noor", Wire.HasMove, 60f));
            Link.Say(Marks((1, 111), (2, 222), (99, 999)));
            Pass(33);
            Assert.IsTrue(room.Friends.All(f => f.Visible));
            room.Block(room.Friends[0]);
            Assert.AreEqual((false, true), (room.Friends[0].Visible, room.Friends[1].Visible));
            CollectionAssert.AreEqual(new[] { 111UL }, room.Blocked);

            // Another number and another name in another world, but the same player.
            Arrive(Player(1, "Tuli", Wire.HasMove, 50f), Player(7, "Not Rana", Wire.HasMove, 60f));
            Link.Say(Marks((1, 333), (7, 111)));
            Pass(33);
            Assert.AreEqual((true, false), (room.Friends[0].Visible, room.Friends[1].Visible));
            room.Unblock(room.Friends[1]);
            Pass(33);
            Assert.IsTrue(room.Friends[1].Visible);
            Assert.IsEmpty(room.Blocked);
        }

        [Test]
        public void DeletingTheWorld_LeavesThePlayerAlone_WithoutAComplaint()
        {
            Arrive(Player(1, "Rana"));
            room.Delete();
            Assert.AreEqual(0, Link.Count(Wire.Delete), "only the owner can");
            room.Make("Mitu");
            Pass(33);
            Link.State = LinkState.Open;
            Pass(33);
            Link.Say(Welcome(1, 2, Player(2, "Noor")));
            Pass(33);
            room.Delete();
            Assert.AreEqual(1, Link.Count(Wire.Delete));
            Link.Say(Wire.Refused, (byte)Refusal.NoSuchWorld, 1, 1, 0);
            Link.State = LinkState.Closed;
            int before = links.Count;
            Pass(60000);
            Assert.AreEqual((RoomState.Off, Refusal.None, "", 0, before), (room.State, room.WhyNot, room.Code, room.Friends.Count, links.Count));
        }

        [Test]
        public void ASeat_IsThisPlayersAtOnce_UntilSomebodyElseWasFaster()
        {
            ArriveWith(4, Player(5, "Rana"));
            Link.Say(Wire.TakenSeats);
            Pass(33);
            Assert.IsTrue(room.Cars.On);
            int lost = 0;
            room.Cars.SeatLost += () => lost++;

            room.Cars.Sit(8, 0);
            CollectionAssert.AreEqual(new byte[] { Wire.Sit, 8, 0 }, Link.Sent.Last());
            Link.Say(Wire.TakenSeats, 8, 3, 0, 0, 0);
            Pass(33);
            Assert.AreEqual((8, 0, 0), (room.Cars.MyCar, room.Cars.MySeat, lost));

            room.Cars.Sit(9, 0);
            Link.Say(Wire.TakenSeats, 9, 5, 0, 0, 0);
            Pass(33);
            Assert.AreEqual((0, 1), (room.Cars.MyCar, lost));
            Assert.AreEqual(9, room.Cars.CarOf(5, out int seat).Number);
            Assert.AreEqual(0, seat);
        }

        [Test]
        public void AfterADrop_ThisPlayerStillSitsInTheCar()
        {
            ArriveWith(4, Player(5, "Rana"));
            Link.Say(Wire.TakenSeats, 8, 5, 0, 0, 0);
            Pass(33);
            room.Cars.Sit(8, 1);
            Link.State = LinkState.Closed;
            Pass(2000);
            Link.State = LinkState.Open;
            Link.Say(Welcome(3, 4, Player(5, "Rana")));
            Link.Say(Wire.TakenSeats, 8, 5, 0, 0, 0);
            Pass(66);
            CollectionAssert.AreEqual(new byte[] { Wire.Sit, 8, 1 }, Link.Sent.Last(m => m[0] == Wire.Sit));
        }

        [Test]
        public void HowCarsAre_IsKept_AndToldOnlyToAServerThatKnowsCars()
        {
            ArriveWith(0);
            room.Cars.Sit(8, 0);
            room.Cars.Tell(8, new byte[] { 1 }, 1);
            Assert.AreEqual(0, Link.Count(Wire.Sit) + Link.Count(Wire.Car));
            room.Leave();

            ArriveWith(4);
            var changed = new List<int>();
            room.Cars.Changed += car => changed.Add(car.Number);
            Link.Say(Wire.Cars, 8, 2, 7, 7, 9, 1, 5);
            Link.Say(Wire.TakenSeats);
            Pass(33);
            Assert.AreEqual(0, changed.Count); // told all at once, by Known
            CollectionAssert.AreEqual(new byte[] { 7, 7 }, room.Cars.Find(8).State);
            Link.Say(Wire.Cars, 9, 1, 6);
            Pass(33);
            CollectionAssert.AreEqual(new[] { 9 }, changed);
            room.Cars.Tell(9, new byte[] { 4, 5 }, 2);
            CollectionAssert.AreEqual(new byte[] { Wire.Car, 9, 4, 5 }, Link.Sent.Last());
        }

        [Test]
        public void NonsenseFromTheServer_BreaksNothing()
        {
            Arrive(Player(1, "Rana"));
            var random = new System.Random(5);
            for (int i = 0; i < 20000; i++)
            {
                var junk = new byte[1 + random.Next(60)];
                random.NextBytes(junk);
                junk[0] = (byte)(65 + random.Next(9));
                if (junk[0] == Wire.Refused) junk[0] = 0;
                Link.Say(junk);
                Pass(33);
            }
            Assert.AreEqual(RoomState.Here, room.State);
        }

        [Test]
        public void AFrame_MakesNoMemory()
        {
            Arrive(Enumerable.Range(4, 12).Select(n => Player(n, "Friend " + n, Wire.HasMove, n)).ToArray());
            Pass(5000, 6f);
            var message = new byte[1 + 12 * 11];
            message[0] = Wire.Moves;
            long frames = 0;
            NoMemory.AssertNone(() =>
            {
                for (int i = 0; i < 300; i++, frames++)
                {
                    tick += 33;
                    if (i % 3 == 0)
                    {
                        for (int n = 0; n < 12; n++)
                        {
                            message[1 + n * 11] = (byte)(4 + n);
                            new Movement { WhenMs = clock.Now(tick) - 60, X = n + frames * 0.2f, Speed = 6f }.Pack(message, 2 + n * 11);
                        }
                        Link.Inbox.TryAdd(message, message.Length, tick);
                    }
                    room.Step(tick, clock.Now(tick), new Movement { X = frames * 0.2f });
                }
            });
            Assert.IsTrue(room.Friends.All(f => f.Shown.Speed > 5f));
        }
    }
}
