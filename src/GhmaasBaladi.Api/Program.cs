using System.Globalization;
using GhmaasBaladi.Api.Hosting;
using Serilog;

// Startup logger for failures before the host is built. A plain (non-reloadable) logger is used so
// several hosts in one process (integration tests) can each configure their own Serilog pipeline.
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, logger) => logger
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    builder.AddApiHosting();

    var app = builder.Build();

    app.UseApiHosting();
    await app.InitializeDatabaseAsync();

    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Ghmaas Baladi FM API terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

/// <summary>Entry point marker so integration tests can host the API with WebApplicationFactory.</summary>
public partial class Program;
