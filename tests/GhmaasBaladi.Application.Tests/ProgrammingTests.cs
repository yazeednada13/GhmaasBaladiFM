using GhmaasBaladi.Application.Programming;
using Shouldly;

namespace GhmaasBaladi.Application.Tests;

public sealed class ProgrammingTests
{
    private static readonly IReadOnlyList<DaypartSlot> Slots = ProgrammingOptions.DefaultSlots;

    [Theory]
    [InlineData("10:00", 0)]
    [InlineData("11:59", 0)] // the first two hours after opening
    [InlineData("12:00", 1)]
    [InlineData("16:30", 2)]
    [InlineData("22:59", 3)]
    [InlineData("23:00", 4)]
    [InlineData("00:00", 4)] // the night daypart runs past midnight
    [InlineData("06:00", 4)]
    [InlineData("09:59", 4)]
    public void The_running_daypart_is_the_last_one_that_started(string local, int expected) =>
        ProgrammingService.CurrentIndex(Slots, TimeOnly.Parse(local, System.Globalization.CultureInfo.InvariantCulture)).ShouldBe(expected);

    [Fact]
    public void The_demo_day_starts_with_Fairuz_and_ends_rayeq()
    {
        Slots[0].Name.ShouldBe("فيروزيات الصبح");
        Slots[^1].Name.ShouldBe("رايق");
        Slots.Select(s => s.StartTime).ShouldBeInOrder();
    }
}
