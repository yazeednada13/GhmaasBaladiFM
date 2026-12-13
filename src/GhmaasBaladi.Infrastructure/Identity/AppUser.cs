using Microsoft.AspNetCore.Identity;

namespace GhmaasBaladi.Infrastructure.Identity;

public sealed class AppUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
}

public static class Roles
{
    /// <summary>Full control: content, broadcast, branches.</summary>
    public const string Admin = "Admin";

    /// <summary>Read-only access to the admin console (for reviewers).</summary>
    public const string Viewer = "Viewer";

    public static readonly IReadOnlyList<string> All = [Admin, Viewer];
}
