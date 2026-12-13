using GhmaasBaladi.Domain.Auditing;
using GhmaasBaladi.Domain.Branches;
using GhmaasBaladi.Domain.Broadcasting;
using GhmaasBaladi.Domain.Playlists;
using GhmaasBaladi.Domain.Tracks;

namespace GhmaasBaladi.Application.Abstractions;

/// <summary>Stations, loaded with the programs needed to compute the broadcast from <c>now</c> on.</summary>
public interface IStationRepository
{
    /// <summary>The station with its latest started program and any pending ones (anchored after <paramref name="now"/>).</summary>
    Task<Station?> GetBySlugAsync(string slug, DateTimeOffset now, CancellationToken cancellationToken);

    Task<bool> AnyAsync(CancellationToken cancellationToken);

    /// <summary>The most recent programs, newest first (read-only).</summary>
    Task<IReadOnlyList<BroadcastProgram>> GetHistoryAsync(Guid stationId, int take, CancellationToken cancellationToken);

    void Add(Station station);
}

public interface ITrackRepository
{
    Task<Track?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, Track>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task<PagedResult<Track>> SearchAsync(TrackQuery query, CancellationToken cancellationToken);

    Task<long> TotalActiveSizeAsync(CancellationToken cancellationToken);

    Task<bool> AnyAsync(CancellationToken cancellationToken);

    void Add(Track track);
}

public sealed record TrackQuery(string? Search, TrackStatus? Status, int Page, int PageSize);

public interface IPlaylistRepository
{
    Task<Playlist?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Playlist>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The row version the playlist was loaded with (for optimistic concurrency).</summary>
    uint GetVersion(Playlist playlist);

    /// <summary>Saves will fail with <see cref="ConcurrencyConflictException"/> unless the stored version still matches.</summary>
    void ExpectVersion(Playlist playlist, uint version);

    void Add(Playlist playlist);

    void Remove(Playlist playlist);
}

public interface IBranchRepository
{
    Task<Branch?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Branch>> ListAsync(CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, Guid? exceptId, CancellationToken cancellationToken);

    void Add(Branch branch);

    void Remove(Branch branch);
}

public interface IAuditLog
{
    void Record(AuditEntry entry);

    Task<IReadOnlyList<AuditEntry>> RecentAsync(int take, CancellationToken cancellationToken);
}

/// <summary>Commits all changes made through the repositories in one transaction.</summary>
public interface IUnitOfWork
{
    /// <exception cref="ConcurrencyConflictException">Someone else changed the same data first.</exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Raised by <see cref="IUnitOfWork"/> when an optimistic concurrency check or a uniqueness rule fails.</summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException()
    {
    }

    public ConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public ConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
