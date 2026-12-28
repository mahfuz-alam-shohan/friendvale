using System;

namespace Friendvale.World
{
    /// <summary>
    /// Random picks that are the same on every phone. A pick depends only on the world's seed, what it is for,
    /// an id (which car, which person) and a time slot (which day, which lap). It never depends on what was
    /// picked before, so phones may ask in any order, and a late joiner gets the same answers.
    /// Whole numbers only.
    /// </summary>
    public static class WorldRandom
    {
        const ulong Step = 0x9E3779B97F4A7C15UL;

        /// <summary>64 random bits.</summary>
        public static ulong Bits(WorldSeed seed, PickFor what, long id, long slot)
        {
            unchecked
            {
                ulong h = Mix(seed.Value + Step);
                h = Mix((h ^ (ulong)(long)what) + Step);
                h = Mix((h ^ (ulong)id) + Step);
                return Mix((h ^ (ulong)slot) + Step);
            }
        }

        /// <summary>A whole number from 0 up to, but not including, count.</summary>
        public static int Below(int count, WorldSeed seed, PickFor what, long id, long slot)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count), "There must be something to pick from.");
            return (int)(((Bits(seed, what, id, slot) >> 32) * (ulong)count) >> 32);
        }

        /// <summary>The SplitMix64 finisher (public domain): spreads every input bit over the whole result.</summary>
        static ulong Mix(ulong z)
        {
            unchecked
            {
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }
}
