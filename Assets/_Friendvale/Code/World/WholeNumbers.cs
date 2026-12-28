namespace Friendvale.World
{
    /// <summary>Whole-number division that rounds down, so times before zero work like times after it.</summary>
    internal static class WholeNumbers
    {
        public static long FloorDiv(long value, long size)
        {
            long result = value / size;
            return value % size < 0 ? result - 1 : result;
        }

        public static long FloorMod(long value, long size)
        {
            long rest = value % size;
            return rest < 0 ? rest + size : rest;
        }

        /// <summary>How much of a change is done, from 0 to 1000.</summary>
        public static int PerMille(long passedMs, int changeMs)
        {
            return passedMs >= changeMs ? 1000 : (int)(passedMs * 1000 / changeMs);
        }
    }
}
