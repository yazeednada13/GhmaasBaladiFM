using FluentValidation;
using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Domain.Auditing;
using GhmaasBaladi.Domain.Common;
using GhmaasBaladi.Domain.Playlists;
using GhmaasBaladi.Domain.Tracks;

namespace GhmaasBaladi.Application.Playlists;

public sealed record PlaylistSummaryDto(
    Guid Id,
    string Name,
    string? Description,
    int TrackCount,
    long TotalDurationMs,
    DateTimeOffset UpdatedAt,
    uint Version);

public sealed record PlaylistItemDto(int Position, Guid TrackId, string Title, string? Artist, long DurationMs, bool IsActive);

public sealed record PlaylistDto(
    Guid Id,
    string Name,
    string? Description,
    IReadOnlyList<PlaylistItemDto> Items,
    long TotalDurationMs,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    uint Version);

public sealed record SavePlaylistRequest(string Name, string? Description);

/// <param name="Version">The version the client edited (from <see cref="PlaylistDto.Version"/>).</param>
public sealed record ReplacePlaylistItemsRequest(IReadOnlyList<Guid> TrackIds, uint Version);

public sealed class PlaylistService(
    IPlaylistRepository playlists,
    ITrackRepository tracks,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    IValidator<SavePlaylistRequest> saveValidator,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<PlaylistSummaryDto>> ListAsync(CancellationToken cancellationToken)
    {
        var all = await playlists.ListAsync(cancellationToken);
        var trackIds = all.SelectMany(p => p.Items).Select(i => i.TrackId).Distinct().ToArray();
        var library = await tracks.GetManyAsync(trackIds, cancellationToken);

        return [.. all.Select(p => new PlaylistSummaryDto(
            p.Id,
            p.Name,
            p.Description,
            p.Items.Count,
            TotalMs(p, library),
            p.UpdatedAt,
            playlists.GetVersion(p)))];
    }

    public async Task<Result<PlaylistDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var playlist = await playlists.GetAsync(id, cancellationToken);
        return playlist is null ? ApplicationErrors.PlaylistNotFound : await ToDtoAsync(playlist, cancellationToken);
    }

    public async Task<Result<PlaylistDto>> CreateAsync(SavePlaylistRequest request, string actor, CancellationToken cancellationToken)
    {
        if (await saveValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var created = Playlist.Create(request.Name, request.Description, clock.GetUtcNow());
        if (created.IsFailure)
        {
            return created.Error;
        }

        playlists.Add(created.Value);
        return await SaveAsync(created.Value, actor, "playlist.create", $"Created '{created.Value.Name}'.", cancellationToken);
    }

    public async Task<Result<PlaylistDto>> UpdateAsync(
        Guid id,
        SavePlaylistRequest request,
        string actor,
        CancellationToken cancellationToken)
    {
        if (await saveValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var playlist = await playlists.GetAsync(id, cancellationToken);
        if (playlist is null)
        {
            return ApplicationErrors.PlaylistNotFound;
        }

        var updated = playlist.UpdateDetails(request.Name, request.Description, clock.GetUtcNow());
        return updated.IsFailure
            ? updated.Error
            : await SaveAsync(playlist, actor, "playlist.update", $"Renamed to '{playlist.Name}'.", cancellationToken);
    }

    /// <summary>
    /// Saves the full order in one go. Fails with a conflict if someone else saved the playlist after the client
    /// loaded it, so two admins never silently overwrite each other's ordering.
    /// </summary>
    public async Task<Result<PlaylistDto>> ReplaceItemsAsync(
        Guid id,
        ReplacePlaylistItemsRequest request,
        string actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var playlist = await playlists.GetAsync(id, cancellationToken);
        if (playlist is null)
        {
            return ApplicationErrors.PlaylistNotFound;
        }

        if (playlists.GetVersion(playlist) != request.Version)
        {
            return ApplicationErrors.ConcurrentChange;
        }

        var trackIds = request.TrackIds ?? [];
        var distinct = trackIds.Distinct().ToArray();
        var library = await tracks.GetManyAsync(distinct, cancellationToken);
        var unknown = distinct.Where(t => !library.ContainsKey(t)).ToArray();
        if (unknown.Length > 0)
        {
            return ApplicationErrors.UnknownTracks(unknown);
        }

        var archived = distinct.Select(t => library[t]).Where(t => !t.IsActive).Select(t => t.Title).ToArray();
        if (archived.Length > 0)
        {
            return ApplicationErrors.ArchivedTracks(archived);
        }

        var replaced = playlist.ReplaceItems(trackIds, clock.GetUtcNow());
        if (replaced.IsFailure)
        {
            return replaced.Error;
        }

        playlists.ExpectVersion(playlist, request.Version);
        return await SaveAsync(playlist, actor, "playlist.items", $"Saved {trackIds.Count} tracks in order.", cancellationToken);
    }

    public async Task<Result> DeleteAsync(Guid id, string actor, CancellationToken cancellationToken)
    {
        var playlist = await playlists.GetAsync(id, cancellationToken);
        if (playlist is null)
        {
            return ApplicationErrors.PlaylistNotFound;
        }

        // Programs on air are snapshots, so deleting the playlist never affects the broadcast.
        playlists.Remove(playlist);
        audit.Record(AuditEntry.Record(actor, "playlist.delete", nameof(Playlist), playlist.Id, $"Deleted '{playlist.Name}'.", clock.GetUtcNow()));
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return ApplicationErrors.ConcurrentChange;
        }

        return Result.Success();
    }

    private async Task<Result<PlaylistDto>> SaveAsync(
        Playlist playlist,
        string actor,
        string action,
        string details,
        CancellationToken cancellationToken)
    {
        audit.Record(AuditEntry.Record(actor, action, nameof(Playlist), playlist.Id, details, clock.GetUtcNow()));
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return ApplicationErrors.ConcurrentChange;
        }

        return await ToDtoAsync(playlist, cancellationToken);
    }

    private async Task<PlaylistDto> ToDtoAsync(Playlist playlist, CancellationToken cancellationToken)
    {
        var ids = playlist.Items.Select(i => i.TrackId).Distinct().ToArray();
        var library = await tracks.GetManyAsync(ids, cancellationToken);

        var items = playlist.Items
            .Where(i => library.ContainsKey(i.TrackId))
            .Select(i =>
            {
                var track = library[i.TrackId];
                return new PlaylistItemDto(
                    i.Position, track.Id, track.Title, track.Artist, (long)track.Duration.TotalMilliseconds, track.IsActive);
            })
            .ToList();

        return new PlaylistDto(
            playlist.Id,
            playlist.Name,
            playlist.Description,
            items,
            TotalMs(playlist, library),
            playlist.CreatedAt,
            playlist.UpdatedAt,
            playlists.GetVersion(playlist));
    }

    private static long TotalMs(Playlist playlist, IReadOnlyDictionary<Guid, Track> library) =>
        playlist.Items.Sum(i => library.TryGetValue(i.TrackId, out var t) ? (long)t.Duration.TotalMilliseconds : 0);
}

public sealed class SavePlaylistValidator : AbstractValidator<SavePlaylistRequest>
{
    public SavePlaylistValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(Playlist.NameMaxLength);
        RuleFor(r => r.Description).MaximumLength(Playlist.DescriptionMaxLength);
    }
}
