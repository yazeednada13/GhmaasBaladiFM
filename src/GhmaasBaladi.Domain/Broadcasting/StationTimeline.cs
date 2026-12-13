namespace GhmaasBaladi.Domain.Broadcasting;

public enum BroadcastStatus
{
    /// <summary>Nothing has been published yet.</summary>
    NotStarted,

    /// <summary>A track is playing.</summary>
    OnAir,

    /// <summary>Outside operating hours; playback resumes at the next opening.</summary>
    Closed,

    /// <summary>An admin paused the broadcast.</summary>
    Paused,
}

/// <summary>What the station is doing at one instant.</summary>
public sealed record BroadcastState(
    BroadcastStatus Status,
    ScheduledSegment? Current,
    DateTimeOffset? NextOpening,
    Guid? ProgramId);

/// <summary>A segment together with the program it belongs to.</summary>
public sealed record StationSegment(Guid ProgramId, ScheduledSegment Segment);

/// <summary>
/// The station's whole broadcast across program changes. Each program is on air from its anchor until the next
/// program's anchor, or until a pause ended it, whichever comes first.
/// </summary>
public sealed class StationTimeline
{
    private readonly IReadOnlyList<BroadcastProgram> _programs;
    private readonly OperatingSchedule _schedule;
    private readonly TimeZoneInfo _timeZone;

    /// <param name="programs">The station's programs in history order (ascending <see cref="BroadcastProgram.Sequence"/>).</param>
    public StationTimeline(IReadOnlyList<BroadcastProgram> programs, OperatingSchedule schedule, TimeZoneInfo timeZone)
    {
        _programs = programs ?? throw new ArgumentNullException(nameof(programs));
        _schedule = schedule ?? throw new ArgumentNullException(nameof(schedule));
        _timeZone = timeZone ?? throw new ArgumentNullException(nameof(timeZone));
    }

    /// <summary>The program on air (or due to resume at the next opening) at <paramref name="instant"/>.</summary>
    public BroadcastProgram? ProgramAt(DateTimeOffset instant)
    {
        for (var i = _programs.Count - 1; i >= 0; i--)
        {
            var (start, end) = Validity(i);
            if (start <= instant)
            {
                return instant < end ? _programs[i] : null;
            }
        }

        return null;
    }

    public BroadcastState StateAt(DateTimeOffset instant)
    {
        var latestStarted = LatestStartedIndex(instant);
        if (latestStarted < 0)
        {
            return new BroadcastState(BroadcastStatus.NotStarted, null, null, null);
        }

        var (_, end) = Validity(latestStarted);
        if (instant >= end)
        {
            // Ended without a successor that has started: only a pause does that.
            return new BroadcastState(BroadcastStatus.Paused, null, null, _programs[latestStarted].Id);
        }

        var program = _programs[latestStarted];
        var timeline = TimelineFor(program);
        var segment = timeline.SegmentAt(instant);
        return segment is null
            ? new BroadcastState(BroadcastStatus.Closed, null, timeline.NextOpening(instant), program.Id)
            : new BroadcastState(BroadcastStatus.OnAir, Clip(segment, end), null, program.Id);
    }

    /// <summary>
    /// The position the station is at, or would resume from, at <paramref name="instant"/>; <c>null</c> before the
    /// first program or after a pause.
    /// </summary>
    public ProgramPosition? PositionAt(DateTimeOffset instant)
    {
        var program = ProgramAt(instant);
        return program is null ? null : TimelineFor(program).PositionAt(instant);
    }

    /// <summary>When the track playing at <paramref name="instant"/> will end, counting only open time.</summary>
    public DateTimeOffset? CurrentTrackEnd(DateTimeOffset instant)
    {
        var program = ProgramAt(instant);
        return program is null ? null : TimelineFor(program).CurrentTrackEnd(instant);
    }

    /// <summary>Every segment overlapping [from, to) across all programs, in order.</summary>
    public IReadOnlyList<StationSegment> Segments(
        DateTimeOffset from,
        DateTimeOffset to,
        int maxCount = BroadcastTimeline.MaxSegments)
    {
        var result = new List<StationSegment>();
        for (var i = 0; i < _programs.Count && result.Count < maxCount; i++)
        {
            var (start, end) = Validity(i);
            var rangeFrom = from > start ? from : start;
            var rangeTo = to < end ? to : end;
            if (rangeTo <= rangeFrom)
            {
                continue;
            }

            var program = _programs[i];
            foreach (var segment in TimelineFor(program).Segments(rangeFrom, rangeTo, maxCount - result.Count))
            {
                result.Add(new StationSegment(program.Id, Clip(segment, end)));
            }
        }

        return result;
    }

    private BroadcastTimeline TimelineFor(BroadcastProgram program) => new(program, _schedule, _timeZone);

    private int LatestStartedIndex(DateTimeOffset instant)
    {
        for (var i = _programs.Count - 1; i >= 0; i--)
        {
            if (_programs[i].AnchorUtc <= instant)
            {
                return i;
            }
        }

        return -1;
    }

    private (DateTimeOffset Start, DateTimeOffset End) Validity(int index)
    {
        var program = _programs[index];
        var end = DateTimeOffset.MaxValue;
        if (index + 1 < _programs.Count)
        {
            end = _programs[index + 1].AnchorUtc;
        }

        if (program.EndedAt is { } endedAt && endedAt < end)
        {
            end = endedAt;
        }

        // A successor anchored before this program (never happens through Station) would leave it empty.
        return (program.AnchorUtc, end < program.AnchorUtc ? program.AnchorUtc : end);
    }

    private static ScheduledSegment Clip(ScheduledSegment segment, DateTimeOffset end) =>
        segment.EndsAt > end ? segment with { EndsAt = end } : segment;
}
