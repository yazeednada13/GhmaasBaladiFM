using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Playlists;

public static class PlaylistErrors
{
    public static readonly Error NameRequired =
        Error.Validation("playlist.name_required", "A playlist name is required.");

    public static readonly Error NameTooLong =
        Error.Validation("playlist.name_too_long", $"A playlist name can be at most {Playlist.NameMaxLength} characters.");

    public static readonly Error DescriptionTooLong = Error.Validation(
        "playlist.description_too_long", $"A description can be at most {Playlist.DescriptionMaxLength} characters.");

    public static readonly Error TooManyItems =
        Error.Validation("playlist.too_many_items", $"A playlist can hold at most {Playlist.MaxItems} tracks.");

    public static readonly Error InvalidTrackId =
        Error.Validation("playlist.invalid_track_id", "Every playlist item must reference a track.");
}
