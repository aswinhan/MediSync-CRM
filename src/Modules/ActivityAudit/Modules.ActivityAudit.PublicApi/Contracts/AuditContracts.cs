namespace Modules.ActivityAudit.PublicApi.Contracts;

public enum AuditCategoryCode
{
    ProfileLifecycle = 0,
    DocumentCustody = 1,
    SalesforceIntegration = 2,
    SecurityRbac = 3,
}

public enum AuditActionCode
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
}

public sealed record AuditFieldDiffDto(
    string FieldPath,
    string FieldLabel,
    string BeforeValue,
    string AfterValue);

public sealed record RecordAuditEventRequest(
    Guid ActorUserId,
    string ActorEmail,
    string ActorRoleSnapshot,
    string ClientIp,
    string CorrelationId,
    AuditCategoryCode Category,
    AuditActionCode Action,
    string EntityType,
    Guid EntityId,
    string EntityDisplayName,
    string? Reason,
    string? PreviousSnapshotJson = null,
    string? CurrentSnapshotJson = null,
    IReadOnlyList<AuditFieldDiffDto>? ExplicitDiffs = null);

public sealed record RecordDraftCheckpointRequest(
    Guid ActorUserId,
    string ActorEmail,
    string ActorRoleSnapshot,
    string ClientIp,
    string CorrelationId,
    string EntityType,
    Guid EntityId,
    string EntityDisplayName,
    int ActiveStepNumber,
    bool IsWizardExit,
    string? PreviousSnapshotJson = null,
    string? CurrentSnapshotJson = null);

public sealed record AuditEventSummaryResponse(
    long SequenceNumber,
    Guid EventId,
    DateTime TimestampUtc,
    Guid ActorUserId,
    string ActorEmail,
    string ActorRoleSnapshot,
    string CorrelationId,
    AuditCategoryCode Category,
    AuditActionCode Action,
    string EntityType,
    Guid EntityId,
    string EntityDisplayName,
    string? Reason,
    int DiffCount,
    string CurrentRowHash);

public sealed record AuditEventDetailResponse(
    long SequenceNumber,
    Guid EventId,
    DateTime TimestampUtc,
    Guid ActorUserId,
    string ActorEmail,
    string ActorRoleSnapshot,
    string ClientIp,
    string CorrelationId,
    AuditCategoryCode Category,
    AuditActionCode Action,
    string EntityType,
    Guid EntityId,
    string EntityDisplayName,
    string? Reason,
    IReadOnlyList<AuditFieldDiffDto> BeforeAfterDiff,
    string PreviousRowHash,
    string CurrentRowHash);

public sealed record PagedAuditEventsResponse(
    IReadOnlyList<AuditEventSummaryResponse> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record AuditChainVerificationResponse(
    bool IsValid,
    long VerifiedCount,
    long? BrokenAtSequenceNumber);
