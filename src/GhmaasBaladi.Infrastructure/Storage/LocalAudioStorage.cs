using GhmaasBaladi.Application.Abstractions;

namespace GhmaasBaladi.Infrastructure.Storage;

/// <summary>
/// Stores audio on the local disk and serves it from the API itself. Used for development and as a fallback until
/// object storage is configured; on an ephemeral host (Render free) files vanish on restart.
/// </summary>
public sealed class LocalAudioStorage(string rootPath, string requestPath) : IAudioStorage
{
    public string Name => "local";

    public string RootPath { get; } = Path.GetFullPath(rootPath);

    public Uri GetPublicUrl(string storageKey) =>
        new($"{requestPath.TrimEnd('/')}/{Uri.EscapeDataString(storageKey).Replace("%2F", "/", StringComparison.Ordinal)}", UriKind.Relative);

    public async Task UploadAsync(string storageKey, Stream content, string contentType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var path = Resolve(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = File.Create(path);
        await content.CopyToAsync(file, cancellationToken);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = Resolve(storageKey);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken) =>
        Task.FromResult(File.Exists(Resolve(storageKey)));

    public Task<bool> IsReachableAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(RootPath);
        return Task.FromResult(true);
    }

    /// <summary>Maps a key to a path inside the root, refusing anything that would escape it.</summary>
    private string Resolve(string storageKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        var path = Path.GetFullPath(Path.Combine(RootPath, storageKey));
        if (!path.StartsWith(RootPath + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException("The storage key is outside the storage root.", nameof(storageKey));
        }

        return path;
    }
}
