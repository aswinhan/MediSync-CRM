using MediatR;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.ActivityAudit.PublicApi.Contracts;
using Modules.IdentityAccess.PublicApi.Events;

namespace Modules.ActivityAudit.Features.EventHandlers;

/// <summary>
/// Records RBAC permission matrix mutations in the immutable audit trail.
/// Additional handlers for Practitioner, Organization, Documents, and Submissions
/// domain events should follow this same IAuditModuleApi integration pattern.
/// </summary>
public sealed class RolePermissionsChangedAuditHandler(
    IAuditModuleApi auditModuleApi) : INotificationHandler<RolePermissionsChangedEvent>
{
    public Task Handle(
        RolePermissionsChangedEvent notification,
        CancellationToken cancellationToken)
    {
        var request = new RecordAuditEventRequest(
            ActorUserId: Guid.Empty,
            ActorEmail: "system@medisync.local",
            ActorRoleSnapshot: "SystemEvent",
            ClientIp: "127.0.0.1",
            CorrelationId: notification.EventId.ToString("D"),
            Category: AuditCategoryCode.SecurityRbac,
            Action: AuditActionCode.RolePermissionUpdated,
            EntityType: "Role",
            EntityId: notification.RoleId,
            EntityDisplayName: notification.RoleName,
            Reason: $"Updated permission grants for role {notification.RoleName}",
            ExplicitDiffs:
            [
                new AuditFieldDiffDto(
                    "grantedPermissions",
                    "Granted Permissions",
                    "—",
                    string.Join(", ", notification.GrantedPermissions)),
                new AuditFieldDiffDto(
                    "affectedUserCount",
                    "Affected Users Evicted",
                    "0",
                    notification.AffectedUserIds.Count.ToString()),
            ]);

        return auditModuleApi.RecordEventAsync(request, cancellationToken);
    }
}
