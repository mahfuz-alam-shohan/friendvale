namespace Friendvale.World
{
    /// <summary>Where something is in its timetable at a world time.</summary>
    public readonly struct TimetableMoment
    {
        /// <summary>How many times the timetable has run before. Use it as the time slot for picks that change each lap.</summary>
        public readonly long Lap;

        /// <summary>Which step, counted from 0.</summary>
        public readonly int Step;

        /// <summary>Milliseconds since this step began.</summary>
        public readonly int PassedMs;

        /// <summary>How long the whole step takes.</summary>
        public readonly int LengthMs;

        internal TimetableMoment(long lap, int step, int passedMs, int lengthMs)
        {
            Lap = lap;
            Step = step;
            PassedMs = passedMs;
            LengthMs = lengthMs;
        }

        /// <summary>
        /// A whole number that moves steadily from one value to another during this step,
        /// such as millimetres along a road.
        /// </summary>
        public int Between(int from, int to)
        {
            return (int)(from + ((long)to - from) * PassedMs / LengthMs);
        }
    }
}
