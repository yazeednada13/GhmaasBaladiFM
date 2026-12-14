using System.Text.RegularExpressions;
using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Branches;

/// <summary>
/// A restaurant branch that listens to the broadcast. Branch devices identify themselves with the branch
/// <see cref="Code"/> so the admin dashboard can show which branches are online and how well they are in sync.
/// Playback itself never requires a branch: the public link works on any device.
/// </summary>
public sealed partial class Branch : Entity
{
    public const int NameMaxLength = 100;
    public const int CityMaxLength = 100;
    public const int OpeningHoursMaxLength = 60;

    private Branch(Guid id, string name, string? city, string code)
        : base(id)
    {
        Name = name;
        City = city;
        Code = code;
        IsActive = true;
    }

    private Branch() => Name = Code = string.Empty;

    public string Name { get; private set; }

    public string? City { get; private set; }

    /// <summary>Short, unique, URL-safe identifier, e.g. <c>AMM-MADINA</c>.</summary>
    public string Code { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>Opening hours as the restaurant writes them, e.g. <c>11 ص – 2/3 ص</c>. Shown to people, not used for scheduling.</summary>
    public string? OpeningHours { get; private set; }

    public static Result<Branch> Create(string name, string? city, string code)
    {
        if (ValidateDetails(name, city) is { } detailsError)
        {
            return detailsError;
        }

        if (NormalizeCode(code) is not { } normalizedCode)
        {
            return BranchErrors.InvalidCode;
        }

        return new Branch(NewId(), name.Trim(), NormalizeCity(city), normalizedCode);
    }

    public Result UpdateDetails(string name, string? city)
    {
        if (ValidateDetails(name, city) is { } error)
        {
            return error;
        }

        Name = name.Trim();
        City = NormalizeCity(city);
        return Result.Success();
    }

    public Result SetOpeningHours(string? hours)
    {
        if (hours is not null && hours.Trim().Length > OpeningHoursMaxLength)
        {
            return BranchErrors.OpeningHoursTooLong;
        }

        OpeningHours = string.IsNullOrWhiteSpace(hours) ? null : hours.Trim();
        return Result.Success();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>Upper-cases and validates a branch code; returns <c>null</c> when it is not valid.</summary>
    public static string? NormalizeCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var normalized = code.Trim().ToUpperInvariant();
        return CodePattern().IsMatch(normalized) ? normalized : null;
    }

    private static Error? ValidateDetails(string name, string? city)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return BranchErrors.NameRequired;
        }

        if (name.Trim().Length > NameMaxLength)
        {
            return BranchErrors.NameTooLong;
        }

        if (city is not null && city.Trim().Length > CityMaxLength)
        {
            return BranchErrors.CityTooLong;
        }

        return null;
    }

    private static string? NormalizeCity(string? city) => string.IsNullOrWhiteSpace(city) ? null : city.Trim();

    // 3–24 characters: letters, digits and single hyphens between them.
    [GeneratedRegex("^(?=.{3,24}$)[A-Z0-9]+(-[A-Z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();
}
