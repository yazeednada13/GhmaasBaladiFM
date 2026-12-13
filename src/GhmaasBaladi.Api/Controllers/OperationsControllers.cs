using GhmaasBaladi.Api.Http;
using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Application.Monitoring;
using GhmaasBaladi.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GhmaasBaladi.Api.Controllers;

[Route("api/v1/auth")]
public sealed class AuthController(SignInManager<AppUser> signIn, UserManager<AppUser> users) : ApiControllerBase
{
    public sealed record LoginRequest(string Email, string Password);

    public sealed record MeDto(string Email, string DisplayName, IReadOnlyList<string> Roles, bool CanEdit);

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(Policies.LoginRateLimit)]
    [ProducesResponseType<MeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = string.IsNullOrWhiteSpace(request.Email) ? null : await users.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            return Unauthorized(new ProblemDetails { Status = 401, Title = "Wrong email or password." });
        }

        var result = await signIn.PasswordSignInAsync(user, request.Password ?? string.Empty, isPersistent: true, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            return StatusCode(StatusCodes.Status423Locked, new ProblemDetails { Status = 423, Title = "Too many attempts. Try again in a few minutes." });
        }

        if (!result.Succeeded)
        {
            return Unauthorized(new ProblemDetails { Status = 401, Title = "Wrong email or password." });
        }

        return Ok(await ToMeAsync(user));
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<MeDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Me()
    {
        var user = await users.GetUserAsync(User);
        return user is null ? Unauthorized() : Ok(await ToMeAsync(user));
    }

    private async Task<MeDto> ToMeAsync(AppUser user)
    {
        var roles = await users.GetRolesAsync(user);
        return new MeDto(user.Email ?? string.Empty, user.DisplayName, [.. roles], roles.Contains(Roles.Admin));
    }
}

[Route("api/v1/dashboard")]
[Authorize(Policies.Console)]
public sealed class DashboardController(LiveMonitor monitor, IBranchRepository branches, IAuditLog audit) : ApiControllerBase
{
    /// <summary>Connected players, their drift and which branches are online.</summary>
    [HttpGet("live")]
    [ProducesResponseType<DashboardDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Live(CancellationToken cancellationToken) =>
        Ok(await monitor.SnapshotAsync(branches, cancellationToken));

    public sealed record AuditDto(DateTimeOffset OccurredAt, string Actor, string Action, string EntityType, Guid? EntityId, string? Details);

    [HttpGet("audit")]
    [ProducesResponseType<IReadOnlyList<AuditDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Audit([FromQuery] int take = 50, CancellationToken cancellationToken = default)
    {
        var entries = await audit.RecentAsync(Math.Clamp(take, 1, 200), cancellationToken);
        // The console is publicly viewable: only admins see who (which account) made each change.
        var showActors = User.IsInRole(Roles.Admin);
        return Ok(entries.Select(e => new AuditDto(
            e.OccurredAt, showActors || e.Actor == "system" ? e.Actor : "admin", e.Action, e.EntityType, e.EntityId, e.Details)));
    }
}

[Route("api/v1")]
[AllowAnonymous]
[EnableRateLimiting(Policies.PublicRateLimit)]
public sealed class ClockController(TimeProvider clock, LiveMonitor monitor) : ApiControllerBase
{
    public sealed record TimeDto(double ServerTimeMs, DateTimeOffset ServerTime);

    /// <summary>The server clock, for NTP-style offset estimation by players. Never cached.</summary>
    [HttpGet("time")]
    [ProducesResponseType<TimeDto>(StatusCodes.Status200OK)]
    public IActionResult Time()
    {
        Response.Headers.CacheControl = "no-store";
        var now = clock.GetUtcNow();
        return Ok(new TimeDto(now.ToUnixTimeMilliseconds() + (now.Ticks % TimeSpan.TicksPerMillisecond / (double)TimeSpan.TicksPerMillisecond), now));
    }

    /// <summary>Heartbeat over HTTP, for players whose WebSocket connection is unavailable.</summary>
    [HttpPost("heartbeat")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Heartbeat(Heartbeat heartbeat)
    {
        monitor.Record(heartbeat, Request.Headers.UserAgent.ToString());
        return NoContent();
    }
}
