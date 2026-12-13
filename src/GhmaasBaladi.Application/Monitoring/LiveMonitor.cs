using System.Collections.Concurrent;
using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Domain.Branches;

namespace GhmaasBaladi.Application.Monitoring;

/// <summary>A player's periodic report: what it is playing and how far it is from the broadcast position.</summary>
/// <param name="ClientId">Random id the player keeps in local storage (identifies the device, not the person).</param>
/// <param name="BranchCode">Set when the device was opened from a branch link (?branch=CODE).</param>
/// <param name="State">playing, buffering, waiting (needs a tap), closed, paused or offline.</param>
/// <param name="DriftMs">Measured playback position minus the expected position, in milliseconds.</param>
public sealed record Heartbeat(
    string ClientId,
    string? BranchCode,
    string State,
    Guid? TrackId,
    double? DriftMs,
    double? ClockOffsetMs,
    double? RoundTripMs);

public sealed record ListenerDto(
    string ClientId,
    string? BranchCode,
    string? BranchName,
    string State,
    Guid? TrackId,
    double? DriftMs,
    double? RoundTripMs,
    string? Device,
    DateTimeOffset LastSeen);

public sealed record DashboardDto(
    DateTimeOffset GeneratedAt,
    int ListenerCount,
    int InSyncCount,
    double? MedianAbsDriftMs,
    IReadOnlyList<ListenerDto> Listeners,
    IReadOnlyList<BranchStatusDto> Branches);

public sealed record BranchStatusDto(Guid Id, string Code, string Name, string? City, bool IsActive, bool IsOnline, int Devices);

/// <summary>
/// In-memory view of connected players. The service runs as a single instance (free tier), so memory is the right
/// store: heartbeats are frequent, short-lived and lose nothing important on restart.
/// </summary>
public sealed class LiveMonitor(TimeProvider clock)
{
    /// <summary>A device that has not reported for this long is considered gone.</summary>
    public static readonly TimeSpan Expiry = TimeSpan.FromSeconds(45);

    /// <summary>Drift below this is shown as "in sync".</summary>
    public const double InSyncThresholdMs = 250;

    public const int MaxListeners = 500;

    private readonly ConcurrentDictionary<string, (Heartbeat Beat, string? Device, DateTimeOffset At)> _listeners = new();

    public int Count => _listeners.Count;

    public void Record(Heartbeat heartbeat, string? device)
    {
        ArgumentNullException.ThrowIfNull(heartbeat);
        if (string.IsNullOrWhiteSpace(heartbeat.ClientId) || heartbeat.ClientId.Length > 64)
        {
            return;
        }

        Prune();
        if (_listeners.Count >= MaxListeners && !_listeners.ContainsKey(heartbeat.ClientId))
        {
            return;
        }

        var sanitized = heartbeat with
        {
            BranchCode = Branch.NormalizeCode(heartbeat.BranchCode),
            State = heartbeat.State is { Length: <= 16 } state ? state : "unknown",
        };
        _listeners[heartbeat.ClientId] = (sanitized, Truncate(device, 120), clock.GetUtcNow());
    }

    public void Remove(string clientId) => _listeners.TryRemove(clientId, out _);

    public async Task<DashboardDto> SnapshotAsync(IBranchRepository branches, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(branches);
        Prune();
        var allBranches = await branches.ListAsync(cancellationToken);
        var byCode = allBranches.ToDictionary(b => b.Code, StringComparer.Ordinal);

        var listeners = _listeners.Values
            .OrderBy(l => l.Beat.BranchCode ?? "~")
            .ThenBy(l => l.Beat.ClientId, StringComparer.Ordinal)
            .Select(l => new ListenerDto(
                l.Beat.ClientId,
                l.Beat.BranchCode,
                l.Beat.BranchCode is { } code && byCode.TryGetValue(code, out var branch) ? branch.Name : null,
                l.Beat.State,
                l.Beat.TrackId,
                l.Beat.DriftMs,
                l.Beat.RoundTripMs,
                l.Device,
                l.At))
            .ToList();

        var drifts = listeners
            .Where(l => l.State == "playing" && l.DriftMs is not null)
            .Select(l => Math.Abs(l.DriftMs!.Value))
            .Order()
            .ToArray();

        var branchStatus = allBranches
            .Select(b =>
            {
                var devices = listeners.Count(l => l.BranchCode == b.Code);
                return new BranchStatusDto(b.Id, b.Code, b.Name, b.City, b.IsActive, devices > 0, devices);
            })
            .ToList();

        return new DashboardDto(
            clock.GetUtcNow(),
            listeners.Count,
            drifts.Count(d => d <= InSyncThresholdMs),
            drifts.Length == 0 ? null : drifts[drifts.Length / 2],
            listeners,
            branchStatus);
    }

    private void Prune()
    {
        var cutoff = clock.GetUtcNow() - Expiry;
        foreach (var (key, value) in _listeners)
        {
            if (value.At < cutoff)
            {
                _listeners.TryRemove(key, out _);
            }
        }
    }

    private static string? Truncate(string? value, int max) =>
        value is null ? null : value.Length <= max ? value : value[..max];
}
