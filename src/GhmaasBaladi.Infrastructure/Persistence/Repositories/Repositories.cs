using GhmaasBaladi.Application;
using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Domain.Auditing;
using GhmaasBaladi.Domain.Branches;
using GhmaasBaladi.Domain.Broadcasting;
using GhmaasBaladi.Domain.Playlists;
using GhmaasBaladi.Domain.Tracks;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GhmaasBaladi.Infrastructure.Persistence.Repositories;

internal sealed class StationRepository(AppDbContext db) : IStationRepository
{
    public async Task<Station?> GetBySlugAsync(string slug, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var station = await db.Stations.FirstOrDefaultAsync(s => s.Slug == slug, cancellationToken);
        if (station is null)
        {
            return null;
        }

        // Only the latest program that has started, and anything pending after it, matter from now on.
        var programs = db.BroadcastPrograms.Where(p => EF.Property<Guid>(p, "StationId") == station.Id);
        var latestStarted = await programs
            .Where(p => p.AnchorUtc <= now)
            .MaxAsync(p => (int?)p.Sequence, cancellationToken) ?? 0;

        await programs.Where(p => p.Sequence >= latestStarted).LoadAsync(cancellationToken);
        return station;
    }

    public Task<bool> AnyAsync(CancellationToken cancellationToken) => db.Stations.AnyAsync(cancellationToken);

    public async Task<IReadOnlyList<BroadcastProgram>> GetHistoryAsync(Guid stationId, int take, CancellationToken cancellationToken) =>
        await db.BroadcastPrograms
            .AsNoTracking()
            .Where(p => EF.Property<Guid>(p, "StationId") == stationId)
            .OrderByDescending(p => p.Sequence)
            .Take(take)
            .ToListAsync(cancellationToken);

    public void Add(Station station) => db.Stations.Add(station);
}

internal sealed class TrackRepository(AppDbContext db) : ITrackRepository
{
    public Task<Track?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Tracks.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, Track>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, Track>();
        }

        return await db.Tracks.Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id, cancellationToken);
    }

    public async Task<PagedResult<Track>> SearchAsync(TrackQuery query, CancellationToken cancellationToken)
    {
        var tracks = db.Tracks.AsNoTracking();
        if (query.Status is { } status)
        {
            tracks = tracks.Where(t => t.Status == status);
        }

        if (query.Search is { } search)
        {
            var pattern = $"%{EscapeLike(search)}%";
            tracks = tracks.Where(t => EF.Functions.ILike(t.Title, pattern, "\\")
                || (t.Artist != null && EF.Functions.ILike(t.Artist, pattern, "\\")));
        }

        var total = await tracks.CountAsync(cancellationToken);
        var items = await tracks
            .OrderByDescending(t => t.UploadedAt)
            .ThenBy(t => t.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Track>(items, query.Page, query.PageSize, total);
    }

    public Task<long> TotalActiveSizeAsync(CancellationToken cancellationToken) =>
        db.Tracks.SumAsync(t => t.SizeBytes, cancellationToken);

    public Task<bool> AnyAsync(CancellationToken cancellationToken) => db.Tracks.AnyAsync(cancellationToken);

    public void Add(Track track) => db.Tracks.Add(track);

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}

internal sealed class PlaylistRepository(AppDbContext db) : IPlaylistRepository
{
    public Task<Playlist?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Playlists.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Playlist>> ListAsync(CancellationToken cancellationToken) =>
        await db.Playlists.OrderByDescending(p => p.UpdatedAt).ToListAsync(cancellationToken);

    public uint GetVersion(Playlist playlist) => db.Entry(playlist).Property<uint>("Version").CurrentValue;

    public void ExpectVersion(Playlist playlist, uint version) =>
        db.Entry(playlist).Property<uint>("Version").OriginalValue = version;

    public void Add(Playlist playlist) => db.Playlists.Add(playlist);

    public void Remove(Playlist playlist) => db.Playlists.Remove(playlist);
}

internal sealed class BranchRepository(AppDbContext db) : IBranchRepository
{
    public Task<Branch?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Branches.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Branch>> ListAsync(CancellationToken cancellationToken) =>
        await db.Branches.OrderBy(b => b.Name).ToListAsync(cancellationToken);

    public Task<bool> CodeExistsAsync(string code, Guid? exceptId, CancellationToken cancellationToken) =>
        db.Branches.AnyAsync(b => b.Code == code && (exceptId == null || b.Id != exceptId), cancellationToken);

    public void Add(Branch branch) => db.Branches.Add(branch);

    public void Remove(Branch branch) => db.Branches.Remove(branch);
}

internal sealed class AuditLog(AppDbContext db) : IAuditLog
{
    public void Record(AuditEntry entry) => db.AuditEntries.Add(entry);

    public async Task<IReadOnlyList<AuditEntry>> RecentAsync(int take, CancellationToken cancellationToken) =>
        await db.AuditEntries.AsNoTracking().OrderByDescending(a => a.OccurredAt).Take(take).ToListAsync(cancellationToken);
}

internal sealed class UnitOfWork(AppDbContext db) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException("The data was changed by someone else.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConcurrencyConflictException("A uniqueness rule was violated, usually by a concurrent change.", ex);
        }
    }
}
