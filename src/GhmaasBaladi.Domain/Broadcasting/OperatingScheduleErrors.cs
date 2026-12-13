using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Broadcasting;

public static class OperatingScheduleErrors
{
    public static readonly Error TooManyWindows = Error.Validation(
        "schedule.too_many_windows", $"A schedule can have at most {OperatingSchedule.MaxWindows} opening windows.");

    public static readonly Error OverlappingWindows = Error.Validation(
        "schedule.overlapping_windows", "Opening windows must not overlap.");
}
