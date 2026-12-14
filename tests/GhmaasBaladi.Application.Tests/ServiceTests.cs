using GhmaasBaladi.Application.Branches;
using GhmaasBaladi.Application.Broadcasting;
using GhmaasBaladi.Application.Monitoring;
using GhmaasBaladi.Application.Playlists;
using GhmaasBaladi.Domain.Branches;
using GhmaasBaladi.Domain.Broadcasting;
using GhmaasBaladi.Domain.Playlists;
using GhmaasBaladi.Domain.Tracks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace GhmaasBaladi.Application.Tests;

public sealed class BroadcastServiceTests
{
    // Monday 14 Dec 2026, 10:00 in Amman (UTC+3).
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 14, 7, 0, 0, TimeSpan.Zero));
    private readonly FakeStore _store = new();
    private readonly FakeNotifier _notifier = new();
    private readonly BroadcastService _service;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public BroadcastServiceTests()
    {
        var schedule = OperatingSchedule.Create(Enum.GetValues<DayOfWeek>()
            .Select(d => new OperatingWindow(d, new TimeOnly(8, 0), new TimeOnly(0, 0)))).Value;
        _store.Stations.Add(Station.Create("FM", "main", "Asia/Amman", schedule).Value);
        _service = new BroadcastService(
            _store, _store, _store, _store, _store, new FakeStorage(), _notifier,
            new OperatingHoursValidator(), _clock, NullLogger<BroadcastService>.Instance);
    }

    private Track AddTrack(string title, int seconds)
    {
        var license = TrackLicense.Create("Original", null).Value;
        var track = Track.Create(title, null, TimeSpan.FromSeconds(seconds), $"tracks/{Guid.NewGuid()}.mp3", "audio/mpeg", 1000, license, _clock.GetUtcNow(), "admin").Value;
        _store.Tracks[track.Id] = track;
        return track;
    }

    private Playlist AddPlaylist(params Track[] tracks)
    {
        var playlist = Playlist.Create("Morning", null, _clock.GetUtcNow()).Value;
        playlist.ReplaceItems([.. tracks.Select(t => t.Id)], _clock.GetUtcNow());
        _store.Playlists[playlist.Id] = playlist;
        return playlist;
    }

    [Fact]
    public async Task Now_reports_not_started_before_anything_is_published()
    {
        var now = (await _service.GetNowAsync("main", Ct)).Value;

        now.Status.ShouldBe("notStarted");
        now.Segments.ShouldBeEmpty();
        now.ServerTime.ShouldBe(_clock.GetUtcNow());
    }

    [Fact]
    public async Task Unknown_station_is_not_found() =>
        (await _service.GetNowAsync("nope", Ct)).Error.ShouldBe(ApplicationErrors.StationNotFound);

    [Fact]
    public async Task Publishing_puts_the_playlist_on_air_and_notifies_players()
    {
        var a = AddTrack("Dabke", 120);
        var b = AddTrack("Mawwal", 200);
        var playlist = AddPlaylist(a, b);

        var change = (await _service.PublishAsync("main", playlist.Id, "admin@test", Ct)).Value;

        change.Reason.ShouldBe("publish");
        change.EffectiveAt.ShouldBe(_clock.GetUtcNow());
        _store.Saves.ShouldBe(1);
        _store.Audit.ShouldHaveSingleItem().Action.ShouldBe("broadcast.publish");
        _notifier.Sent.ShouldHaveSingleItem().Slug.ShouldBe("main");

        _clock.Advance(TimeSpan.FromSeconds(150));
        var now = (await _service.GetNowAsync("main", Ct)).Value;
        now.Status.ShouldBe("onAir");
        now.Current!.Track.Title.ShouldBe("Mawwal");
        now.Current.Track.AudioUrl.ShouldBe(new Uri($"https://cdn.test/{b.StorageKey}"));
        now.Segments[0].StartsAt.ShouldBe(_clock.GetUtcNow().AddSeconds(-30));
        now.Segments.Count.ShouldBeGreaterThan(20); // two hours of a 320 s rotation
        now.ValidUntil.ShouldBe(_clock.GetUtcNow() + BroadcastService.Horizon);
    }

    [Fact]
    public async Task Empty_playlists_cannot_be_published()
    {
        var playlist = AddPlaylist();

        (await _service.PublishAsync("main", playlist.Id, "admin", Ct)).Error.ShouldBe(ApplicationErrors.EmptyPlaylist);
        _store.Saves.ShouldBe(0);
    }

    [Fact]
    public async Task Archived_tracks_block_publishing()
    {
        var track = AddTrack("Old song", 120);
        var playlist = AddPlaylist(track);
        track.Archive();

        var result = await _service.PublishAsync("main", playlist.Id, "admin", Ct);

        result.Error!.Code.ShouldBe("playlist.archived_tracks");
        result.Error.Message.ShouldContain("Old song");
    }

    [Fact]
    public async Task A_concurrent_change_is_reported_as_a_conflict()
    {
        var playlist = AddPlaylist(AddTrack("A", 60));
        _store.FailNextSave = true;

        (await _service.PublishAsync("main", playlist.Id, "admin", Ct)).Error.ShouldBe(ApplicationErrors.ConcurrentChange);
        _notifier.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_failed_push_does_not_fail_the_change()
    {
        var playlist = AddPlaylist(AddTrack("A", 60));
        _notifier.Fail = true;

        (await _service.PublishAsync("main", playlist.Id, "admin", Ct)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Skip_pause_and_resume_flow_through_the_station()
    {
        await _service.PublishAsync("main", AddPlaylist(AddTrack("A", 60), AddTrack("B", 60)).Id, "admin", Ct);
        _clock.Advance(TimeSpan.FromSeconds(10));

        (await _service.SkipAsync("main", "admin", Ct)).Value.Reason.ShouldBe("skip");
        (await _service.GetNowAsync("main", Ct)).Value.Current!.Track.Title.ShouldBe("B");

        (await _service.PauseAsync("main", "admin", Ct)).IsSuccess.ShouldBeTrue();
        (await _service.GetNowAsync("main", Ct)).Value.Status.ShouldBe("paused");
        (await _service.SkipAsync("main", "admin", Ct)).Error.ShouldBe(BroadcastErrors.Paused);

        _clock.Advance(TimeSpan.FromMinutes(5));
        (await _service.ResumeAsync("main", "admin", Ct)).Value.Reason.ShouldBe("resume");
        (await _service.GetNowAsync("main", Ct)).Value.Current!.Track.Title.ShouldBe("B");
    }

    [Fact]
    public async Task Invalid_hours_are_rejected_per_field()
    {
        var result = await _service.UpdateHoursAsync(
            "main", new UpdateOperatingHoursRequest([new OperatingWindowDto(9, "8am", "23:00")]), "admin", Ct);

        result.Error!.Fields.ShouldNotBeNull();
        result.Error.Fields.Keys.ShouldContain("windows[0].Day");
        result.Error.Fields.Keys.ShouldContain("windows[0].Opens");
    }

    [Fact]
    public async Task Hours_round_trip_with_midnight_as_00_00()
    {
        var windows = Enumerable.Range(0, 7).Select(d => new OperatingWindowDto(d, "09:30", "24:00")).ToArray();

        var hours = (await _service.UpdateHoursAsync("main", new UpdateOperatingHoursRequest(windows), "admin", Ct)).Value;

        hours.Windows.Count.ShouldBe(7);
        hours.Windows[0].ShouldBe(new OperatingWindowDto(0, "09:30", "00:00"));
        hours.TimeZoneId.ShouldBe("Asia/Amman");
    }

    [Fact]
    public async Task Overlapping_hours_are_rejected()
    {
        var windows = new[] { new OperatingWindowDto(1, "08:00", "02:00"), new OperatingWindowDto(2, "01:00", "05:00") };

        (await _service.UpdateHoursAsync("main", new UpdateOperatingHoursRequest(windows), "admin", Ct))
            .Error.ShouldBe(OperatingScheduleErrors.OverlappingWindows);
    }
}

public sealed class PlaylistServiceTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 14, 7, 0, 0, TimeSpan.Zero));
    private readonly FakeStore _store = new();
    private readonly PlaylistService _service;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public PlaylistServiceTests() =>
        _service = new PlaylistService(_store, _store, _store, _store, new SavePlaylistValidator(), _clock);

    private Guid AddTrack(string title)
    {
        var track = Track.Create(title, null, TimeSpan.FromMinutes(3), $"k/{Guid.NewGuid()}", "audio/mpeg", 1, TrackLicense.Create("x", null).Value, _clock.GetUtcNow(), "a").Value;
        _store.Tracks[track.Id] = track;
        return track.Id;
    }

    [Fact]
    public async Task Create_validates_the_name()
    {
        var result = await _service.CreateAsync(new SavePlaylistRequest("", null), "admin", Ct);

        result.Error!.Fields!.Keys.ShouldContain("name");
    }

    [Fact]
    public async Task Replacing_items_saves_the_order_and_reports_the_total()
    {
        var playlist = (await _service.CreateAsync(new SavePlaylistRequest("Mix", null), "admin", Ct)).Value;
        var a = AddTrack("A");
        var b = AddTrack("B");

        var saved = (await _service.ReplaceItemsAsync(playlist.Id, new ReplacePlaylistItemsRequest([b, a, b], playlist.Version), "admin", Ct)).Value;

        saved.Items.Select(i => i.Title).ShouldBe(["B", "A", "B"]);
        saved.TotalDurationMs.ShouldBe(9 * 60 * 1000);
        saved.Version.ShouldNotBe(playlist.Version);
    }

    [Fact]
    public async Task A_stale_version_is_a_conflict_so_edits_are_never_lost()
    {
        var playlist = (await _service.CreateAsync(new SavePlaylistRequest("Mix", null), "admin", Ct)).Value;
        _store.BumpVersion(playlist.Id); // another admin saved meanwhile

        var result = await _service.ReplaceItemsAsync(playlist.Id, new ReplacePlaylistItemsRequest([AddTrack("A")], playlist.Version), "admin", Ct);

        result.Error.ShouldBe(ApplicationErrors.ConcurrentChange);
    }

    [Fact]
    public async Task Unknown_tracks_are_rejected()
    {
        var playlist = (await _service.CreateAsync(new SavePlaylistRequest("Mix", null), "admin", Ct)).Value;

        var result = await _service.ReplaceItemsAsync(playlist.Id, new ReplacePlaylistItemsRequest([Guid.NewGuid()], playlist.Version), "admin", Ct);

        result.Error!.Code.ShouldBe("playlist.unknown_tracks");
    }
}

