namespace GhmaasBaladi.Application.Abstractions;

/// <summary>Where audio files live. Players download audio directly from <see cref="GetPublicUrl"/>.</summary>
public interface IAudioStorage
{
    /// <summary>Short name shown in diagnostics, e.g. <c>r2</c> or <c>local</c>.</summary>
    string Name { get; }

    Uri GetPublicUrl(string storageKey);

    Task UploadAsync(string storageKey, Stream content, string contentType, CancellationToken cancellationToken);

    Task DeleteAsync(string storageKey, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken);

    Task<bool> IsReachableAsync(CancellationToken cancellationToken);
}

/// <summary>Reads technical facts from an audio file (never trusts the client's claims).</summary>
public interface IAudioMetadataReader
{
    /// <returns><c>null</c> when the content is not a readable audio file of the claimed type.</returns>
    AudioMetadata? Read(Stream content, string contentType);
}

public sealed record AudioMetadata(TimeSpan Duration, string? Title, string? Artist, int? BitrateKbps);

/// <summary>Pushes live changes to connected players and dashboards.</summary>
public interface IBroadcastNotifier
{
    Task TimelineChangedAsync(string stationSlug, TimelineChange change, CancellationToken cancellationToken);
}

public sealed record TimelineChange(Guid ProgramId, string Reason, DateTimeOffset EffectiveAt);
