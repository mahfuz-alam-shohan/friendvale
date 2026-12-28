using System;

namespace Friendvale.World
{
    /// <summary>
    /// A list of timed steps that repeats for ever: a bus route (drive, wait, drive back) or a person's day
    /// (sleep, walk, work). At() gives the step for any world time straight away, however long the world has run.
    /// Make it once when the data loads. Asking it makes no memory.
    /// </summary>
    public sealed class Timetable
    {
        readonly long[] starts; // when each step starts within a lap, with the lap's length at the end

        /// <param name="stepLengthsMs">How long each step takes. For a daily routine they add up to DayCycle.DayMs.</param>
        public Timetable(params int[] stepLengthsMs)
        {
            if (stepLengthsMs == null) throw new ArgumentNullException(nameof(stepLengthsMs));
            starts = new long[stepLengthsMs.Length + 1];
            for (int i = 0; i < stepLengthsMs.Length; i++)
            {
                if (stepLengthsMs[i] < 0) throw new ArgumentException("A step can't take less than no time.", nameof(stepLengthsMs));
                starts[i + 1] = starts[i] + stepLengthsMs[i];
            }
            if (LapMs == 0) throw new ArgumentException("A timetable must take some time.", nameof(stepLengthsMs));
        }

        /// <summary>How long one time through all the steps takes.</summary>
        public long LapMs => starts[starts.Length - 1];

        /// <summary>Which step it is at this world time.</summary>
        /// <param name="worldMs">World time, from WorldClock.Now.</param>
        /// <param name="startMs">
        /// When lap 0 began. Give each car on a route its own start to space them out.
        /// Leave it 0 for a daily routine, so that it stays in step with the game day.
        /// </param>
        public TimetableMoment At(long worldMs, long startMs = 0)
        {
            long lapMs = LapMs;
            long time = worldMs - startMs;
            long lap = WholeNumbers.FloorDiv(time, lapMs);
            long ms = WholeNumbers.FloorMod(time, lapMs);

            // Find the last step that has started.
            int low = 0;
            int high = starts.Length - 2;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (starts[middle] <= ms) low = middle;
                else high = middle - 1;
            }
            return new TimetableMoment(lap, low, (int)(ms - starts[low]), (int)(starts[low + 1] - starts[low]));
        }
    }
}
