using GhmaasBaladi.Application.Broadcasting;
using GhmaasBaladi.Application.Programming;
using GhmaasBaladi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GhmaasBaladi.Infrastructure.Programming;

/// <summary>
/// Puts each daypart's playlist on air when its time comes (checked every 30 s). It acts when the daypart changes,
/// and once at startup if the air does not match the daypart, so an admin's manual publish holds until the next
/// daypart. Publishing switches at the end of the current song, so every branch changes together without a cut.
/// </summary>
internal sealed partial class DaypartScheduler(
    IServiceScopeFactory scopes,
    IOptions<ProgrammingOptions> options,
    TimeProvider clock,
    ILogger<DaypartScheduler> logger) : BackgroundService
{
    public const string Actor = "برنامج اليوم";
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private int? _appliedSlot;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled || settings.Slots.Count == 0)
        {
            return;
        }

        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            try
            {
                await TickAsync(settings, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogTickFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task TickAsync(ProgrammingOptions settings, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var station = await db.Stations.AsNoTracking().FirstOrDefaultAsync(s => s.Slug == settings.StationSlug, cancellationToken);
        if (station is null)
        {
            return;
        }

        var index = ProgrammingService.CurrentIndex(settings.Slots, ProgrammingService.LocalTime(clock.GetUtcNow(), station.TimeZoneId));
        var slot = settings.Slots[index];
        var name = ProgrammingOptions.PlaylistName(slot);
        var playlist = await db.Playlists.AsNoTracking().FirstOrDefaultAsync(p => p.Name == name, cancellationToken);
        if (playlist is null)
        {
            if (index != _appliedSlot)
            {
                LogMissingPlaylist(logger, name);
            }

            _appliedSlot = index;
            return;
        }

        var latest = await db.BroadcastPrograms.AsNoTracking()
            .Where(p => EF.Property<Guid>(p, "StationId") == station.Id)
            .OrderByDescending(p => p.Sequence)
            .FirstOrDefaultAsync(cancellationToken);

        var onAirSource = latest?.SourcePlaylistId;
        var playlistTracks = playlist.Items.OrderBy(i => i.Position).Select(i => i.TrackId);
        var changedSongs = onAirSource == playlist.Id && latest is not null && !latest.Items.Select(i => i.TrackId).SequenceEqual(playlistTracks);

        // A new daypart, or the daypart's playlist was edited. Within the same daypart a manual publish of another
        // playlist is respected until the next daypart starts.
        var newDaypart = index != _appliedSlot && onAirSource != playlist.Id;
        if (newDaypart || changedSongs)
        {
            var playlistId = playlist.Id;
            var broadcast = scope.ServiceProvider.GetRequiredService<BroadcastService>();
            var published = await broadcast.PublishAsync(settings.StationSlug, playlistId, Actor, cancellationToken);
            if (published.IsFailure)
            {
                LogPublishFailed(logger, slot.Name, published.Error.Message);
                return;
            }

            LogSwitched(logger, slot.Name);
        }

        _appliedSlot = index;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Daypart '{Slot}' put on air (switches at the end of the current song)")]
    private static partial void LogSwitched(ILogger logger, string slot);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Daypart playlist '{Playlist}' does not exist; the broadcast stays as it is")]
    private static partial void LogMissingPlaylist(ILogger logger, string playlist);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not put daypart '{Slot}' on air: {Reason}")]
    private static partial void LogPublishFailed(ILogger logger, string slot, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Daypart scheduler tick failed")]
    private static partial void LogTickFailed(ILogger logger, Exception exception);
}
