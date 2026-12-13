using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Domain.Auditing;
using GhmaasBaladi.Domain.Common;
using GhmaasBaladi.Domain.Tracks;
using Microsoft.Extensions.Logging;

namespace GhmaasBaladi.Application.Tracks;

public sealed record UploadTrackRequest(
    Stream Content,
    string FileName,
    string? Title,
    string? Artist,
    string LicenseSource,
    string? LicenseUrl);

/// <summary>
/// Adds audio to the library: checks the bytes are real, browser-playable audio, measures the exact duration,
/// enforces the size limits (which keep the free storage tier free) and stores the file under a fresh key.
/// </summary>
public sealed partial class TrackUploadService(
    ITrackRepository tracks,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    IAudioStorage storage,
    IAudioMetadataReader metadataReader,
    TrackService trackService,
    TimeProvider clock,
    ILogger<TrackUploadService> logger)
{
    public const long MaxUploadBytes = 25L * 1024 * 1024;

    /// <summary>Total library cap: well inside Cloudflare R2's 10 GB free storage.</summary>
    public const long MaxLibraryBytes = 1024L * 1024 * 1024;

    public async Task<Result<TrackDto>> UploadAsync(UploadTrackRequest request, string actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var license = TrackLicense.Create(request.LicenseSource, request.LicenseUrl);
        if (license.IsFailure)
        {
            return license.Error;
        }

        var bytes = await ReadCappedAsync(request.Content, cancellationToken);
        if (bytes is null)
        {
            return TrackUploadErrors.TooLarge;
        }

        if (bytes.Length == 0)
        {
            return TrackErrors.EmptyFile;
        }

        var contentType = AudioFormat.Sniff(bytes);
        if (contentType is null)
        {
            return TrackUploadErrors.Unsupported;
        }

        using var buffer = new MemoryStream(bytes, writable: false);
        var metadata = metadataReader.Read(buffer, contentType);
        if (metadata is null)
        {
            return TrackUploadErrors.Unreadable;
        }

        if (await tracks.TotalActiveSizeAsync(cancellationToken) + bytes.Length > MaxLibraryBytes)
        {
            return TrackUploadErrors.LibraryFull;
        }

        var title = FirstNonBlank(request.Title, metadata.Title, Path.GetFileNameWithoutExtension(request.FileName), "Untitled");
        var key = $"tracks/{Guid.CreateVersion7():N}{Extension(contentType)}";
        var created = Track.Create(
            title!,
            FirstNonBlank(request.Artist, metadata.Artist),
            metadata.Duration,
            key,
            contentType,
            bytes.Length,
            license.Value,
            clock.GetUtcNow(),
            actor);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var track = created.Value;
        buffer.Position = 0;
        await storage.UploadAsync(key, buffer, contentType, cancellationToken);

        tracks.Add(track);
        audit.Record(AuditEntry.Record(actor, "track.upload", nameof(Track), track.Id, $"Uploaded '{track.Title}' ({track.Duration:m\\:ss}).", clock.GetUtcNow()));
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Do not leave an orphaned file behind when the database write fails.
            await storage.DeleteAsync(key, CancellationToken.None);
            throw;
        }

        LogUploaded(logger, track.Id, track.Duration, bytes.Length);
        return trackService.ToDto(track);
    }

    private static async Task<byte[]?> ReadCappedAsync(Stream content, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxUploadBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static string? FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();

    private static string Extension(string contentType) => contentType switch
    {
        AudioFormat.Mp3 => ".mp3",
        AudioFormat.Aac => ".aac",
        _ => ".m4a",
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "Uploaded track {TrackId} ({Duration}, {Bytes} bytes)")]
    private static partial void LogUploaded(ILogger logger, Guid trackId, TimeSpan duration, long bytes);
}

public static class TrackUploadErrors
{
    public static readonly Error TooLarge = Error.Validation("upload.too_large", "The file is larger than 25 MB.");

    public static readonly Error Unsupported = Error.Validation(
        "upload.unsupported", "Only MP3, AAC and M4A audio files are supported.");

    public static readonly Error Unreadable = Error.Validation(
        "upload.unreadable", "The file could not be read as audio. It may be damaged.");

    public static readonly Error LibraryFull = Error.Validation(
        "upload.library_full", "The music library is full (1 GB). Archive and delete old tracks first.");
}
