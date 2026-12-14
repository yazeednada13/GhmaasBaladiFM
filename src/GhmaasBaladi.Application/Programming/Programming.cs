using System.Globalization;
using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Domain.Common;
using Microsoft.Extensions.Options;

namespace GhmaasBaladi.Application.Programming;

/// <summary>
/// The day is split into dayparts, each with its own playlist (Fairuz in the morning, hjeeni and joubi in the
/// evening, …). The scheduler puts the right playlist on air when a daypart starts; the switch happens at the end
/// of the current song, so nothing is cut.
/// </summary>
public sealed class ProgrammingOptions
{
    public const string SectionName = "Programming";

    /// <summary>When false, nothing switches automatically and the broadcast stays on whatever an admin published.</summary>
    public bool Enabled { get; set; } = true;

    public string StationSlug { get; set; } = "main";

    /// <summary>In order of start time; the last slot runs until the first one starts the next day.</summary>
    public IReadOnlyList<DaypartSlot> Slots { get; set; } = DefaultSlots;

    /// <summary>
    /// The demo day. Until the licensed songs are added, each daypart plays a share of the bundled original music
    /// (by seed file name); an admin can replace the tracks of each daypart playlist at any time.
    /// </summary>
    public static readonly IReadOnlyList<DaypartSlot> DefaultSlots =
    [
        // 10:00 is the earliest opening (شارع مكة); the night daypart runs until then, past the last closing (6 ص).
        new("10:00", "فيروزيات الصبح", "1-fairuz", "أول ساعتين من الفتحة: فيروز مع أول صاج", ["saj-al-subh.mp3", "shams-al-aqaba.mp3"]),
        new("12:00", "نغمات", "2-naghamat", "عزف بلدي على العود والقانون", ["darb-al-batra.mp3", "amidat-jerash.mp3"]),
        new("15:00", "أغاني هادية", "3-hadia", "على مهل، مع غدا الناس", ["raml-wadi-rum.mp3", "layl-amman.mp3"]),
        new("19:00", "هجيني وجوبي", "4-hjeeni-joubi", "دبكة وهجيني لوقت الزحمة", ["amidat-jerash.mp3", "darb-al-batra.mp3", "saj-al-subh.mp3"]),
        new("23:00", "رايق", "5-rayeq", "آخر السهرة لحد الفجر، رجعنا رايقين", ["layl-amman.mp3", "raml-wadi-rum.mp3"]),
    ];

    /// <summary>The playlist that holds a daypart's songs (its name is the key, so admins see it in the console).</summary>
    public static string PlaylistName(DaypartSlot slot) => $"برنامج اليوم · {slot.Name}";
}

/// <param name="Folder">Songs dropped in <c>seed-music/dayparts/{Folder}</c> replace the bundled <paramref name="Tracks"/>.</param>
public sealed record DaypartSlot(string Start, string Name, string Folder, string Description, IReadOnlyList<string> Tracks)
{
    public TimeOnly StartTime => TimeOnly.ParseExact(Start, "HH:mm", CultureInfo.InvariantCulture);
}

public sealed record DaypartTrackDto(Guid Id, string Title, string? Artist, long DurationMs, Uri AudioUrl);

/// <summary>A daypart and the songs its playlist holds now, so anyone can listen to it before it is on air.</summary>
public sealed record DaypartDto(string Name, string Description, string Start, string End, bool IsCurrent, IReadOnlyList<DaypartTrackDto> Tracks);

public sealed record ProgrammingDto(string TimeZoneId, bool Enabled, int CurrentIndex, IReadOnlyList<DaypartDto> Slots);

/// <summary>Which daypart is on now, and the day's lineup for the players.</summary>
public sealed class ProgrammingService(
    IStationRepository stations,
    IPlaylistRepository playlists,
    ITrackRepository tracks,
    IAudioStorage storage,
    IOptions<ProgrammingOptions> options,
    TimeProvider clock)
{
    /// <summary>The slot running at local time <paramref name="local"/>: the last one that has started, wrapping past midnight.</summary>
    public static int CurrentIndex(IReadOnlyList<DaypartSlot> slots, TimeOnly local)
    {
        var index = slots.Count - 1;
        for (var i = 0; i < slots.Count; i++)
        {
            if (slots[i].StartTime <= local)
            {
                index = i;
            }
        }

        return index;
    }

    public static TimeOnly LocalTime(DateTimeOffset now, string timeZoneId) =>
        TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(timeZoneId)).DateTime);

    public async Task<Result<ProgrammingDto>> GetAsync(string slug, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var station = await stations.GetBySlugAsync(slug, now, cancellationToken);
        if (station is null)
        {
            return ApplicationErrors.StationNotFound;
        }

        var settings = options.Value;
        var slots = settings.Slots;
        var current = slots.Count == 0 ? -1 : CurrentIndex(slots, LocalTime(now, station.TimeZoneId));
        var byName = (await playlists.ListAsync(cancellationToken)).ToDictionary(p => p.Name);
        var playlistFor = slots.Select(s => byName.GetValueOrDefault(ProgrammingOptions.PlaylistName(s))).ToList();
        var trackIds = playlistFor.Where(p => p is not null).SelectMany(p => p!.Items.Select(i => i.TrackId)).Distinct().ToArray();
        var library = await tracks.GetManyAsync(trackIds, cancellationToken);

        var dtos = slots
            .Select((s, i) => new DaypartDto(
                s.Name,
                s.Description,
                s.Start,
                slots[(i + 1) % slots.Count].Start,
                i == current,
                [.. (playlistFor[i]?.Items ?? [])
                    .Where(item => library.ContainsKey(item.TrackId))
                    .Select(item => library[item.TrackId])
                    .Select(t => new DaypartTrackDto(t.Id, t.Title, t.Artist, (long)t.Duration.TotalMilliseconds, storage.GetPublicUrl(t.StorageKey)))]))
            .ToList();

        return new ProgrammingDto(station.TimeZoneId, settings.Enabled, current, dtos);
    }
}
