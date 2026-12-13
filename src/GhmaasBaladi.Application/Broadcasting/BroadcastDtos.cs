namespace GhmaasBaladi.Application.Broadcasting;

/// <summary>Everything a player needs to play the broadcast in sync for the next couple of hours.</summary>
/// <param name="ServerTime">The server clock when the response was built (players also sync via <c>/time</c>).</param>
/// <param name="Status">notStarted, onAir, closed or paused.</param>
/// <param name="Segments">Upcoming segments in order; the first may have started before <paramref name="ServerTime"/>.</param>
/// <param name="ValidUntil">After this instant the player must fetch again (end of the horizon).</param>
public sealed record NowPlayingDto(
    string StationSlug,
    string StationName,
    DateTimeOffset ServerTime,
    string Status,
    Guid? ProgramId,
    SegmentDto? Current,
    IReadOnlyList<SegmentDto> Segments,
    DateTimeOffset? NextOpening,
    DateTimeOffset ValidUntil,
    string TimeZoneId);

/// <summary>A stretch of one track: play <see cref="Track"/> from <see cref="OffsetAtStartMs"/> at <see cref="StartsAt"/>.</summary>
public sealed record SegmentDto(
    Guid ProgramId,
    int Index,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    long OffsetAtStartMs,
    TrackSummaryDto Track);

public sealed record TrackSummaryDto(Guid Id, string Title, string? Artist, long DurationMs, Uri AudioUrl);

public sealed record BroadcastChangeDto(Guid ProgramId, string Reason, DateTimeOffset EffectiveAt);

public sealed record ProgramHistoryDto(
    Guid ProgramId,
    int Sequence,
    string Reason,
    DateTimeOffset AnchorUtc,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EndedAt,
    Guid? SourcePlaylistId,
    int TrackCount,
    long CycleDurationMs);

/// <summary>Opening hours for one day. <c>Day</c>: 0 = Sunday … 6 = Saturday. Times are "HH:mm" local time.</summary>
public sealed record OperatingWindowDto(int Day, string Opens, string Closes);

public sealed record OperatingHoursDto(string TimeZoneId, IReadOnlyList<OperatingWindowDto> Windows);

public sealed record UpdateOperatingHoursRequest(IReadOnlyList<OperatingWindowDto> Windows);

public sealed record StationSummaryDto(Guid Id, string Slug, string Name, string TimeZoneId, string Status, bool IsPaused);
