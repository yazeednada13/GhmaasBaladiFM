using Npgsql;
using Testcontainers.PostgreSql;

namespace GhmaasBaladi.Api.IntegrationTests;

/// <summary>
/// One PostgreSQL server for the whole test run: the <c>GHMAAS_TEST_POSTGRES</c> connection string if set,
/// otherwise a Testcontainers container (needs Docker). Without either, database tests are skipped with the reason.
/// </summary>
internal static class TestDatabase
{
    public const string EnvironmentVariable = "GHMAAS_TEST_POSTGRES";

    private static readonly Lazy<Task<(string? ConnectionString, string? SkipReason)>> Server = new(StartAsync);

    /// <summary>A connection string to a fresh, uniquely named database (created by the app's migrations).</summary>
    public static async Task<(string? ConnectionString, string? SkipReason)> CreateDatabaseAsync()
    {
        var (server, skip) = await Server.Value;
        if (server is null)
        {
            return (null, skip);
        }

        var builder = new NpgsqlConnectionStringBuilder(server) { Database = $"ghmaas_test_{Guid.NewGuid():N}" };
        return (builder.ConnectionString, null);
    }

    private static async Task<(string?, string?)> StartAsync()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            return (fromEnvironment, null);
        }

        try
        {
            var container = new PostgreSqlBuilder("postgres:17-alpine").Build();
            await container.StartAsync();
            // Testcontainers' Ryuk sidecar removes the container when the test process exits.
            return (container.GetConnectionString(), null);
        }
#pragma warning disable CA1031 // Any failure to start Docker means "skip", with the reason shown.
        catch (Exception ex) when (Environment.GetEnvironmentVariable("CI") != "true")
#pragma warning restore CA1031
        {
            // In CI the database tests must run, never silently skip: the exception propagates there.
            return (null, $"No PostgreSQL for integration tests (set {EnvironmentVariable} or start Docker): {ex.GetType().Name}");
        }
    }
}
