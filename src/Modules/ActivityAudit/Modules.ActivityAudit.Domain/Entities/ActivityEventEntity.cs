using Modules.ActivityAudit.Domain.Abstractions;
using Modules.ActivityAudit.Domain.Enums;
using Modules.ActivityAudit.Domain.ValueObjects;

namespace Modules.ActivityAudit.Domain.Entities;

public sealed class ActivityEventEntity : IActivityAuditDomainEntity
{
    Guid IActivityAuditDomainEntity.Id => EventId;

    public long SequenceNumber { get; private set; }

    public Guid EventId { get; init; }

    public DateTime TimestampUtc { get; init; }

    public Guid ActorUserId { get; init; }

    public string ActorEmail { get; init; } = string.Empty;

    public string ActorRoleSnapshot { get; init; } = string.Empty;

    public string ClientIp { get; init; } = string.Empty;

    public string CorrelationId { get; init; } = string.Empty;

    public AuditCategory Category { get; init; }

    public AuditAction Action { get; init; }

    public string EntityType { get; init; } = string.Empty;

    public Guid EntityId { get; init; }

    public string EntityDisplayName { get; init; } = string.Empty;

    public string? Reason { get; init; }

    public List<AuditFieldDiff> BeforeAfterDiff { get; private set; } = [];

    public string PreviousRowHash { get; private set; } = string.Empty;

    public string CurrentRowHash { get; private set; } = string.Empty;

    private ActivityEventEntity()
    {
    }

    public static ActivityEventEntity Create(
        Guid eventId,
        DateTime timestampUtc,
        Guid actorUserId,
        string actorEmail,
        string actorRoleSnapshot,
        string clientIp,
        string correlationId,
        AuditCategory category,
        AuditAction action,
        string entityType,
        Guid entityId,
        string entityDisplayName,
        string? reason,
        IEnumerable<AuditFieldDiff> beforeAfterDiff,
        string previousRowHash,
        string currentRowHash)
    {
        var entity = new ActivityEventEntity
        {
            EventId = eventId,
            TimestampUtc = timestampUtc,
            ActorUserId = actorUserId,
            ActorEmail = actorEmail,
            ActorRoleSnapshot = actorRoleSnapshot,
            ClientIp = clientIp,
            CorrelationId = correlationId,
            Category = category,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            EntityDisplayName = entityDisplayName,
            Reason = reason,
            PreviousRowHash = previousRowHash,
            CurrentRowHash = currentRowHash,
        };

        entity.BeforeAfterDiff.AddRange(beforeAfterDiff);
        return entity;
    }
}
