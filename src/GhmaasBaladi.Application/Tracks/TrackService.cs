using FluentValidation;
using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Domain.Auditing;
using GhmaasBaladi.Domain.Common;
using GhmaasBaladi.Domain.Tracks;

namespace GhmaasBaladi.Application.Tracks;

public sealed record TrackDto(
    Guid Id,
    string Title,
    string? Artist,
    long DurationMs,
    string ContentType,
    long SizeBytes,
    string LicenseSource,
    Uri? LicenseUrl,
    string Status,
    DateTimeOffset UploadedAt,
    string UploadedBy,
    Uri AudioUrl);

public sealed record UpdateTrackRequest(string Title, string? Artist, string LicenseSource, string? LicenseUrl);

public sealed record TrackListRequest(string? Search, string? Status, int Page = 1, int PageSize = 25);

/// <summary>Library management (listing, editing, archiving).</summary>
public sealed class TrackService(
    ITrackRepository tracks,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    IAudioStorage storage,
    IValidator<UpdateTrackRequest> updateValidator,
    TimeProvider clock)
{
    public const int MaxPageSize = 100;

    public async Task<PagedResult<TrackDto>> ListAsync(TrackListRequest request, CancellationToken cancellationToken)
    {
        TrackStatus? status = request.Status?.ToUpperInvariant() switch
        {
            "ACTIVE" => TrackStatus.Active,
            "ARCHIVED" => TrackStatus.Archived,
            _ => null,
        };

        var query = new TrackQuery(
            string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim(),
            status,
            Math.Max(1, request.Page),
            Math.Clamp(request.PageSize, 1, MaxPageSize));

        var page = await tracks.SearchAsync(query, cancellationToken);
        return page.Map(ToDto);
    }

    public async Task<Result<TrackDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var track = await tracks.GetAsync(id, cancellationToken);
        return track is null ? ApplicationErrors.TrackNotFound : ToDto(track);
    }

    public async Task<Result<TrackDto>> UpdateAsync(
        Guid id,
        UpdateTrackRequest request,
        string actor,
        CancellationToken cancellationToken)
    {
        if (await updateValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var track = await tracks.GetAsync(id, cancellationToken);
        if (track is null)
        {
            return ApplicationErrors.TrackNotFound;
        }

        var license = TrackLicense.Create(request.LicenseSource, request.LicenseUrl);
        if (license.IsFailure)
        {
            return license.Error;
        }

        var updated = track.UpdateDetails(request.Title, request.Artist, license.Value);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        return await SaveAsync(track, actor, "track.update", $"Updated '{track.Title}'.", cancellationToken);
    }

    /// <summary>Archived tracks keep playing in programs already on air but cannot be published again.</summary>
    public async Task<Result<TrackDto>> SetArchivedAsync(
        Guid id,
        bool archived,
        string actor,
        CancellationToken cancellationToken)
    {
        var track = await tracks.GetAsync(id, cancellationToken);
        if (track is null)
        {
            return ApplicationErrors.TrackNotFound;
        }

        if (archived)
        {
            track.Archive();
        }
        else
        {
            track.Restore();
        }

        return await SaveAsync(
            track,
            actor,
            archived ? "track.archive" : "track.restore",
            $"{(archived ? "Archived" : "Restored")} '{track.Title}'.",
            cancellationToken);
    }

    internal TrackDto ToDto(Track track) => new(
        track.Id,
        track.Title,
        track.Artist,
        (long)track.Duration.TotalMilliseconds,
        track.ContentType,
        track.SizeBytes,
        track.License.Source,
        track.License.Url,
        track.Status == TrackStatus.Active ? "active" : "archived",
        track.UploadedAt,
        track.UploadedBy,
        storage.GetPublicUrl(track.StorageKey));

    private async Task<Result<TrackDto>> SaveAsync(
        Track track,
        string actor,
        string action,
        string details,
        CancellationToken cancellationToken)
    {
        audit.Record(AuditEntry.Record(actor, action, nameof(Track), track.Id, details, clock.GetUtcNow()));
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return ApplicationErrors.ConcurrentChange;
        }

        return ToDto(track);
    }
}

public sealed class UpdateTrackValidator : AbstractValidator<UpdateTrackRequest>
{
    public UpdateTrackValidator()
    {
        RuleFor(r => r.Title).NotEmpty().MaximumLength(Track.TitleMaxLength);
        RuleFor(r => r.Artist).MaximumLength(Track.ArtistMaxLength);
        RuleFor(r => r.LicenseSource).NotEmpty().MaximumLength(TrackLicense.SourceMaxLength);
        RuleFor(r => r.LicenseUrl).MaximumLength(TrackLicense.UrlMaxLength);
    }
}
