namespace GhmaasBaladi.Domain.Broadcasting;

/// <summary>
/// The branches' opening hours for one day of the week, in the station's local time.
/// <list type="bullet">
/// <item><c>Closes</c> later than <c>Opens</c>: same-day window (08:00–23:00).</item>
/// <item><c>Closes</c> earlier than <c>Opens</c>: the window runs past midnight into the next day (18:00–02:00).</item>
/// <item><c>Closes</c> equal to <c>Opens</c>: open for 24 hours from <c>Opens</c>.</item>
/// </list>
/// </summary>
public sealed record OperatingWindow(DayOfWeek Day, TimeOnly Opens, TimeOnly Closes)
{
    private static readonly TimeSpan FullDay = TimeSpan.FromDays(1);

    public TimeSpan Length => Closes > Opens
        ? Closes - Opens
        : FullDay - (Opens - Closes);

    /// <summary>Start of the window as minutes from Sunday 00:00, for overlap checks on the weekly cycle.</summary>
    internal int WeekStartMinute => ((int)Day * 24 * 60) + (Opens.Hour * 60) + Opens.Minute;
}
