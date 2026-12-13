using System.Threading.RateLimiting;
using GhmaasBaladi.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GhmaasBaladi.Api.Http;

internal static class Policies
{
    /// <summary>Change content or the broadcast.</summary>
    public const string Admin = "Admin";

    /// <summary>
    /// Read the admin console. Open to everyone, so the console can be shared as a plain link (no account needed);
    /// every change still requires <see cref="Admin"/>.
    /// </summary>
    public const string Console = "Console";

    public const string LoginRateLimit = "login";
    public const string PublicRateLimit = "public";
}

internal static class SecurityExtensions
{
    public const string CsrfHeader = "X-Requested-With";
    public const string CsrfHeaderValue = "ghmaas";

    public static IServiceCollection AddApiSecurity(this IServiceCollection services, IHostEnvironment environment)
    {
        services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddCookie(IdentityConstants.ApplicationScheme, options =>
            {
                options.Cookie.Name = "ghmaas.auth";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = environment.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
                options.ExpireTimeSpan = TimeSpan.FromHours(12);
                options.SlidingExpiration = true;

                // An API answers with status codes, never redirects to a login page.
                options.Events = new CookieAuthenticationEvents
                {
                    OnRedirectToLogin = context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return Task.CompletedTask;
                    },
                    OnRedirectToAccessDenied = context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        return Task.CompletedTask;
                    },
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Admin, policy => policy.RequireRole(Roles.Admin))
            .AddPolicy(Policies.Console, policy => policy.RequireAssertion(_ => true));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Policies.LoginRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                ClientKey(context),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(5) }));
            options.AddPolicy(Policies.PublicRateLimit, context => RateLimitPartition.GetTokenBucketLimiter(
                ClientKey(context),
                _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = 60,
                    TokensPerPeriod = 30,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(10),
                    QueueLimit = 0,
                }));
        });

        return services;
    }

    private static string ClientKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}

/// <summary>
/// CSRF defence for cookie-authenticated state changes: every unsafe request must carry a custom header. Browsers
/// cannot add custom headers to cross-site form posts, and cross-origin scripts would need a CORS preflight, which
/// this API never grants. Combined with SameSite=Strict cookies this closes the CSRF vector without tokens.
/// </summary>
internal sealed class RequireCsrfHeaderFilter : IAsyncActionFilter
{
    public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) && !HttpMethods.IsOptions(request.Method)
            && request.Headers[SecurityExtensions.CsrfHeader] != SecurityExtensions.CsrfHeaderValue)
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = $"Missing the {SecurityExtensions.CsrfHeader} header.",
            })
            { StatusCode = StatusCodes.Status400BadRequest };
            return Task.CompletedTask;
        }

        return next();
    }
}
