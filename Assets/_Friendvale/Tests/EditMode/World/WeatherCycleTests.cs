using Friendvale.World;
using NUnit.Framework;

namespace Friendvale.Tests
{
    public class WeatherCycleTests
    {
        static readonly WorldSeed Seed = new WorldSeed(20261228);

        [Test]
        public void WeatherNumbers_NeverChange()
        {
            Assert.AreEqual(0, (int)Weather.Clear);
            Assert.AreEqual(1, (int)Weather.Cloudy);
            Assert.AreEqual(2, (int)Weather.Rain);
            Assert.AreEqual(3, (int)Weather.Fog);
        }

        // If this fails, the weather of every world has changed: raise WorldData.Version and update the value.
        [Test]
        public void KnownWeather_NeverChanges()
        {
            var days = new System.Text.StringBuilder();
            for (int stretch = -8; stretch < 32; stretch++)
            {
                days.Append((int)WeatherCycle.At(Seed, StartOf(stretch)).Now);
            }
            Assert.AreEqual("1221012003000023000201100100101300000101", days.ToString());
        }

        static long StartOf(long stretch)
        {
            var starts = new long[]
            {
                0, WorldSettings.MorningMs, WorldSettings.MorningMs + WorldSettings.NoonMs, DayCycle.DayMs - WorldSettings.NightMs,
            };
            long day = stretch >> 2; // rounds down, also below zero
            return day * DayCycle.DayMs + starts[stretch & 3];
        }

        [Test]
        public void EachWeather_ComesAsOftenAsSet()
        {
            Assert.AreEqual(1000, WorldSettings.ClearPerMille + WorldSettings.CloudyPerMille + WorldSettings.RainPerMille + WorldSettings.FogPerMille);

            const int Stretches = 100000;
            var seen = new int[4];
            for (int i = 0; i < Stretches; i++) seen[(int)WeatherCycle.At(Seed, StartOf(i)).Now]++;
            Assert.AreEqual(WorldSettings.ClearPerMille, seen[0] / 100.0, 10);
            Assert.AreEqual(WorldSettings.CloudyPerMille, seen[1] / 100.0, 10);
            Assert.AreEqual(WorldSettings.RainPerMille, seen[2] / 100.0, 10);
            Assert.AreEqual(WorldSettings.FogPerMille, seen[3] / 100.0, 10);
        }

        [Test]
        public void Weather_HoldsAndThenChangesSlowly()
        {
            int changes = 0;
            for (int i = 1; i < 200; i++)
            {
                long start = StartOf(i);
                var last = WeatherCycle.At(Seed, start - 1);
                var first = WeatherCycle.At(Seed, start);
                Assert.AreEqual(1000, last.ChangePerMille);
                Assert.AreEqual(last.Now, first.Before);
                if (first.Now == first.Before)
                {
                    Assert.AreEqual(1000, first.ChangePerMille);
                    continue;
                }
                changes++;
                Assert.AreEqual(0, first.ChangePerMille);
                Assert.AreEqual(500, WeatherCycle.At(Seed, start + WorldSettings.WeatherChangeMs / 2).ChangePerMille);
                Assert.AreEqual(1000, WeatherCycle.At(Seed, start + WorldSettings.WeatherChangeMs).ChangePerMille);
            }
            Assert.Greater(changes, 50);
        }

        [Test]
        public void AnotherSeed_HasOtherWeather()
        {
            int same = 0;
            for (int i = 0; i < 1000; i++)
            {
                if (WeatherCycle.At(Seed, StartOf(i)).Now == WeatherCycle.At(new WorldSeed(20261229), StartOf(i)).Now) same++;
            }
            Assert.Less(same, 480); // two unrelated worlds agree about 386 times in 1000 by chance
        }

        [Test]
        public void Asking_MakesNoMemory()
        {
            NoMemory.AssertNone(() => WeatherCycle.At(Seed, 123456789));
        }
    }
}
