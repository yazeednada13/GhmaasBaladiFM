using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Tracks;

public static class TrackErrors
{
    public static readonly Error TitleRequired =
        Error.Validation("track.title_required", "A track title is required.");

    public static readonly Error TitleTooLong =
        Error.Validation("track.title_too_long", $"A track title can be at most {Track.TitleMaxLength} characters.");

    public static readonly Error ArtistTooLong =
        Error.Validation("track.artist_too_long", $"An artist name can be at most {Track.ArtistMaxLength} characters.");

    public static readonly Error InvalidDuration = Error.Validation(
        "track.invalid_duration",
        $"A track must last between {Track.MinDuration.TotalSeconds:0} seconds and {Track.MaxDuration.TotalMinutes:0} minutes.");

    public static readonly Error StorageKeyRequired =
        Error.Validation("track.storage_key_required", "A track must reference a stored audio file.");

    public static readonly Error EmptyFile =
        Error.Validation("track.empty_file", "The audio file is empty.");

    public static readonly Error LicenseRequired =
        Error.Validation("track.license_required", "The track's license source is required.");

    public static readonly Error LicenseTooLong = Error.Validation(
        "track.license_too_long", $"A license source can be at most {TrackLicense.SourceMaxLength} characters.");

    public static readonly Error InvalidLicenseUrl =
        Error.Validation("track.invalid_license_url", "The license URL must be an absolute http(s) URL.");

    public static Error UnsupportedContentType(string contentType) => Error.Validation(
        "track.unsupported_content_type",
        $"'{contentType}' is not supported. Use MP3 (audio/mpeg) or AAC (audio/mp4, audio/aac).");
}
