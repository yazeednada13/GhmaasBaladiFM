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
        new("08:00", "فيروزيات الصبح", "أول ساعتين: صوت فيروز مع قهوة الصبح وأول صاج", ["saj-al-subh.mp3", "shams-al-aqaba.mp3"]),
        new("10:00", "نغمات", "عزف بلدي على العود والقانون", ["darb-al-batra.mp3", "amidat-jerash.mp3"]),
        new("13:00", "أغاني هادية", "على مهل، مع غدا الناس", ["raml-wadi-rum.mp3", "layl-amman.mp3"]),
        new("17:00", "هجيني وجوبي", "دبكة وهجيني لوقت الزحمة", ["amidat-jerash.mp3", "darb-al-batra.mp3", "saj-al-subh.mp3"]),
        new("21:00", "رايق", "آخر السهرة، رجعنا رايقين", ["layl-amman.mp3", "raml-wadi-rum.mp3"]),
    ];

    /// <summary>The playlist that holds a daypart's songs (its name is the key, so admins see it in the console).</summary>
    public static string PlaylistName(DaypartSlot slot) => $"برنامج اليوم · {slot.Name}";
}

public sealed record DaypartSlot(string Start, string Name, string Description, IReadOnlyList<string> Tracks)
{
    public TimeOnly StartTime => TimeOnly.ParseExact(Start, "HH:mm", CultureInfo.InvariantCulture);
}

public sealed record DaypartDto(string Name, string Description, string Start, string End, bool IsCurrent);

public sealed record ProgrammingDto(string TimeZoneId, bool Enabled, int CurrentIndex, IReadOnlyList<DaypartDto> Slots);

/// <summary>Which daypart is on now, and the day's lineup for the players.</summary>
public sealed class ProgrammingService(IStationRepository stations, IOptions<ProgrammingOptions> options, TimeProvider clock)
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
        var dtos = slots
            .Select((s, i) => new DaypartDto(s.Name, s.Description, s.Start, slots[(i + 1) % slots.Count].Start, i == current))
            .ToList();

        return new ProgrammingDto(station.TimeZoneId, settings.Enabled, current, dtos);
    }
}
