using GhmaasBaladi.Infrastructure.Persistence;
using Npgsql;

namespace GhmaasBaladi.Api.IntegrationTests;

public sealed class ConnectionStringTests
{
    [Fact]
    public void Neon_style_urls_are_converted()
    {
        var normalized = PostgresConnectionString.Normalize(
            "postgresql://app_user:p%40ss@ep-cool-name-123.eu-central-1.aws.neon.tech/ghmaas?sslmode=require&channel_binding=require");

        var builder = new NpgsqlConnectionStringBuilder(normalized);
        builder.Host.ShouldBe("ep-cool-name-123.eu-central-1.aws.neon.tech");
        builder.Port.ShouldBe(5432);
        builder.Database.ShouldBe("ghmaas");
        builder.Username.ShouldBe("app_user");
        builder.Password.ShouldBe("p@ss");
        builder.SslMode.ShouldBe(SslMode.Require);
        builder.ChannelBinding.ShouldBe(ChannelBinding.Require);
    }

    [Fact]
    public void Key_value_strings_pass_through() =>
        PostgresConnectionString.Normalize(" Host=db;Database=x ").ShouldBe("Host=db;Database=x");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_means_not_configured(string? value) => PostgresConnectionString.Normalize(value).ShouldBeNull();
}
