using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Application.Programming;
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
/// Keeps one playlist per daypart. Songs dropped in <c>seed-music/dayparts/{folder}</c> (for example
/// <c>1-fairuz/فيروز - صباح ومسا.mp3</c>) are loaded as tracks and become that daypart's playlist; a daypart with an
/// empty folder plays its share of the bundled original music. A playlist an admin filled with other uploads is
/// left alone, so the console always wins over the folders.
/// </summary>
internal sealed partial class DaypartPlaylistsContributor(
    AppDbContext db,
    IAudioStorage storage,
    IAudioMetadataReader metadataReader,
    IHostEnvironment environment,
    IOptions<SeedOptions> seedOptions,
    IOptions<ProgrammingOptions> options,
    TimeProvider clock,
    ILogger<DaypartPlaylistsContributor> logger) : ISeedContributor
{
    public const string SuppliedLicense = "Supplied by Ghmaas Baladi for the demo; broadcast rights under review";
    private static readonly string[] AudioExtensions = [".mp3", ".m4a", ".aac", ".ogg"];

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            return;
        }

        var library = seedOptions.Value.LibraryPath;
        var root = Path.Combine(Path.IsPathRooted(library) ? library : Path.Combine(environment.ContentRootPath, library), "dayparts");
        var playlists = await db.Playlists.ToListAsync(cancellationToken);

        foreach (var slot in settings.Slots)
        {
            var bundledKeys = slot.Tracks.Select(file => $"seed/{file}").ToList();
            var bundled = await IdsInOrderAsync(bundledKeys, cancellationToken);
            var songs = await LoadFolderAsync(Path.Combine(root, slot.Folder), slot.Folder, cancellationToken);
            var desired = songs.Count > 0 ? songs : bundled;
            if (desired.Count == 0)
            {
                continue;
            }

            var name = ProgrammingOptions.PlaylistName(slot);
            var playlist = playlists.FirstOrDefault(p => p.Name == name);
            if (playlist is null)
            {
                playlist = Playlist.Create(name, slot.Description, clock.GetUtcNow()).Value;
                playlist.ReplaceItems(desired, clock.GetUtcNow());
                db.Playlists.Add(playlist);
                continue;
            }

            var current = playlist.Items.OrderBy(i => i.Position).Select(i => i.TrackId).ToList();
            var managed = bundled.Concat(songs).ToHashSet();
            if (!current.SequenceEqual(desired) && current.All(managed.Contains))
            {
                playlist.ReplaceItems(desired, clock.GetUtcNow());
                LogUpdated(logger, slot.Name, desired.Count);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<List<Guid>> IdsInOrderAsync(List<string> keys, CancellationToken cancellationToken)
    {
        var found = await db.Tracks.Where(t => keys.Contains(t.StorageKey)).ToDictionaryAsync(t => t.StorageKey, t => t.Id, cancellationToken);
        return [.. keys.Where(found.ContainsKey).Select(k => found[k])];
    }

    /// <summary>Uploads and registers the songs in a daypart folder, in file-name order.</summary>
    private async Task<List<Guid>> LoadFolderAsync(string folder, string folderKey, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        var files = Directory.EnumerateFiles(folder)
            .Where(f => AudioExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Order(StringComparer.Ordinal)
            .ToList();

        var ids = new List<Guid>();
        foreach (var file in files)
        {
            var key = $"dayparts/{folderKey}/{Path.GetFileName(file)}";
            var bytes = await File.ReadAllBytesAsync(file, cancellationToken);
            var contentType = AudioFormat.Sniff(bytes);
            if (contentType is null)
            {
                LogSkipped(logger, Path.GetFileName(file));
                continue;
            }

            if (!await storage.ExistsAsync(key, cancellationToken))
            {
                using var upload = new MemoryStream(bytes, writable: false);
                await storage.UploadAsync(key, upload, contentType, cancellationToken);
            }

            var track = await db.Tracks.FirstOrDefaultAsync(t => t.StorageKey == key, cancellationToken);
            if (track is null)
            {
                using var read = new MemoryStream(bytes, writable: false);
                var metadata = metadataReader.Read(read, contentType);
                if (metadata is null)
                {
                    LogSkipped(logger, Path.GetFileName(file));
                    continue;
                }

                var (artist, title) = ParseName(Path.GetFileNameWithoutExtension(file));
                var license = TrackLicense.Create(SuppliedLicense, null).Value;
                track = Track.Create(title, artist, metadata.Duration, key, contentType, bytes.Length, license, clock.GetUtcNow(), SeedLibraryContributor.Actor).Value;
                db.Tracks.Add(track);
            }

            ids.Add(track.Id);
        }

        return ids;
    }

    /// <summary>"فيروز - صباح ومسا" → artist فيروز, title صباح ومسا; a leading "01 " order number is dropped.</summary>
    internal static (string? Artist, string Title) ParseName(string fileName)
    {
        var name = fileName.Replace('_', ' ').Trim();
        var digits = name.TakeWhile(char.IsDigit).Count();
        if (digits > 0 && digits < name.Length && (name[digits] is ' ' or '.' or '-'))
        {
            name = name[(digits + 1)..].TrimStart(' ', '.', '-');
        }

        var dash = name.IndexOf(" - ", StringComparison.Ordinal);
        return dash > 0 ? (name[..dash].Trim(), name[(dash + 3)..].Trim()) : (null, name);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Daypart '{Slot}' now plays {Count} songs")]
    private static partial void LogUpdated(ILogger logger, string slot, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipped {File}: not a supported audio file")]
    private static partial void LogSkipped(ILogger logger, string file);
}
