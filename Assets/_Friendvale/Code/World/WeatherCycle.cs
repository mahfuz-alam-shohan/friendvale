namespace Friendvale.World
{
    /// <summary>The weather, picked from the seed once for each set time of day.</summary>
    public static class WeatherCycle
    {
        public static WeatherMoment At(WorldSeed seed, long worldMs)
        {
            var day = DayCycle.At(worldMs);
            var now = Pick(seed, day.Stretch);
            var before = Pick(seed, day.Stretch - 1);
            int change = now == before ? 1000 : WholeNumbers.PerMille(day.PassedMs, WorldSettings.WeatherChangeMs);
            return new WeatherMoment(now, before, change);
        }

        static Weather Pick(WorldSeed seed, long stretch)
        {
            int n = WorldRandom.Below(1000, seed, PickFor.Weather, 0, stretch);
            if ((n -= WorldSettings.ClearPerMille) < 0) return Weather.Clear;
            if ((n -= WorldSettings.CloudyPerMille) < 0) return Weather.Cloudy;
            if (n < WorldSettings.RainPerMille) return Weather.Rain;
            return Weather.Fog;
        }
    }
}
