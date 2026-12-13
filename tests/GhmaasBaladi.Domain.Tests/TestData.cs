using GhmaasBaladi.Domain.Broadcasting;

namespace GhmaasBaladi.Domain.Tests;

/// <summary>Shared builders. Amman has been permanently UTC+3 since 2022, so local times below use that offset.</summary>
internal static class TestData
{
    public static readonly TimeZoneInfo Amman = TimeZoneInfo.FindSystemTimeZoneById(Station.DefaultTimeZoneId);

    /// <summary>A time zone with daylight saving, for transition tests.</summary>
    public static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    private static readonly TimeSpan AmmanOffset = TimeSpan.FromHours(3);

    /// <summary>An Amman wall-clock instant. 2026-12-14 is a Monday.</summary>
    public static DateTimeOffset AmmanTime(int year, int month, int day, int hour, int minute = 0, int second = 0) =>
        new(year, month, day, hour, minute, second, AmmanOffset);

    public static DateTimeOffset Monday(int hour, int minute = 0, int second = 0) => AmmanTime(2026, 12, 14, hour, minute, second);

    public static ProgramItem Item(int seconds) => new(Guid.CreateVersion7(), TimeSpan.FromSeconds(seconds));

    public static ProgramItem[] Items(params int[] seconds) => [.. seconds.Select(Item)];

    public static BroadcastProgram Program(DateTimeOffset anchor, params int[] seconds) =>
        Program(anchor, ProgramPosition.Beginning, seconds);

    public static BroadcastProgram Program(DateTimeOffset anchor, ProgramPosition start, params int[] seconds) =>
        BroadcastProgram.Create(Items(seconds), anchor, start, ProgramChangeReason.Publish, anchor).Value;

    /// <summary>Every day of the week, same hours (closing earlier than opening means it runs past midnight).</summary>
    public static OperatingSchedule Daily(TimeOnly opens, TimeOnly closes) =>
        OperatingSchedule.Create(Enum.GetValues<DayOfWeek>().Select(d => new OperatingWindow(d, opens, closes))).Value;

    /// <summary>The demo default: 08:00 until midnight.</summary>
    public static OperatingSchedule EightToMidnight => Daily(new TimeOnly(8, 0), new TimeOnly(0, 0));

    public static TimeSpan Seconds(double value) => TimeSpan.FromSeconds(value);
}
