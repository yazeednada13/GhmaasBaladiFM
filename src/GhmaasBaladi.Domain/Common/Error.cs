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
    /// <summary>Per-field messages for validation failures (field name → messages).</summary>
    public IReadOnlyDictionary<string, string[]>? Fields { get; init; }

    public static Error Validation(string code, string message) => new(code, message, ErrorKind.Validation);

    public static Error NotFound(string code, string message) => new(code, message, ErrorKind.NotFound);

    public static Error Conflict(string code, string message) => new(code, message, ErrorKind.Conflict);

    public static Error InvalidFields(IReadOnlyDictionary<string, string[]> fields) =>
        new("validation.failed", "One or more fields are invalid.", ErrorKind.Validation) { Fields = fields };
}
