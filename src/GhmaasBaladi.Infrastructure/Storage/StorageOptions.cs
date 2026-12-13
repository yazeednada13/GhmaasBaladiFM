namespace GhmaasBaladi.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary><c>local</c> (development, or until R2 is configured) or <c>r2</c>.</summary>
    public string Provider { get; set; } = "local";

    public LocalStorageOptions Local { get; set; } = new();
}

public sealed class LocalStorageOptions
{
    /// <summary>Folder for audio files. Relative paths resolve against the app's content root.</summary>
    public string RootPath { get; set; } = "data/media";

    /// <summary>URL path the files are served from.</summary>
    public string RequestPath { get; set; } = "/media";
}
