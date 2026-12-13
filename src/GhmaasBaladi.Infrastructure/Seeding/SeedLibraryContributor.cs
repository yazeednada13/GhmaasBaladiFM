using System.Text.Json;
using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Application.Broadcasting;
using GhmaasBaladi.Application.Tracks;
using GhmaasBaladi.Domain.Playlists;
using GhmaasBaladi.Domain.Tracks;
using GhmaasBaladi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GhmaasBaladi.Infrastructure.Seeding;

/// <summary>
/// Loads the bundled, original music library so the station plays out of the box. Idempotent on every start:
/// existing tracks are kept, and any missing audio object is uploaded again (local storage on an ephemeral host
/// loses its files on restart). On a fresh database it also builds the main playlist and puts it on air.
/// </summary>
internal sealed partial class SeedLibraryContributor(
    AppDbContext db,
    IAudioStorage storage,
    IAudioMetadataReader metadataReader,
    BroadcastService broadcast,
    IHostEnvironment environment,
    IOptions<SeedOptions> options,
    TimeProvider clock,
    ILogger<SeedLibraryContributor> logger) : ISeedContributor
{
    public const string Actor = "system";
    public const string PlaylistName = "البث الرئيسي · Main rotation";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var seed = options.Value;
        var folder = Path.IsPathRooted(seed.LibraryPath) ? seed.LibraryPath : Path.Combine(environment.ContentRootPath, seed.LibraryPath);
        var manifestPath = Path.Combine(folder, "manifest.json");
        if (!File.Exists(manifestPath))
        {
            LogNoLibrary(logger, folder);
            return;
        }

        var entries = JsonSerializer.Deserialize<SeedTrack[]>(await File.ReadAllTextAsync(manifestPath, cancellationToken), Json) ?? [];
        var seeded = new List<Track>();
        var created = 0;

        foreach (var entry in entries)
        {
            var file = Path.Combine(folder, Path.GetFileName(entry.File));
            var key = $"seed/{Path.GetFileName(entry.File)}";
            var bytes = await File.ReadAllBytesAsync(file, cancellationToken);
            var contentType = AudioFormat.Sniff(bytes) ?? throw new InvalidDataException($"{entry.File} is not supported audio.");

            if (!await storage.ExistsAsync(key, cancellationToken))
            {
                using var upload = new MemoryStream(bytes, writable: false);
                await storage.UploadAsync(key, upload, contentType, cancellationToken);
            }

            var track = await db.Tracks.FirstOrDefaultAsync(t => t.StorageKey == key, cancellationToken);
            if (track is null)
            {
                using var read = new MemoryStream(bytes, writable: false);
                var metadata = metadataReader.Read(read, contentType)
                    ?? throw new InvalidDataException($"{entry.File} could not be read as audio.");
                var license = TrackLicense.Create(entry.LicenseSource, entry.LicenseUrl).Value;
                track = Track.Create(entry.Title, entry.Artist, metadata.Duration, key, contentType, bytes.Length, license, clock.GetUtcNow(), Actor).Value;
                db.Tracks.Add(track);
                created++;
            }

            seeded.Add(track);
        }

        await db.SaveChangesAsync(cancellationToken);
        LogSeeded(logger, seeded.Count, created, storage.Name);

        if (created == 0 || await db.Playlists.AnyAsync(cancellationToken))
        {
            return;
        }

        var playlist = Playlist.Create(PlaylistName, "Original instrumental music in Arabic maqamat, bundled with the app.", clock.GetUtcNow()).Value;
        playlist.ReplaceItems([.. seeded.Select(t => t.Id)], clock.GetUtcNow());
        db.Playlists.Add(playlist);
        await db.SaveChangesAsync(cancellationToken);

        if (seed.PublishOnFirstRun && !await db.BroadcastPrograms.AnyAsync(cancellationToken))
        {
            var published = await broadcast.PublishAsync(seed.StationSlug, playlist.Id, Actor, cancellationToken);
            if (published.IsFailure)
            {
                LogPublishFailed(logger, published.Error.Message);
            }
        }
    }

    private sealed record SeedTrack(string File, string Title, string? Artist, string LicenseSource, string? LicenseUrl);

    [LoggerMessage(Level = LogLevel.Information, Message = "No bundled music library at {Folder}; skipping")]
    private static partial void LogNoLibrary(ILogger logger, string folder);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bundled library: {Count} tracks ({Created} new) in {Storage} storage")]
    private static partial void LogSeeded(ILogger logger, int count, int created, string storage);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not put the bundled playlist on air: {Reason}")]
    private static partial void LogPublishFailed(ILogger logger, string reason);
}
