namespace Friendvale.World
{
    /// <summary>The game day, worked out from world time alone. Every day starts with morning.</summary>
    public static class DayCycle
    {
        /// <summary>The length of one game day.</summary>
        public const int DayMs = WorldSettings.MorningMs + WorldSettings.NoonMs + WorldSettings.EveningMs + WorldSettings.NightMs;

        const int NoonStart = WorldSettings.MorningMs;
        const int EveningStart = NoonStart + WorldSettings.NoonMs;
        const int NightStart = EveningStart + WorldSettings.EveningMs;

        public static DayMoment At(long worldMs)
        {
            long day = WholeNumbers.FloorDiv(worldMs, DayMs);
            int ms = (int)WholeNumbers.FloorMod(worldMs, DayMs);

            if (ms < NoonStart) return new DayMoment(day, TimeOfDay.Morning, ms, WorldSettings.MorningMs);
            if (ms < EveningStart) return new DayMoment(day, TimeOfDay.Noon, ms - NoonStart, WorldSettings.NoonMs);
            if (ms < NightStart) return new DayMoment(day, TimeOfDay.Evening, ms - EveningStart, WorldSettings.EveningMs);
            return new DayMoment(day, TimeOfDay.Night, ms - NightStart, WorldSettings.NightMs);
        }
    }
}
