using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Infrastructure.Audio;
using GhmaasBaladi.Infrastructure.Identity;
using GhmaasBaladi.Infrastructure.Persistence;
using GhmaasBaladi.Infrastructure.Persistence.Repositories;
using GhmaasBaladi.Application.Programming;
using GhmaasBaladi.Infrastructure.Programming;
using GhmaasBaladi.Infrastructure.Seeding;
using GhmaasBaladi.Infrastructure.Storage;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GhmaasBaladi.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var connectionString = PostgresConnectionString.Normalize(configuration.GetConnectionString("Database"));

        services.AddDbContext<AppDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure(3))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IStationRepository, StationRepository>();
        services.AddScoped<ITrackRepository, TrackRepository>();
        services.AddScoped<IPlaylistRepository, PlaylistRepository>();
        services.AddScoped<IBranchRepository, BranchRepository>();
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 10;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager();

        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));
        services.Configure<ProgrammingOptions>(o => o.Enabled = configuration.GetValue($"{ProgrammingOptions.SectionName}:Enabled", true));
        services.AddHostedService<DaypartScheduler>();
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.AddScoped<DatabaseInitializer>();

        var storage = configuration.GetSection(StorageOptions.SectionName).Get<StorageOptions>() ?? new StorageOptions();
        var localRoot = Path.IsPathRooted(storage.Local.RootPath)
            ? storage.Local.RootPath
            : Path.Combine(environment.ContentRootPath, storage.Local.RootPath);
        services.AddSingleton(new LocalAudioStorage(localRoot, storage.Local.RequestPath));

        // Cloudflare R2 when its settings are complete (and not explicitly overridden); local disk otherwise.
        var r2 = configuration.GetSection($"{StorageOptions.SectionName}:R2").Get<R2StorageOptions>() ?? new R2StorageOptions();
        var useR2 = !string.Equals(storage.Provider, "local", StringComparison.OrdinalIgnoreCase) && r2.IsConfigured;
        if (string.Equals(storage.Provider, "r2", StringComparison.OrdinalIgnoreCase) && !r2.IsConfigured)
        {
            throw new InvalidOperationException("Storage:Provider is r2 but the Storage:R2 settings are incomplete.");
        }

        if (useR2)
        {
            services.AddSingleton(new R2AudioStorage(r2));
            services.AddSingleton<IAudioStorage>(sp => sp.GetRequiredService<R2AudioStorage>());
        }
        else
        {
            services.AddSingleton<IAudioStorage>(sp => sp.GetRequiredService<LocalAudioStorage>());
        }

        services.AddSingleton<IAudioMetadataReader, AudioMetadataReader>();
        services.AddScoped<ISeedContributor, SeedLibraryContributor>();
        services.AddScoped<ISeedContributor, DaypartPlaylistsContributor>();
        services.AddScoped<ISeedContributor, BranchesContributor>();

        services.AddHealthChecks()
            .AddDbContextCheck<AppDbContext>("database", tags: ["ready"])
            .AddCheck<StorageHealthCheck>("storage", tags: ["ready"]);

        return services;
    }
}
