using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Application;

public static class ApplicationErrors
{
    public static readonly Error StationNotFound = Error.NotFound("station.not_found", "The station does not exist.");

    public static readonly Error TrackNotFound = Error.NotFound("track.not_found", "The track does not exist.");

    public static readonly Error PlaylistNotFound = Error.NotFound("playlist.not_found", "The playlist does not exist.");

    public static readonly Error BranchNotFound = Error.NotFound("branch.not_found", "The branch does not exist.");

    public static readonly Error EmptyPlaylist =
        Error.Validation("playlist.empty", "Add at least one track to the playlist before publishing it.");

    public static readonly Error ConcurrentChange = Error.Conflict(
        "concurrency.conflict", "Someone else changed this at the same time. Reload and try again.");

    public static readonly Error BranchCodeTaken =
        Error.Conflict("branch.code_taken", "Another branch already uses this code.");

    public static Error UnknownTracks(IEnumerable<Guid> ids) => Error.Validation(
        "playlist.unknown_tracks", $"These tracks do not exist: {string.Join(", ", ids)}.");

    public static Error ArchivedTracks(IEnumerable<string> titles) => Error.Validation(
        "playlist.archived_tracks", $"These tracks are archived and cannot be broadcast: {string.Join(", ", titles)}.");
}
