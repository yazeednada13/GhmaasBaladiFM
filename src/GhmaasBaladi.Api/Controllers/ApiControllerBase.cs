using Microsoft.AspNetCore.Mvc;

namespace GhmaasBaladi.Api.Controllers;

[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>Who is acting, for the audit log.</summary>
    protected string Actor => User.Identity?.Name ?? "anonymous";
}
