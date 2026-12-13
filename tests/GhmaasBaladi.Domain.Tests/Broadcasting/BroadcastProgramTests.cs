using GhmaasBaladi.Domain.Broadcasting;
using static GhmaasBaladi.Domain.Tests.TestData;

namespace GhmaasBaladi.Domain.Tests.Broadcasting;

public sealed class BroadcastProgramTests
{
    private static readonly DateTimeOffset Anchor = Monday(10);

    [Fact]
    public void Rejects_an_empty_program() =>
        BroadcastProgram.Create([], Anchor, ProgramPosition.Beginning, ProgramChangeReason.Publish, Anchor)
            .Error.ShouldBe(BroadcastErrors.EmptyProgram);

    [Fact]
    public void Rejects_items_without_a_positive_duration() =>
        BroadcastProgram.Create([new ProgramItem(Guid.CreateVersion7(), TimeSpan.Zero)], Anchor, ProgramPosition.Beginning, ProgramChangeReason.Publish, Anchor)
            .Error.ShouldBe(BroadcastErrors.InvalidItem);

    [Theory]
    [InlineData(2, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, 60)]
    [InlineData(0, -1)]
    public void Rejects_a_start_position_outside_the_program(int index, int offsetSeconds) =>
        BroadcastProgram.Create(Items(60, 60), Anchor, new ProgramPosition(index, Seconds(offsetSeconds)), ProgramChangeReason.Publish, Anchor)
            .Error.ShouldBe(BroadcastErrors.InvalidStartPosition);

    [Fact]
    public void Copies_the_items_so_later_changes_to_the_source_do_not_leak_in()
    {
        var items = Items(60, 90).ToList();
        var program = BroadcastProgram.Create(items, Anchor, ProgramPosition.Beginning, ProgramChangeReason.Publish, Anchor).Value;

        items.Clear();

        program.Items.Count.ShouldBe(2);
        program.CycleDuration.ShouldBe(Seconds(150));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(59.5, 0, 59.5)]
    [InlineData(60, 1, 0)] // exact boundary belongs to the next track
    [InlineData(149, 1, 89)]
    [InlineData(150, 0, 0)] // wraps around
    [InlineData(150 * 1000 + 75, 1, 15)] // many cycles later
    public void Locate_maps_air_time_to_track_and_offset(double elapsedSeconds, int index, double offsetSeconds)
    {
        var program = Program(Anchor, 60, 90);

        program.Locate(Seconds(elapsedSeconds)).ShouldBe(new ProgramPosition(index, Seconds(offsetSeconds)));
    }

    [Fact]
    public void Locate_counts_from_a_non_zero_start_position()
    {
        var program = Program(Anchor, new ProgramPosition(1, Seconds(80)), 60, 90, 30);

        program.Locate(TimeSpan.Zero).ShouldBe(new ProgramPosition(1, Seconds(80)));
        program.Locate(Seconds(10)).ShouldBe(new ProgramPosition(2, TimeSpan.Zero));
        program.Locate(Seconds(40)).ShouldBe(new ProgramPosition(0, TimeSpan.Zero));
    }

    [Fact]
    public void A_single_track_program_loops_that_track()
    {
        var program = Program(Anchor, 200);

        program.Locate(Seconds(450)).ShouldBe(new ProgramPosition(0, Seconds(50)));
        program.After(0).ShouldBe(ProgramPosition.Beginning);
    }

    [Fact]
    public void After_the_last_track_comes_the_first()
    {
        var program = Program(Anchor, 60, 90);

        program.After(0).ShouldBe(new ProgramPosition(1, TimeSpan.Zero));
        program.After(1).ShouldBe(ProgramPosition.Beginning);
    }

    [Fact]
    public void Reanchor_creates_a_new_program_with_the_same_rotation()
    {
        var program = Program(Anchor, 60, 90);
        var later = Anchor.AddHours(1);

        var moved = program.Reanchor(later, new ProgramPosition(1, Seconds(5)), ProgramChangeReason.Skip, later);

        moved.Id.ShouldNotBe(program.Id);
        moved.Items.ShouldBe(program.Items);
        moved.AnchorUtc.ShouldBe(later);
        moved.Start.ShouldBe(new ProgramPosition(1, Seconds(5)));
        moved.Reason.ShouldBe(ProgramChangeReason.Skip);
    }

    [Fact]
    public void Anchor_is_stored_in_utc()
    {
        var program = Program(Monday(10), 60);

        program.AnchorUtc.Offset.ShouldBe(TimeSpan.Zero);
        program.AnchorUtc.ShouldBe(Monday(10));
    }
}
