namespace Friendvale.World
{
    /// <summary>
    /// Version of the fixed world data (roads, routes, timetables, ids).
    /// Raise it whenever that data changes; only games with the same version share a room.
    /// </summary>
    public static class WorldData
    {
        public const int Version = 3; // 3: the town plan (streets, flyover, plots); 2: hills, land kinds and land areas
    }
}
