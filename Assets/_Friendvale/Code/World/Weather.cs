namespace Friendvale.World
{
    /// <summary>
    /// The kinds of weather. Values are fixed: never renumber them, and add new ones at the end.
    /// How often each comes is in WorldSettings.
    /// </summary>
    public enum Weather
    {
        Clear = 0,
        Cloudy = 1,
        Rain = 2,
        Fog = 3,
    }
}
