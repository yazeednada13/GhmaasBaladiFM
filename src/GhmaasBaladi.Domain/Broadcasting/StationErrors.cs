using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Broadcasting;

public static class StationErrors
{
    public static readonly Error NameRequired =
        Error.Validation("station.name_required", "A station name is required.");

    public static readonly Error NameTooLong =
        Error.Validation("station.name_too_long", $"A station name can be at most {Station.NameMaxLength} characters.");

    public static readonly Error InvalidSlug = Error.Validation(
        "station.invalid_slug", "A station slug uses lowercase letters, digits and single hyphens (for example main).");

    public static Error UnknownTimeZone(string? id) =>
        Error.Validation("station.unknown_time_zone", $"'{id}' is not a known time zone.");
}
