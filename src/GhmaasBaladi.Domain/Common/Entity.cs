namespace GhmaasBaladi.Domain.Common;

/// <summary>Base for entities: identity-based equality.</summary>
public abstract class Entity : IEquatable<Entity>
{
    protected Entity(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("An entity id cannot be empty.", nameof(id));
        }

        Id = id;
    }

    /// <summary>For ORM materialization only.</summary>
    protected Entity()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Time-ordered ids (UUID v7) keep database indexes compact and inserts sequential.</summary>
    protected static Guid NewId() => Guid.CreateVersion7();

    public bool Equals(Entity? other) =>
        other is not null && other.GetType() == GetType() && other.Id == Id;

    public override bool Equals(object? obj) => obj is Entity other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
