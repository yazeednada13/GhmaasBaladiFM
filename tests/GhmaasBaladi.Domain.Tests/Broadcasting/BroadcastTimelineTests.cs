using GhmaasBaladi.Domain.Broadcasting;
using static GhmaasBaladi.Domain.Tests.TestData;

namespace GhmaasBaladi.Domain.Tests.Broadcasting;

public sealed class BroadcastTimelineTests
{
    private static BroadcastTimeline AlwaysOn(BroadcastProgram program) => new(program, OperatingSchedule.AlwaysOpen, Amman);

    private static BroadcastTimeline Hours(BroadcastProgram program) => new(program, EightToMidnight, Amman);

    [Fact]
    public void Plays_the_first_track_from_the_start_at_the_anchor()
    {
        var program = Program(Monday(10), 60, 90);

        var segment = AlwaysOn(program).SegmentAt(Monday(10))!;

        segment.Index.ShouldBe(0);
        segment.TrackId.ShouldBe(program.Items[0].TrackId);
        segment.StartsAt.ShouldBe(Monday(10));
        segment.EndsAt.ShouldBe(Monday(10, 1));
        segment.OffsetAtStart.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void A_device_joining_mid_track_gets_the_track_already_playing_and_its_offset()
    {
        var timeline = AlwaysOn(Program(Monday(10), 60, 90));
        var joinedAt = Monday(10, 1, 30); // 30 s into the second track

        var segment = timeline.SegmentAt(joinedAt)!;

        segment.Index.ShouldBe(1);
        segment.StartsAt.ShouldBe(Monday(10, 1));
        segment.OffsetAt(joinedAt).ShouldBe(Seconds(30));
        timeline.PositionAt(joinedAt).ShouldBe(new ProgramPosition(1, Seconds(30)));
    }

    [Fact]
    public void Two_devices_asking_at_different_times_agree_on_the_same_schedule()
    {
        var timeline = AlwaysOn(Program(Monday(10), 60, 90, 45));

        var early = timeline.Segments(Monday(10, 0, 10), Monday(11));
        var late = timeline.Segments(Monday(10, 20, 0), Monday(11));

        // Every segment the late device sees is exactly one the early device also sees.
        late.ShouldAllBe(segment => early.Contains(segment));
    }

    [Fact]
    public void Segments_are_contiguous_while_open()
    {
        var timeline = AlwaysOn(Program(Monday(10), 61, 93, 47));

        var segments = timeline.Segments(Monday(10), Monday(14));

        segments.Count.ShouldBeGreaterThan(10);
        for (var i = 1; i < segments.Count; i++)
        {
            segments[i].StartsAt.ShouldBe(segments[i - 1].EndsAt);
            segments[i].Index.ShouldBe((segments[i - 1].Index + 1) % 3);
        }
    }

    [Fact]
    public void Nothing_plays_before_the_anchor()
    {
        var timeline = AlwaysOn(Program(Monday(10), 60));

        timeline.SegmentAt(Monday(9, 59)).ShouldBeNull();
        timeline.Segments(Monday(9), Monday(10)).ShouldBeEmpty();
        timeline.Segments(Monday(9), Monday(10, 0, 30)).ShouldHaveSingleItem().StartsAt.ShouldBe(Monday(10));
    }

    [Fact]
    public void Closing_time_cuts_the_track_and_it_resumes_at_the_same_point_next_morning()
    {
        // A 10-minute track starts at 23:55: five minutes tonight, the other five at 08:00 tomorrow.
        var program = Program(Monday(23, 55), 600, 60);
        var timeline = Hours(program);
        var tuesdayEight = AmmanTime(2026, 12, 15, 8, 0);

        var segments = timeline.Segments(Monday(23, 56), tuesdayEight.AddMinutes(6));

        segments.Count.ShouldBe(3);
        segments[0].ShouldBe(new ScheduledSegment(0, program.Items[0].TrackId, Monday(23, 55), AmmanTime(2026, 12, 15, 0, 0), TimeSpan.Zero, Seconds(600)));
        segments[1].ShouldBe(new ScheduledSegment(0, program.Items[0].TrackId, tuesdayEight, tuesdayEight.AddMinutes(5), TimeSpan.FromMinutes(5), Seconds(600)));
        segments[2].Index.ShouldBe(1);
        segments[2].StartsAt.ShouldBe(tuesdayEight.AddMinutes(5));
    }

    [Fact]
    public void While_closed_there_is_no_segment_but_the_resume_point_is_known()
    {
        var timeline = Hours(Program(Monday(23, 55), 600, 60));
        var night = AmmanTime(2026, 12, 15, 3, 0);

        timeline.IsOpen(night).ShouldBeFalse();
        timeline.SegmentAt(night).ShouldBeNull();
        timeline.PositionAt(night).ShouldBe(new ProgramPosition(0, TimeSpan.FromMinutes(5)));
        timeline.NextOpening(night).ShouldBe(AmmanTime(2026, 12, 15, 8, 0));
    }

    [Fact]
    public void A_device_joining_after_the_opening_sees_the_resumed_segment_start_at_the_opening()
    {
        var timeline = Hours(Program(Monday(23, 55), 600, 60));
        var joinedAt = AmmanTime(2026, 12, 15, 8, 2);

        var segment = timeline.SegmentAt(joinedAt)!;

        segment.StartsAt.ShouldBe(AmmanTime(2026, 12, 15, 8, 0));
        segment.OffsetAtStart.ShouldBe(TimeSpan.FromMinutes(5));
        segment.OffsetAt(joinedAt).ShouldBe(TimeSpan.FromMinutes(7));
    }

    [Fact]
    public void A_program_published_at_night_starts_at_the_next_opening()
    {
        var program = Program(AmmanTime(2026, 12, 15, 2, 0), 60);

        var first = Hours(program).Segments(AmmanTime(2026, 12, 15, 2, 0), AmmanTime(2026, 12, 15, 9, 0))[0];

        first.StartsAt.ShouldBe(AmmanTime(2026, 12, 15, 8, 0));
        first.OffsetAtStart.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void Current_track_end_counts_only_open_time()
    {
        var timeline = Hours(Program(Monday(23, 55), 600));

        timeline.CurrentTrackEnd(Monday(23, 56)).ShouldBe(AmmanTime(2026, 12, 15, 8, 5));
        timeline.CurrentTrackEnd(Monday(10)).ShouldBeNull(); // before the anchor nothing is playing: position is the start
    }

    [Fact]
    public void Rotation_continues_across_days_instead_of_restarting()
    {
        // 16 open hours a day, a 7-minute cycle: the next morning starts wherever the rotation stopped.
        var program = Program(Monday(8), 180, 240);
        var timeline = Hours(program);

        var position = timeline.PositionAt(AmmanTime(2026, 12, 15, 8, 0));

        // 16 h = 960 min = 137 cycles of 7 min + 1 min → 60 s into the first track.
        position.ShouldBe(new ProgramPosition(0, Seconds(60)));
    }

    [Fact]
    public void Max_count_limits_the_result()
    {
        var timeline = AlwaysOn(Program(Monday(10), 60));

        timeline.Segments(Monday(10), Monday(20), maxCount: 5).Count.ShouldBe(5);
    }

    [Fact]
    public void Offsets_always_fall_inside_the_track_and_match_the_segment_list()
    {
        // Property-style check over many instants, including closing times and day boundaries.
        var program = Program(Monday(9, 13, 7), 187, 241, 59, 305, 122);
        var timeline = Hours(program);
        var segments = timeline.Segments(Monday(9), Monday(9).AddDays(3));
        var random = new Random(20261214);

        for (var i = 0; i < 2_000; i++)
        {
            var instant = Monday(9).AddSeconds(random.NextDouble() * TimeSpan.FromDays(3).TotalSeconds);
            var segment = timeline.SegmentAt(instant);

            if (!timeline.IsOpen(instant) || instant < program.AnchorUtc)
            {
                segment.ShouldBeNull();
                continue;
            }

            segment.ShouldNotBeNull();
            var offset = segment.OffsetAt(instant);
            offset.ShouldBeGreaterThanOrEqualTo(TimeSpan.Zero);
            offset.ShouldBeLessThan(segment.TrackDuration);
            segments.ShouldContain(segment);
            timeline.PositionAt(instant).ShouldBe(new ProgramPosition(segment.Index, offset));
        }
    }

    [Fact]
    public void Total_scheduled_time_equals_open_time()
    {
        var program = Program(Monday(8), 187, 241, 59);
        var timeline = Hours(program);
        var to = Monday(8).AddDays(2);

        var scheduled = timeline.Segments(Monday(8), to).Sum(s => (s.EndsAt < to ? s.EndsAt : to).Ticks - s.StartsAt.Ticks);

        TimeSpan.FromTicks(scheduled).ShouldBe(EightToMidnight.OpenDurationBetween(Monday(8), to, Amman));
    }
}
