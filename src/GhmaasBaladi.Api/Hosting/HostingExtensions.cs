using GhmaasBaladi.Api.Http;
using GhmaasBaladi.Api.Realtime;
using GhmaasBaladi.Application;
using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Infrastructure;
using GhmaasBaladi.Infrastructure.Persistence;
using GhmaasBaladi.Infrastructure.Seeding;
using GhmaasBaladi.Infrastructure.Storage;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.FileProviders;
using Scalar.AspNetCore;
using Serilog;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace GhmaasBaladi.Api.Hosting;

/// <summary>
/// Web host composition: proxy headers, problem details, security, API, real-time hub, health checks and SPA hosting.
/// </summary>
internal static partial class HostingExtensions
{
    public const string LivenessPath = "/health/live";
    public const string ReadinessPath = "/health/ready";
    private const string ReadyTag = "ready";

    public static WebApplicationBuilder AddApiHosting(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;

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
        services.AddHealthChecks();

        services.AddControllers(options => options.Filters.Add<RequireCsrfHeaderFilter>());
        services.AddSignalR(options => options.MaximumReceiveMessageSize = 8 * 1024);

        services.AddApplication();
        services.AddInfrastructure(builder.Configuration, builder.Environment);
        services.AddApiSecurity(builder.Environment);
        services.AddSingleton<IBroadcastNotifier, SignalRBroadcastNotifier>();

        return builder;
    }

    public static WebApplication UseApiHosting(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseForwardedHeaders();

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler();
            app.UseHsts();
        }

        app.UseStatusCodePages();
        app.Use(SecurityHeaders(app.Environment.IsDevelopment()));
        app.UseSerilogRequestLogging(options =>
        {
            // Keep the keep-alive pinger and player polling out of the request log.
            options.GetLevel = (context, _, ex) =>
                ex is null && (context.Request.Path.StartsWithSegments("/health", StringComparison.Ordinal)
                    || context.Request.Path.StartsWithSegments("/api/v1/time", StringComparison.Ordinal))
                    ? Serilog.Events.LogEventLevel.Verbose
                    : Serilog.Events.LogEventLevel.Information;
        });

        UseLocalMedia(app);

        // Routing explicitly after the media file server: otherwise endpoint routing runs first and the /media
        // catch-all 404 endpoint would win over real audio files.
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();

        app.MapOpenApi();
        if (app.Environment.IsDevelopment())
        {
            app.MapScalarApiReference();
        }

        // Liveness: the process is up. Never touches the database, so the pinger does not wake Neon.
        app.MapHealthChecks(LivenessPath, new HealthCheckOptions { Predicate = _ => false });
        // Readiness: dependencies (database, storage) are reachable.
        app.MapHealthChecks(ReadinessPath, new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) });

        app.MapControllers();
        app.MapHub<BroadcastHub>(BroadcastHub.Path);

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

    /// <summary>Migrates and seeds the database. Without a connection string the app still serves the SPA.</summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
        if (PostgresConnectionString.Normalize(app.Configuration.GetConnectionString("Database")) is null)
        {
            LogNoDatabase(logger);
            return;
        }

        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync(app.Lifetime.ApplicationStopping);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Keep serving: readiness reports the database as unhealthy and the next restart retries.
            LogInitFailed(logger, ex);
        }
    }

    /// <summary>Serves locally stored audio (development, or until object storage is configured).</summary>
    private static void UseLocalMedia(WebApplication app)
    {
        var storage = app.Services.GetRequiredService<LocalAudioStorage>();
        var requestPath = app.Configuration.GetSection(StorageOptions.SectionName).Get<StorageOptions>()?.Local.RequestPath ?? "/media";
        Directory.CreateDirectory(storage.RootPath);
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(storage.RootPath),
            RequestPath = requestPath,
            ServeUnknownFileTypes = false,
            // Keys are unique per upload, so a file never changes: cache it forever.
            OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable",
        });
    }

    /// <summary>
    /// Browser hardening. The CSP allows only this origin for scripts, plus HTTPS audio (the R2 bucket) and the
    /// same-host WebSocket. Inline style attributes are allowed for dynamic widths (progress bar). Development
    /// skips the CSP so the Scalar API explorer and Vite tooling work.
    /// </summary>
    private static Func<HttpContext, RequestDelegate, Task> SecurityHeaders(bool development) => (context, next) =>
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
        headers.XFrameOptions = "DENY";
        if (!development)
        {
            headers.ContentSecurityPolicy =
                "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; " +
                $"media-src 'self' https: data:; connect-src 'self' wss://{context.Request.Host}; font-src 'self'; " +
                "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
        }

        return next(context);
    };

    private static readonly string[] ServerRoutePrefixes = ["api", "hubs", "health", "openapi", "media"];

    [LoggerMessage(Level = LogLevel.Warning, Message = "No database connection string (ConnectionStrings__Database); the API will not work until one is set")]
    private static partial void LogNoDatabase(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Database initialization failed; the API is degraded until the database is reachable")]
    private static partial void LogInitFailed(ILogger logger, Exception exception);
}
