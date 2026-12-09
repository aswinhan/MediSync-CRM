using Microsoft.EntityFrameworkCore;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Primitives;
using Modules.Documents.PublicApi.Abstractions;
using Modules.Organization.PublicApi.Abstractions;
using Modules.Organization.PublicApi.Contracts;
using Modules.Practitioner.PublicApi.Abstractions;
using Modules.Practitioner.PublicApi.Contracts;
using Modules.SalesforceIntegration.PublicApi.Abstractions;
using Modules.SalesforceIntegration.PublicApi.Contracts;
using Modules.Submissions.Domain.Enums;
using Modules.Submissions.Features.Abstractions;
using Modules.Submissions.Infrastructure.Persistence;
using Modules.Submissions.PublicApi.Contracts;

namespace Modules.Submissions.Infrastructure.Services;

public sealed class SyncQueueWorkflowService(
    SubmissionsDbContext dbContext,
    IPractitionerModuleApi practitionerModuleApi,
    IOrganizationModuleApi organizationModuleApi,
    ISalesforceIntegrationModuleApi salesforceModuleApi,
    IDocumentsModuleApi documentsModuleApi,
    IDateTimeProvider dateTimeProvider)
    : ISyncQueueWorkflowService
{
    public async Task<Result<SyncQueueSummaryDto>> GetSummaryAsync(
        CancellationToken cancellationToken)
    {
        var pracTask = practitionerModuleApi.GetSyncQueueCandidatesAsync(cancellationToken);
        var orgTask = organizationModuleApi.GetSyncQueueCandidatesAsync(cancellationToken);

        await Task.WhenAll(pracTask, orgTask);

        var pracCandidates = pracTask.Result.IsSuccess ? pracTask.Result.Value : [];
        var orgCandidates = orgTask.Result.IsSuccess ? orgTask.Result.Value : [];

        var readyPractitioners = pracCandidates.Count(candidate =>
            candidate.ProfileStatus is PractitionerProfileStatusCode.Completed or PractitionerProfileStatusCode.AmendmentDraft &&
            candidate.SyncStatus != PractitionerSyncStatusCode.SyncFailed &&
            candidate.SyncStatus != PractitionerSyncStatusCode.Queued);

        var readyOrganizations = orgCandidates.Count(candidate =>
            candidate.ProfileStatus is OrganizationProfileStatusCode.Completed or OrganizationProfileStatusCode.AmendmentDraft &&
            candidate.SyncStatus != OrganizationSyncStatusCode.SyncFailed &&
            candidate.SyncStatus != OrganizationSyncStatusCode.Queued);

        var failedPractitioners = pracCandidates.Count(candidate =>
            candidate.SyncStatus == PractitionerSyncStatusCode.SyncFailed);

        var failedOrganizations = orgCandidates.Count(candidate =>
            candidate.SyncStatus == OrganizationSyncStatusCode.SyncFailed);

        var syncingProfiles =
            pracCandidates.Count(candidate =>
                candidate.ProfileStatus == PractitionerProfileStatusCode.Syncing ||
                candidate.SyncStatus == PractitionerSyncStatusCode.Queued) +
            orgCandidates.Count(candidate =>
                candidate.ProfileStatus == OrganizationProfileStatusCode.Syncing ||
                candidate.SyncStatus == OrganizationSyncStatusCode.Queued);

        var activeJobsCount = await dbContext.SubmissionJobs
            .AsNoTracking()
            .CountAsync(
                job => job.Status == SubmissionJobStatus.Pending || job.Status == SubmissionJobStatus.InProgress,
                cancellationToken);

        var utcTodayStart = dateTimeProvider.UtcNow.Date;
        var syncedTodayCount = await dbContext.SubmissionJobs
            .AsNoTracking()
            .CountAsync(
                job => job.Status == SubmissionJobStatus.Succeeded &&
                       job.CompletedAtUtc.HasValue &&
                       job.CompletedAtUtc.Value >= utcTodayStart,
                cancellationToken);

        return Result.Success(new SyncQueueSummaryDto(
            readyPractitioners + readyOrganizations,
            Math.Max(activeJobsCount, syncingProfiles),
            syncedTodayCount,
            failedPractitioners + failedOrganizations));
    }

    public async Task<Result<PagedResult<SyncQueueItemDto>>> QuerySyncQueueAsync(
        string? tab,
        string? search,
        string? entityType,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 200);
        var normalizedTab = string.IsNullOrWhiteSpace(tab) ? "ready_and_failed" : tab.Trim();
        var normalizedEntityFilter = ParseEntityFilter(entityType);

        if (string.Equals(normalizedTab, "history", StringComparison.OrdinalIgnoreCase))
        {
            return await QueryHistoryAsync(
                search,
                normalizedEntityFilter,
                normalizedPage,
                normalizedPageSize,
                cancellationToken);
        }

        return await QueryReadyAndFailedAsync(
            search,
            normalizedEntityFilter,
            normalizedPage,
            normalizedPageSize,
            cancellationToken);
    }

    public async Task<Result<BatchSyncResponseDto>> BatchPushAsync(
        BatchSyncRequest request,
        SyncQueueActorContext actorContext,
        CancellationToken cancellationToken)
    {
        if (request.Items is null || request.Items.Count == 0)
        {
            return Error.Validation(
                "SyncQueue.EmptyBatch",
                "At least one Practitioner or Organization item is required for batch dispatch.");
        }

        SalesforceEnvironmentCode? targetEnvironment = null;
        if (!string.IsNullOrWhiteSpace(request.TargetEnvironment))
        {
            if (!Enum.TryParse<SalesforceEnvironmentCode>(request.TargetEnvironment.Trim(), ignoreCase: true, out var parsedEnv))
            {
                return Error.Validation(
                    "SyncQueue.InvalidEnvironment",
                    $"Unknown Salesforce environment '{request.TargetEnvironment}'.");
            }

            targetEnvironment = parsedEnv;
        }

        var batchId = Guid.NewGuid();
        var distinctItems = request.Items
            .DistinctBy(item => (item.EntityType, item.EntityId))
            .ToArray();

        var results = new List<BatchSyncItemResultDto>(distinctItems.Length);
        var pushActor = new SalesforcePushActorDto(
            actorContext.ActorUserId,
            actorContext.ActorEmail,
            actorContext.ActorRoleSnapshot,
            actorContext.ClientIp,
            actorContext.CorrelationId);

        foreach (var item in distinctItems)
        {
            var sfEntityType = item.EntityType == SubmissionEntityTypeCode.Practitioner
                ? SalesforceSyncEntityType.Practitioner
                : SalesforceSyncEntityType.Organization;

            var preflightResult = await salesforceModuleApi.EvaluatePreFlightAsync(
                sfEntityType,
                item.EntityId,
                targetEnvironment,
                cancellationToken);

            if (preflightResult.IsFailure)
            {
                results.Add(new BatchSyncItemResultDto(
                    item.EntityType,
                    item.EntityId,
                    item.EntityId.ToString(),
                    false,
                    null,
                    null,
                    null,
                    0,
                    preflightResult.Error.Code,
                    preflightResult.Error.Description));
                continue;
            }

            var displayName = preflightResult.Value.EntityDisplayName;
            var pushRequest = new SalesforcePushRequest(
                $"batch-{batchId:N}-{item.EntityType.ToString().ToLowerInvariant()}-{item.EntityId:N}",
                targetEnvironment);

            var pushResult = item.EntityType == SubmissionEntityTypeCode.Practitioner
                ? await salesforceModuleApi.PushPractitionerAsync(item.EntityId, pushRequest, pushActor, cancellationToken)
                : await salesforceModuleApi.PushOrganizationAsync(item.EntityId, pushRequest, pushActor, cancellationToken);

            if (pushResult.IsFailure)
            {
                results.Add(new BatchSyncItemResultDto(
                    item.EntityType,
                    item.EntityId,
                    displayName,
                    false,
                    null,
                    null,
                    preflightResult.Value.DispatchTier.ToString(),
                    0,
                    pushResult.Error.Code,
                    pushResult.Error.Description));
                continue;
            }

            var pushResponse = pushResult.Value;
            if (pushResponse.SubmissionJobId != Guid.Empty)
            {
                var trackedJob = await dbContext.SubmissionJobs
                    .SingleOrDefaultAsync(job => job.Id == pushResponse.SubmissionJobId, cancellationToken);

                if (trackedJob is not null)
                {
                    trackedJob.AssignBatch(batchId);
                    await dbContext.SaveChangesAsync(cancellationToken);
                }
            }

            var isSucceeded = string.Equals(
                pushResponse.Status,
                SubmissionJobStatusCode.Succeeded.ToString(),
                StringComparison.OrdinalIgnoreCase);

            var syncedDocumentCount = 0;
            if (isSucceeded && pushResponse.DocumentToContentVersionIdMap is { Count: > 0 } docMap)
            {
                syncedDocumentCount = docMap.Count;
                await documentsModuleApi.MarkDocumentsSyncedAsync(docMap, cancellationToken);
            }

            results.Add(new BatchSyncItemResultDto(
                item.EntityType,
                item.EntityId,
                displayName,
                isSucceeded,
                pushResponse.SubmissionJobId == Guid.Empty ? null : pushResponse.SubmissionJobId,
                pushResponse.SalesforceProfileId,
                pushResponse.DispatchTier.ToString(),
                syncedDocumentCount,
                pushResponse.ErrorCode,
                pushResponse.ErrorMessage));
        }

        var succeededCount = results.Count(result => result.Succeeded);
        var failedCount = results.Count - succeededCount;

        return Result.Success(new BatchSyncResponseDto(
            batchId,
            distinctItems.Length,
            succeededCount,
            failedCount,
            results));
    }

    private async Task<Result<PagedResult<SyncQueueItemDto>>> QueryReadyAndFailedAsync(
        string? search,
        SubmissionEntityTypeCode? entityFilter,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var rawCandidates = new List<CandidateEnvelope>();

        if (!entityFilter.HasValue || entityFilter.Value == SubmissionEntityTypeCode.Practitioner)
        {
            var pracResult = await practitionerModuleApi.GetSyncQueueCandidatesAsync(cancellationToken);
            if (pracResult.IsFailure)
            {
                return pracResult.Error;
            }

            foreach (var prac in pracResult.Value)
            {
                if (prac.ProfileStatus is not (PractitionerProfileStatusCode.Completed or PractitionerProfileStatusCode.AmendmentDraft) &&
                    prac.SyncStatus != PractitionerSyncStatusCode.SyncFailed)
                {
                    continue;
                }

                rawCandidates.Add(new CandidateEnvelope(
                    SubmissionEntityTypeCode.Practitioner,
                    prac.Id,
                    prac.DisplayName,
                    prac.SalesforceProfileId,
                    prac.ProfileStatus.ToString(),
                    prac.PsvStatus.ToString(),
                    prac.SyncStatus.ToString(),
                    prac.CompletionPercentage == 100 &&
                    prac.ProfileStatus is PractitionerProfileStatusCode.Completed or PractitionerProfileStatusCode.AmendmentDraft,
                    prac.PsvStatus == PractitionerPsvStatusCode.Complete,
                    prac.IsPostPublishAmendment,
                    prac.ChildRecordCount,
                    prac.UpdatedAtUtc ?? prac.CreatedAtUtc));
            }
        }

        if (!entityFilter.HasValue || entityFilter.Value == SubmissionEntityTypeCode.Organization)
        {
            var orgResult = await organizationModuleApi.GetSyncQueueCandidatesAsync(cancellationToken);
            if (orgResult.IsFailure)
            {
                return orgResult.Error;
            }

            foreach (var org in orgResult.Value)
            {
                if (org.ProfileStatus is not (OrganizationProfileStatusCode.Completed or OrganizationProfileStatusCode.AmendmentDraft) &&
                    org.SyncStatus != OrganizationSyncStatusCode.SyncFailed)
                {
                    continue;
                }

                rawCandidates.Add(new CandidateEnvelope(
                    SubmissionEntityTypeCode.Organization,
                    org.Id,
                    org.LegalOrganizationName,
                    org.SalesforceProfileId,
                    org.ProfileStatus.ToString(),
                    org.PsvStatus.ToString(),
                    org.SyncStatus.ToString(),
                    org.CompletionPercentage == 100 &&
                    org.ProfileStatus is OrganizationProfileStatusCode.Completed or OrganizationProfileStatusCode.AmendmentDraft,
                    org.PsvStatus == OrganizationPsvStatusCode.Complete,
                    org.IsPostPublishAmendment,
                    org.ChildRecordCount,
                    org.UpdatedAtUtc ?? org.CreatedAtUtc));
            }
        }

        IEnumerable<CandidateEnvelope> filtered = rawCandidates;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(item =>
                item.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(item.SalesforceProfileId) &&
                 item.SalesforceProfileId.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                item.EntityId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = filtered
            .OrderByDescending(item => item.LastActivityUtc)
            .ToArray();

        var totalCount = ordered.Length;
        var pageSlice = ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToArray();

        var pageEntityIds = pageSlice.Select(item => item.EntityId).ToArray();
        var latestJobsByEntity = pageEntityIds.Length == 0
            ? new Dictionary<Guid, LatestJobInfo>()
            : (await dbContext.SubmissionJobs
                .AsNoTracking()
                .Where(job => pageEntityIds.Contains(job.EntityId))
                .OrderByDescending(job => job.CreatedAtUtc)
                .Select(job => new LatestJobInfo(job.EntityId, job.Id, job.Status, job.ErrorMessage))
                .ToListAsync(cancellationToken))
                .GroupBy(job => job.EntityId)
                .ToDictionary(group => group.Key, group => group.First());

        var items = new List<SyncQueueItemDto>(pageSlice.Length);
        foreach (var candidate in pageSlice)
        {
            var sfType = candidate.EntityType == SubmissionEntityTypeCode.Practitioner
                ? SalesforceSyncEntityType.Practitioner
                : SalesforceSyncEntityType.Organization;

            var preflight = await salesforceModuleApi.EvaluatePreFlightAsync(
                sfType,
                candidate.EntityId,
                null,
                cancellationToken);

            var errorCount = (candidate.IsCompleted ? 0 : 1) + (candidate.IsPsvComplete ? 0 : 1);
            var recommendedTier = SubmissionDispatchTierCode.StandardComposite;
            var estimatedSubrequests = 2 + candidate.ChildRecordCount;
            long estimatedBase64Bytes = 0;
            string? changeLogSummary = null;
            string? preflightError = null;

            if (preflight.IsSuccess)
            {
                recommendedTier = (SubmissionDispatchTierCode)preflight.Value.DispatchTier;
                estimatedSubrequests = preflight.Value.TotalSubrequests;
                estimatedBase64Bytes = EstimateBase64Bytes(preflight.Value.TotalRawPdfBytes);
                changeLogSummary = preflight.Value.GeneratedChangeLogSummary;
            }
            else
            {
                errorCount++;
                preflightError = preflight.Error.Description;
            }

            latestJobsByEntity.TryGetValue(candidate.EntityId, out var latestJob);

            items.Add(new SyncQueueItemDto(
                $"{candidate.EntityType.ToString().ToLowerInvariant()}:{candidate.EntityId:N}",
                candidate.EntityType,
                candidate.EntityId,
                candidate.DisplayName,
                candidate.SalesforceProfileId,
                candidate.ProfileStatus,
                candidate.PsvStatus,
                candidate.SyncStatus,
                recommendedTier,
                estimatedSubrequests,
                estimatedBase64Bytes,
                errorCount == 0,
                errorCount,
                candidate.IsPostPublishAmendment,
                changeLogSummary,
                latestJob?.JobId,
                latestJob?.Status.ToString(),
                preflightError ?? latestJob?.ErrorMessage,
                candidate.LastActivityUtc));
        }

        return Result.Success(new PagedResult<SyncQueueItemDto>(
            items,
            page,
            pageSize,
            totalCount));
    }

    private async Task<Result<PagedResult<SyncQueueItemDto>>> QueryHistoryAsync(
        string? search,
        SubmissionEntityTypeCode? entityFilter,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = dbContext.SubmissionJobs.AsNoTracking();

        if (entityFilter.HasValue)
        {
            var domainType = (SubmissionEntityType)entityFilter.Value;
            query = query.Where(job => job.EntityType == domainType);
        }

        var materializedJobs = await query
            .OrderByDescending(job => job.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        IEnumerable<Domain.Entities.SubmissionJobEntity> filtered = materializedJobs;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(job =>
                job.RequestSummary.EntityDisplayName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(job.SalesforceProfileId) &&
                 job.SalesforceProfileId.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                job.CorrelationId.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                job.InitiatedByEmail.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var filteredList = filtered.ToArray();
        var totalCount = filteredList.Length;

        var items = filteredList
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(job =>
            {
                var failed = job.Status is SubmissionJobStatus.Failed or SubmissionJobStatus.RolledBack or SubmissionJobStatus.DeadLettered;
                return new SyncQueueItemDto(
                    $"job:{job.Id:N}",
                    (SubmissionEntityTypeCode)job.EntityType,
                    job.EntityId,
                    string.IsNullOrWhiteSpace(job.RequestSummary.EntityDisplayName)
                        ? job.EntityId.ToString()
                        : job.RequestSummary.EntityDisplayName,
                    job.SalesforceProfileId,
                    job.RequestSummary.IsPostPublishAmendment ? "AmendmentDraft" : "Completed",
                    "Complete",
                    job.Status == SubmissionJobStatus.Succeeded ? "Synced" : job.Status.ToString(),
                    (SubmissionDispatchTierCode)job.DispatchTier,
                    job.RequestSummary.TotalSubrequests,
                    EstimateBase64Bytes(job.RequestSummary.TotalRawPdfBytes),
                    job.Status == SubmissionJobStatus.Succeeded,
                    failed ? 1 : 0,
                    job.RequestSummary.IsPostPublishAmendment,
                    job.RequestSummary.GeneratedChangeLogSummary,
                    job.Id,
                    job.Status.ToString(),
                    job.ErrorMessage,
                    job.CompletedAtUtc ?? job.UpdatedAtUtc ?? job.CreatedAtUtc);
            })
            .ToArray();

        return Result.Success(new PagedResult<SyncQueueItemDto>(
            items,
            page,
            pageSize,
            totalCount));
    }

    private static SubmissionEntityTypeCode? ParseEntityFilter(string? entityType)
    {
        if (string.IsNullOrWhiteSpace(entityType) ||
            string.Equals(entityType.Trim(), "All", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return Enum.TryParse<SubmissionEntityTypeCode>(entityType.Trim(), ignoreCase: true, out var parsed)
            ? parsed
            : null;
    }

    private static long EstimateBase64Bytes(long rawBytes) =>
        rawBytes <= 0 ? 0 : ((rawBytes + 2) / 3) * 4;

    private sealed record CandidateEnvelope(
        SubmissionEntityTypeCode EntityType,
        Guid EntityId,
        string DisplayName,
        string? SalesforceProfileId,
        string ProfileStatus,
        string PsvStatus,
        string SyncStatus,
        bool IsCompleted,
        bool IsPsvComplete,
        bool IsPostPublishAmendment,
        int ChildRecordCount,
        DateTime LastActivityUtc);

    private sealed record LatestJobInfo(
        Guid EntityId,
        Guid JobId,
        SubmissionJobStatus Status,
        string? ErrorMessage);
}
