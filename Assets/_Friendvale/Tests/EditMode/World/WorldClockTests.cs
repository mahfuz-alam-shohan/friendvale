using System;
using Friendvale.World;
using NUnit.Framework;

namespace Friendvale.Tests
{
    public class WorldClockTests
    {
        const long Server = 1798467422000; // the server's time when the phone's counter is 0
        const int Second = 1000;
        const int Minute = 60 * Second;

        /// <summary>A clock that has already been set right by a perfect answer at tick 0.</summary>
        static WorldClock Synced()
        {
            var clock = new WorldClock(0, 0);
            Assert.AreEqual(ClockChange.Jumped, clock.AddServerTime(0, Server, 0));
            return clock;
        }

        [Test]
        public void WithNoInternet_ItFollowsThePhone()
        {
            var clock = new WorldClock(500, Server);
            Assert.IsFalse(clock.HasServerTime);
            Assert.AreEqual(Server, clock.Now(500));
            Assert.AreEqual(Server + Minute, clock.Now(500 + Minute));
        }

        [Test]
        public void AnEvenRoundTrip_GivesTheExactTime()
        {
            var clock = new WorldClock(0, 0);
            Assert.AreEqual(ClockChange.Jumped, clock.AddServerTime(1000, Server + 1200, 1400));
            Assert.IsTrue(clock.HasServerTime);
            Assert.AreEqual(Server + 1400, clock.Now(1400));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(-1)]
        [TestCase(700)]
        [TestCase(-700)]
        [TestCase(WorldClock.JumpMs)]
        [TestCase(-WorldClock.JumpMs)]
        public void ASmallError_IsEasedAndTimeNeverRunsBackwards(int error)
        {
            var clock = new WorldClock(0, Server + error);
            Assert.AreEqual(ClockChange.Eased, clock.AddServerTime(0, Server, 0));
            long last = clock.Now(0);
            Assert.AreEqual(Server + error, last, "Nothing jumps");

            int needed = Math.Abs(error) * 1000 / WorldClock.EasePerMille;
            for (int tick = 1; tick <= needed; tick++)
            {
                long now = clock.Now(tick);
                Assert.That(now - last, NUnit.Framework.Is.InRange(0, 2));
                last = now;
            }
            Assert.AreEqual(Server + needed, last, "Right again on time");
        }

        [TestCase(WorldClock.JumpMs + 1)]
        [TestCase(-WorldClock.JumpMs - 1)]
        [TestCase(26 * 60 * Minute)] // a phone set to the wrong day
        [TestCase(-26 * 60 * Minute)]
        public void ALargeError_IsFixedAtOnce(int error)
        {
            var clock = new WorldClock(0, Server + error);
            Assert.AreEqual(ClockChange.Jumped, clock.AddServerTime(0, Server, 0));
            Assert.AreEqual(Server, clock.Now(0));
        }

        [Test]
        public void Joining_SetsTheClockAtOnce()
        {
            var clock = new WorldClock(0, Server + 900);
            Assert.AreEqual(ClockChange.Jumped, clock.AddServerTime(0, Server, 0, atOnce: true));
            Assert.AreEqual(Server, clock.Now(0));
        }

        [Test]
        public void HowOftenItIsAsked_MakesNoDifference()
        {
            var often = new WorldClock(0, Server + 900);
            var rarely = new WorldClock(0, Server + 900);
            often.AddServerTime(0, Server, 0);
            rarely.AddServerTime(0, Server, 0);
            for (int tick = 0; tick < 10000; tick++) often.Now(tick);
            Assert.AreEqual(rarely.Now(10000), often.Now(10000));
        }

        [Test]
        public void BadAnswers_AreIgnored()
        {
            var clock = Synced();
            Assert.AreEqual(ClockChange.Ignored, clock.AddServerTime(1000, Server + 99999, 999), "Arrived before it was sent");
            Assert.AreEqual(ClockChange.Ignored, clock.AddServerTime(0, Server + 99999, WorldClock.MaxRoundTripMs + 1), "Too slow");
            Assert.AreEqual(ClockChange.Ignored, clock.AddServerTime(0, -1, 0));
            Assert.AreEqual(ClockChange.Ignored, clock.AddServerTime(0, long.MaxValue, 0));
            Assert.AreEqual(ClockChange.Ignored, clock.AddServerTime(long.MinValue, Server, long.MaxValue));
            Assert.AreEqual(Server + 1000, clock.Now(1000));
        }

        [Test]
        public void ASlowAnswer_DoesNotSpoilAGoodOne()
        {
            var clock = Synced();
            // The answer took 3 seconds to come back, so halfway is 1.5 seconds wrong.
            Assert.AreEqual(ClockChange.Eased, clock.AddServerTime(1000, Server + 1000, 4000));
            Assert.AreEqual(Server + Minute, clock.Now(Minute));
        }

        [Test]
        public void AnAnswerHandledLate_NeverTurnsTimeBack()
        {
            // The clock is catching up. The next answer says the opposite: the clock is ahead.
            var clock = new WorldClock(0, Server - 700);
            clock.AddServerTime(0, Server, 0);
            long before = clock.Now(10000);

            // It arrived just before this frame, and was handled after the frame had asked the time.
            Assert.AreEqual(ClockChange.Eased, clock.AddServerTime(9900, Server + 6900, 9900));
            Assert.GreaterOrEqual(clock.Now(10000), before);

            // This one arrived after the frame began.
            Assert.AreEqual(ClockChange.Eased, clock.AddServerTime(10020, Server + 5000, 10020));
            Assert.GreaterOrEqual(clock.Now(10000), before);
        }

