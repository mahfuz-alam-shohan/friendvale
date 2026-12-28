using Friendvale.World;
using NUnit.Framework;

namespace Friendvale.Tests
{
    public class DayCycleTests
    {
        const long Day = DayCycle.DayMs;

        // If this fails, the length of the day has changed: raise WorldData.Version and update the value.
        [Test]
        public void KnownTime_NeverChanges()
        {
            var moment = DayCycle.At(1798467422000); // 28 December 2026, 14:17:02 UTC
            Assert.AreEqual(749361, moment.Day);
            Assert.AreEqual(TimeOfDay.Noon, moment.Time);
            Assert.AreEqual(422000, moment.PassedMs);
        }

        [Test]
        public void TheFourTimes_FollowEachOther()
        {
            CheckEdge(WorldSettings.MorningMs, TimeOfDay.Morning, TimeOfDay.Noon);
            CheckEdge(WorldSettings.MorningMs + WorldSettings.NoonMs, TimeOfDay.Noon, TimeOfDay.Evening);
            CheckEdge(Day - WorldSettings.NightMs, TimeOfDay.Evening, TimeOfDay.Night);
            CheckEdge(Day, TimeOfDay.Night, TimeOfDay.Morning);
        }

        static void CheckEdge(long edge, TimeOfDay before, TimeOfDay after)
        {
            // Also days before 1970 (a phone with a very wrong date) and thousands of years on.
            foreach (long day in new long[] { 0, 1, -1, -2, -30000, 700000, 100000000 })
            {
                var last = DayCycle.At(day * Day + edge - 1);
                Assert.AreEqual(before, last.Time);
                Assert.AreEqual(1, last.LeftMs);
                Assert.AreEqual(1000, last.ChangePerMille);

                var first = DayCycle.At(day * Day + edge);
                Assert.AreEqual(after, first.Time);
                Assert.AreEqual(before, first.Before);
                Assert.AreEqual(0, first.PassedMs);
                Assert.AreEqual(0, first.ChangePerMille);
                Assert.AreEqual(last.Stretch + 1, first.Stretch);
                Assert.AreEqual(after == TimeOfDay.Morning ? last.Day + 1 : last.Day, first.Day);
            }
        }

        [Test]
        public void TheChange_GoesSteadilyToTheEnd()
        {
            Assert.AreEqual(500, DayCycle.At(WorldSettings.TimeOfDayChangeMs / 2).ChangePerMille);
            Assert.AreEqual(999, DayCycle.At(WorldSettings.TimeOfDayChangeMs - 1).ChangePerMille);
            Assert.AreEqual(1000, DayCycle.At(WorldSettings.TimeOfDayChangeMs).ChangePerMille);
        }

        [Test]
        public void EveryChange_FitsInsideTheShortestTimeOfDay()
        {
            foreach (int length in new[] { WorldSettings.MorningMs, WorldSettings.NoonMs, WorldSettings.EveningMs, WorldSettings.NightMs })
            {
                Assert.Less(WorldSettings.TimeOfDayChangeMs, length);
                Assert.Less(WorldSettings.WeatherChangeMs, length);
            }
        }

        [Test]
        public void Asking_MakesNoMemory()
        {
            NoMemory.AssertNone(() => DayCycle.At(123456789));
        }
    }
}
