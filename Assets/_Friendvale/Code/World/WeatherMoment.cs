namespace Friendvale.World
{
    /// <summary>The weather at a world time.</summary>
    public readonly struct WeatherMoment
    {
        /// <summary>The weather now.</summary>
        public readonly Weather Now;

        /// <summary>The weather before this one.</summary>
        public readonly Weather Before;

        /// <summary>How much of the change from Before to Now is done, 0 to 1000. 1000 while the weather holds.</summary>
        public readonly int ChangePerMille;

        internal WeatherMoment(Weather now, Weather before, int changePerMille)
        {
            Now = now;
            Before = before;
            ChangePerMille = changePerMille;
        }
    }
}
