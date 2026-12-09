namespace Modules.ActivityAudit.Domain.Enums;

public enum AuditAction
{
    Created = 0,
    DraftCheckpoint = 1,
    Updated = 2,
    StatusChanged = 3,
    SoftDeleted = 4,
    DocumentUploaded = 5,
    DocumentReplaced = 6,
    DocumentPreviewed = 7,
    PullExecuted = 8,
    PushQueued = 9,
    PushSucceeded = 10,
    PushFailed = 11,
    LoginSucceeded = 12,
    LoginFailed = 13,
    RolePermissionUpdated = 14,
    UserStatusChanged = 15,
    UserRegistered = 16,
    UserRoleChanged = 17,
    DocumentArchived = 18,
    SalesforceSettingsUpdated = 19,
    ServiceCatalogSynced = 20,
}
