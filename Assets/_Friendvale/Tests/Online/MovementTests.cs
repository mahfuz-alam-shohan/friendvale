using System;
using System.Collections.Generic;
using Friendvale.Online;
using NUnit.Framework;

namespace Friendvale.Tests
{
    /// <summary>What one player does, sent by MoveSender over a pretend connection and shown by FriendTrack.</summary>
    public class MovementTests
    {
        const long Start = 1766930400000;
        const int FrameMs = 33;

        delegate void Path(float seconds, ref Movement at);

        sealed class Run
        {
            public int Sent;
            public float WorstError;
            public float WorstStep; // the largest change of speed in one frame, in metres a second
            public float DelayMs;
            public Movement Last;
        }

        /// <param name="lateMs">How late message number n arrives. They stay in order, as on a real connection.</param>
        static Run Play(Path path, float seconds, Func<int, int> lateMs, float judgeAfter = 1f)
        {
            var sender = new MoveSender();
            var track = new FriendTrack();
            var onTheWay = new Queue<(long at, byte[] bytes)>();
            var run = new Run();
            long lastArrival = 0;
            Movement before = default, beforeThat = default;

            for (int frame = 0; frame * FrameMs < seconds * 1000f; frame++)
            {
                long now = Start + frame * FrameMs;
                var me = new Movement { WhenMs = now };
                path(frame * FrameMs / 1000f, ref me);
                if (sender.ShouldSend(ref me, true))
                {
                    var bytes = new byte[Movement.Bytes];
                    me.Pack(bytes, 0);
                    lastArrival = Math.Max(lastArrival, now + lateMs(run.Sent++));
                    onTheWay.Enqueue((lastArrival, bytes));
                }
                while (onTheWay.Count > 0 && onTheWay.Peek().at <= now)
                {
                    track.Add(Movement.Unpack(onTheWay.Dequeue().bytes, 0, now), now);
                }

                var shown = track.Show(now);
                if (frame * FrameMs > judgeAfter * 1000f)
                {
                    var real = new Movement();
                    path(Math.Max(0f, (now - Start - track.DelayMs) / 1000f), ref real);
                    run.WorstError = Math.Max(run.WorstError, Distance(shown, real));
                    float vx = shown.X - 2f * before.X + beforeThat.X, vz = shown.Z - 2f * before.Z + beforeThat.Z;
                    run.WorstStep = Math.Max(run.WorstStep, (float)Math.Sqrt(vx * vx + vz * vz) / FrameMs * 1000f);
                }
                beforeThat = before;
                before = shown;
                run.Last = shown;
                run.DelayMs = track.DelayMs;
            }
            return run;
        }

        static float Distance(in Movement a, in Movement b)
        {
            return (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z) + (a.Height - b.Height) * (a.Height - b.Height));
        }

        static void Straight(float t, ref Movement m)
        {
            m.X = 100f + 6f * t;
            m.Z = 200f;
        }

        static void Circle(float t, ref Movement m)
        {
            m.X = 100f + 8f * (float)Math.Cos(t * 0.75f);
            m.Z = 200f + 8f * (float)Math.Sin(t * 0.75f);
            m.Direction = 1f - t * 0.75f / 6.2831853f;
        }

        static void Drive(float t, ref Movement m)
        {
            m.X = 500f + 60f * (float)Math.Cos(t * 0.4f);
            m.Z = 500f + 60f * (float)Math.Sin(t * 0.4f);
            m.Action = 1;
        }

        static void WalkThenStop(float t, ref Movement m)
        {
            m.X = 100f + 6f * Math.Min(t, 3f);
            m.Z = 200f;
        }

        [Test]
        public void Walking_SendsFiveASecond_DrivingTen_StandingNone()
        {
            Assert.That(Play(Straight, 10f, _ => 50).Sent, Is.InRange(45, 52));
            Assert.That(Play(Circle, 10f, _ => 50).Sent, Is.InRange(45, 75));
            Assert.That(Play(Drive, 10f, _ => 50).Sent, Is.InRange(70, 105));
            Assert.AreEqual(1, Play((float t, ref Movement m) => m.X = 5f, 60f, _ => 50).Sent);
        }

