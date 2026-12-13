using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Broadcasting;

/// <summary>
/// The weekly opening hours of the branches. The broadcast only advances while the station is open, so each morning
/// the music continues exactly where it stopped the night before.
/// </summary>
/// <remarks>
/// Windows are defined in local time and converted to UTC with the station's <see cref="TimeZoneInfo"/>, so
/// daylight-saving transitions are handled by the time zone rules rather than by fixed offsets.
/// </remarks>
public sealed class OperatingSchedule
{
    public const int MaxWindows = 21;
    private const int MinutesPerWeek = 7 * 24 * 60;

    private OperatingSchedule(IReadOnlyList<OperatingWindow> windows) => Windows = windows;

    public IReadOnlyList<OperatingWindow> Windows { get; }

    /// <summary>Open around the clock (every day 00:00–24:00).</summary>
    public static OperatingSchedule AlwaysOpen { get; } = new(
        Enum.GetValues<DayOfWeek>().Select(day => new OperatingWindow(day, TimeOnly.MinValue, TimeOnly.MinValue)).ToArray());

    public static Result<OperatingSchedule> Create(IEnumerable<OperatingWindow> windows)
    {
        ArgumentNullException.ThrowIfNull(windows);
        var list = windows.OrderBy(w => w.WeekStartMinute).ToArray();

        if (list.Length > MaxWindows)
        {
            return OperatingScheduleErrors.TooManyWindows;
        }

        if (HasOverlap(list))
        {
            return OperatingScheduleErrors.OverlappingWindows;
        }

        return new OperatingSchedule(list);
    }

    public bool IsOpen(DateTimeOffset instant, TimeZoneInfo timeZone) =>
        OpenIntervals(instant, instant.AddTicks(1), timeZone).Any();

    /// <summary>Total open time inside [from, to).</summary>
    public TimeSpan OpenDurationBetween(DateTimeOffset from, DateTimeOffset to, TimeZoneInfo timeZone)
    {
        if (to <= from)
        {
            return TimeSpan.Zero;
        }

        var total = TimeSpan.Zero;
        foreach (var interval in OpenIntervals(from, to, timeZone))
        {
            total += interval.Duration;
        }

        return total;
    }

    /// <summary>The first instant at or after <paramref name="from"/> when the station is open; <c>null</c> if it never opens.</summary>
    public DateTimeOffset? NextOpening(DateTimeOffset from, TimeZoneInfo timeZone)
    {
        // Every window recurs weekly, so looking slightly more than a week ahead is enough.
        foreach (var interval in OpenIntervals(from, from.AddDays(8), timeZone))
        {
            return interval.Start;
        }

        return null;
    }

    /// <summary>
    /// The instant at which <paramref name="openTime"/> of open (on-air) time has elapsed after <paramref name="from"/>.
    /// Returns <c>null</c> if the schedule is never open.
    /// </summary>
    public DateTimeOffset? AdvanceOpenTime(DateTimeOffset from, TimeSpan openTime, TimeZoneInfo timeZone)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(openTime, TimeSpan.Zero);

        var remaining = openTime;
        var cursor = from;
        while (true)
        {
            var chunkEnd = cursor.AddDays(14);
            var sawAny = false;
            foreach (var interval in OpenIntervals(cursor, chunkEnd, timeZone))
            {
                sawAny = true;
                if (interval.Duration >= remaining)
                {
                    return interval.Start + remaining;
                }

                remaining -= interval.Duration;
            }

            if (!sawAny)
            {
                return null;
            }

            cursor = chunkEnd;
        }
    }

    /// <summary>The open periods overlapping [from, to), in UTC, ordered, merged and clipped to the range.</summary>
    public IEnumerable<UtcInterval> OpenIntervals(DateTimeOffset from, DateTimeOffset to, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        if (to <= from || Windows.Count == 0)
        {
            yield break;
        }

        // A window can start the day before 'from' (overnight shifts), so start one local day early.
        var firstDay = TimeZoneInfo.ConvertTime(from, timeZone).Date.AddDays(-1);
        var lastDay = TimeZoneInfo.ConvertTime(to, timeZone).Date;

        UtcInterval? pending = null;
        for (var day = firstDay; day <= lastDay; day = day.AddDays(1))
        {
            foreach (var window in Windows.Where(w => w.Day == day.DayOfWeek).OrderBy(w => w.Opens))
            {
                var localStart = day + window.Opens.ToTimeSpan();
                var start = ToUtc(localStart, timeZone);
                var end = ToUtc(localStart + window.Length, timeZone);
                if (end <= start)
                {
                    continue;
                }

                var current = new UtcInterval(start, end);
                if (pending is { } previous && current.Start <= previous.End)
                {
                    // Contiguous or overlapping windows (e.g. 24h days) form one continuous open period.
                    pending = new UtcInterval(previous.Start, current.End > previous.End ? current.End : previous.End);
                    continue;
                }

                if (pending is { } completed && completed.Clip(from, to) is { IsEmpty: false } clipped)
                {
                    yield return clipped;
                }

                pending = current;
            }
        }

        if (pending is { } last && last.Clip(from, to) is { IsEmpty: false } lastClipped)
        {
            yield return lastClipped;
        }
    }

    /// <summary>
    /// Converts a local wall-clock time to UTC. Times skipped by a spring-forward transition move to the first valid
    /// minute after the gap; repeated times in a fall-back transition resolve to their first occurrence.
    /// </summary>
    private static DateTimeOffset ToUtc(DateTime local, TimeZoneInfo timeZone)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);

        var guard = 0;
        while (timeZone.IsInvalidTime(unspecified) && guard++ < 24 * 60)
        {
            unspecified = unspecified.AddMinutes(1);
        }

        var offset = timeZone.IsAmbiguousTime(unspecified)
            ? timeZone.GetAmbiguousTimeOffsets(unspecified).Max()
            : timeZone.GetUtcOffset(unspecified);

        return new DateTimeOffset(unspecified, offset).ToUniversalTime();
    }

    private static bool HasOverlap(IReadOnlyList<OperatingWindow> sortedWindows)
    {
        // Lay every window on the weekly cycle (minutes from Sunday 00:00), splitting those that wrap past Saturday.
        var segments = new List<(int Start, int End)>();
        foreach (var window in sortedWindows)
        {
            var start = window.WeekStartMinute;
            var end = start + (int)window.Length.TotalMinutes;
            if (end <= MinutesPerWeek)
            {
                segments.Add((start, end));
            }
            else
            {
                segments.Add((start, MinutesPerWeek));
                segments.Add((0, end - MinutesPerWeek));
            }
        }

        segments.Sort((a, b) => a.Start.CompareTo(b.Start));
        for (var i = 1; i < segments.Count; i++)
        {
            if (segments[i].Start < segments[i - 1].End)
            {
                return true;
            }
        }

        return false;
    }
}
