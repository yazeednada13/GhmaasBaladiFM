using System.Globalization;
using FluentValidation;
using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Domain.Auditing;
using GhmaasBaladi.Domain.Broadcasting;
using GhmaasBaladi.Domain.Common;
using GhmaasBaladi.Domain.Tracks;
using Microsoft.Extensions.Logging;

namespace GhmaasBaladi.Application.Broadcasting;

/// <summary>Use cases of the broadcast: what is playing, and the admin controls (publish, skip, pause, hours).</summary>
public sealed partial class BroadcastService(
    IStationRepository stations,
    IPlaylistRepository playlists,
    ITrackRepository tracks,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    IAudioStorage storage,
    IBroadcastNotifier notifier,
    IValidator<UpdateOperatingHoursRequest> hoursValidator,
    TimeProvider clock,
    ILogger<BroadcastService> logger)
{
    /// <summary>How far ahead players receive the schedule.</summary>
    public static readonly TimeSpan Horizon = TimeSpan.FromHours(2);

    public const int MaxSegments = 200;

    public async Task<Result<NowPlayingDto>> GetNowAsync(string slug, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var station = await stations.GetBySlugAsync(slug, now, cancellationToken);
        if (station is null)
        {
            return ApplicationErrors.StationNotFound;
        }

        var state = station.StateAt(now);
        var validUntil = now + Horizon;
        var segments = station.Timeline.Segments(now, validUntil, MaxSegments);

        var trackIds = segments.Select(s => s.Segment.TrackId).Distinct().ToArray();
        var trackMap = await tracks.GetManyAsync(trackIds, cancellationToken);

        var segmentDtos = segments
            .Where(s => trackMap.ContainsKey(s.Segment.TrackId))
            .Select(s => ToDto(s, trackMap[s.Segment.TrackId]))
            .ToList();

        SegmentDto? current = null;
        if (state.Current is { } playing && trackMap.TryGetValue(playing.TrackId, out var currentTrack))
        {
            current = ToDto(new StationSegment(state.ProgramId!.Value, playing), currentTrack);
        }

        // A short final segment means the horizon ended mid-track; a player must refetch before then anyway.
        return new NowPlayingDto(
            station.Slug,
            station.Name,
            now,
            ToApiStatus(state.Status),
            state.ProgramId,
            current,
            segmentDtos,
            state.NextOpening,
            validUntil,
            station.TimeZoneId);
    }

    public async Task<Result<StationSummaryDto>> GetSummaryAsync(string slug, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var station = await stations.GetBySlugAsync(slug, now, cancellationToken);
        if (station is null)
        {
            return ApplicationErrors.StationNotFound;
        }

        return new StationSummaryDto(
            station.Id, station.Slug, station.Name, station.TimeZoneId, ToApiStatus(station.StateAt(now).Status), station.IsPaused);
    }

    public async Task<Result<BroadcastChangeDto>> PublishAsync(
        string slug,
        Guid playlistId,
        string actor,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var station = await stations.GetBySlugAsync(slug, now, cancellationToken);
        if (station is null)
        {
            return ApplicationErrors.StationNotFound;
        }

        var playlist = await playlists.GetAsync(playlistId, cancellationToken);
        if (playlist is null)
        {
            return ApplicationErrors.PlaylistNotFound;
        }

        if (playlist.Items.Count == 0)
        {
            return ApplicationErrors.EmptyPlaylist;
        }

        var ids = playlist.Items.Select(i => i.TrackId).Distinct().ToArray();
        var library = await tracks.GetManyAsync(ids, cancellationToken);
        if (CheckBroadcastable(ids, library) is { } trackError)
        {
            return trackError;
        }

        var items = playlist.Items.Select(i => new ProgramItem(i.TrackId, library[i.TrackId].Duration)).ToArray();
        var published = station.Publish(items, playlist.Id, now);
        if (published.IsFailure)
        {
            return published.Error;
        }

        return await CommitAsync(
            station,
            published.Value,
            actor,
            "broadcast.publish",
            $"Published playlist '{playlist.Name}' ({items.Length} tracks).",
            cancellationToken);
    }

    public Task<Result<BroadcastChangeDto>> SkipAsync(string slug, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(slug, actor, "broadcast.skip", "Skipped the current track.", (s, now) => s.Skip(now), cancellationToken);

    public Task<Result<BroadcastChangeDto>> ResumeAsync(string slug, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(slug, actor, "broadcast.resume", "Resumed the broadcast.", (s, now) => s.Resume(now), cancellationToken);

    public async Task<Result> PauseAsync(string slug, string actor, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var station = await stations.GetBySlugAsync(slug, now, cancellationToken);
        if (station is null)
        {
            return ApplicationErrors.StationNotFound;
        }

        var paused = station.Pause(now);
        if (paused.IsFailure)
        {
            return paused;
        }

        audit.Record(AuditEntry.Record(actor, "broadcast.pause", nameof(Station), station.Id, "Paused the broadcast.", now));
        if (await TrySaveAsync(cancellationToken) is { } conflict)
        {
            return conflict;
        }

        await NotifyAsync(station.Slug, new TimelineChange(station.Id, "pause", now), cancellationToken);
        return Result.Success();
    }

    public async Task<Result<OperatingHoursDto>> GetHoursAsync(string slug, CancellationToken cancellationToken)
    {
        var station = await stations.GetBySlugAsync(slug, clock.GetUtcNow(), cancellationToken);
        return station is null
            ? ApplicationErrors.StationNotFound
            : new OperatingHoursDto(station.TimeZoneId, [.. station.Schedule.Windows.Select(ToDto)]);
    }

    public async Task<Result<OperatingHoursDto>> UpdateHoursAsync(
        string slug,
        UpdateOperatingHoursRequest request,
        string actor,
        CancellationToken cancellationToken)
    {
        if (await hoursValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var now = clock.GetUtcNow();
        var station = await stations.GetBySlugAsync(slug, now, cancellationToken);
        if (station is null)
        {
            return ApplicationErrors.StationNotFound;
        }

        var schedule = OperatingSchedule.Create(request.Windows.Select(w =>
            new OperatingWindow((DayOfWeek)w.Day, ParseTime(w.Opens), ParseTime(w.Closes))));
        if (schedule.IsFailure)
        {
            return schedule.Error;
        }

        var updated = station.UpdateSchedule(schedule.Value, now);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        audit.Record(AuditEntry.Record(
            actor, "broadcast.hours", nameof(Station), station.Id, $"Set {request.Windows.Count} opening windows.", now));
        if (await TrySaveAsync(cancellationToken) is { } conflict)
        {
            return conflict;
        }

        await NotifyAsync(station.Slug, new TimelineChange(station.Id, "hours", now), cancellationToken);
        return new OperatingHoursDto(station.TimeZoneId, [.. station.Schedule.Windows.Select(ToDto)]);
    }

    public async Task<Result<IReadOnlyList<ProgramHistoryDto>>> GetHistoryAsync(
        string slug,
        int take,
        CancellationToken cancellationToken)
    {
        var station = await stations.GetBySlugAsync(slug, clock.GetUtcNow(), cancellationToken);
        if (station is null)
        {
            return ApplicationErrors.StationNotFound;
        }

        var history = await stations.GetHistoryAsync(station.Id, Math.Clamp(take, 1, 100), cancellationToken);
        return Result.Success<IReadOnlyList<ProgramHistoryDto>>([.. history.Select(p => new ProgramHistoryDto(
            p.Id,
            p.Sequence,
            ToApiReason(p.Reason),
            p.AnchorUtc,
            p.CreatedAt,
            p.EndedAt,
            p.SourcePlaylistId,
            p.Items.Count,
            (long)p.CycleDuration.TotalMilliseconds))]);
    }

    internal static string ToApiStatus(BroadcastStatus status) => status switch
    {
        BroadcastStatus.NotStarted => "notStarted",
        BroadcastStatus.OnAir => "onAir",
        BroadcastStatus.Closed => "closed",
        BroadcastStatus.Paused => "paused",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    internal static string ToApiReason(ProgramChangeReason reason) => reason switch
    {
        ProgramChangeReason.Publish => "publish",
        ProgramChangeReason.Skip => "skip",
        ProgramChangeReason.Resume => "resume",
        ProgramChangeReason.ScheduleChange => "hours",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null),
    };

    internal static TimeOnly ParseTime(string value) =>
        TimeOnly.ParseExact(value == "24:00" ? "00:00" : value, "HH:mm", CultureInfo.InvariantCulture);

    private static OperatingWindowDto ToDto(OperatingWindow window) => new(
        (int)window.Day,
        window.Opens.ToString("HH:mm", CultureInfo.InvariantCulture),
        window.Closes.ToString("HH:mm", CultureInfo.InvariantCulture));

    private SegmentDto ToDto(StationSegment segment, Track track) => new(
        segment.ProgramId,
        segment.Segment.Index,
        segment.Segment.StartsAt,
        segment.Segment.EndsAt,
        (long)segment.Segment.OffsetAtStart.TotalMilliseconds,
        new TrackSummaryDto(
            track.Id,
            track.Title,
            track.Artist,
            (long)segment.Segment.TrackDuration.TotalMilliseconds,
            storage.GetPublicUrl(track.StorageKey)));

    private static Error? CheckBroadcastable(IReadOnlyCollection<Guid> ids, IReadOnlyDictionary<Guid, Track> library)
    {
        var missing = ids.Where(id => !library.ContainsKey(id)).ToArray();
        if (missing.Length > 0)
        {
            return ApplicationErrors.UnknownTracks(missing);
        }

        var archived = ids.Select(id => library[id]).Where(t => !t.IsActive).Select(t => t.Title).ToArray();
        return archived.Length > 0 ? ApplicationErrors.ArchivedTracks(archived) : null;
    }

    private async Task<Result<BroadcastChangeDto>> ChangeAsync(
        string slug,
        string actor,
        string action,
        string details,
        Func<Station, DateTimeOffset, Result<BroadcastProgram>> change,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var station = await stations.GetBySlugAsync(slug, now, cancellationToken);
        if (station is null)
        {
            return ApplicationErrors.StationNotFound;
        }

        var result = change(station, now);
        return result.IsFailure
            ? result.Error
            : await CommitAsync(station, result.Value, actor, action, details, cancellationToken);
    }

    private async Task<Result<BroadcastChangeDto>> CommitAsync(
        Station station,
        BroadcastProgram program,
        string actor,
        string action,
        string details,
        CancellationToken cancellationToken)
    {
        audit.Record(AuditEntry.Record(actor, action, nameof(BroadcastProgram), program.Id, details, program.CreatedAt));
        if (await TrySaveAsync(cancellationToken) is { } conflict)
        {
            return conflict;
        }

        var change = new BroadcastChangeDto(program.Id, ToApiReason(program.Reason), program.AnchorUtc);
        await NotifyAsync(station.Slug, new TimelineChange(program.Id, change.Reason, change.EffectiveAt), cancellationToken);
        LogChanged(logger, station.Slug, change.Reason, program.Id, change.EffectiveAt);
        return change;
    }

    private async Task<Error?> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (ConcurrencyConflictException)
        {
            return ApplicationErrors.ConcurrentChange;
        }
    }

    private async Task NotifyAsync(string slug, TimelineChange change, CancellationToken cancellationToken)
    {
        // The change is saved; players also poll, so a failed push must not fail the request.
        try
        {
            await notifier.TimelineChangedAsync(slug, change, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogNotifyFailed(logger, ex, slug);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Broadcast {Slug} changed ({Reason}): program {ProgramId} effective {EffectiveAt}")]
    private static partial void LogChanged(ILogger logger, string slug, string reason, Guid programId, DateTimeOffset effectiveAt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not push the timeline change for {Slug} to connected players")]
    private static partial void LogNotifyFailed(ILogger logger, Exception exception, string slug);
}
