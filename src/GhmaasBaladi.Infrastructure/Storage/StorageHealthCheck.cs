using GhmaasBaladi.Application.Abstractions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GhmaasBaladi.Infrastructure.Storage;

internal sealed class StorageHealthCheck(IAudioStorage storage) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await storage.IsReachableAsync(cancellationToken)
                ? HealthCheckResult.Healthy($"Audio storage: {storage.Name}")
                : HealthCheckResult.Unhealthy($"Audio storage ({storage.Name}) is not reachable");
        }
#pragma warning disable CA1031 // A health check reports failures instead of throwing.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return HealthCheckResult.Unhealthy($"Audio storage ({storage.Name}) failed", ex);
        }
    }
}
