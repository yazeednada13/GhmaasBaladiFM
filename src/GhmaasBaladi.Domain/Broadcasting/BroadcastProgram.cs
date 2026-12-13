using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Broadcasting;

/// <summary>A track's slot in a broadcast program. The duration is copied so the program never depends on the library.</summary>
public sealed record ProgramItem(Guid TrackId, TimeSpan Duration);

/// <summary>A point in a program: which item is playing and how far into it.</summary>
public readonly record struct ProgramPosition(int Index, TimeSpan Offset)
{
    public static ProgramPosition Beginning { get; } = new(0, TimeSpan.Zero);
}

/// <summary>Why a program was put on air.</summary>
public enum ProgramChangeReason
{
    /// <summary>An admin published a playlist.</summary>
    Publish,

    /// <summary>An admin skipped the current track.</summary>
    Skip,

    /// <summary>The broadcast resumed after a pause.</summary>
    Resume,

    /// <summary>The operating hours changed, so the rotation was re-anchored to keep its current position.</summary>
    ScheduleChange,
}

/// <summary>
/// An immutable snapshot of what is on air: an ordered rotation of tracks that starts at <see cref="Start"/> at the
/// instant <see cref="AnchorUtc"/> and loops forever (counting only open hours). Every change to the broadcast
/// (publish, skip, resume) creates a new program rather than mutating this one, so the history of what played is
/// never rewritten. The only later change is <see cref="EndedAt"/>, set when a pause takes it off air early.
/// </summary>
public sealed class BroadcastProgram : Entity
{
    public const int MaxItems = 500;

    private readonly List<ProgramItem> _items;

    // Cumulative start offsets within one cycle: _cycleStarts[i] = sum of the durations before item i.
    private TimeSpan[]? _cycleStarts;

    private BroadcastProgram(
        Guid id,
        List<ProgramItem> items,
        DateTimeOffset anchorUtc,
        ProgramPosition start,
        ProgramChangeReason reason,
        DateTimeOffset createdAt,
        Guid? sourcePlaylistId)
        : base(id)
    {
        _items = items;
        AnchorUtc = anchorUtc.ToUniversalTime();
        StartIndex = start.Index;
        StartOffset = start.Offset;
        Reason = reason;
        CreatedAt = createdAt;
        SourcePlaylistId = sourcePlaylistId;
    }

    private BroadcastProgram() => _items = [];

    public IReadOnlyList<ProgramItem> Items => _items;

    /// <summary>The instant at which the program starts playing from <see cref="Start"/>.</summary>
    public DateTimeOffset AnchorUtc { get; private set; }

    public int StartIndex { get; private set; }

    public TimeSpan StartOffset { get; private set; }

    public ProgramPosition Start => new(StartIndex, StartOffset);

    public ProgramChangeReason Reason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>The playlist this program was published from, for traceability.</summary>
    public Guid? SourcePlaylistId { get; private set; }

    /// <summary>Order of the program in its station's history (assigned by the station).</summary>
    public int Sequence { get; private set; }

    /// <summary>When a pause took the program off air; <c>null</c> while it runs until the next program replaces it.</summary>
    public DateTimeOffset? EndedAt { get; private set; }

    /// <summary>Length of one full rotation.</summary>
    public TimeSpan CycleDuration => CycleStarts[^1] + _items[^1].Duration;

    private TimeSpan[] CycleStarts => _cycleStarts ??= BuildCycleStarts(_items);

    public static Result<BroadcastProgram> Create(
        IReadOnlyList<ProgramItem> items,
        DateTimeOffset anchorUtc,
        ProgramPosition start,
        ProgramChangeReason reason,
        DateTimeOffset createdAt,
        Guid? sourcePlaylistId = null)
    {
        ArgumentNullException.ThrowIfNull(items);

        if (items.Count == 0)
        {
            return BroadcastErrors.EmptyProgram;
        }

        if (items.Count > MaxItems)
        {
            return BroadcastErrors.TooManyItems;
        }

        if (items.Any(i => i is null || i.TrackId == Guid.Empty || i.Duration <= TimeSpan.Zero))
        {
            return BroadcastErrors.InvalidItem;
        }

        if (start.Index < 0 || start.Index >= items.Count
            || start.Offset < TimeSpan.Zero || start.Offset >= items[start.Index].Duration)
        {
            return BroadcastErrors.InvalidStartPosition;
        }

        return new BroadcastProgram(NewId(), [.. items], anchorUtc, start, reason, createdAt, sourcePlaylistId);
    }

    /// <summary>The same rotation as a new program, restarted from <paramref name="position"/> at <paramref name="anchorUtc"/>.</summary>
    public BroadcastProgram Reanchor(
        DateTimeOffset anchorUtc,
        ProgramPosition position,
        ProgramChangeReason reason,
        DateTimeOffset createdAt) =>
        Create(_items, anchorUtc, position, reason, createdAt, SourcePlaylistId).Value;

    /// <summary>The position reached after <paramref name="onAirElapsed"/> of on-air time since the anchor.</summary>
    public ProgramPosition Locate(TimeSpan onAirElapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(onAirElapsed, TimeSpan.Zero);

        var cycleTicks = CycleDuration.Ticks;
        var absolute = TimeSpan.FromTicks((CycleStarts[StartIndex] + StartOffset + onAirElapsed).Ticks % cycleTicks);
        var index = FindItem(absolute);
        return new ProgramPosition(index, absolute - CycleStarts[index]);
    }

    /// <summary>The position that follows the end of item <paramref name="index"/>.</summary>
    public ProgramPosition After(int index) => new((index + 1) % _items.Count, TimeSpan.Zero);

    internal void AssignSequence(int sequence) => Sequence = sequence;

    internal void EndAt(DateTimeOffset instant) => EndedAt = instant.ToUniversalTime();

    private int FindItem(TimeSpan cycleOffset)
    {
        // Last item whose start is <= offset. Zero-length items are rejected, so starts are strictly increasing.
        var index = Array.BinarySearch(CycleStarts, cycleOffset);
        return index >= 0 ? index : ~index - 1;
    }

    private static TimeSpan[] BuildCycleStarts(List<ProgramItem> items)
    {
        var starts = new TimeSpan[items.Count];
        var total = TimeSpan.Zero;
        for (var i = 0; i < items.Count; i++)
        {
            starts[i] = total;
            total += items[i].Duration;
        }

        return starts;
    }
}
