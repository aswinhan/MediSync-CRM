namespace Modules.Submissions.PublicApi.Contracts;

public enum SubmissionEntityTypeCode
{
    Practitioner = 0,
    Organization = 1,
}

public enum SubmissionDispatchTierCode
{
    StandardComposite = 0,
    CompressedCollections = 1,
    CompositeGraphMultipart = 2,
}

public enum SubmissionJobStatusCode
{
    Pending = 0,
    InProgress = 1,
    Succeeded = 2,
    Failed = 3,
    RolledBack = 4,
    DeadLettered = 5,
}

public sealed record SubmissionCreatedRecordDto(
    string ReferenceId,
    string? SalesforceId,
    string ObjectApiName,
    int HttpStatusCode);

public sealed record SubmissionRequestSummaryDto(
    string EntityType,
    Guid EntityId,
    string EntityDisplayName,
    string SalesforceEnvironment,
    string? SalesforceProfileId,
    string DispatchTier,
    int TotalSubrequests,
    int TotalAttachments,
    long TotalRawPdfBytes,
    bool IsPostPublishAmendment,
    string? GeneratedChangeLogSummary,
    IReadOnlyList<string> SubrequestPaths);

public sealed record SubmissionSalesforceResponseDto(
    int HttpStatusCode,
    bool OverallSuccess,
    bool AllOrNoneRolledBack,
    string? FailedSubrequestReferenceId,
    string? ErrorCode,
    string? ErrorMessage,
    string? RawResponseExcerpt,
    IReadOnlyList<SubmissionCreatedRecordDto> CreatedRecords);

public sealed record SubmissionJobDto(
    Guid Id,
    string IdempotencyKey,
    string CorrelationId,
    SubmissionEntityTypeCode EntityType,
    Guid EntityId,
    string SalesforceEnvironment,
    string? SalesforceProfileId,
    SubmissionDispatchTierCode DispatchTier,
    SubmissionJobStatusCode Status,
    int AttemptCount,
    int MaxAttempts,
    DateTime? NextRetryUtc,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    Guid InitiatedByUserId,
    string InitiatedByEmail,
    string? ErrorCode,
    string? ErrorMessage,
    SubmissionRequestSummaryDto RequestSummary,
    SubmissionSalesforceResponseDto? SalesforceResponse,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record CreateSubmissionJobRequest(
    string IdempotencyKey,
    string CorrelationId,
    SubmissionEntityTypeCode EntityType,
    Guid EntityId,
    string SalesforceEnvironment,
    string? SalesforceProfileId,
    SubmissionDispatchTierCode DispatchTier,
    Guid InitiatedByUserId,
    string InitiatedByEmail,
    SubmissionRequestSummaryDto RequestSummary,
    int MaxAttempts = 3);

public sealed record RecordSubmissionOutcomeRequest(
    SubmissionJobStatusCode OutcomeStatus,
    string? SalesforceProfileId,
    string? ErrorCode,
    string? ErrorMessage,
    SubmissionSalesforceResponseDto SalesforceResponse);

public sealed record PagedSubmissionJobsResponse(
    IReadOnlyList<SubmissionJobDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record SyncQueueSummaryDto(
    int ReadyToSync,
    int Syncing,
    int SyncedToday,
    int SyncFailed);

public sealed record SyncQueueItemDto(
    string ItemKey,
    SubmissionEntityTypeCode EntityType,
    Guid EntityId,
    string DisplayName,
    string? SalesforceProfileId,
    string ProfileStatus,
    string PsvStatus,
    string SyncStatus,
    SubmissionDispatchTierCode RecommendedTier,
    int EstimatedSubrequests,
    long EstimatedBase64Bytes,
    bool ReadinessPassed,
    int ValidationErrorCount,
    bool IsPostPublishAmendment,
    string? ChangeLogSummary,
    Guid? SubmissionJobId,
    string? JobStatus,
    string? ErrorMessage,
    DateTime? LastActivityUtc,
    string? ErrorCode = null,
    string? FailedSubrequestReferenceId = null,
    string? RawResponseExcerpt = null);

public sealed record BatchSyncItemRequest(
    SubmissionEntityTypeCode EntityType,
    Guid EntityId);

public sealed record BatchSyncRequest(
    IReadOnlyList<BatchSyncItemRequest> Items,
    string? TargetEnvironment = null);

public sealed record BatchSyncItemResultDto(
    SubmissionEntityTypeCode EntityType,
    Guid EntityId,
    string DisplayName,
    bool Succeeded,
    Guid? SubmissionJobId,
    string? SalesforceProfileId,
    string? DispatchTier,
    int SyncedDocumentCount,
    string? ErrorCode,
    string? ErrorMessage);

public sealed record BatchSyncResponseDto(
    Guid BatchId,
    int TotalRequested,
    int SucceededCount,
    int FailedCount,
    IReadOnlyList<BatchSyncItemResultDto> Results);