public sealed class BranchServiceTests
{
    private readonly FakeStore _store = new();
    private readonly BranchService _service;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public BranchServiceTests() =>
        _service = new BranchService(_store, _store, _store, new SaveBranchValidator(), TimeProvider.System);

    [Fact]
    public async Task Codes_must_be_unique()
    {
        await _service.CreateAsync(new SaveBranchRequest("Madina", "Amman", "amm-madina"), "admin", Ct);

        (await _service.CreateAsync(new SaveBranchRequest("Other", null, "AMM-MADINA"), "admin", Ct))
            .Error.ShouldBe(ApplicationErrors.BranchCodeTaken);
    }

    [Fact]
    public async Task Invalid_codes_are_rejected_with_a_field_error() =>
        (await _service.CreateAsync(new SaveBranchRequest("X", null, "a b"), "admin", Ct)).Error!.Fields!.Keys.ShouldContain("code");

    [Fact]
    public async Task Opening_hours_are_saved_and_can_be_changed()
    {
        var created = (await _service.CreateAsync(new SaveBranchRequest("طبربور", "عمّان", "TAB-01", true, "11 ص – 2 ص"), "admin", Ct)).Value;
        created.OpeningHours.ShouldBe("11 ص – 2 ص");

        var updated = await _service.UpdateAsync(created.Id, new SaveBranchRequest("طبربور", "عمّان", "TAB-01", true, "11 ص – 3 ص"), "admin", Ct);

        updated.Value.OpeningHours.ShouldBe("11 ص – 3 ص");
    }
}