        [Test]
        public void ACounterThatStepsBack_NeverTurnsTimeBack()
        {
            var clock = Synced();
            long now = clock.Now(5000);
            Assert.AreEqual(now, clock.Now(4000));
        }

        [Test]
        public void AfterThePhoneSlept_OneAnswerSetsItRight()
        {
            var clock = Synced();
            for (int tick = 30 * Second; tick <= 5 * Minute; tick += 30 * Second) clock.AddServerTime(tick, Server + tick, tick);

            // The counter stood still for an hour. The new answer is slower than the old ones and must still win.
            long slept = Server + 60 * Minute;
            int back = 5 * Minute + Second;
            Assert.AreEqual(ClockChange.Jumped, clock.AddServerTime(back, slept + back + 500, back + 1000));
            Assert.AreEqual(slept + back + 1000, clock.Now(back + 1000));
        }

        [Test]
        public void RestartFromPhone_ForgetsTheServer()
        {
            var clock = Synced();
            clock.RestartFromPhone(100, 5000);
            Assert.IsFalse(clock.HasServerTime);
            Assert.AreEqual(5000, clock.Now(100));
        }

        // Phones with wrong dates and drifting counters on slow, uneven connections, for three hours.
        // round trip = quickest + anything up to extra, split unevenly between the two ways.
        [TestCase(20, 60, 60)]
        [TestCase(100, 300, 200)]
        [TestCase(400, 2500, 900)]
        public void PhonesOnBadConnections_AgreeWithTheServer(int quickest, int extra, int allowedError)
        {
            var seed = new WorldSeed(5);
            for (int phone = 0; phone < 20; phone++)
            {
                int id = phone;
                int step = 0;
                int Pick(int count) => WorldRandom.Below(count, seed, (PickFor)99, id, step++);

                int driftPerMillion = Pick(101) - 50;
                long wrongBy = (Pick(2001) - 1000) * 100000L; // up to 28 hours
                var clock = new WorldClock(0, Server + wrongBy);
                long Tick(long realMs) => realMs + realMs * driftPerMillion / 1000000;

                long last = long.MinValue;
                long nextAsk = 0;
                long sent = 0, server = 0, arrives = -1;
                for (long real = 0; real < 180 * Minute; real += 33)
                {
                    if (arrives >= 0 && real >= arrives)
                    {
                        var change = clock.AddServerTime(Tick(sent), server, Tick(arrives), atOnce: !clock.HasServerTime);
                        if (last != long.MinValue && change != ClockChange.Eased) Assert.Fail("The clock jumped while playing");
                        arrives = -1;
                    }
                    if (real >= nextAsk && arrives < 0)
                    {
                        sent = real;
                        server = Server + real + quickest / 2 + Pick(extra + 1) / 2;
                        arrives = server - Server + quickest / 2 + Pick(extra + 1) / 2;
                        nextAsk += 30 * Second;
                    }
                    if (!clock.HasServerTime) continue;

                    long now = clock.Now(Tick(real));
                    if (now < last) Assert.Fail("Time ran backwards");
                    if (real > 10 * Minute && Math.Abs(now - (Server + real)) > allowedError)
                    {
                        Assert.Fail("Phone " + phone + " is " + (now - (Server + real)) + " ms wrong after " + real + " ms");
                    }
                    last = now;
                }
            }
        }

        [Test]
        public void AfterYears_ItIsStillExact()
        {
            const long Years = 200L * 365 * 24 * 60 * Minute;
            var clock = Synced();
            Assert.AreEqual(Server + Years, clock.Now(Years));
            Assert.AreEqual(ClockChange.Eased, clock.AddServerTime(Years, Server + Years + 100, Years));
            Assert.AreEqual(Server + Years + Minute + 100, clock.Now(Years + Minute));
        }

        [Test]
        public void ExtremeNumbers_DoNotBreakIt()
        {
            foreach (long tick in new[] { long.MinValue, 0, long.MaxValue })
            {
                foreach (long utc in new[] { long.MinValue, -1, long.MaxValue })
                {
                    var clock = new WorldClock(tick, utc);
                    long first = clock.Now(tick);
                    Assert.GreaterOrEqual(clock.Now(long.MaxValue), first);
                    DayCycle.At(first);
                    WeatherCycle.At(new WorldSeed(1), first);
                }
            }
        }

        [Test]
        public void ALateJoiner_SeesTheSameWorld()
        {
            // One phone has played for five hours. Another has a wrong date and joins now.
            var seed = new WorldSeed(77);
            var bus = new Timetable(30000, 5000, 30000, 5000);
            var early = Synced();
            long now = 0;
            for (; now < 300 * Minute; now += 30 * Second) early.AddServerTime(now, Server + now + 40, now + 80);

            const long OtherCounter = 987654;
            var late = new WorldClock(now + OtherCounter, 0);
            late.AddServerTime(now + OtherCounter, Server + now + 150, now + OtherCounter + 300, atOnce: true);

            for (now += 300; now < 400 * Minute; now += 997)
            {
                long a = early.Now(now);
                long b = late.Now(now + OtherCounter);
                if (a != b) Assert.Fail("The clocks differ by " + (a - b) + " ms");
                Assert.AreEqual(DayCycle.At(a), DayCycle.At(b));
                Assert.AreEqual(WeatherCycle.At(seed, a), WeatherCycle.At(seed, b));
                Assert.AreEqual(bus.At(a, 1234), bus.At(b, 1234));
            }
        }

        [Test]
        public void RunningTheClock_MakesNoMemory()
        {
            var clock = Synced();
            int tick = 0;
            NoMemory.AssertNone(() =>
            {
                tick += 100;
                clock.AddServerTime(tick, Server + tick, tick + 50);
                clock.Now(tick + 60);
            });
        }
    }
}
