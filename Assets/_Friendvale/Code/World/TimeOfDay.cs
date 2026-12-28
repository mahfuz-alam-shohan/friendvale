namespace Friendvale.World
{
    /// <summary>
    /// The four set times of day. The shared clock decides which one it is;
    /// the lighting (SkyMood) switches to that time's mood with a short fade.
    /// Values are fixed: they are sent between phones and saved, so never renumber them.
    /// </summary>
    public enum TimeOfDay
    {
        Morning = 0,
        Noon = 1,
        Evening = 2,
        Night = 3,
    }
}
