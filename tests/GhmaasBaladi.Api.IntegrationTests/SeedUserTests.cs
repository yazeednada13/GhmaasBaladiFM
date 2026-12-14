using System.Net;
using System.Net.Http.Json;
using GhmaasBaladi.Infrastructure.Identity;
using GhmaasBaladi.Infrastructure.Seeding;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace GhmaasBaladi.Api.IntegrationTests;

/// <summary>The admin set on the host (Render's environment) always works after a restart.</summary>
public sealed class SeedUserTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_restart_restores_the_configured_password_and_unlocks_the_account()
    {
        Assert.SkipWhen(factory.SkipReason is not null, factory.SkipReason ?? string.Empty);
        using var client = await factory.CreateClientAsync();

        // The password in the database drifted from the configuration, and the account got locked out.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var admin = await users.FindByEmailAsync(ApiFactory.AdminEmail) ?? throw new InvalidOperationException("no admin");
            await users.RemovePasswordAsync(admin);
            await users.AddPasswordAsync(admin, "Another-Password-456");
            await users.SetLockoutEndDateAsync(admin, DateTimeOffset.UtcNow.AddHours(1));
        }

        using (var refused = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.Password }, Ct))
        {
            refused.IsSuccessStatusCode.ShouldBeFalse();
        }

        // What happens at every start.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync(Ct);
        }

        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.Password }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
