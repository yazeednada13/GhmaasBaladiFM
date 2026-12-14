using GhmaasBaladi.Application.Programming;
using GhmaasBaladi.Domain.Playlists;
using GhmaasBaladi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GhmaasBaladi.Infrastructure.Seeding;

/// <summary>
/// Creates one playlist per daypart from the bundled library, if it does not exist yet. Existing playlists are left
/// alone, so tracks an admin puts in them (the real songs, once licensed) survive every restart.
/// </summary>
internal sealed partial class DaypartPlaylistsContributor(
    AppDbContext db,
    IOptions<ProgrammingOptions> options,
    TimeProvider clock,
    ILogger<DaypartPlaylistsContributor> logger) : ISeedContributor
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            return;
        }

        var existing = await db.Playlists.Select(p => p.Name).ToListAsync(cancellationToken);
        var created = 0;
        foreach (var slot in settings.Slots)
        {
            var name = ProgrammingOptions.PlaylistName(slot);
            if (existing.Contains(name))
            {
                continue;
            }

            var keys = slot.Tracks.Select(file => $"seed/{file}").ToList();
            var library = await db.Tracks.Where(t => keys.Contains(t.StorageKey)).ToDictionaryAsync(t => t.StorageKey, t => t.Id, cancellationToken);
            var ids = keys.Where(library.ContainsKey).Select(k => library[k]).ToList();
            if (ids.Count == 0)
            {
                continue;
            }

            var playlist = Playlist.Create(name, slot.Description, clock.GetUtcNow()).Value;
            playlist.ReplaceItems(ids, clock.GetUtcNow());
            db.Playlists.Add(playlist);
            created++;
        }

        if (created > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            LogCreated(logger, created);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Created {Count} daypart playlists")]
    private static partial void LogCreated(ILogger logger, int count);
}
