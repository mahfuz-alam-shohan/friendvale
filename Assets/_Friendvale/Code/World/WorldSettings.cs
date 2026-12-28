namespace Friendvale.World
{
    /// <summary>
    /// Every choice about the shared day and weather, in one place.
    /// All players in a room must have the same numbers, so raise WorldData.Version
    /// whenever one of them changes. The known-value tests fail as a reminder.
    /// </summary>
    public static class WorldSettings
    {
        // How long each set time of day lasts, in real time. Together they make one game day (40 minutes).
        public const int MorningMs = 10 * 60 * 1000;
        public const int NoonMs = 14 * 60 * 1000;
        public const int EveningMs = 8 * 60 * 1000;
        public const int NightMs = 8 * 60 * 1000;

        /// <summary>How long the light takes to change when a new time of day starts.</summary>
        public const int TimeOfDayChangeMs = 4 * 1000;

        // How often each weather is picked, out of 1000. The four must add up to 1000.
        public const int ClearPerMille = 550;
        public const int CloudyPerMille = 250;
        public const int RainPerMille = 120;
        public const int FogPerMille = 80;

        /// <summary>How long the weather takes to change. Weather is picked once for each set time of day.</summary>
        public const int WeatherChangeMs = 60 * 1000;
    }
}
