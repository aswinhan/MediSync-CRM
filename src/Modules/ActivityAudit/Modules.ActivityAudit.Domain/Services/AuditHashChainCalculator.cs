using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Modules.ActivityAudit.Domain.Entities;
using Modules.ActivityAudit.Domain.Enums;
using Modules.ActivityAudit.Domain.ValueObjects;

namespace Modules.ActivityAudit.Domain.Services;

public static class AuditHashChainCalculator
{
    public static readonly string GenesisHash = new('0', 64);

    public static string ComputeRowHash(
        string previousRowHash,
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
        IReadOnlyList<AuditFieldDiff>? beforeAfterDiff)
    {
        var normalizedDiffs = (beforeAfterDiff ?? [])
            .Select(diffItem => new AuditFieldDiff
            {
                FieldPath = diffItem.FieldPath,
                FieldLabel = diffItem.FieldLabel,
                BeforeValue = diffItem.BeforeValue,
                AfterValue = diffItem.AfterValue,
            })
            .ToArray();

        var canonicalDiffJson = JsonSerializer.Serialize(normalizedDiffs);
        var utcTimestamp = DateTime.SpecifyKind(timestampUtc, DateTimeKind.Utc);
        var formattedTimestamp = utcTimestamp.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ", CultureInfo.InvariantCulture);

        var canonicalPayload = string.Join(
            '|',
            previousRowHash,
            eventId.ToString("D", CultureInfo.InvariantCulture),
            formattedTimestamp,
            actorUserId.ToString("D", CultureInfo.InvariantCulture),
            actorEmail,
            actorRoleSnapshot,
            clientIp,
            correlationId,
            category.ToString(),
            action.ToString(),
            entityType,
            entityId.ToString("D", CultureInfo.InvariantCulture),
            entityDisplayName,
            reason ?? string.Empty,
            canonicalDiffJson);

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonicalPayload));
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    public static string ComputeEntityHash(ActivityEventEntity activityEvent) =>
        ComputeRowHash(
            activityEvent.PreviousRowHash,
            activityEvent.EventId,
            activityEvent.TimestampUtc,
            activityEvent.ActorUserId,
            activityEvent.ActorEmail,
            activityEvent.ActorRoleSnapshot,
            activityEvent.ClientIp,
            activityEvent.CorrelationId,
            activityEvent.Category,
            activityEvent.Action,
            activityEvent.EntityType,
            activityEvent.EntityId,
            activityEvent.EntityDisplayName,
            activityEvent.Reason,
            activityEvent.BeforeAfterDiff);
}
