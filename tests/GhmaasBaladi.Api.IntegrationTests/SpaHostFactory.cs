using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GhmaasBaladi.Api.IntegrationTests;

/// <summary>
/// Hosts the API with a temporary web root that contains a minimal SPA shell, mirroring the
/// production image where the built React app lives in wwwroot.
/// </summary>
public sealed class SpaHostFactory : WebApplicationFactory<Program>
{
    public const string ShellMarker = "<!-- ghmaas-spa-shell -->";

    private readonly string _webRoot = Directory.CreateTempSubdirectory("ghfm-webroot-").FullName;

    public SpaHostFactory()
    {
        File.WriteAllText(Path.Combine(_webRoot, "index.html"), $"<!doctype html><html>{ShellMarker}</html>");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseWebRoot(_webRoot);
        // No database: the shell and liveness must work even before one is configured.
        builder.UseSetting("ConnectionStrings:Database", string.Empty);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_webRoot))
        {
            Directory.Delete(_webRoot, recursive: true);
        }
    }
}
