using GhmaasBaladi.Domain.Broadcasting;
using static GhmaasBaladi.Domain.Tests.TestData;

namespace GhmaasBaladi.Domain.Tests.Broadcasting;

public sealed class StationTests
{
    private static Station NewStation(OperatingSchedule? schedule = null) =>
        Station.Create("غماس بلدي FM", "main", Station.DefaultTimeZoneId, schedule ?? EightToMidnight).Value;

    private static Guid TrackAt(Station station, DateTimeOffset instant) =>
        station.StateAt(instant).Current!.TrackId;

    [Theory]
    [InlineData("", "main", "Asia/Amman", "station.name_required")]
    [InlineData("FM", "Main", "Asia/Amman", "station.invalid_slug")]
    [InlineData("FM", "main", "Mars/Olympus", "station.unknown_time_zone")]
    public void Create_validates_its_input(string name, string slug, string timeZone, string code) =>
        Station.Create(name, slug, timeZone, EightToMidnight).Error!.Code.ShouldBe(code);

    [Fact]
    public void Create_rejects_a_schedule_that_never_opens() =>
        Station.Create("FM", "main", "Asia/Amman", OperatingSchedule.Create([]).Value).Error.ShouldBe(BroadcastErrors.NeverOpen);

    [Fact]
    public void Before_anything_is_published_the_station_has_not_started()
    {
        var station = NewStation();

        station.StateAt(Monday(10)).Status.ShouldBe(BroadcastStatus.NotStarted);
        station.Skip(Monday(10)).Error.ShouldBe(BroadcastErrors.NothingOnAir);
        station.Pause(Monday(10)).Error.ShouldBe(BroadcastErrors.NothingOnAir);
    }

    [Fact]
    public void First_publish_goes_on_air_immediately()
    {
        var station = NewStation();
        var items = Items(60, 90);

        var program = station.Publish(items, sourcePlaylistId: null, Monday(10)).Value;

        program.AnchorUtc.ShouldBe(Monday(10));
        program.Sequence.ShouldBe(1);
        var state = station.StateAt(Monday(10, 0, 30));
        state.Status.ShouldBe(BroadcastStatus.OnAir);
        state.Current!.TrackId.ShouldBe(items[0].TrackId);
        state.ProgramId.ShouldBe(program.Id);
    }

    [Fact]
    public void Publishing_while_a_track_plays_waits_for_that_track_to_end()
    {
        var station = NewStation();
        var oldItems = Items(60, 90);
        var newItems = Items(30, 30);
        station.Publish(oldItems, null, Monday(10));

        var program = station.Publish(newItems, null, Monday(10, 1, 20)).Value; // 20 s into the 90 s track

        program.AnchorUtc.ShouldBe(Monday(10, 2, 30));
        TrackAt(station, Monday(10, 2, 29)).ShouldBe(oldItems[1].TrackId);
        TrackAt(station, Monday(10, 2, 30)).ShouldBe(newItems[0].TrackId);
    }

    [Fact]
    public void The_segment_list_switches_programs_exactly_at_the_boundary()
    {
        var station = NewStation();
        station.Publish(Items(60, 90), null, Monday(10));
        var program = station.Publish(Items(30, 30), null, Monday(10, 1, 20)).Value;

        var segments = station.Timeline.Segments(Monday(10, 1, 20), Monday(10, 4));

        segments.Select(s => s.Segment.StartsAt).ShouldBe([Monday(10, 1), Monday(10, 2, 30), Monday(10, 3), Monday(10, 3, 30)]);
        segments.Skip(1).ShouldAllBe(s => s.ProgramId == program.Id);
        for (var i = 1; i < segments.Count; i++)
        {
            segments[i].Segment.StartsAt.ShouldBe(segments[i - 1].Segment.EndsAt);
        }
    }

    [Fact]
    public void A_second_publish_before_the_boundary_replaces_the_pending_one()
    {
        var station = NewStation();
        station.Publish(Items(60, 90), null, Monday(10));
        station.Publish(Items(30), null, Monday(10, 0, 10));
        var latest = Items(45);

        var program = station.Publish(latest, null, Monday(10, 0, 20)).Value;

        station.Programs.Count.ShouldBe(2);
        program.AnchorUtc.ShouldBe(Monday(10, 1));
        TrackAt(station, Monday(10, 1)).ShouldBe(latest[0].TrackId);
    }

