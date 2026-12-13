namespace GhmaasBaladi.Domain.Common;

/// <summary>The broad category of a failure, used by outer layers to choose a response (e.g. HTTP status).</summary>
public enum ErrorKind
{
    Validation,
    NotFound,
    Conflict,
}

/// <summary>
/// An expected business failure: a stable machine-readable <see cref="Code"/> plus a human-readable message.
/// Unexpected failures (bugs, infrastructure outages) are exceptions, not errors.
/// </summary>
public sealed record Error(string Code, string Message, ErrorKind Kind = ErrorKind.Validation)
{
    public static Error Validation(string code, string message) => new(code, message, ErrorKind.Validation);

    public static Error NotFound(string code, string message) => new(code, message, ErrorKind.NotFound);

    public static Error Conflict(string code, string message) => new(code, message, ErrorKind.Conflict);
}
