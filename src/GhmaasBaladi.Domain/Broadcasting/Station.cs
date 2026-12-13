using System.Text.RegularExpressions;
using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Broadcasting;

/// <summary>
/// The central radio station: one broadcast that every branch plays. All control actions go through this aggregate,
/// which keeps the timeline consistent:
/// <list type="bullet">
/// <item><b>Publish</b> takes effect at the end of the track playing now, so nobody hears a song cut mid-way.</item>
/// <item><b>Skip</b> takes effect immediately (and jumps straight to a pending publish, if there is one).</item>
/// <item><b>Pause</b>/<b>Resume</b> stop and restart the broadcast at the same point.</item>
/// <item>Changing the <b>operating hours</b> keeps the current position instead of recomputing the past.</item>
/// </list>
/// </summary>
/// <remarks>
/// Programs are kept in history order. Persistence only needs to load the recent ones: the latest program that has
/// started plus any pending one (anchored in the future).
/// </remarks>
public sealed partial class Station : Entity
{
    public const int NameMaxLength = 100;
    public const string DefaultTimeZoneId = "Asia/Amman";

    private readonly List<BroadcastProgram> _programs = [];
    private TimeZoneInfo? _timeZone;

    private Station(Guid id, string name, string slug, TimeZoneInfo timeZone, OperatingSchedule schedule)
        : base(id)
    {
        Name = name;
        Slug = slug;
        TimeZoneId = timeZone.Id;
        _timeZone = timeZone;
        Schedule = schedule;
    }

    private Station()
    {
        Name = Slug = TimeZoneId = string.Empty;
        Schedule = OperatingSchedule.AlwaysOpen;
    }

    public string Name { get; private set; }

    /// <summary>URL identifier, e.g. <c>main</c>.</summary>
    public string Slug { get; private set; }

    /// <summary>IANA time zone the operating hours are expressed in.</summary>
    public string TimeZoneId { get; private set; }

    public OperatingSchedule Schedule { get; private set; }

    /// <summary>When the broadcast was paused; <c>null</c> when it is not paused.</summary>
    public DateTimeOffset? PausedAt { get; private set; }

    public bool IsPaused => PausedAt is not null;

    /// <summary>Where playback resumes after the pause.</summary>
    public int? ResumeIndex { get; private set; }

    public TimeSpan? ResumeOffset { get; private set; }

    /// <summary>The loaded programs in history order. Persistence may load only the recent ones, in any order.</summary>
    public IReadOnlyList<BroadcastProgram> Programs => [.. _programs.OrderBy(p => p.Sequence)];

    public TimeZoneInfo TimeZone => _timeZone ??= TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    public StationTimeline Timeline => new(Programs, Schedule, TimeZone);

    private BroadcastProgram? Latest => _programs.Count == 0 ? null : _programs.MaxBy(p => p.Sequence);

    public static Result<Station> Create(string name, string slug, string timeZoneId, OperatingSchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);

        if (string.IsNullOrWhiteSpace(name))
        {
            return StationErrors.NameRequired;
        }

        if (name.Trim().Length > NameMaxLength)
        {
            return StationErrors.NameTooLong;
        }

        if (string.IsNullOrWhiteSpace(slug) || !SlugPattern().IsMatch(slug))
        {
            return StationErrors.InvalidSlug;
        }

        if (!TryFindTimeZone(timeZoneId, out var timeZone))
        {
            return StationErrors.UnknownTimeZone(timeZoneId);
        }

        if (schedule.Windows.Count == 0)
        {
            return BroadcastErrors.NeverOpen;
        }