    [Fact]
    public void Publishing_while_closed_starts_from_the_first_track_at_the_next_opening()
    {
        var station = NewStation();
        var items = Items(60, 90);

        station.Publish(items, null, AmmanTime(2026, 12, 15, 2, 0));

        var state = station.StateAt(AmmanTime(2026, 12, 15, 3, 0));
        state.Status.ShouldBe(BroadcastStatus.Closed);
        state.NextOpening.ShouldBe(AmmanTime(2026, 12, 15, 8, 0));
        TrackAt(station, AmmanTime(2026, 12, 15, 8, 0)).ShouldBe(items[0].TrackId);
    }

    [Fact]
    public void Skip_moves_to_the_next_track_immediately()
    {
        var station = NewStation();
        var items = Items(60, 90, 45);
        station.Publish(items, null, Monday(10));

        var program = station.Skip(Monday(10, 0, 20)).Value;

        program.Reason.ShouldBe(ProgramChangeReason.Skip);
        var current = station.StateAt(Monday(10, 0, 20)).Current!;
        current.TrackId.ShouldBe(items[1].TrackId);
        current.StartsAt.ShouldBe(Monday(10, 0, 20));
        current.OffsetAtStart.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void Skipping_the_last_track_wraps_to_the_first()
    {
        var station = NewStation();
        var items = Items(60, 90);
        station.Publish(items, null, Monday(10));

        station.Skip(Monday(10, 1, 10));

        TrackAt(station, Monday(10, 1, 10)).ShouldBe(items[0].TrackId);
    }

    [Fact]
    public void Skip_with_a_pending_publish_starts_the_published_rotation_now()
    {
        var station = NewStation();
        station.Publish(Items(60, 90), null, Monday(10));
        var published = Items(30, 30);
        station.Publish(published, null, Monday(10, 0, 10));

        station.Skip(Monday(10, 0, 15));

        TrackAt(station, Monday(10, 0, 15)).ShouldBe(published[0].TrackId);
        station.Programs.ShouldNotContain(p => p.AnchorUtc > Monday(10, 0, 15));
    }

    [Fact]
    public void Pause_stops_the_broadcast_and_resume_continues_from_the_same_point()
    {
        var station = NewStation();
        var items = Items(60, 90);
        station.Publish(items, null, Monday(10));

        station.Pause(Monday(10, 1, 20)).IsSuccess.ShouldBeTrue(); // 20 s into track 2

        station.IsPaused.ShouldBeTrue();
        station.StateAt(Monday(10, 5)).Status.ShouldBe(BroadcastStatus.Paused);
        station.Timeline.Segments(Monday(10, 1, 20), Monday(11)).ShouldBeEmpty();

        station.Resume(Monday(10, 30)).IsSuccess.ShouldBeTrue();

        station.IsPaused.ShouldBeFalse();
        var current = station.StateAt(Monday(10, 30)).Current!;
        current.TrackId.ShouldBe(items[1].TrackId);
        current.OffsetAtStart.ShouldBe(Seconds(20));
    }

    [Fact]
    public void History_before_a_pause_is_preserved()
    {
        var station = NewStation();
        var items = Items(60, 90);
        station.Publish(items, null, Monday(10));
        station.Pause(Monday(10, 1, 20));
        station.Resume(Monday(10, 30));

        var history = station.Timeline.Segments(Monday(10), Monday(10, 31));

        history.Select(s => s.Segment.StartsAt).ShouldBe([Monday(10), Monday(10, 1), Monday(10, 30)]);
        history[1].Segment.EndsAt.ShouldBe(Monday(10, 1, 20)); // cut by the pause
    }

    [Fact]
    public void Pause_and_resume_are_guarded()
    {
        var station = NewStation();
        station.Publish(Items(60), null, Monday(10));

        station.Resume(Monday(10)).Error.ShouldBe(BroadcastErrors.NotPaused);
        station.Pause(Monday(10, 0, 5));
        station.Pause(Monday(10, 0, 6)).Error.ShouldBe(BroadcastErrors.AlreadyPaused);
        station.Skip(Monday(10, 0, 7)).Error.ShouldBe(BroadcastErrors.Paused);
    }

    [Fact]
    public void Publishing_while_paused_waits_for_resume_and_then_starts_from_the_first_track()
    {
        var station = NewStation();
        station.Publish(Items(60, 90), null, Monday(10));
        station.Pause(Monday(10, 0, 30));
        var published = Items(45, 45);

        station.Publish(published, null, Monday(10, 5));

        station.StateAt(Monday(10, 6)).Status.ShouldBe(BroadcastStatus.Paused);
        station.Resume(Monday(10, 10));
        var current = station.StateAt(Monday(10, 10)).Current!;
        current.TrackId.ShouldBe(published[0].TrackId);
        current.OffsetAtStart.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void Pausing_with_a_pending_publish_resumes_into_the_published_rotation()
    {
        var station = NewStation();
        station.Publish(Items(60, 90), null, Monday(10));
        var published = Items(45);
        station.Publish(published, null, Monday(10, 0, 10));

        station.Pause(Monday(10, 0, 20));
        station.Resume(Monday(10, 2));

        TrackAt(station, Monday(10, 2)).ShouldBe(published[0].TrackId);
    }

    [Fact]
    public void Changing_operating_hours_keeps_the_current_position()
    {
        var station = NewStation();
        var items = Items(600, 600);
        station.Publish(items, null, Monday(10));
        var before = station.Timeline.PositionAt(Monday(10, 15));

        station.UpdateSchedule(OperatingSchedule.AlwaysOpen, Monday(10, 15)).IsSuccess.ShouldBeTrue();

        station.Timeline.PositionAt(Monday(10, 15)).ShouldBe(before);
        station.Programs[^1].Reason.ShouldBe(ProgramChangeReason.ScheduleChange);
    }

    [Fact]
    public void Shorter_hours_do_not_rewrite_where_the_rotation_has_reached()
    {
        // Without re-anchoring, shrinking past open hours would jump the rotation backwards.
        var station = NewStation();
        var items = Items(300, 300, 300);
        station.Publish(items, null, Monday(8));
        var tuesdayNine = AmmanTime(2026, 12, 15, 9, 0);
        var expected = station.Timeline.PositionAt(tuesdayNine);

        station.UpdateSchedule(Daily(new TimeOnly(9, 0), new TimeOnly(17, 0)), tuesdayNine);

        station.Timeline.PositionAt(tuesdayNine).ShouldBe(expected);
        station.StateAt(AmmanTime(2026, 12, 15, 20, 0)).Status.ShouldBe(BroadcastStatus.Closed);
    }

    [Fact]
    public void A_pending_publish_moves_to_the_new_track_end_when_hours_change()
    {
        var station = NewStation();
        station.Publish(Items(600), null, Monday(23, 55));
        var published = Items(60);
        station.Publish(published, null, Monday(23, 56)); // waits for the track to end at 08:05 tomorrow

        station.UpdateSchedule(OperatingSchedule.AlwaysOpen, Monday(23, 57));

        TrackAt(station, Monday(23, 59, 59)).ShouldNotBe(published[0].TrackId);
        TrackAt(station, AmmanTime(2026, 12, 15, 0, 5)).ShouldBe(published[0].TrackId);
    }

    [Fact]
    public void Program_sequence_increases_with_every_change()
    {
        var station = NewStation();
        station.Publish(Items(60, 90), null, Monday(10));
        station.Skip(Monday(10, 0, 10));
        station.Pause(Monday(10, 0, 20));
        station.Resume(Monday(10, 1));

        station.Programs.Select(p => p.Sequence).ShouldBe([1, 2, 3]);
        station.Programs.Select(p => p.Reason).ShouldBe([ProgramChangeReason.Publish, ProgramChangeReason.Skip, ProgramChangeReason.Resume]);
    }
}
