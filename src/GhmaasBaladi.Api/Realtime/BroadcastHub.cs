using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Application.Monitoring;
using Microsoft.AspNetCore.SignalR;

namespace GhmaasBaladi.Api.Realtime;

/// <summary>
/// Live channel for players. The server pushes <c>TimelineChanged</c> when an admin acts; players send heartbeats.
/// Playback never depends on this connection: players also poll and keep the prefetched schedule.
/// </summary>
public sealed class BroadcastHub(LiveMonitor monitor) : Hub
{
    public const string Path = "/hubs/broadcast";
    private const string ClientIdKey = "clientId";

    public static string GroupFor(string stationSlug) => $"station:{stationSlug}";

    public Task JoinStation(string stationSlug)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stationSlug);
        return Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(stationSlug[..Math.Min(stationSlug.Length, 64)]));
    }

    public void Heartbeat(Heartbeat heartbeat)
    {
        ArgumentNullException.ThrowIfNull(heartbeat);
        Context.Items[ClientIdKey] = heartbeat.ClientId;
        var userAgent = Context.GetHttpContext()?.Request.Headers.UserAgent.ToString();
        monitor.Record(heartbeat, userAgent);
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        if (Context.Items.TryGetValue(ClientIdKey, out var id) && id is string clientId)
        {
            monitor.Remove(clientId);
        }

        return base.OnDisconnectedAsync(exception);
    }
}

internal sealed class SignalRBroadcastNotifier(IHubContext<BroadcastHub> hub) : IBroadcastNotifier
{
    public Task TimelineChangedAsync(string stationSlug, TimelineChange change, CancellationToken cancellationToken) =>
        hub.Clients.Group(BroadcastHub.GroupFor(stationSlug)).SendAsync("TimelineChanged", change, cancellationToken);
}