        [Test]
        public void GoodConnection_IsSmoothAndRight()
        {
            foreach (var path in new Path[] { Straight, Circle })
            {
                var run = Play(path, 10f, n => 40 + n * 37 % 60);
                Assert.Less(run.WorstError, 0.35f);
                Assert.Less(run.WorstStep, 1f);
                Assert.Less(run.DelayMs, 280f);
            }
            var drive = Play(Drive, 10f, n => 40 + n * 37 % 60);
            Assert.Less(drive.WorstError, 0.7f); // at 24 metres a second
            Assert.Less(drive.WorstStep, 1f);
        }

        [Test]
        public void LateMessages_NeverMakeAJump()
        {
            // Every 12th message is held up by 0.8 s, and the ones behind it with it.
            Func<int, int> bad = n => n % 12 == 11 ? 800 : 60 + n * 53 % 120;
            foreach (var path in new Path[] { Straight, Circle })
            {
                var run = Play(path, 30f, bad, 6f);
                Assert.Less(run.WorstError, 1.2f);
                Assert.Less(run.WorstStep, 4f, "changed speed by more than this within one frame");
            }
        }

        [Test]
        public void Stopping_EndsAtTheRightPlace_AndNothingMoreIsSent()
        {
            var run = Play(WalkThenStop, 8f, n => 80);
            Assert.AreEqual(118f, run.Last.X, 0.02f);
            Assert.AreEqual(0f, run.Last.Speed);
            Assert.That(run.Sent, Is.InRange(15, 19));
        }

        [Test]
        public void StartingAfterALongStand_DoesNotSlideThere()
        {
            var track = new FriendTrack();
            track.Add(new Movement { WhenMs = Start, X = 10f }, Start);
            long now = Start + 60000;
            track.Add(new Movement { WhenMs = now - 50, X = 10.5f, Speed = 6f }, now);
            for (int i = 0; i < 6; i++)
            {
                float x = track.Show(now + i * 16).X;
                Assert.That(x, Is.InRange(10f, 10.6f));
            }
        }

        [Test]
        public void BeingPutSomewhereElse_ShowsAtOnce()
        {
            var track = new FriendTrack();
            track.Add(new Movement { WhenMs = Start, X = 10f }, Start);
            track.Show(Start);
            track.Add(new Movement { WhenMs = Start + 5000, X = 900f }, Start + 5050);
            Assert.AreEqual(900f, track.Show(Start + 5066).X);
        }

        [Test]
        public void Turning_TakesTheShortWay()
        {
            var track = new FriendTrack();
            for (int i = 0; i < 20; i++)
            {
                long at = Start + i * 100;
                track.Add(new Movement { WhenMs = at, X = i, Speed = 6f, Direction = i % 2 == 0 ? 0.95f : 0.05f }, at + 50);
                for (int f = 0; f < 3; f++)
                {
                    float direction = track.Show(at + 50 + f * 33).Direction;
                    Assert.IsTrue(direction >= 0.94f || direction <= 0.06f, $"faced {direction}");
                }
            }
        }

        [Test]
        public void WrongTimes_ChangeNothing()
        {
            var track = new FriendTrack();
            track.Add(new Movement { WhenMs = Start, X = 10f, Speed = 2f }, Start);
            track.Add(new Movement { WhenMs = Start - 100, X = 50f, Speed = 2f }, Start + 10);
            track.Add(new Movement { WhenMs = Start, X = 50f, Speed = 2f }, Start + 20);
            track.Add(new Movement { WhenMs = Start + 7000, X = 50f, Speed = 2f }, Start + 30);
            Assert.AreEqual(10f, track.Show(Start + 1000).X);
        }

        [Test]
        public void MakesNoMemory()
        {
            var track = new FriendTrack();
            var sender = new MoveSender();
            var bytes = new byte[Movement.Bytes];
            long now = Start;
            NoMemory.AssertNone(() =>
            {
                for (int i = 0; i < 300; i++)
                {
                    now += FrameMs;
                    var me = new Movement { WhenMs = now, X = i * 0.2f };
                    if (sender.ShouldSend(ref me, true))
                    {
                        me.Pack(bytes, 0);
                        track.Add(Movement.Unpack(bytes, 0, now), now);
                    }
                    track.Show(now);
                }
            });
        }
    }
}
