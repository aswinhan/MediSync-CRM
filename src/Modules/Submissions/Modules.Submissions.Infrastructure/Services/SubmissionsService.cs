using Microsoft.EntityFrameworkCore;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Primitives;
using Modules.Submissions.Domain.Entities;
using Modules.Submissions.Domain.Enums;
using Modules.Submissions.Domain.ValueObjects;
using Modules.Submissions.Features.Abstractions;
using Modules.Submissions.Infrastructure.Persistence;
using Modules.Submissions.PublicApi.Abstractions;
using Modules.Submissions.PublicApi.Contracts;

namespace Modules.Submissions.Infrastructure.Services;

public sealed class SubmissionsService(
    SubmissionsDbContext dbContext,
    IDateTimeProvider dateTimeProvider)
    : ISubmissionsModuleApi, ISubmissionsReadService
{
    public Task<Result<SubmissionsModuleStatusResponse>> GetStatusAsync(
        CancellationToken cancellationToken) =>
        ReadModuleStatusAsync(cancellationToken);

    public Task<Result<SubmissionsModuleStatusResponse>> ReadModuleStatusAsync(
        CancellationToken cancellationToken)
    {
        var response = new SubmissionsModuleStatusResponse(
            "Submissions",
            SubmissionsDbContext.SchemaName,
            true,
            dateTimeProvider.UtcNow);

        return Task.FromResult(Result.Success(response));
    }

    public async Task<Result<SubmissionJobDto>> EnqueueOrGetByIdempotencyKeyAsync(
        CreateSubmissionJobRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return Error.Validation(
                "Submissions.IdempotencyKeyRequired",
                "IdempotencyKey is required for outbox submission tracking.");
        }

        var normalizedKey = request.IdempotencyKey.Trim();
        var existingJob = await dbContext.SubmissionJobs
            .AsNoTracking()
            .SingleOrDefaultAsync(job => job.IdempotencyKey == normalizedKey, cancellationToken);

        if (existingJob is not null)
        {
            return Result.Success(ToDto(existingJob));
        }

        var domainSummary = new SubmissionRequestSummary
        {
            EntityType = request.RequestSummary.EntityType,
            EntityId = request.RequestSummary.EntityId,
            EntityDisplayName = request.RequestSummary.EntityDisplayName,
            SalesforceEnvironment = request.RequestSummary.SalesforceEnvironment,
            SalesforceProfileId = request.RequestSummary.SalesforceProfileId,
            DispatchTier = request.RequestSummary.DispatchTier,
            TotalSubrequests = request.RequestSummary.TotalSubrequests,
            TotalAttachments = request.RequestSummary.TotalAttachments,
            TotalRawPdfBytes = request.RequestSummary.TotalRawPdfBytes,
            IsPostPublishAmendment = request.RequestSummary.IsPostPublishAmendment,
            GeneratedChangeLogSummary = request.RequestSummary.GeneratedChangeLogSummary,
            SubrequestPaths = request.RequestSummary.SubrequestPaths.ToList(),
        };

        var job = SubmissionJobEntity.CreatePending(
            Guid.NewGuid(),
            normalizedKey,
            request.CorrelationId,
            (SubmissionEntityType)request.EntityType,
            request.EntityId,
            request.SalesforceEnvironment,
            request.SalesforceProfileId,
            (SubmissionDispatchTier)request.DispatchTier,
            request.InitiatedByUserId,
            request.InitiatedByEmail,
            domainSummary,
            request.MaxAttempts);

        dbContext.SubmissionJobs.Add(job);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(ToDto(job));
    }

    public async Task<Result<SubmissionJobDto>> MarkInProgressAsync(
        Guid jobId,
        CancellationToken cancellationToken)
    {
        var job = await dbContext.SubmissionJobs
            .SingleOrDefaultAsync(candidate => candidate.Id == jobId, cancellationToken);

        if (job is null)
        {
            return Error.NotFound("Submissions.NotFound", $"Submission job '{jobId}' was not found.");
        }

        job.MarkInProgress(dateTimeProvider.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(ToDto(job));
    }

    public async Task<Result<SubmissionJobDto>> RecordOutcomeAsync(
        Guid jobId,
        RecordSubmissionOutcomeRequest request,
        CancellationToken cancellationToken)
    {
        var job = await dbContext.SubmissionJobs
            .SingleOrDefaultAsync(candidate => candidate.Id == jobId, cancellationToken);

        if (job is null)
        {
            return Error.NotFound("Submissions.NotFound", $"Submission job '{jobId}' was not found.");
        }

        var responsePayload = new SubmissionSalesforceResponse
        {
            HttpStatusCode = request.SalesforceResponse.HttpStatusCode,
            OverallSuccess = request.SalesforceResponse.OverallSuccess,
            AllOrNoneRolledBack = request.SalesforceResponse.AllOrNoneRolledBack,
            FailedSubrequestReferenceId = request.SalesforceResponse.FailedSubrequestReferenceId,
            ErrorCode = request.SalesforceResponse.ErrorCode,
            ErrorMessage = request.SalesforceResponse.ErrorMessage,
            RawResponseExcerpt = request.SalesforceResponse.RawResponseExcerpt,
            CreatedRecords = request.SalesforceResponse.CreatedRecords
                .Select(created => new SubmissionCreatedRecord
                {
                    ReferenceId = created.ReferenceId,
                    SalesforceId = created.SalesforceId,
                    ObjectApiName = created.ObjectApiName,
                    HttpStatusCode = created.HttpStatusCode,
                })
                .ToList(),
        };

        job.MarkOutcome(
            (SubmissionJobStatus)request.OutcomeStatus,
            request.SalesforceProfileId,
            request.ErrorCode,
            request.ErrorMessage,
            responsePayload,
            dateTimeProvider.UtcNow);

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success(ToDto(job));
    }

    public async Task<Result<SubmissionJobDto>> GetJobByIdAsync(
        Guid jobId,
        CancellationToken cancellationToken)
    {
        var job = await dbContext.SubmissionJobs
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == jobId, cancellationToken);

        if (job is null)
        {
            return Error.NotFound("Submissions.NotFound", $"Submission job '{jobId}' was not found.");
        }

        return Result.Success(ToDto(job));
    }

    public async Task<Result<IReadOnlyList<SubmissionJobDto>>> GetJobsForEntityAsync(
        SubmissionEntityTypeCode entityType,
        Guid entityId,
        CancellationToken cancellationToken)
    {
        var domainEntityType = (SubmissionEntityType)entityType;
        var jobs = await dbContext.SubmissionJobs
            .AsNoTracking()
            .Where(job => job.EntityType == domainEntityType && job.EntityId == entityId)
            .OrderByDescending(job => job.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        IReadOnlyList<SubmissionJobDto> result = jobs.Select(ToDto).ToArray();
        return Result.Success(result);
    }

    public async Task<Result<PagedSubmissionJobsResponse>> QueryJobsAsync(
        SubmissionEntityTypeCode? entityType,
        Guid? entityId,
        SubmissionJobStatusCode? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 200);

        IQueryable<SubmissionJobEntity> queryable = dbContext.SubmissionJobs.AsNoTracking();

        if (entityType.HasValue)
        {
            var domainType = (SubmissionEntityType)entityType.Value;
            queryable = queryable.Where(job => job.EntityType == domainType);
        }

        if (entityId.HasValue)
        {
            queryable = queryable.Where(job => job.EntityId == entityId.Value);
        }

        if (status.HasValue)
        {
            var domainStatus = (SubmissionJobStatus)status.Value;
            queryable = queryable.Where(job => job.Status == domainStatus);
        }

        var totalCount = await queryable.CountAsync(cancellationToken);
        var items = await queryable
            .OrderByDescending(job => job.CreatedAtUtc)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedSubmissionJobsResponse(
            items.Select(ToDto).ToArray(),
            normalizedPage,
            normalizedPageSize,
            totalCount));
    }

    private static SubmissionJobDto ToDto(SubmissionJobEntity job) =>
        new(
            job.Id,
            job.IdempotencyKey,
            job.CorrelationId,
            (SubmissionEntityTypeCode)job.EntityType,
            job.EntityId,
            job.SalesforceEnvironment,
            job.SalesforceProfileId,
            (SubmissionDispatchTierCode)job.DispatchTier,
            (SubmissionJobStatusCode)job.Status,
            job.AttemptCount,
            job.MaxAttempts,
            job.NextRetryUtc,
            job.StartedAtUtc,
            job.CompletedAtUtc,
            job.InitiatedByUserId,
            job.InitiatedByEmail,
            job.ErrorCode,
            job.ErrorMessage,
            new SubmissionRequestSummaryDto(
                job.RequestSummary.EntityType,
                job.RequestSummary.EntityId,
                job.RequestSummary.EntityDisplayName,
                job.RequestSummary.SalesforceEnvironment,
                job.RequestSummary.SalesforceProfileId,
                job.RequestSummary.DispatchTier,
                job.RequestSummary.TotalSubrequests,
                job.RequestSummary.TotalAttachments,
                job.RequestSummary.TotalRawPdfBytes,
                job.RequestSummary.IsPostPublishAmendment,
                job.RequestSummary.GeneratedChangeLogSummary,
                job.RequestSummary.SubrequestPaths.ToArray()),
            job.SalesforceResponse is null
                ? null
                : new SubmissionSalesforceResponseDto(
                    job.SalesforceResponse.HttpStatusCode,
                    job.SalesforceResponse.OverallSuccess,
                    job.SalesforceResponse.AllOrNoneRolledBack,
                    job.SalesforceResponse.FailedSubrequestReferenceId,
                    job.SalesforceResponse.ErrorCode,
                    job.SalesforceResponse.ErrorMessage,
                    job.SalesforceResponse.RawResponseExcerpt,
                    job.SalesforceResponse.CreatedRecords.Select(created => new SubmissionCreatedRecordDto(
                        created.ReferenceId,
                        created.SalesforceId,
                        created.ObjectApiName,
                        created.HttpStatusCode)).ToArray()),
            job.CreatedAtUtc,
            job.UpdatedAtUtc);
}
