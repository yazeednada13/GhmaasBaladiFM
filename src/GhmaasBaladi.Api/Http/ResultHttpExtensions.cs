using GhmaasBaladi.Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace GhmaasBaladi.Api.Http;

/// <summary>Turns application results into HTTP responses: values to 200/201, errors to RFC 9457 problem details.</summary>
internal static class ResultHttpExtensions
{
    public static IActionResult ToHttp<T>(this Result<T> result, ControllerBase controller, Func<T, IActionResult>? onSuccess = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(controller);
        return result.IsSuccess
            ? onSuccess?.Invoke(result.Value) ?? controller.Ok(result.Value)
            : controller.Problem(result.Error);
    }

    public static IActionResult ToHttp(this Result result, ControllerBase controller)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(controller);
        return result.IsSuccess ? controller.NoContent() : controller.Problem(result.Error);
    }

    public static IActionResult Problem(this ControllerBase controller, Error error)
    {
        var status = error.Kind switch
        {
            ErrorKind.NotFound => StatusCodes.Status404NotFound,
            ErrorKind.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest,
        };

        ProblemDetails problem = error.Fields is { } fields
            ? new ValidationProblemDetails(fields.ToDictionary(f => f.Key, f => f.Value))
            : new ProblemDetails();
        problem.Status = status;
        problem.Title = error.Message;
        problem.Extensions["code"] = error.Code;

        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }
}
