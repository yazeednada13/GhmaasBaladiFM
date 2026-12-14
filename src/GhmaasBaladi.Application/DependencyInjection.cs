using FluentValidation;
using GhmaasBaladi.Application.Branches;
using GhmaasBaladi.Application.Broadcasting;
using GhmaasBaladi.Application.Monitoring;
using GhmaasBaladi.Application.Playlists;
using GhmaasBaladi.Application.Programming;
using GhmaasBaladi.Application.Tracks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GhmaasBaladi.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddValidatorsFromAssemblyContaining<OperatingHoursValidator>(ServiceLifetime.Singleton, includeInternalTypes: true);

        services.AddScoped<BroadcastService>();
        services.AddScoped<TrackService>();
        services.AddScoped<TrackUploadService>();
        services.AddScoped<PlaylistService>();
        services.AddScoped<BranchService>();
        services.AddScoped<ProgrammingService>();
        services.AddSingleton<LiveMonitor>();

        return services;
    }
}
