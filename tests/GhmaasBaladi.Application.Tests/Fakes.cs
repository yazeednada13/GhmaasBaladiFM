using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Domain.Auditing;
using GhmaasBaladi.Domain.Branches;
using GhmaasBaladi.Domain.Broadcasting;
using GhmaasBaladi.Domain.Playlists;
using GhmaasBaladi.Domain.Tracks;

namespace GhmaasBaladi.Application.Tests;

/// <summary>In-memory stand-ins for the persistence ports.</summary>
internal sealed class FakeStore : IStationRepository, ITrackRepository, IPlaylistRepository, IBranchRepository, IAuditLog, IUnitOfWork
{
    private readonly Dictionary<Guid, uint> _versions = [];
    private readonly Dictionary<Guid, uint> _expected = [];

    public List<Station> Stations { get; } = [];

    public Dictionary<Guid, Track> Tracks { get; } = [];

    public Dictionary<Guid, Playlist> Playlists { get; } = [];

    public Dictionary<Guid, Branch> Branches { get; } = [];

    public List<AuditEntry> Audit { get; } = [];

    public int Saves { get; private set; }

    /// <summary>Makes the next save fail as if someone else had changed the data.</summary>
    public bool FailNextSave { get; set; }

    Task<Station?> IStationRepository.GetBySlugAsync(string slug, DateTimeOffset now, CancellationToken cancellationToken) =>
        Task.FromResult(Stations.FirstOrDefault(s => s.Slug == slug));

    Task<bool> IStationRepository.AnyAsync(CancellationToken cancellationToken) => Task.FromResult(Stations.Count > 0);

    Task<IReadOnlyList<BroadcastProgram>> IStationRepository.GetHistoryAsync(Guid stationId, int take, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<BroadcastProgram>>([.. Stations.Single(s => s.Id == stationId).Programs.Reverse().Take(take)]);

    void IStationRepository.Add(Station station) => Stations.Add(station);

    Task<Track?> ITrackRepository.GetAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Tracks.GetValueOrDefault(id));

    Task<IReadOnlyDictionary<Guid, Track>> ITrackRepository.GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, Track>>(Tracks.Where(t => ids.Contains(t.Key)).ToDictionary());

    Task<PagedResult<Track>> ITrackRepository.SearchAsync(TrackQuery query, CancellationToken cancellationToken)
    {
        var all = Tracks.Values
            .Where(t => query.Status is null || t.Status == query.Status)
            .Where(t => query.Search is null || t.Title.Contains(query.Search, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return Task.FromResult(new PagedResult<Track>(
            [.. all.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)], query.Page, query.PageSize, all.Count));
    }

    Task<long> ITrackRepository.TotalActiveSizeAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Tracks.Values.Sum(t => t.SizeBytes));

    Task<bool> ITrackRepository.AnyAsync(CancellationToken cancellationToken) => Task.FromResult(Tracks.Count > 0);

    void ITrackRepository.Add(Track track) => Tracks[track.Id] = track;

    Task<Playlist?> IPlaylistRepository.GetAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Playlists.GetValueOrDefault(id));

    Task<IReadOnlyList<Playlist>> IPlaylistRepository.ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Playlist>>([.. Playlists.Values]);

    public uint GetVersion(Playlist playlist) => _versions.GetValueOrDefault(playlist.Id, 1u);

    void IPlaylistRepository.ExpectVersion(Playlist playlist, uint version) => _expected[playlist.Id] = version;

    void IPlaylistRepository.Add(Playlist playlist) => Playlists[playlist.Id] = playlist;

    void IPlaylistRepository.Remove(Playlist playlist) => Playlists.Remove(playlist.Id);

    Task<Branch?> IBranchRepository.GetAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Branches.GetValueOrDefault(id));

    Task<IReadOnlyList<Branch>> IBranchRepository.ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Branch>>([.. Branches.Values]);

    Task<bool> IBranchRepository.CodeExistsAsync(string code, Guid? exceptId, CancellationToken cancellationToken) =>
        Task.FromResult(Branches.Values.Any(b => b.Code == code && b.Id != exceptId));

    void IBranchRepository.Add(Branch branch) => Branches[branch.Id] = branch;

    void IBranchRepository.Remove(Branch branch) => Branches.Remove(branch.Id);

    void IAuditLog.Record(AuditEntry entry) => Audit.Add(entry);

    Task<IReadOnlyList<AuditEntry>> IAuditLog.RecentAsync(int take, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AuditEntry>>([.. Audit.TakeLast(take).Reverse()]);

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        if (FailNextSave)
        {
            FailNextSave = false;
            throw new ConcurrencyConflictException();
        }

        foreach (var (id, expected) in _expected)
        {
            if (GetVersion(Playlists[id]) != expected)
            {
                throw new ConcurrencyConflictException();
            }
        }

        foreach (var id in _expected.Keys)
        {
            _versions[id] = GetVersion(Playlists[id]) + 1;
        }

        _expected.Clear();
        Saves++;
        return Task.CompletedTask;
    }

    /// <summary>Simulates another admin saving the playlist.</summary>
    public void BumpVersion(Guid playlistId) => _versions[playlistId] = GetVersion(Playlists[playlistId]) + 1;
}

internal sealed class FakeStorage : IAudioStorage
{
    public string Name => "fake";

    public Uri GetPublicUrl(string storageKey) => new($"https://cdn.test/{storageKey}");

    public Task UploadAsync(string storageKey, Stream content, string contentType, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<bool> IsReachableAsync(CancellationToken cancellationToken) => Task.FromResult(true);

    public Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken) => Task.FromResult(true);
}

internal sealed class FakeNotifier : IBroadcastNotifier
{
    public List<(string Slug, TimelineChange Change)> Sent { get; } = [];

    public bool Fail { get; set; }

    public Task TimelineChangedAsync(string stationSlug, TimelineChange change, CancellationToken cancellationToken)
    {
        if (Fail)
        {
            throw new InvalidOperationException("Hub unavailable");
        }

        Sent.Add((stationSlug, change));
        return Task.CompletedTask;
    }
}
