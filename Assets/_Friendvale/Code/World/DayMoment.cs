namespace Friendvale.World
{
    /// <summary>Where a world time falls in the game day.</summary>
    public readonly struct DayMoment
    {
        /// <summary>Which game day. Use it as the time slot for picks that change daily.</summary>
        public readonly long Day;

        /// <summary>The set time of day now.</summary>
        public readonly TimeOfDay Time;

        /// <summary>The set time of day before this one.</summary>
        public readonly TimeOfDay Before;

        /// <summary>How much of the change from Before to Time is done, 0 to 1000. 1000 while the time holds.</summary>
        public readonly int ChangePerMille;

        /// <summary>Milliseconds since this set time began.</summary>
        public readonly int PassedMs;

        /// <summary>Milliseconds until the next set time begins.</summary>
        public readonly int LeftMs;

        internal DayMoment(long day, TimeOfDay time, int passedMs, int lengthMs)
        {
            Day = day;
            Time = time;
            Before = (TimeOfDay)(((int)time + 3) % 4);
            ChangePerMille = WholeNumbers.PerMille(passedMs, WorldSettings.TimeOfDayChangeMs);
            PassedMs = passedMs;
            LeftMs = lengthMs - passedMs;
        }

        /// <summary>Counts set times one after another across days. Weather is picked once for each.</summary>
        public long Stretch => Day * 4 + (int)Time;
    }
}
