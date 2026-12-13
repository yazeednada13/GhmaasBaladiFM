using GhmaasBaladi.Api.Http;
using GhmaasBaladi.Application;
using GhmaasBaladi.Application.Branches;
using GhmaasBaladi.Application.Playlists;
using GhmaasBaladi.Application.Tracks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GhmaasBaladi.Api.Controllers;

[Route("api/v1/tracks")]
[Authorize(Policies.Console)]
public sealed class TracksController(TrackService tracks, TrackUploadService uploads) : ApiControllerBase
{
    /// <summary>Upload form fields. The file's bytes decide its type; the duration is measured on the server.</summary>
    public sealed class UploadForm
    {
        public IFormFile? File { get; set; }

        public string? Title { get; set; }

        public string? Artist { get; set; }

        public string LicenseSource { get; set; } = string.Empty;

        public string? LicenseUrl { get; set; }
    }

    [HttpPost]
    [Authorize(Policies.Admin)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(TrackUploadService.MaxUploadBytes + (1024 * 1024))]
    [RequestFormLimits(MultipartBodyLengthLimit = TrackUploadService.MaxUploadBytes + (1024 * 1024))]
    [ProducesResponseType<TrackDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Upload([FromForm] UploadForm form, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (form.File is null || form.File.Length == 0)
        {
            return this.Problem(Domain.Common.Error.InvalidFields(new Dictionary<string, string[]> { ["file"] = ["Choose an audio file."] }));
        }

        await using var stream = form.File.OpenReadStream();
        var result = await uploads.UploadAsync(
            new UploadTrackRequest(stream, form.File.FileName, form.Title, form.Artist, form.LicenseSource, form.LicenseUrl),
            Actor,
            cancellationToken);
        return result.ToHttp(this, dto => CreatedAtAction(nameof(Get), new { id = dto.Id }, dto));
    }

    [HttpGet]
    [ProducesResponseType<PagedResult<TrackDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] TrackListRequest request, CancellationToken cancellationToken) =>
        Ok(await tracks.ListAsync(request, cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<TrackDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        (await tracks.GetAsync(id, cancellationToken)).ToHttp(this);

    [HttpPut("{id:guid}")]
    [Authorize(Policies.Admin)]
    [ProducesResponseType<TrackDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, UpdateTrackRequest request, CancellationToken cancellationToken) =>
        (await tracks.UpdateAsync(id, request, Actor, cancellationToken)).ToHttp(this);

    [HttpPost("{id:guid}/archive")]
    [Authorize(Policies.Admin)]
    [ProducesResponseType<TrackDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken) =>
        (await tracks.SetArchivedAsync(id, archived: true, Actor, cancellationToken)).ToHttp(this);

    [HttpPost("{id:guid}/restore")]
    [Authorize(Policies.Admin)]
    [ProducesResponseType<TrackDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Restore(Guid id, CancellationToken cancellationToken) =>
        (await tracks.SetArchivedAsync(id, archived: false, Actor, cancellationToken)).ToHttp(this);
}

[Route("api/v1/playlists")]
[Authorize(Policies.Console)]
public sealed class PlaylistsController(PlaylistService playlists) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PlaylistSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await playlists.ListAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<PlaylistDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        (await playlists.GetAsync(id, cancellationToken)).ToHttp(this);

    [HttpPost]
    [Authorize(Policies.Admin)]
    [ProducesResponseType<PlaylistDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SavePlaylistRequest request, CancellationToken cancellationToken) =>
        (await playlists.CreateAsync(request, Actor, cancellationToken))
            .ToHttp(this, dto => CreatedAtAction(nameof(Get), new { id = dto.Id }, dto));

    [HttpPut("{id:guid}")]
    [Authorize(Policies.Admin)]
    [ProducesResponseType<PlaylistDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, SavePlaylistRequest request, CancellationToken cancellationToken) =>
        (await playlists.UpdateAsync(id, request, Actor, cancellationToken)).ToHttp(this);

    /// <summary>Replaces the full track order. Send the version you loaded; a stale version returns 409.</summary>
    [HttpPut("{id:guid}/items")]
    [Authorize(Policies.Admin)]
    [ProducesResponseType<PlaylistDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ReplaceItems(Guid id, ReplacePlaylistItemsRequest request, CancellationToken cancellationToken) =>
        (await playlists.ReplaceItemsAsync(id, request, Actor, cancellationToken)).ToHttp(this);

    [HttpDelete("{id:guid}")]
    [Authorize(Policies.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        (await playlists.DeleteAsync(id, Actor, cancellationToken)).ToHttp(this);
}

[Route("api/v1/branches")]
[Authorize(Policies.Console)]
public sealed class BranchesController(BranchService branches) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<BranchDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await branches.ListAsync(cancellationToken));

    [HttpPost]
    [Authorize(Policies.Admin)]
    [ProducesResponseType<BranchDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SaveBranchRequest request, CancellationToken cancellationToken) =>
        (await branches.CreateAsync(request, Actor, cancellationToken))
            .ToHttp(this, dto => Created($"/api/v1/branches/{dto.Id}", dto));

    [HttpPut("{id:guid}")]
    [Authorize(Policies.Admin)]
    [ProducesResponseType<BranchDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, SaveBranchRequest request, CancellationToken cancellationToken) =>
        (await branches.UpdateAsync(id, request, Actor, cancellationToken)).ToHttp(this);

    [HttpDelete("{id:guid}")]
    [Authorize(Policies.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        (await branches.DeleteAsync(id, Actor, cancellationToken)).ToHttp(this);
}
