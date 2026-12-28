using System;
using Friendvale.World;
using NUnit.Framework;

namespace Friendvale.Tests
{
    public class TimetableTests
    {
        // Drive 30 s, wait 5 s, drive back 30 s, wait 5 s.
        static readonly Timetable Bus = new Timetable(30000, 5000, 30000, 5000);

        [TestCase(0, 0, 0, 0)]
        [TestCase(29999, 0, 0, 29999)]
        [TestCase(30000, 0, 1, 0)]
        [TestCase(34999, 0, 1, 4999)]
        [TestCase(35000, 0, 2, 0)]
        [TestCase(69999, 0, 3, 4999)]
        [TestCase(70000, 1, 0, 0)]
        [TestCase(-1, -1, 3, 4999)]
        [TestCase(-70000, -1, 0, 0)]
        [TestCase(-70001, -2, 3, 4999)]
        public void At_FindsTheStep(long worldMs, long lap, int step, int passedMs)
        {
            var moment = Bus.At(worldMs);
            Assert.AreEqual(lap, moment.Lap);
            Assert.AreEqual(step, moment.Step);
            Assert.AreEqual(passedMs, moment.PassedMs);
        }

        [Test]
        public void AfterThousandsOfYears_ItIsStillExact()
        {
            const long Laps = 2000000000; // about 4,400 years
            for (int ms = 0; ms < 70000; ms += 7)
            {
                var now = Bus.At(ms);
                var later = Bus.At(Laps * Bus.LapMs + ms);
                Assert.AreEqual(Laps, later.Lap);
                Assert.AreEqual(now.Step, later.Step);
                Assert.AreEqual(now.PassedMs, later.PassedMs);
            }
        }

        [Test]
        public void ItsOwnStart_ShiftsTheTimetable()
        {
            var moment = Bus.At(100000, 65000); // 35 s after its start
            Assert.AreEqual(2, moment.Step);
            Assert.AreEqual(0, moment.PassedMs);
        }

        [Test]
        public void Between_MovesSteadily()
        {
            Assert.AreEqual(0, Bus.At(0).Between(0, 600000));
            Assert.AreEqual(300000, Bus.At(15000).Between(0, 600000));
            Assert.AreEqual(300000, Bus.At(50000).Between(600000, 0));

            int last = 0;
            for (int ms = 0; ms < 30000; ms++)
            {
                int place = Bus.At(ms).Between(0, 600000);
                Assert.That(place - last, NUnit.Framework.Is.InRange(0, 20)); // 20 m a second is 20 mm in a millisecond
                last = place;
            }
        }

        [Test]
        public void Between_HoldsTheLargestNumbers()
        {
            var slow = new Timetable(int.MaxValue);
            Assert.AreEqual(int.MinValue, slow.At(0).Between(int.MinValue, int.MaxValue));
            Assert.AreEqual(int.MaxValue - 3, slow.At(int.MaxValue - 1).Between(int.MinValue, int.MaxValue), 2);
        }

        [Test]
        public void ManySteps_MatchASimpleCount()
        {
            var lengths = new int[100];
            for (int i = 0; i < lengths.Length; i++)
            {
                // About one step in ten takes no time and must be passed over.
                lengths[i] = WorldRandom.Below(10, new WorldSeed(1), (PickFor)99, i, 0) * 37;
            }
            var table = new Timetable(lengths);
            long ms = 0;
            for (int step = 0; step < lengths.Length; step++)
            {
                for (int passed = 0; passed < lengths[step]; passed++, ms++)
                {
                    var moment = table.At(ms);
                    if (moment.Step != step || moment.PassedMs != passed || moment.LengthMs != lengths[step])
                    {
                        Assert.Fail("Wrong step at " + ms);
                    }
                }
            }
            Assert.AreEqual(table.LapMs, ms);
        }

        [Test]
        public void ADailyRoutine_StaysInStepWithTheGameDay()
        {
            var routine = new Timetable(WorldSettings.MorningMs, WorldSettings.NoonMs, WorldSettings.EveningMs, WorldSettings.NightMs);
            for (long now = -3 * DayCycle.DayMs; now < 3 * DayCycle.DayMs; now += 9973)
            {
                Assert.AreEqual((int)DayCycle.At(now).Time, routine.At(now).Step);
                Assert.AreEqual(DayCycle.At(now).Day, routine.At(now).Lap);
            }
        }

        [Test]
        public void BadTimetables_AreRefused()
        {
            Assert.Throws<ArgumentNullException>(() => new Timetable(null));
            Assert.Throws<ArgumentException>(() => new Timetable());
            Assert.Throws<ArgumentException>(() => new Timetable(0, 0));
            Assert.Throws<ArgumentException>(() => new Timetable(100, -1));
        }

        [Test]
        public void Asking_MakesNoMemory()
        {
            NoMemory.AssertNone(() => Bus.At(123456789).Between(0, 1000));
        }
    }
}
