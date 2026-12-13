namespace GhmaasBaladi.Infrastructure.Seeding;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Apply EF migrations at startup (safe here: the app runs as a single instance).</summary>
    public bool RunMigrationsOnStartup { get; set; }
}

public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public SeedUser Admin { get; set; } = new();

    public SeedUser Viewer { get; set; } = new();

    public string StationName { get; set; } = "غماس بلدي FM";

    public string StationSlug { get; set; } = "main";

    public string TimeZoneId { get; set; } = "Asia/Amman";

    /// <summary>
    /// Keep the station open around the clock (the evaluation can happen at any hour). Applied at every startup, so
    /// set it to false to use <see cref="Opens"/>/<see cref="Closes"/> and the hours edited in the console.
    /// </summary>
    public bool AlwaysOpen { get; set; } = true;

    /// <summary>Daily opening time (local), HH:mm.</summary>
    public string Opens { get; set; } = "08:00";

    /// <summary>Daily closing time (local), HH:mm; 00:00 means midnight.</summary>
    public string Closes { get; set; } = "00:00";

    /// <summary>
    /// Folder with the bundled music library (<c>manifest.json</c> plus audio files). Relative paths resolve against
    /// the content root. Missing folder: nothing is seeded.
    /// </summary>
    public string LibraryPath { get; set; } = "seed-music";

    /// <summary>On a fresh database, build a playlist from the bundled library and put it on air.</summary>
    public bool PublishOnFirstRun { get; set; } = true;
}

/// <summary>A user created at startup if missing. Without a password nothing is created.</summary>
public sealed class SeedUser
{
    public string? Email { get; set; }

    public string? Password { get; set; }

    public string? DisplayName { get; set; }
}
