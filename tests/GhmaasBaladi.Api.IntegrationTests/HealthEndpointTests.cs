using System.Net;

namespace GhmaasBaladi.Api.IntegrationTests;

public sealed class HealthEndpointTests(SpaHostFactory factory) : IClassFixture<SpaHostFactory>
{
    [Fact]
    public async Task Liveness_never_depends_on_the_database()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("Healthy");
    }

    [Fact]
    public async Task Readiness_reports_a_missing_database_as_unhealthy()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }
}
