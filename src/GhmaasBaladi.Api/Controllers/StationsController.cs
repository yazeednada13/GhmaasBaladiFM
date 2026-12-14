using GhmaasBaladi.Application.Programming;
using GhmaasBaladi.Api.Http;
using GhmaasBaladi.Application.Broadcasting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GhmaasBaladi.Api.Controllers;

/// <summary>The public broadcast: what is playing and the schedule players follow.</summary>
[Route("api/v1/stations/{slug}")]
[AllowAnonymous]
[EnableRateLimiting(Policies.PublicRateLimit)]
public sealed class StationsController(BroadcastService broadcast, ProgrammingService programming) : ApiControllerBase
{
    /// <summary>The current track, its offset and the next ~2 hours of segments, with absolute start times.</summary>
    [HttpGet("now")]
    [ProducesResponseType<NowPlayingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Now(string slug, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return (await broadcast.GetNowAsync(slug, cancellationToken)).ToHttp(this);
    }

    [HttpGet("")]
    [ProducesResponseType<StationSummaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary(string slug, CancellationToken cancellationToken) =>
        (await broadcast.GetSummaryAsync(slug, cancellationToken)).ToHttp(this);

    /// <summary>The day's dayparts (Fairuz in the morning, hjeeni in the evening, …) and which one is on now.</summary>
    [HttpGet("programming")]
    [ProducesResponseType<ProgrammingDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Programming(string slug, CancellationToken cancellationToken) =>
        (await programming.GetAsync(slug, cancellationToken)).ToHttp(this);
}

/// <summary>Control of the broadcast: anyone with the console link can read, only the admin can change it.</summary>
[Route("api/v1/stations/{slug}/broadcast")]
[Authorize(Policies.Console)]
public sealed class BroadcastController(BroadcastService broadcast) : ApiControllerBase
{
    public sealed record PublishRequest(Guid PlaylistId);

    /// <summary>Puts a playlist on air. It starts when the current track ends.</summary>
    [HttpPost("publish")]
    [Authorize(Policies.Admin)]
    [ProducesResponseType<BroadcastChangeDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Publish(string slug, PublishRequest request, CancellationToken cancellationToken) =>
        (await broadcast.PublishAsync(slug, request.PlaylistId, Actor, cancellationToken)).ToHttp(this);

    [HttpPost("skip")]
    [Authorize(Policies.Admin)]
    [ProducesResponseType<BroadcastChangeDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Skip(string slug, CancellationToken cancellationToken) =>
        (await broadcast.SkipAsync(slug, Actor, cancellationToken)).ToHttp(this);

    [HttpPost("pause")]
    [Authorize(Policies.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Pause(string slug, CancellationToken cancellationToken) =>
        (await broadcast.PauseAsync(slug, Actor, cancellationToken)).ToHttp(this);

    [HttpPost("resume")]
    [Authorize(Policies.Admin)]
    [ProducesResponseType<BroadcastChangeDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Resume(string slug, CancellationToken cancellationToken) =>
        (await broadcast.ResumeAsync(slug, Actor, cancellationToken)).ToHttp(this);

    [HttpGet("history")]
    [ProducesResponseType<IReadOnlyList<ProgramHistoryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> History(string slug, [FromQuery] int take = 20, CancellationToken cancellationToken = default) =>
        (await broadcast.GetHistoryAsync(slug, take, cancellationToken)).ToHttp(this);

    [HttpGet("hours")]
    [ProducesResponseType<OperatingHoursDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHours(string slug, CancellationToken cancellationToken) =>
        (await broadcast.GetHoursAsync(slug, cancellationToken)).ToHttp(this);

    [HttpPut("hours")]
    [Authorize(Policies.Admin)]
    [ProducesResponseType<OperatingHoursDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateHours(string slug, UpdateOperatingHoursRequest request, CancellationToken cancellationToken) =>
        (await broadcast.UpdateHoursAsync(slug, request, Actor, cancellationToken)).ToHttp(this);
}
