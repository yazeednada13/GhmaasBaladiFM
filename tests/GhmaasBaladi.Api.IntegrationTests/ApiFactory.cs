using System.Net.Http.Json;
using GhmaasBaladi.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GhmaasBaladi.Api.IntegrationTests;

/// <summary>The real API against a real PostgreSQL database, migrated and seeded on startup like production.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@ghmaas.test";
    public const string ViewerEmail = "viewer@ghmaas.test";
    public const string Password = "Test-Password-123";

    private readonly string _mediaRoot = Directory.CreateTempSubdirectory("ghfm-media-").FullName;
    private string? _connectionString;

    public string? SkipReason { get; private set; }

    public async ValueTask InitializeAsync() => (_connectionString, SkipReason) = await TestDatabase.CreateDatabaseAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Database", _connectionString ?? string.Empty);
        builder.UseSetting("Database:RunMigrationsOnStartup", "true");
        builder.UseSetting("Seed:Admin:Email", AdminEmail);
        builder.UseSetting("Seed:Admin:Password", Password);
        builder.UseSetting("Seed:Viewer:Email", ViewerEmail);
        builder.UseSetting("Seed:Viewer:Password", Password);
        builder.UseSetting("Seed:Opens", "00:00");
        builder.UseSetting("Seed:Closes", "00:00"); // open around the clock, so tests do not depend on the time of day
        builder.UseSetting("Storage:Local:RootPath", _mediaRoot);
        builder.UseSetting("Programming:Enabled", "false"); // tests control the broadcast themselves
    }

    /// <summary>A client that sends the CSRF header, optionally signed in.</summary>
    public async Task<HttpClient> CreateClientAsync(string? email = null)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        client.DefaultRequestHeaders.Add("X-Requested-With", "ghmaas");
        if (email is not null)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
            response.EnsureSuccessStatusCode();
        }

        return client;
    }

    public async Task WithDbAsync(Func<AppDbContext, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await action(db);
        await db.SaveChangesAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (Directory.Exists(_mediaRoot))
        {
            Directory.Delete(_mediaRoot, recursive: true);
        }
    }
}
