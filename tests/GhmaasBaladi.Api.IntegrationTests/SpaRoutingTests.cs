using System.Net;

namespace GhmaasBaladi.Api.IntegrationTests;

public sealed class SpaRoutingTests(SpaHostFactory factory) : IClassFixture<SpaHostFactory>
{
    [Theory]
    [InlineData("/")]
    [InlineData("/live")]
    [InlineData("/admin/playlists/42")]
    public async Task Client_side_routes_return_the_spa_shell(string path)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain(SpaHostFactory.ShellMarker);
    }

    [Theory]
    [InlineData("/api/v1/does-not-exist")]
    [InlineData("/hubs/unknown")]
    [InlineData("/health/unknown")]
    public async Task Unknown_server_routes_return_404_problem_details_instead_of_the_spa_shell(string path)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }
}