public sealed class LiveMonitorTests
{
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.UnixEpoch.AddYears(56));
    private readonly FakeStore _store = new();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reports_listeners_drift_and_online_branches()
    {
        var branch = Branch.Create("Madina", "Amman", "AMM-MADINA").Value;
        _store.Branches[branch.Id] = branch;
        var monitor = new LiveMonitor(_clock);

        monitor.Record(new Heartbeat("a", "amm-madina", "playing", null, 40, 0, 50), "Safari");
        monitor.Record(new Heartbeat("b", null, "playing", null, -400, 0, 80), "Chrome");
        monitor.Record(new Heartbeat("c", null, "waiting", null, null, null, null), null);

        var snapshot = await monitor.SnapshotAsync(_store, Ct);

        snapshot.ListenerCount.ShouldBe(3);
        snapshot.InSyncCount.ShouldBe(1);
        snapshot.MedianAbsDriftMs.ShouldBe(400);
        snapshot.Listeners.Single(l => l.ClientId == "a").BranchName.ShouldBe("Madina");
        snapshot.Branches.ShouldHaveSingleItem().IsOnline.ShouldBeTrue();
    }

    [Fact]
    public async Task Silent_devices_expire()
    {
        var monitor = new LiveMonitor(_clock);
        monitor.Record(new Heartbeat("a", null, "playing", null, 0, 0, 10), null);

        _clock.Advance(LiveMonitor.Expiry + TimeSpan.FromSeconds(1));

        (await monitor.SnapshotAsync(_store, Ct)).ListenerCount.ShouldBe(0);
    }

    [Fact]
    public void Ignores_heartbeats_without_a_usable_client_id()
    {
        var monitor = new LiveMonitor(_clock);

        monitor.Record(new Heartbeat("", null, "playing", null, 0, 0, 0), null);
        monitor.Record(new Heartbeat(new string('x', 65), null, "playing", null, 0, 0, 0), null);

        monitor.Count.ShouldBe(0);
    }
}
