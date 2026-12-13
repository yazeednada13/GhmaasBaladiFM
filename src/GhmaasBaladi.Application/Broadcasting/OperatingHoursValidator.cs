using System.Globalization;
using FluentValidation;
using GhmaasBaladi.Domain.Broadcasting;

namespace GhmaasBaladi.Application.Broadcasting;

public sealed class OperatingHoursValidator : AbstractValidator<UpdateOperatingHoursRequest>
{
    public OperatingHoursValidator()
    {
        RuleFor(r => r.Windows)
            .NotNull()
            .NotEmpty().WithMessage("Open the station at least once a week.")
            .Must(w => w.Count <= OperatingSchedule.MaxWindows)
            .WithMessage($"At most {OperatingSchedule.MaxWindows} opening windows are allowed.");

        RuleForEach(r => r.Windows).ChildRules(window =>
        {
            window.RuleFor(w => w.Day).InclusiveBetween(0, 6).WithMessage("Day must be 0 (Sunday) to 6 (Saturday).");
            window.RuleFor(w => w.Opens).Must(BeATime).WithMessage("Use HH:mm, for example 08:00.");
            window.RuleFor(w => w.Closes).Must(BeATime).WithMessage("Use HH:mm, for example 23:30 (00:00 means midnight).");
        });
    }

    private static bool BeATime(string? value) =>
        value == "24:00"
        || TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}
