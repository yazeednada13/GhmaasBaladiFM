using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Playlists;

/// <summary>
/// An editable, ordered list of tracks. Editing a playlist never changes what is on air: it only reaches the
/// branches once it is published, which snapshots it into a broadcast program.
/// </summary>
public sealed class Playlist : Entity
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 500;
    public const int MaxItems = 500;

    private readonly List<PlaylistItem> _items = [];

    private Playlist(Guid id, string name, string? description, DateTimeOffset createdAt)
        : base(id)
    {
        Name = name;
        Description = description;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    private Playlist() => Name = string.Empty;

    public string Name { get; private set; }

    public string? Description { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Items in play order (positions are contiguous, starting at 0).</summary>
    public IReadOnlyList<PlaylistItem> Items => _items;

    public static Result<Playlist> Create(string name, string? description, DateTimeOffset now)
    {
        if (ValidateDetails(name, description) is { } error)
        {
            return error;
        }

        return new Playlist(NewId(), name.Trim(), NormalizeDescription(description), now);
    }

    public Result UpdateDetails(string name, string? description, DateTimeOffset now)
    {
        if (ValidateDetails(name, description) is { } error)
        {
            return error;
        }

        Name = name.Trim();
        Description = NormalizeDescription(description);
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>
    /// Replaces the whole ordered list in one operation (the admin UI sends the full order after a drag-and-drop).
    /// The same track may appear more than once. Whether each track exists and is active is checked by the caller,
    /// which has access to the library.
    /// </summary>
    public Result ReplaceItems(IReadOnlyList<Guid> trackIds, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(trackIds);

        if (trackIds.Count > MaxItems)
        {
            return PlaylistErrors.TooManyItems;
        }

        if (trackIds.Contains(Guid.Empty))
        {
            return PlaylistErrors.InvalidTrackId;
        }

        _items.Clear();
        _items.AddRange(trackIds.Select((trackId, position) => new PlaylistItem(position, trackId)));
        UpdatedAt = now;
        return Result.Success();
    }

    private static Error? ValidateDetails(string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return PlaylistErrors.NameRequired;
        }

        if (name.Trim().Length > NameMaxLength)
        {
            return PlaylistErrors.NameTooLong;
        }

        if (description is not null && description.Trim().Length > DescriptionMaxLength)
        {
            return PlaylistErrors.DescriptionTooLong;
        }

        return null;
    }

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}

/// <summary>A track at a position in a playlist.</summary>
public sealed record PlaylistItem(int Position, Guid TrackId);
