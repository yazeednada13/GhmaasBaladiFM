using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Branches;

public static class BranchErrors
{
    public static readonly Error NameRequired =
        Error.Validation("branch.name_required", "A branch name is required.");

    public static readonly Error NameTooLong =
        Error.Validation("branch.name_too_long", $"A branch name can be at most {Branch.NameMaxLength} characters.");

    public static readonly Error OpeningHoursTooLong =
        Error.Validation("branch.opening_hours_too_long", $"Opening hours can be at most {Branch.OpeningHoursMaxLength} characters.");

    public static readonly Error CityTooLong =
        Error.Validation("branch.city_too_long", $"A city name can be at most {Branch.CityMaxLength} characters.");

    public static readonly Error InvalidCode = Error.Validation(
        "branch.invalid_code",
        "A branch code must be 3–24 characters of letters, digits and hyphens (for example AMM-MADINA).");
}
