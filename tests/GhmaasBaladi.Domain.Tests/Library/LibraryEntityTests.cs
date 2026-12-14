using GhmaasBaladi.Domain.Common;
using GhmaasBaladi.Domain.Branches;
using GhmaasBaladi.Domain.Playlists;
using GhmaasBaladi.Domain.Tracks;

namespace GhmaasBaladi.Domain.Tests.Library;

public sealed class TrackTests
{
    private static readonly DateTimeOffset Now = TestData.Monday(10);
    private static readonly TrackLicense License = TrackLicense.Create("Pixabay Content License", "https://pixabay.com/service/license-summary/").Value;

    private static Result<Track> Create(
        string title = "  دبكة الفجر ",
        string? artist = " فرقة البلد ",
        int seconds = 180,
        string contentType = "audio/MPEG",
        long size = 1_000_000) =>
        Track.Create(title, artist, TimeSpan.FromSeconds(seconds), "tracks/abc.mp3", contentType, size, License, Now, "admin");

    [Fact]
    public void Creates_an_active_track_with_trimmed_details()
    {
        var track = Create().Value;

        track.Title.ShouldBe("دبكة الفجر");
        track.Artist.ShouldBe("فرقة البلد");
        track.ContentType.ShouldBe("audio/mpeg");
        track.IsActive.ShouldBeTrue();
        track.Id.ShouldNotBe(Guid.Empty);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_a_missing_title(string title) =>
        Create(title: title).Error.ShouldBe(TrackErrors.TitleRequired);

    [Fact]
    public void Rejects_a_title_that_is_too_long() =>
        Create(title: new string('x', Track.TitleMaxLength + 1)).Error.ShouldBe(TrackErrors.TitleTooLong);

    [Theory]
    [InlineData(4)]
    [InlineData(30 * 60 + 1)]
    public void Rejects_durations_outside_the_allowed_range(int seconds) =>
        Create(seconds: seconds).Error.ShouldBe(TrackErrors.InvalidDuration);

    [Fact]
    public void Rejects_unsupported_audio_formats() =>
        Create(contentType: "audio/x-ms-wma").Error!.Code.ShouldBe("track.unsupported_content_type");

    [Fact]
    public void Rejects_an_empty_file() => Create(size: 0).Error.ShouldBe(TrackErrors.EmptyFile);

    [Fact]
    public void Blank_artist_becomes_null() => Create(artist: "  ").Value.Artist.ShouldBeNull();

    [Fact]
    public void Archive_and_restore_toggle_availability()
    {
        var track = Create().Value;

        track.Archive();
        track.IsActive.ShouldBeFalse();

        track.Restore();
        track.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void Update_details_validates_like_create()
    {
        var track = Create().Value;

        track.UpdateDetails("", null, License).Error.ShouldBe(TrackErrors.TitleRequired);
        track.Title.ShouldBe("دبكة الفجر");

        track.UpdateDetails("New", null, License).IsSuccess.ShouldBeTrue();
        track.Title.ShouldBe("New");
        track.Artist.ShouldBeNull();
    }

    [Theory]
    [InlineData("ftp://example.com/license")]
    [InlineData("not a url")]
    [InlineData("/relative")]
    public void License_url_must_be_absolute_http(string url) =>
        TrackLicense.Create("Source", url).Error.ShouldBe(TrackErrors.InvalidLicenseUrl);

    [Fact]
    public void License_requires_a_source() =>
        TrackLicense.Create(" ", null).Error.ShouldBe(TrackErrors.LicenseRequired);

    [Fact]
    public void License_url_is_optional() =>
        TrackLicense.Create("Own recording", null).Value.Url.ShouldBeNull();
}

public sealed class PlaylistTests
{
    private static readonly DateTimeOffset Now = TestData.Monday(10);

    [Fact]
    public void Creates_an_empty_playlist()
    {
        var playlist = Playlist.Create(" الصبحية ", null, Now).Value;

        playlist.Name.ShouldBe("الصبحية");
        playlist.Items.ShouldBeEmpty();
        playlist.UpdatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Rejects_a_missing_name() =>
        Playlist.Create("", null, Now).Error.ShouldBe(PlaylistErrors.NameRequired);

    [Fact]
    public void Replace_items_sets_contiguous_positions_and_allows_repeats()
    {
        var playlist = Playlist.Create("Mix", null, Now).Value;
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        var later = Now.AddMinutes(5);

        playlist.ReplaceItems([a, b, a], later).IsSuccess.ShouldBeTrue();

        playlist.Items.Select(i => (i.Position, i.TrackId)).ShouldBe([(0, a), (1, b), (2, a)]);
        playlist.UpdatedAt.ShouldBe(later);
    }

    [Fact]
    public void Replace_items_rejects_empty_ids_and_keeps_the_old_order()
    {
        var playlist = Playlist.Create("Mix", null, Now).Value;
        var a = Guid.CreateVersion7();
        playlist.ReplaceItems([a], Now);

        playlist.ReplaceItems([a, Guid.Empty], Now).Error.ShouldBe(PlaylistErrors.InvalidTrackId);

        playlist.Items.Count.ShouldBe(1);
    }

    [Fact]
    public void Replace_items_enforces_the_size_limit()
    {
        var playlist = Playlist.Create("Mix", null, Now).Value;
        var ids = Enumerable.Range(0, Playlist.MaxItems + 1).Select(_ => Guid.CreateVersion7()).ToArray();

        playlist.ReplaceItems(ids, Now).Error.ShouldBe(PlaylistErrors.TooManyItems);
    }
}

public sealed class BranchTests
{
    [Theory]
    [InlineData("amm-madina", "AMM-MADINA")]
    [InlineData(" irbid1 ", "IRBID1")]
    public void Codes_are_normalized_to_upper_case(string code, string expected) =>
        Branch.Create("Branch", "Amman", code).Value.Code.ShouldBe(expected);

    [Theory]
    [InlineData("ab")]
    [InlineData("AMM--X")]
    [InlineData("-AMM")]
    [InlineData("AMM MADINA")]
    [InlineData("عمان")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXY")]
    public void Rejects_invalid_codes(string code) =>
        Branch.Create("Branch", null, code).Error.ShouldBe(BranchErrors.InvalidCode);

    [Fact]
    public void New_branches_are_active_and_can_be_deactivated()
    {
        var branch = Branch.Create("شارع المدينة", "عمّان", "AMM-MADINA").Value;
        branch.IsActive.ShouldBeTrue();

        branch.Deactivate();

        branch.IsActive.ShouldBeFalse();
    }

    [Fact]
    public void Opening_hours_are_trimmed_cleared_and_limited()
    {
        var branch = Branch.Create("طبربور", "عمّان", "TAB-01").Value;

        branch.SetOpeningHours("  11 ص – 2/3 ص ").IsSuccess.ShouldBeTrue();
        branch.OpeningHours.ShouldBe("11 ص – 2/3 ص");

        branch.SetOpeningHours(new string('x', Branch.OpeningHoursMaxLength + 1)).Error.ShouldBe(BranchErrors.OpeningHoursTooLong);
        branch.OpeningHours.ShouldBe("11 ص – 2/3 ص");

        branch.SetOpeningHours(" ").IsSuccess.ShouldBeTrue();
        branch.OpeningHours.ShouldBeNull();
    }
}
