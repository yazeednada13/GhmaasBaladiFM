using System.Globalization;
using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Domain.Broadcasting;
using GhmaasBaladi.Infrastructure.Identity;
using GhmaasBaladi.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GhmaasBaladi.Infrastructure.Seeding;

/// <summary>Brings the database up to date and creates the station, roles and configured users if missing.</summary>
public sealed partial class DatabaseInitializer(
    AppDbContext db,
    IStationRepository stations,
    UserManager<AppUser> users,
    RoleManager<IdentityRole<Guid>> roles,
    IOptions<DatabaseOptions> databaseOptions,
    IOptions<SeedOptions> seedOptions,
    IEnumerable<ISeedContributor> contributors,
    TimeProvider clock,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        if (databaseOptions.Value.RunMigrationsOnStartup)
        {
            LogMigrating(logger);
            await db.Database.MigrateAsync(cancellationToken);
        }

        await SeedRolesAsync();
        await SeedUserAsync(seedOptions.Value.Admin, Roles.Admin);
        await SeedUserAsync(seedOptions.Value.Viewer, Roles.Viewer);
        await SeedStationAsync(cancellationToken);
        await ApplyAlwaysOpenAsync(cancellationToken);

        foreach (var contributor in contributors)
        {
            await contributor.SeedAsync(cancellationToken);
        }
    }

    private async Task SeedRolesAsync()
    {
        foreach (var role in Roles.All)
        {
            if (!await roles.RoleExistsAsync(role))
            {
                await roles.CreateAsync(new IdentityRole<Guid>(role) { Id = Guid.CreateVersion7() });
            }
        }
    }

    /// <summary>
    /// Creates the configured user, or brings an existing one in line with the configuration: the settings on the
    /// host (Render's environment) are the source of truth, so changing the password there and restarting resets
    /// it, and a locked-out account is unlocked. Spaces copied around the values are ignored.
    /// </summary>
    private async Task SeedUserAsync(SeedUser seed, string role)
    {
        var email = seed.Email?.Trim();
        var password = seed.Password?.Trim();
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            LogSeedUserSkipped(logger, role);
            return;
        }

        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new AppUser
            {
                Id = Guid.CreateVersion7(),
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = seed.DisplayName ?? role,
            };

            var created = await users.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                // Never log the password; the codes say which rule failed.
                LogSeedUserFailed(logger, role, string.Join(", ", created.Errors.Select(e => e.Code)));
                return;
            }

            LogSeedUserCreated(logger, role);
        }
        else if (!await users.CheckPasswordAsync(user, password))
        {
            // Check the new password against the rules first, so a bad value never leaves the account without one.
            var errors = new List<IdentityError>();
            foreach (var validator in users.PasswordValidators)
            {
                var check = await validator.ValidateAsync(users, user, password);
                errors.AddRange(check.Errors);
            }

            var reset = errors.Count == 0 ? await users.RemovePasswordAsync(user) : IdentityResult.Failed([.. errors]);
            if (reset.Succeeded)
            {
                reset = await users.AddPasswordAsync(user, password);
            }

            if (!reset.Succeeded)
            {
                LogSeedUserFailed(logger, role, string.Join(", ", reset.Errors.Select(e => e.Code)));
                return;
            }

            LogSeedPasswordReset(logger, role);
        }

        if (await users.IsLockedOutAsync(user))
        {
            await users.SetLockoutEndDateAsync(user, null);
            await users.ResetAccessFailedCountAsync(user);
        }

        if (!await users.IsInRoleAsync(user, role))
        {
            await users.AddToRoleAsync(user, role);
        }
    }

    private async Task SeedStationAsync(CancellationToken cancellationToken)
    {
        if (await stations.AnyAsync(cancellationToken))
        {
            return;
        }

        var seed = seedOptions.Value;
        var opens = TimeOnly.ParseExact(seed.Opens, "HH:mm", CultureInfo.InvariantCulture);
        var closes = TimeOnly.ParseExact(seed.Closes, "HH:mm", CultureInfo.InvariantCulture);
        var schedule = OperatingSchedule.Create(Enum.GetValues<DayOfWeek>().Select(d => new OperatingWindow(d, opens, closes))).Value;

        var station = Station.Create(seed.StationName, seed.StationSlug, seed.TimeZoneId, schedule);
        if (station.IsFailure)
        {
            throw new InvalidOperationException($"Invalid station seed settings: {station.Error.Message}");
        }

        stations.Add(station.Value);
        await db.SaveChangesAsync(cancellationToken);
        LogStationCreated(logger, seed.StationSlug);
    }

    private async Task ApplyAlwaysOpenAsync(CancellationToken cancellationToken)
    {
        if (!seedOptions.Value.AlwaysOpen)
        {
            return;
        }

        var now = clock.GetUtcNow();
        var station = await stations.GetBySlugAsync(seedOptions.Value.StationSlug, now, cancellationToken);
        if (station is null || IsAlwaysOpen(station.Schedule))
        {
            return;
        }

        if (station.UpdateSchedule(OperatingSchedule.AlwaysOpen, now).IsSuccess)
        {
            await db.SaveChangesAsync(cancellationToken);
            LogAlwaysOpen(logger, station.Slug);
        }
    }

    private static bool IsAlwaysOpen(OperatingSchedule schedule) =>
        schedule.Windows.Count == 7 && schedule.Windows.All(w => w.Opens == TimeOnly.MinValue && w.Closes == TimeOnly.MinValue);

    [LoggerMessage(Level = LogLevel.Information, Message = "Station {Slug} set to open around the clock (Seed:AlwaysOpen)")]
    private static partial void LogAlwaysOpen(ILogger logger, string slug);

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying database migrations")]
    private static partial void LogMigrating(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "No {Role} seed user configured; skipping")]
    private static partial void LogSeedUserSkipped(ILogger logger, string role);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not create the {Role} seed user: {Errors}")]
    private static partial void LogSeedUserFailed(ILogger logger, string role, string errors);

    [LoggerMessage(Level = LogLevel.Information, Message = "Created the {Role} seed user")]
    private static partial void LogSeedUserCreated(ILogger logger, string role);

    [LoggerMessage(Level = LogLevel.Information, Message = "The {Role} seed user's password was set from the configuration")]
    private static partial void LogSeedPasswordReset(ILogger logger, string role);

    [LoggerMessage(Level = LogLevel.Information, Message = "Created station {Slug}")]
    private static partial void LogStationCreated(ILogger logger, string slug);
}

/// <summary>Extra startup seeding (e.g. the demo music library), run after the core data exists.</summary>
public interface ISeedContributor
{
    Task SeedAsync(CancellationToken cancellationToken);
}
