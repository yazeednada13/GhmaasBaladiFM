using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Auditing;

/// <summary>A record of who changed what, kept for every admin action (publish, skip, uploads, edits).</summary>
public sealed class AuditEntry : Entity
{
    public const int ActionMaxLength = 64;
    public const int EntityTypeMaxLength = 64;

    private AuditEntry(
        Guid id,
        string actor,
        string action,
        string entityType,
        Guid? entityId,
        string? details,
        DateTimeOffset occurredAt)
        : base(id)
    {
        Actor = actor;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        Details = details;
        OccurredAt = occurredAt;
    }

    private AuditEntry() => Actor = Action = EntityType = string.Empty;

    /// <summary>The user name (email) of whoever acted, or <c>system</c>.</summary>
    public string Actor { get; private set; }

    /// <summary>A stable, dotted action name, e.g. <c>broadcast.publish</c>.</summary>
    public string Action { get; private set; }

    public string EntityType { get; private set; }

    public Guid? EntityId { get; private set; }

    /// <summary>Short human-readable context (never secrets).</summary>
    public string? Details { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public static AuditEntry Record(
        string actor,
        string action,
        string entityType,
        Guid? entityId,
        string? details,
        DateTimeOffset occurredAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actor);
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);

        return new AuditEntry(
            NewId(),
            actor,
            action[..Math.Min(action.Length, ActionMaxLength)],
            entityType[..Math.Min(entityType.Length, EntityTypeMaxLength)],
            entityId,
            details is { Length: > 1000 } ? details[..1000] : details,
            occurredAt);
    }
}
