using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Tracks;

public enum TrackStatus
{
    Active,
    Archived,
}

/// <summary>
/// An audio file in the station's library. The audio itself lives in object storage under <see cref="StorageKey"/>;
/// the duration is measured server-side at upload and drives the broadcast timeline.
/// </summary>
public sealed class Track : Entity
{
    public const int TitleMaxLength = 200;
    public const int ArtistMaxLength = 200;
    public static readonly TimeSpan MaxDuration = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan MinDuration = TimeSpan.FromSeconds(5);

    /// <summary>Audio formats every target browser (iOS Safari, Android Chrome, desktop) can play.</summary>
    public static readonly IReadOnlySet<string> SupportedContentTypes =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "audio/mpeg", "audio/mp4", "audio/aac" };

    private Track(
        Guid id,
        string title,
        string? artist,
        TimeSpan duration,
        string storageKey,
        string contentType,
        long sizeBytes,
        TrackLicense license,
        DateTimeOffset uploadedAt,
        string uploadedBy)
        : base(id)
    {
        Title = title;
        Artist = artist;
        Duration = duration;
        StorageKey = storageKey;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        License = license;
        UploadedAt = uploadedAt;
        UploadedBy = uploadedBy;
        Status = TrackStatus.Active;
    }

    private Track()
    {
        Title = StorageKey = ContentType = UploadedBy = string.Empty;
        License = null!;
    }

    public string Title { get; private set; }

    public string? Artist { get; private set; }

    public TimeSpan Duration { get; private set; }

    public string StorageKey { get; private set; }

    public string ContentType { get; private set; }

    public long SizeBytes { get; private set; }

    public TrackLicense License { get; private set; }

    public TrackStatus Status { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }

    public string UploadedBy { get; private set; }

    public bool IsActive => Status == TrackStatus.Active;

    public static Result<Track> Create(
        string title,
        string? artist,
        TimeSpan duration,
        string storageKey,
        string contentType,
        long sizeBytes,
        TrackLicense license,
        DateTimeOffset uploadedAt,
        string uploadedBy)
    {
        ArgumentNullException.ThrowIfNull(license);

        if (ValidateDetails(title, artist) is { } detailsError)
        {
            return detailsError;
        }

        if (duration < MinDuration || duration > MaxDuration)
        {
            return TrackErrors.InvalidDuration;
        }

        if (string.IsNullOrWhiteSpace(storageKey))
        {
            return TrackErrors.StorageKeyRequired;
        }

        if (!SupportedContentTypes.Contains(contentType))
        {
            return TrackErrors.UnsupportedContentType(contentType);
        }

        if (sizeBytes <= 0)
        {
            return TrackErrors.EmptyFile;
        }

        return new Track(
            NewId(),
            title.Trim(),
            NormalizeArtist(artist),
            duration,
            storageKey,
            contentType.ToLowerInvariant(),
            sizeBytes,
            license,
            uploadedAt,
            uploadedBy);
    }

    public Result UpdateDetails(string title, string? artist, TrackLicense license)
    {
        ArgumentNullException.ThrowIfNull(license);

        if (ValidateDetails(title, artist) is { } error)
        {
            return error;
        }

        Title = title.Trim();
        Artist = NormalizeArtist(artist);
        License = license;
        return Result.Success();
    }

    /// <summary>Archived tracks stay in history but can no longer be added to playlists or published.</summary>
    public void Archive() => Status = TrackStatus.Archived;

    public void Restore() => Status = TrackStatus.Active;

    private static Error? ValidateDetails(string title, string? artist)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return TrackErrors.TitleRequired;
        }

        if (title.Trim().Length > TitleMaxLength)
        {
            return TrackErrors.TitleTooLong;
        }

        if (artist is not null && artist.Trim().Length > ArtistMaxLength)
        {
            return TrackErrors.ArtistTooLong;
        }

        return null;
    }

    private static string? NormalizeArtist(string? artist) =>
        string.IsNullOrWhiteSpace(artist) ? null : artist.Trim();
}
