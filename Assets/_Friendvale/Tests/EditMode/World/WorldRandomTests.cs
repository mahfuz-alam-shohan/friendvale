using System;
using Friendvale.World;
using NUnit.Framework;

namespace Friendvale.Tests
{
    public class WorldRandomTests
    {
        static readonly WorldSeed Seed = new WorldSeed(20261228);

        // If this fails, every world has changed. Undo the change, or raise WorldData.Version and update the values.
        [TestCase(0UL, 1, 0L, 0L, 0xD1C0270687984B37UL)]
        [TestCase(1UL, 1, 0L, 0L, 0xC965D6348C188782UL)]
        [TestCase(20261228UL, 1, 7L, 42L, 0x33DBEE62886C6697UL)]
        [TestCase(20261228UL, 2, 7L, 42L, 0xFC593AA45E544077UL)]
        [TestCase(20261228UL, 1, -7L, -42L, 0x79E6DEDD33BD5D2FUL)]
        [TestCase(ulong.MaxValue, 1, long.MaxValue, long.MinValue, 0xCCA8C2EF20164D10UL)]
        public void Bits_NeverChange(ulong seed, int what, long id, long slot, ulong expected)
        {
            Assert.AreEqual(expected, WorldRandom.Bits(new WorldSeed(seed), (PickFor)what, id, slot));
        }

        [Test]
        public void PickNumbers_NeverChange()
        {
            Assert.AreEqual(1, (int)PickFor.Weather);
        }

        [Test]
        public void TheOrderOfAsking_MakesNoDifference()
        {
            var forwards = new int[500];
            for (int i = 0; i < forwards.Length; i++) forwards[i] = WorldRandom.Below(1000, Seed, PickFor.Weather, i, 3);
            for (int i = forwards.Length - 1; i >= 0; i--)
            {
                Assert.AreEqual(forwards[i], WorldRandom.Below(1000, Seed, PickFor.Weather, i, 3));
            }
        }

        // Each case changes only one of the four inputs, one step at a time.
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Picks_AreEvenlySpread(int input)
        {
            const int Boxes = 16;
            const int Picks = 160000;
            var pairs = new int[Boxes * Boxes]; // two picks in a row, so a pattern between neighbours shows too
            int last = PickWith(input, -1, Boxes);
            for (int i = 0; i < Picks; i++)
            {
                int pick = PickWith(input, i, Boxes);
                pairs[last * Boxes + pick]++;
                last = pick;
            }

            // Chi-squared with 255 degrees of freedom: 255 on average, over 360 about once in 60,000 tries.
            double expected = Picks / (double)pairs.Length;
            double sum = 0;
            foreach (int n in pairs) sum += (n - expected) * (n - expected) / expected;
            Assert.Less(sum, 360);
            Assert.Greater(sum, 165, "Too even to be random");
        }

        static int PickWith(int input, int i, int count)
        {
            switch (input)
            {
                case 0: return WorldRandom.Below(count, new WorldSeed((ulong)(i + 1)), PickFor.Weather, 0, 0);
                case 1: return WorldRandom.Below(count, Seed, (PickFor)i, 0, 0);
                case 2: return WorldRandom.Below(count, Seed, PickFor.Weather, i, 0);
                default: return WorldRandom.Below(count, Seed, PickFor.Weather, 0, i);
            }
        }

        [Test]
        public void ChangingOneBit_ChangesHalfTheResult()
        {
            for (int bit = 0; bit < 64; bit++)
            {
                long flipped = 0;
                for (long i = 0; i < 1000; i++)
                {
                    ulong change = WorldRandom.Bits(Seed, PickFor.Weather, i, 0) ^ WorldRandom.Bits(Seed, PickFor.Weather, i ^ (1L << bit), 0);
                    while (change != 0)
                    {
                        change &= change - 1;
                        flipped++;
                    }
                }
                Assert.That(flipped, NUnit.Framework.Is.InRange(31000, 33000), "Bit " + bit);
            }
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(int.MaxValue)]
        public void Below_StaysInRange(int count)
        {
            for (int i = 0; i < 10000; i++)
            {
                Assert.That(WorldRandom.Below(count, Seed, PickFor.Weather, i, i), NUnit.Framework.Is.InRange(0, count - 1));
            }
        }

        [TestCase(0)]
        [TestCase(-5)]
        public void Below_NeedsSomethingToPickFrom(int count)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => WorldRandom.Below(count, Seed, PickFor.Weather, 0, 0));
        }

        [Test]
        public void Picking_MakesNoMemory()
        {
            NoMemory.AssertNone(() => WorldRandom.Below(10, Seed, PickFor.Weather, 5, 6));
        }
    }
}
