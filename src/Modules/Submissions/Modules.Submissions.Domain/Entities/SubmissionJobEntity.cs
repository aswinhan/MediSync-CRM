using Modules.Common.Domain.Abstractions;
using Modules.Submissions.Domain.Abstractions;
using Modules.Submissions.Domain.Enums;
using Modules.Submissions.Domain.ValueObjects;

namespace Modules.Submissions.Domain.Entities;

public sealed class SubmissionJobEntity : ISubmissionsDomainEntity, IAuditableEntity
{
    public Guid Id { get; init; }

    public string IdempotencyKey { get; private set; } = string.Empty;

    public string CorrelationId { get; private set; } = string.Empty;

    public SubmissionEntityType EntityType { get; private set; }

    public Guid EntityId { get; private set; }

    public string SalesforceEnvironment { get; private set; } = string.Empty;

    public string? SalesforceProfileId { get; private set; }

    public SubmissionDispatchTier DispatchTier { get; private set; }

    public SubmissionJobStatus Status { get; private set; }

    public int AttemptCount { get; private set; }

    public int MaxAttempts { get; private set; }

    public DateTime? NextRetryUtc { get; private set; }

    public DateTime? StartedAtUtc { get; private set; }

    public DateTime? CompletedAtUtc { get; private set; }

    public Guid InitiatedByUserId { get; private set; }

    public string InitiatedByEmail { get; private set; } = string.Empty;

    public string? ErrorCode { get; private set; }

    public string? ErrorMessage { get; private set; }

    public Guid? BatchId { get; private set; }

    public SubmissionRequestSummary RequestSummary { get; private set; } = new();

    public SubmissionSalesforceResponse? SalesforceResponse { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public DateTime CreatedAtUtc { get; private set; }

    public string? CreatedBy { get; private set; }

    public DateTime? UpdatedAtUtc { get; private set; }

    public string? UpdatedBy { get; private set; }

    private SubmissionJobEntity()
    {
    }

    public static SubmissionJobEntity CreatePending(
        Guid id,
        string idempotencyKey,
        string correlationId,
        SubmissionEntityType entityType,
        Guid entityId,
        string salesforceEnvironment,
        string? salesforceProfileId,
        SubmissionDispatchTier dispatchTier,
        Guid initiatedByUserId,
        string initiatedByEmail,
        SubmissionRequestSummary requestSummary,
        int maxAttempts = 3)
    {
        return new SubmissionJobEntity
        {
            Id = id,
            IdempotencyKey = idempotencyKey.Trim(),
            CorrelationId = correlationId.Trim(),
            EntityType = entityType,
            EntityId = entityId,
            SalesforceEnvironment = salesforceEnvironment.Trim(),
            SalesforceProfileId = string.IsNullOrWhiteSpace(salesforceProfileId)
                ? null
                : salesforceProfileId.Trim(),
            DispatchTier = dispatchTier,
            Status = SubmissionJobStatus.Pending,
            AttemptCount = 0,
            MaxAttempts = Math.Max(1, maxAttempts),
            InitiatedByUserId = initiatedByUserId,
            InitiatedByEmail = initiatedByEmail.Trim(),
            RequestSummary = requestSummary,
        };
    }

    public void MarkInProgress(DateTime utcNow)
    {
        Status = SubmissionJobStatus.InProgress;
        AttemptCount++;
        StartedAtUtc ??= utcNow;
        ErrorCode = null;
        ErrorMessage = null;
    }

    public void MarkOutcome(
        SubmissionJobStatus outcomeStatus,
        string? salesforceProfileId,
        string? errorCode,
        string? errorMessage,
        SubmissionSalesforceResponse salesforceResponse,
        DateTime utcNow)
    {
        Status = outcomeStatus;
        SalesforceResponse = salesforceResponse;
        CompletedAtUtc = utcNow;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;

        if (!string.IsNullOrWhiteSpace(salesforceProfileId))
        {
            SalesforceProfileId = salesforceProfileId.Trim();
            RequestSummary.SalesforceProfileId = SalesforceProfileId;
        }

        if (outcomeStatus is SubmissionJobStatus.Failed or SubmissionJobStatus.RolledBack &&
            AttemptCount < MaxAttempts)
        {
            var backoffMinutes = Math.Pow(2, AttemptCount);
            NextRetryUtc = utcNow.AddMinutes(backoffMinutes);
        }
        else
        {
            NextRetryUtc = null;
        }
    }

    public void AssignBatch(Guid batchId)
    {
        BatchId = batchId;
    }

    public void SetCreatedAudit(DateTime createdAtUtc, string? createdBy)
    {
        CreatedAtUtc = createdAtUtc;
        CreatedBy = createdBy;
    }

    public void SetUpdatedAudit(DateTime updatedAtUtc, string? updatedBy)
    {
        UpdatedAtUtc = updatedAtUtc;
        UpdatedBy = updatedBy;
    }
}
