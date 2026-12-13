using GhmaasBaladi.Domain.Broadcasting;
using static GhmaasBaladi.Domain.Tests.TestData;

namespace GhmaasBaladi.Domain.Tests.Broadcasting;

public sealed class OperatingScheduleTests
{
    private static readonly TimeOnly Eight = new(8, 0);
    private static readonly TimeOnly Midnight = new(0, 0);

    [Fact]
    public void Same_day_window_is_open_only_inside_its_hours()
    {
        var schedule = Daily(Eight, new TimeOnly(23, 0));

        schedule.IsOpen(Monday(7, 59, 59), Amman).ShouldBeFalse();
        schedule.IsOpen(Monday(8), Amman).ShouldBeTrue();
        schedule.IsOpen(Monday(22, 59, 59), Amman).ShouldBeTrue();
        schedule.IsOpen(Monday(23), Amman).ShouldBeFalse();
    }

    [Fact]
    public void Closing_at_midnight_means_open_until_the_end_of_the_day()
    {
        var schedule = EightToMidnight;

        schedule.IsOpen(Monday(23, 59, 59), Amman).ShouldBeTrue();
        schedule.IsOpen(AmmanTime(2026, 12, 15, 0, 0), Amman).ShouldBeFalse();
        schedule.OpenDurationBetween(Monday(0), AmmanTime(2026, 12, 15, 0, 0), Amman).ShouldBe(TimeSpan.FromHours(16));
    }

    [Fact]
    public void Overnight_window_runs_into_the_next_day()
    {
        var schedule = OperatingSchedule.Create([new OperatingWindow(DayOfWeek.Monday, new TimeOnly(18, 0), new TimeOnly(2, 0))]).Value;

        schedule.IsOpen(Monday(17, 59), Amman).ShouldBeFalse();
        schedule.IsOpen(AmmanTime(2026, 12, 15, 1, 30), Amman).ShouldBeTrue(); // Tuesday 01:30
        schedule.IsOpen(AmmanTime(2026, 12, 15, 2, 0), Amman).ShouldBeFalse();
    }

    [Fact]
    public void Equal_open_and_close_times_mean_twenty_four_hours()
    {
        var window = new OperatingWindow(DayOfWeek.Monday, Eight, Eight);

        window.Length.ShouldBe(TimeSpan.FromHours(24));
    }

    [Fact]
    public void Always_open_is_one_continuous_period()
    {
        var intervals = OperatingSchedule.AlwaysOpen.OpenIntervals(Monday(10), Monday(10).AddDays(3), Amman).ToList();

        intervals.Count.ShouldBe(1);
        intervals[0].Duration.ShouldBe(TimeSpan.FromDays(3));
    }

    [Fact]
    public void Open_duration_counts_only_open_hours()
    {
        // Monday 20:00 → Tuesday 10:00: four hours on Monday night, two on Tuesday morning.
        var open = EightToMidnight.OpenDurationBetween(Monday(20), AmmanTime(2026, 12, 15, 10, 0), Amman);

        open.ShouldBe(TimeSpan.FromHours(6));
    }

    [Fact]
    public void Next_opening_is_now_while_open_and_the_next_morning_once_closed()
    {
        EightToMidnight.NextOpening(Monday(9), Amman).ShouldBe(Monday(9));
        EightToMidnight.NextOpening(Monday(3), Amman).ShouldBe(Monday(8));
        EightToMidnight.NextOpening(AmmanTime(2026, 12, 15, 0, 30), Amman).ShouldBe(AmmanTime(2026, 12, 15, 8, 0));
    }

    [Fact]
    public void Next_opening_skips_closed_days()
    {
        var weekdaysOnly = OperatingSchedule.Create(
            [new OperatingWindow(DayOfWeek.Monday, Eight, Midnight), new OperatingWindow(DayOfWeek.Wednesday, Eight, Midnight)]).Value;

        // Tuesday morning → Wednesday 08:00.
        weekdaysOnly.NextOpening(AmmanTime(2026, 12, 15, 9, 0), Amman).ShouldBe(AmmanTime(2026, 12, 16, 8, 0));
    }

