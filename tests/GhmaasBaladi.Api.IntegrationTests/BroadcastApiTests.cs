using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GhmaasBaladi.Domain.Tracks;

namespace GhmaasBaladi.Api.IntegrationTests;

/// <summary>End-to-end through HTTP, EF Core and PostgreSQL. Skipped (with the reason) when no database is available.</summary>
public sealed class BroadcastApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void RequireDatabase() => Assert.SkipWhen(factory.SkipReason is not null, factory.SkipReason ?? string.Empty);

    private async Task<Guid[]> SeedTracksAsync(params int[] seconds)
    {
        var ids = new List<Guid>();
        await factory.WithDbAsync(db =>
        {
            foreach (var s in seconds)
            {
                var track = Track.Create($"Track {s}", "Test", TimeSpan.FromSeconds(s), $"seed/{Guid.NewGuid()}.mp3", "audio/mpeg", 1000,
                    TrackLicense.Create("Original test tone", null).Value, DateTimeOffset.UtcNow, "test").Value;
                db.Tracks.Add(track);
                ids.Add(track.Id);
            }

            return Task.CompletedTask;
        });
        return [.. ids];
    }

    [Fact]
    public async Task Public_now_works_without_signing_in()
    {
        RequireDatabase();
        using var client = await factory.CreateClientAsync();

        using var response = await client.GetAsync("/api/v1/stations/main/now", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        body.GetProperty("status").GetString().ShouldBeOneOf("notStarted", "onAir", "paused");

        // The bundled library is on air at startup and its audio is downloadable.
        var audioUrl = body.GetProperty("current").GetProperty("track").GetProperty("audioUrl").GetString();
        using var audio = await client.GetAsync(audioUrl, Ct);
        audio.StatusCode.ShouldBe(HttpStatusCode.OK);
        audio.Content.Headers.ContentType!.MediaType.ShouldBe("audio/mpeg");
    }

    [Fact]
    public async Task The_day_programming_is_public()
    {
        RequireDatabase();
        using var client = await factory.CreateClientAsync();

        using var response = await client.GetAsync("/api/v1/stations/main/programming", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        json.RootElement.GetProperty("slots").GetArrayLength().ShouldBe(5);
        json.RootElement.GetProperty("currentIndex").GetInt32().ShouldBeInRange(0, 4);
    }

    [Fact]
    public async Task Admin_routes_need_a_sign_in_and_the_right_role()
    {
        RequireDatabase();
        using var anonymous = await factory.CreateClientAsync();
        using var viewer = await factory.CreateClientAsync(ApiFactory.ViewerEmail);

        // The console is viewable from a plain link; changes need an admin.
        (await anonymous.GetAsync("/api/v1/playlists", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await anonymous.PostAsJsonAsync("/api/v1/playlists", new { name = "x" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await viewer.GetAsync("/api/v1/playlists", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await viewer.PostAsJsonAsync("/api/v1/playlists", new { name = "x" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        (await anonymous.GetAsync("/api/v1/stations/main/broadcast/hours", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await anonymous.GetAsync("/api/v1/stations/main/broadcast/history", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await anonymous.GetAsync("/api/v1/dashboard/live", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await anonymous.PostAsync("/api/v1/stations/main/broadcast/skip", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await viewer.PostAsync("/api/v1/stations/main/broadcast/skip", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Wrong_passwords_are_rejected()
    {
        RequireDatabase();
        using var client = await factory.CreateClientAsync();

        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = ApiFactory.AdminEmail, password = "nope-nope-nope" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Unsafe_requests_without_the_csrf_header_are_refused()
    {
        RequireDatabase();
        using var client = await factory.CreateClientAsync(ApiFactory.AdminEmail);
        client.DefaultRequestHeaders.Remove("X-Requested-With");

        using var response = await client.PostAsJsonAsync("/api/v1/playlists", new { name = "x" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Validation_errors_come_back_as_problem_details_with_fields()
    {
        RequireDatabase();
        using var client = await factory.CreateClientAsync(ApiFactory.AdminEmail);

        using var response = await client.PostAsJsonAsync("/api/v1/playlists", new { name = "" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        body.GetProperty("errors").TryGetProperty("name", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Build_publish_and_listen_round_trip_through_postgres()
    {
        RequireDatabase();
        var tracks = await SeedTracksAsync(180, 240);
        using var admin = await factory.CreateClientAsync(ApiFactory.AdminEmail);

        var created = await (await admin.PostAsJsonAsync("/api/v1/playlists", new { name = "Round trip" }, Ct)).Content.ReadFromJsonAsync<JsonElement>(Ct);
        var playlistId = created.GetProperty("id").GetGuid();
        var version = created.GetProperty("version").GetUInt32();

        using var saved = await admin.PutAsJsonAsync($"/api/v1/playlists/{playlistId}/items", new { trackIds = tracks, version }, Ct);
        saved.StatusCode.ShouldBe(HttpStatusCode.OK);

        // The same stale version again must conflict (xmin optimistic concurrency).
        using var stale = await admin.PutAsJsonAsync($"/api/v1/playlists/{playlistId}/items", new { trackIds = tracks, version }, Ct);
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        using var published = await admin.PostAsJsonAsync("/api/v1/stations/main/broadcast/publish", new { playlistId }, Ct);
        published.StatusCode.ShouldBe(HttpStatusCode.OK);

        var now = await admin.GetFromJsonAsync<JsonElement>("/api/v1/stations/main/now", Ct);
        now.GetProperty("status").GetString().ShouldBe("onAir");
        now.GetProperty("segments").GetArrayLength().ShouldBeGreaterThan(0);

        var history = await admin.GetFromJsonAsync<JsonElement>("/api/v1/stations/main/broadcast/history", Ct);
        history.GetArrayLength().ShouldBeGreaterThan(0);

        var audit = await admin.GetFromJsonAsync<JsonElement>("/api/v1/dashboard/audit", Ct);
        audit.EnumerateArray().Select(a => a.GetProperty("action").GetString()).ShouldContain("broadcast.publish");
    }

    [Fact]
    public async Task Readiness_is_healthy_with_a_database()
    {
        RequireDatabase();
        using var client = factory.CreateClient();

        (await client.GetAsync("/health/ready", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
