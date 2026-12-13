using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Scalar.AspNetCore;
using Serilog;

namespace GhmaasBaladi.Api.Hosting;

/// <summary>
/// Cross-cutting web host configuration: proxy headers, problem details, OpenAPI,
/// health checks and SPA hosting. Feature registrations live in their own modules.
/// </summary>
internal static class HostingExtensions
{
    public const string LivenessPath = "/health/live";
    public const string ReadinessPath = "/health/ready";
    private const string ReadyTag = "ready";

    public static IServiceCollection AddApiHosting(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // Render terminates TLS at its proxy; trust the forwarded scheme/IP so redirects, cookies and
        // HSTS behave correctly. The proxy address is not fixed, so known networks are cleared.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        services.AddProblemDetails();
        services.AddOpenApi();

        // Readiness checks (database, storage) are registered by their modules with the "ready" tag.
        services.AddHealthChecks();

        return services;
    }

    public static WebApplication UseApiHosting(this WebApplication app)
    {
        app.UseForwardedHeaders();

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler();
            app.UseHsts();
        }

        app.UseStatusCodePages();
        app.UseSerilogRequestLogging(options =>
        {
            // Keep the keep-alive pinger out of the request log.
            options.GetLevel = (context, _, ex) =>
                ex is null && context.Request.Path.StartsWithSegments("/health", StringComparison.Ordinal)
                    ? Serilog.Events.LogEventLevel.Verbose
                    : Serilog.Events.LogEventLevel.Information;
        });

        app.MapOpenApi();
        if (app.Environment.IsDevelopment())
        {
            app.MapScalarApiReference();
        }

        // Liveness: the process is up. Never touches the database, so the pinger does not wake Neon.
        app.MapHealthChecks(LivenessPath, new HealthCheckOptions { Predicate = _ => false });
        // Readiness: dependencies (database, storage) are reachable.
        app.MapHealthChecks(ReadinessPath, new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) });

        // The React SPA is built into wwwroot at image build time (fingerprinted, pre-compressed).
        app.MapStaticAssets();

        // Unknown server routes must return 404 (ProblemDetails), never the SPA shell. These catch-alls have
        // the lowest route precedence, so every concrete endpoint under the same prefix still wins.
        foreach (var prefix in ServerRoutePrefixes)
        {
            app.Map($"/{prefix}/{{**rest}}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound))
                .ExcludeFromDescription();
        }

        // Everything else is a client-side route of the SPA.
        app.MapFallbackToFile("index.html");

        return app;
    }

    private static readonly string[] ServerRoutePrefixes = ["api", "hubs", "health", "openapi"];
}
