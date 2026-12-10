using System.Collections.Generic;

namespace YALCYStageTour;

/// <summary>One timed chart event: a time in microseconds and the names it carries.</summary>
public readonly record struct ChartEvent(long Time, string[] Names)
{
    /// <summary>The index of the last event at or before the time, or -1. The events must be in time order.</summary>
    public static int IndexAt(IReadOnlyList<ChartEvent> events, long time)
    {
        int lo = 0, hi = events.Count - 1, found = -1;
        while (lo <= hi)
        {
            var mid = (lo + hi) / 2;
            if (events[mid].Time <= time) { found = mid; lo = mid + 1; }
            else hi = mid - 1;
        }

        return found;
    }
}