    [Fact]
    public void Advance_open_time_continues_across_closing_time()
    {
        // 30 minutes of air time starting at 23:50 → 10 minutes tonight, 20 tomorrow morning.
        var end = EightToMidnight.AdvanceOpenTime(Monday(23, 50), TimeSpan.FromMinutes(30), Amman);

        end.ShouldBe(AmmanTime(2026, 12, 15, 8, 20));
    }

    [Fact]
    public void Advance_open_time_is_null_for_a_schedule_that_never_opens()
    {
        var never = OperatingSchedule.Create([]).Value;

        never.AdvanceOpenTime(Monday(10), TimeSpan.FromMinutes(1), Amman).ShouldBeNull();
        never.NextOpening(Monday(10), Amman).ShouldBeNull();
    }

    [Fact]
    public void Rejects_overlapping_windows()
    {
        var result = OperatingSchedule.Create(
        [
            new OperatingWindow(DayOfWeek.Monday, new TimeOnly(18, 0), new TimeOnly(2, 0)), // until Tuesday 02:00
            new OperatingWindow(DayOfWeek.Tuesday, new TimeOnly(1, 0), new TimeOnly(5, 0)),
        ]);

        result.Error.ShouldBe(OperatingScheduleErrors.OverlappingWindows);
    }

    [Fact]
    public void Rejects_overlap_across_the_end_of_the_week()
    {
        var result = OperatingSchedule.Create(
        [
            new OperatingWindow(DayOfWeek.Saturday, new TimeOnly(20, 0), new TimeOnly(4, 0)), // until Sunday 04:00
            new OperatingWindow(DayOfWeek.Sunday, new TimeOnly(3, 0), new TimeOnly(6, 0)),
        ]);

        result.Error.ShouldBe(OperatingScheduleErrors.OverlappingWindows);
    }

    [Fact]
    public void Back_to_back_windows_merge_into_one_open_period()
    {
        var schedule = OperatingSchedule.Create(
        [
            new OperatingWindow(DayOfWeek.Monday, Eight, new TimeOnly(12, 0)),
            new OperatingWindow(DayOfWeek.Monday, new TimeOnly(12, 0), new TimeOnly(16, 0)),
        ]).Value;

        var intervals = schedule.OpenIntervals(Monday(0), Monday(23), Amman).ToList();

        intervals.ShouldHaveSingleItem().Duration.ShouldBe(TimeSpan.FromHours(8));
    }

    [Fact]
    public void Daylight_saving_spring_forward_shortens_the_night()
    {
        // Berlin skips 02:00–03:00 on 29 March 2026: a 01:00–05:00 window is only three real hours long.
        var schedule = OperatingSchedule.Create([new OperatingWindow(DayOfWeek.Sunday, new TimeOnly(1, 0), new TimeOnly(5, 0))]).Value;
        var from = new DateTimeOffset(2026, 3, 29, 0, 0, 0, TimeSpan.FromHours(1));

        var open = schedule.OpenDurationBetween(from, from.AddDays(1), Berlin);

        open.ShouldBe(TimeSpan.FromHours(3));
    }

    [Fact]
    public void Daylight_saving_fall_back_lengthens_the_night()
    {
        // Berlin repeats 02:00–03:00 on 25 October 2026: a 01:00–05:00 window lasts five real hours.
        var schedule = OperatingSchedule.Create([new OperatingWindow(DayOfWeek.Sunday, new TimeOnly(1, 0), new TimeOnly(5, 0))]).Value;
        var from = new DateTimeOffset(2026, 10, 25, 0, 0, 0, TimeSpan.FromHours(2));

        var open = schedule.OpenDurationBetween(from, from.AddDays(1), Berlin);

        open.ShouldBe(TimeSpan.FromHours(5));
    }
}
