namespace GhmaasBaladi.Domain.Broadcasting;

/// <summary>
/// A continuous stretch of one track on air: from <see cref="StartsAt"/> to <see cref="EndsAt"/> the branches play
/// track <see cref="Index"/> starting <see cref="OffsetAtStart"/> into it. A segment is cut short when the station
/// closes; the track then resumes from the same point at the next opening.
/// </summary>
public sealed record ScheduledSegment(
    int Index,
    Guid TrackId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    TimeSpan OffsetAtStart,
    TimeSpan TrackDuration)
{
    public TimeSpan Length => EndsAt - StartsAt;

    /// <summary>How far into the track playback is at <paramref name="instant"/> (which must lie in the segment).</summary>
    public TimeSpan OffsetAt(DateTimeOffset instant) => OffsetAtStart + (instant - StartsAt);
}

/// <summary>
/// Pure timeline math for one program: given any instant it tells exactly which track is playing and at what offset,
/// and it can list the upcoming segments so players can schedule playback against the server clock.
/// On-air time only accumulates while the station is open.
/// </summary>
public sealed class BroadcastTimeline
{
    /// <summary>Hard cap on segments returned in one call, protecting against pathological inputs.</summary>
    public const int MaxSegments = 2_000;

    private readonly TimeZoneInfo _timeZone;

    public BroadcastTimeline(BroadcastProgram program, OperatingSchedule schedule, TimeZoneInfo timeZone)
    {
        Program = program ?? throw new ArgumentNullException(nameof(program));
        Schedule = schedule ?? throw new ArgumentNullException(nameof(schedule));
        _timeZone = timeZone ?? throw new ArgumentNullException(nameof(timeZone));
    }

    public BroadcastProgram Program { get; }

    public OperatingSchedule Schedule { get; }

    public bool IsOpen(DateTimeOffset instant) => Schedule.IsOpen(instant, _timeZone);

    public DateTimeOffset? NextOpening(DateTimeOffset from) => Schedule.NextOpening(from, _timeZone);

    /// <summary>On-air time elapsed since the program's anchor (zero before the anchor).</summary>
    public TimeSpan OnAirElapsed(DateTimeOffset instant) =>
        Schedule.OpenDurationBetween(Program.AnchorUtc, instant, _timeZone);

    /// <summary>The program position at <paramref name="instant"/>. While closed this is where playback will resume.</summary>
    public ProgramPosition PositionAt(DateTimeOffset instant) => Program.Locate(OnAirElapsed(instant));

    /// <summary>The segment playing at <paramref name="instant"/>, or <c>null</c> when the station is closed.</summary>
    public ScheduledSegment? SegmentAt(DateTimeOffset instant)
    {
        var segments = Segments(instant, instant.AddTicks(1), maxCount: 1);
        return segments.Count == 1 && segments[0].StartsAt <= instant ? segments[0] : null;
    }

    /// <summary>
    /// The instant the track playing at <paramref name="instant"/> finishes, counting only open time.
    /// <c>null</c> before the anchor (nothing is playing yet) or if the schedule never opens again.
    /// </summary>
    public DateTimeOffset? CurrentTrackEnd(DateTimeOffset instant)
    {
        if (instant < Program.AnchorUtc)
        {
            return null;
        }

        var position = PositionAt(instant);
        var remaining = Program.Items[position.Index].Duration - position.Offset;
        return Schedule.AdvanceOpenTime(instant, remaining, _timeZone);
    }

    /// <summary>
    /// Every segment overlapping [from, to), in order. The first segment may start before <paramref name="from"/>
    /// (it is the track already playing). Nothing is returned before the program's anchor.
    /// </summary>
    public IReadOnlyList<ScheduledSegment> Segments(DateTimeOffset from, DateTimeOffset to, int maxCount = MaxSegments)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCount, 1);
        maxCount = Math.Min(maxCount, MaxSegments);

        var result = new List<ScheduledSegment>();
        var rangeStart = from > Program.AnchorUtc ? from : Program.AnchorUtc;
        if (to <= rangeStart)
        {
            return result;
        }

        var position = PositionAt(rangeStart);
        var isFirstPeriod = true;
        foreach (var open in Schedule.OpenIntervals(rangeStart, to, _timeZone))
        {
            // Within one open period the program plays continuously. The period may continue past 'to'; its real
            // end is needed to know where the last segment stops.
            var periodEnd = ExtendToPeriodEnd(open, to);
            var cursor = open.Start;

            if (isFirstPeriod && open.Start == rangeStart)
            {
                // The track playing at 'from' started earlier: rewind to its real start in this program.
                var trackStart = CurrentSegmentStart(rangeStart, position.Offset);
                position = position with { Offset = position.Offset - (rangeStart - trackStart) };
                cursor = trackStart;
            }

            isFirstPeriod = false;

            while (cursor < periodEnd && cursor < to)
            {
                var item = Program.Items[position.Index];
                var trackEnd = cursor + (item.Duration - position.Offset);
                var segmentEnd = trackEnd < periodEnd ? trackEnd : periodEnd;

                result.Add(new ScheduledSegment(position.Index, item.TrackId, cursor, segmentEnd, position.Offset, item.Duration));
                if (result.Count >= maxCount)
                {
                    return result;
                }

                position = segmentEnd == trackEnd
                    ? Program.After(position.Index)
                    // Cut by closing time: the same track resumes from here at the next opening.
                    : position with { Offset = position.Offset + (segmentEnd - cursor) };
                cursor = segmentEnd;
            }
        }

        return result;
    }

    /// <summary>
    /// Where the segment playing at <paramref name="instant"/> began: the track's start, unless it resumed at an
    /// opening or the program's anchor later than that.
    /// </summary>
    private DateTimeOffset CurrentSegmentStart(DateTimeOffset instant, TimeSpan offsetIntoTrack)
    {
        var candidate = instant - offsetIntoTrack;
        if (candidate < Program.AnchorUtc)
        {
            candidate = Program.AnchorUtc;
        }

        if (candidate >= instant)
        {
            return instant;
        }

        // The latest open period that runs right up to 'instant' marks the continuous stretch.
        var start = instant;
        foreach (var interval in Schedule.OpenIntervals(candidate, instant, _timeZone))
        {
            start = interval.End == instant ? interval.Start : instant;
        }

        return start;
    }

    private DateTimeOffset ExtendToPeriodEnd(UtcInterval open, DateTimeOffset to)
    {
        if (open.End < to)
        {
            return open.End;
        }

        // The open period was clipped at 'to'; find where it really ends (bounded look-ahead).
        foreach (var interval in Schedule.OpenIntervals(open.Start, to.AddDays(8), _timeZone))
        {
            return interval.End;
        }

        return open.End;
    }
}
