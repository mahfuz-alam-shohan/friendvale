using System;

namespace Friendvale.World
{
    /// <summary>
    /// The shared clock. World time is the server's time in milliseconds since 1970 (UTC),
    /// so every phone in every world agrees on it.
    ///
    /// It never reads a clock itself. The caller passes "tick": milliseconds from one steady
    /// counter on this phone (a Stopwatch) that players can't change. Until the server answers,
    /// world time follows the phone's own clock.
    ///
    /// Small errors are eased away by running up to 5% faster or slower, so nothing jumps and time
    /// never runs backwards. An error over JumpMs would take too long to ease, so it is fixed at once.
    ///
    /// Use it from one thread. It makes no memory after it is created.
    /// </summary>
    public sealed class WorldClock
    {
        /// <summary>Replies slower than this are ignored: they say too little about the time.</summary>
        public const int MaxRoundTripMs = 4000;

        /// <summary>
        /// Errors up to this are eased, larger ones are fixed at once. A reply is wrong by at most half its
        /// round trip, so two bad replies differ by less than this: a slow connection never causes a jump.
        /// </summary>
        public const int JumpMs = 5000;

        /// <summary>How much faster or slower the clock may run while easing, out of 1000.</summary>
        public const int EasePerMille = 50;

        const int SampleCount = 8;
        const int DriftPerMillion = 200; // more than any phone's counter drifts
        const long TimeLimit = 1L << 52; // far beyond any real time, and safe from overflow

        readonly long[] offsets = new long[SampleCount];
        readonly long[] receivedTicks = new long[SampleCount];
        readonly int[] roundTrips = new int[SampleCount];
        int count;
        int next;

        // World time = tick + offset. The offset moves from easeOffset towards targetOffset, starting at easeTick.
        long easeTick;
        long easeOffset;
        long targetOffset;
        long lastTick;

        /// <param name="tickMs">The phone's steady counter now.</param>
        /// <param name="phoneUtcMs">The phone's own date and time now, in milliseconds since 1970 (UTC).</param>
        public WorldClock(long tickMs, long phoneUtcMs)
        {
            RestartFromPhone(tickMs, phoneUtcMs);
        }

        /// <summary>True once the server has given the time. False means the phone's own clock is used.</summary>
        public bool HasServerTime => count > 0;

        /// <summary>
        /// Go back to the phone's own clock and forget the server. For playing alone with no internet,
        /// for example after the phone slept, because the steady counter may stop during sleep.
        /// </summary>
        public void RestartFromPhone(long tickMs, long phoneUtcMs)
        {
            count = 0;
            next = 0;
            lastTick = Limit(tickMs);
            easeTick = lastTick;
            easeOffset = Limit(phoneUtcMs) - lastTick;
            targetOffset = easeOffset;
        }

        /// <summary>World time now. Ask once per frame and use that one answer for the whole frame.</summary>
        public long Now(long tickMs)
        {
            lastTick = Math.Max(lastTick, Limit(tickMs));
            return lastTick + OffsetAt(lastTick);
        }

        /// <summary>
        /// Add the server's answer to "what time is it?".
        /// </summary>
        /// <param name="sentTickMs">The steady counter when the question was sent.</param>
        /// <param name="serverMs">The server's time in its answer.</param>
        /// <param name="receivedTickMs">The steady counter when the answer arrived.</param>
        /// <param name="atOnce">Set the clock right at once. Only while joining, behind the loading screen.</param>
        public ClockChange AddServerTime(long sentTickMs, long serverMs, long receivedTickMs, bool atOnce = false)
        {
            if (serverMs < 0 || serverMs > TimeLimit) return ClockChange.Ignored;
            if (sentTickMs != Limit(sentTickMs) || receivedTickMs != Limit(receivedTickMs)) return ClockChange.Ignored;

            long roundTrip = receivedTickMs - sentTickMs;
            if (roundTrip < 0 || roundTrip > MaxRoundTripMs) return ClockChange.Ignored;

            // The server is taken to have answered halfway through the round trip.
            long offset = serverMs - (sentTickMs + roundTrip / 2);
            long tick = Math.Max(lastTick, receivedTickMs);
            long current = OffsetAt(tick);

            // If the old answers can't be true together with the new one, the phone's counter stopped
            // (it slept) or the server's clock was changed. The old ones are worthless then.
            if (count > 0)
            {
                int old = BestSample(tick);
                long possible = SampleError(old, tick) + LargestError(roundTrip, tick - receivedTickMs);
                if (Math.Abs(offset - offsets[old]) > possible)
                {
                    count = 0;
                    next = 0;
                }
            }

            offsets[next] = offset;
            receivedTicks[next] = receivedTickMs;
            roundTrips[next] = (int)roundTrip;
            next = (next + 1) % SampleCount;
            count = Math.Min(count + 1, SampleCount);

            lastTick = tick;
            easeTick = tick;
            targetOffset = offsets[BestSample(tick)];

            bool jump = atOnce || Math.Abs(targetOffset - current) > JumpMs;
            easeOffset = jump ? targetOffset : current;
            return jump ? ClockChange.Jumped : ClockChange.Eased;
        }

        long OffsetAt(long tick)
        {
            // Worked out from when the easing began, so it doesn't matter how often the clock is asked.
            long allowed = (tick - easeTick) * EasePerMille / 1000;
            long gap = targetOffset - easeOffset;
            if (gap > allowed) gap = allowed;
            else if (gap < -allowed) gap = -allowed;
            return easeOffset + gap;
        }

        /// <summary>The kept answer that can be wrong by the least: quick round trips win, until they get old.</summary>
        int BestSample(long tick)
        {
            int best = 0;
            for (int i = 1; i < count; i++)
            {
                if (SampleError(i, tick) < SampleError(best, tick)) best = i;
            }
            return best;
        }

        long SampleError(int sample, long tick)
        {
            return LargestError(roundTrips[sample], tick - receivedTicks[sample]);
        }

        static long LargestError(long roundTrip, long ageMs)
        {
            return roundTrip / 2 + 1 + ageMs / (1000000 / DriftPerMillion);
        }

        static long Limit(long ms)
        {
            return Math.Max(-TimeLimit, Math.Min(TimeLimit, ms));
        }
    }
}