        return new Station(NewId(), name.Trim(), slug, timeZone, schedule);
    }

    public BroadcastState StateAt(DateTimeOffset now) => Timeline.StateAt(now);

    /// <summary>
    /// Puts a new rotation on air. While a track is playing, the new program starts when that track ends; otherwise
    /// (nothing published yet, closed or paused) it starts from its first track at the next moment of air time.
    /// A publish that has not started yet is replaced.
    /// </summary>
    public Result<BroadcastProgram> Publish(IReadOnlyList<ProgramItem> items, Guid? sourcePlaylistId, DateTimeOffset now)
    {
        DiscardPending(now);

        var anchor = now;
        if (!IsPaused && Timeline.StateAt(now).Status == BroadcastStatus.OnAir)
        {
            anchor = Timeline.CurrentTrackEnd(now) ?? now;
        }

        var created = BroadcastProgram.Create(
            items, anchor, ProgramPosition.Beginning, ProgramChangeReason.Publish, now, sourcePlaylistId);
        if (created.IsFailure)
        {
            return created;
        }

        var program = created.Value;
        if (IsPaused)
        {
            // Not on air until the broadcast resumes, then from its first track.
            program.EndAt(anchor);
            ResumeIndex = 0;
            ResumeOffset = TimeSpan.Zero;
        }

        Append(program);
        return program;
    }

    /// <summary>
    /// Ends the current track now and plays the next one. If a publish is waiting for the current track to end,
    /// skipping starts the published rotation immediately. While closed, the track that would have resumed at the
    /// next opening is skipped.
    /// </summary>
    public Result<BroadcastProgram> Skip(DateTimeOffset now)
    {
        if (IsPaused)
        {
            return BroadcastErrors.Paused;
        }

        var pending = Pending(now);
        BroadcastProgram next;
        if (pending is not null)
        {
            DiscardPending(now);
            next = pending.Reanchor(now, pending.Start, ProgramChangeReason.Skip, now);
        }
        else
        {
            var current = Timeline.ProgramAt(now);
            if (current is null || Timeline.PositionAt(now) is not { } position)
            {
                return BroadcastErrors.NothingOnAir;
            }

            next = current.Reanchor(now, current.After(position.Index), ProgramChangeReason.Skip, now);
        }

        Append(next);
        return next;
    }

    /// <summary>Stops the broadcast now; it resumes from the same point.</summary>
    public Result Pause(DateTimeOffset now)
    {
        if (IsPaused)
        {
            return BroadcastErrors.AlreadyPaused;
        }

        var pending = Pending(now);
        var current = Timeline.ProgramAt(now);
        if (current is null && pending is null)
        {
            return BroadcastErrors.NothingOnAir;
        }

        ProgramPosition resumeAt;
        if (pending is not null)
        {
            // A publish was waiting for the current track to end: resume straight into it.
            DiscardPending(now);
            pending = pending.Reanchor(now, pending.Start, ProgramChangeReason.Publish, now);
            pending.EndAt(now);
            Append(pending);
            resumeAt = pending.Start;
            current?.EndAt(now);
        }
        else
        {
            resumeAt = Timeline.PositionAt(now)!.Value;
            current!.EndAt(now);
        }

        PausedAt = now;
        ResumeIndex = resumeAt.Index;
        ResumeOffset = resumeAt.Offset;
        return Result.Success();
    }

    /// <summary>Restarts a paused broadcast from where it stopped.</summary>
    public Result<BroadcastProgram> Resume(DateTimeOffset now)
    {
        if (!IsPaused)
        {
            return BroadcastErrors.NotPaused;
        }

        var source = Latest!;
        var position = new ProgramPosition(ResumeIndex ?? 0, ResumeOffset ?? TimeSpan.Zero);
        var resumed = source.Reanchor(now, position, ProgramChangeReason.Resume, now);
        Append(resumed);

        PausedAt = null;
        ResumeIndex = null;
        ResumeOffset = null;
        return resumed;
    }

    /// <summary>
    /// Replaces the operating hours. The rotation keeps its current position: the program on air is re-anchored now
    /// (so past air time is not recomputed with the new hours) and a pending publish moves to the new end of the
    /// current track.
    /// </summary>
    public Result UpdateSchedule(OperatingSchedule schedule, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        if (schedule.Windows.Count == 0)
        {
            return BroadcastErrors.NeverOpen;
        }

        var pending = Pending(now);
        DiscardPending(now);

        if (!IsPaused && Timeline.ProgramAt(now) is { } current && Timeline.PositionAt(now) is { } position)
        {
            Append(current.Reanchor(now, position, ProgramChangeReason.ScheduleChange, now));
        }

        Schedule = schedule;

        if (pending is not null)
        {
            var anchor = Timeline.StateAt(now).Status == BroadcastStatus.OnAir
                ? Timeline.CurrentTrackEnd(now) ?? now
                : now;
            Append(pending.Reanchor(anchor, pending.Start, pending.Reason, now));
        }

        return Result.Success();
    }

    public Result Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return StationErrors.NameRequired;
        }

        if (name.Trim().Length > NameMaxLength)
        {
            return StationErrors.NameTooLong;
        }

        Name = name.Trim();
        return Result.Success();
    }

    private void Append(BroadcastProgram program)
    {
        program.AssignSequence((Latest?.Sequence ?? 0) + 1);
        _programs.Add(program);
    }

    private BroadcastProgram? Pending(DateTimeOffset now) =>
        _programs.Where(p => p.AnchorUtc > now).MaxBy(p => p.Sequence);

    /// <summary>Drops programs that have not started yet; they never aired, so no history is lost.</summary>
    private void DiscardPending(DateTimeOffset now) => _programs.RemoveAll(p => p.AnchorUtc > now);

    private static bool TryFindTimeZone(string? id, out TimeZoneInfo timeZone)
    {
        timeZone = TimeZoneInfo.Utc;
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(id);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}
