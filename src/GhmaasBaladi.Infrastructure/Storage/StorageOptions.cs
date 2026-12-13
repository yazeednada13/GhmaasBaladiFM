namespace GhmaasBaladi.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>
    /// <c>auto</c> (default: R2 when its settings are complete, otherwise local disk), <c>r2</c> (fail fast if
    /// incomplete) or <c>local</c>.
    /// </summary>
    public string Provider { get; set; } = "auto";

    public LocalStorageOptions Local { get; set; } = new();
}

public sealed class LocalStorageOptions
{
    /// <summary>Folder for audio files. Relative paths resolve against the app's content root.</summary>
    public string RootPath { get; set; } = "data/media";

    /// <summary>URL path the files are served from.</summary>
    public string RequestPath { get; set; } = "/media";
}
