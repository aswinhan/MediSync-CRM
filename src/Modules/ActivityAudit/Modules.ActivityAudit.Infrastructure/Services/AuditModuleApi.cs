using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Modules.ActivityAudit.Domain.Entities;
using Modules.ActivityAudit.Domain.Enums;
using Modules.ActivityAudit.Domain.Services;
using Modules.ActivityAudit.Domain.ValueObjects;
using Modules.ActivityAudit.Features.Abstractions;
using Modules.ActivityAudit.Infrastructure.Diffing;
using Modules.ActivityAudit.Infrastructure.Persistence;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.ActivityAudit.PublicApi.Contracts;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Primitives;

namespace Modules.ActivityAudit.Infrastructure.Services;

public sealed class AuditModuleApi(
    ActivityAuditDbContext dbContext,
    IDistributedCache distributedCache,
    JsonDiffEngine jsonDiffEngine,
    IDateTimeProvider dateTimeProvider)
    : IAuditModuleApi, IAuditQueryAndExportService, IActivityAuditModuleApi
{
    private static readonly SemaphoreSlim AppendGate = new(1, 1);
    private static readonly TimeSpan CoalesceWindow = TimeSpan.FromMinutes(5);

    public Task<Result<ActivityAuditModuleStatusResponse>> GetStatusAsync(
        CancellationToken cancellationToken)
    {
        var status = new ActivityAuditModuleStatusResponse(
            "ActivityAudit",
            ActivityAuditDbContext.SchemaName,
            true,
            dateTimeProvider.UtcNow);

        return Task.FromResult(Result.Success(status));
    }

    public async Task<Result<Guid>> RecordEventAsync(
        RecordAuditEventRequest request,
        CancellationToken cancellationToken)
    {
        var diffs = BuildFieldDiffList(request);
        var eventId = Guid.NewGuid();
        var timestampUtc = dateTimeProvider.UtcNow;
        var domainCategory = (AuditCategory)request.Category;
        var domainAction = (AuditAction)request.Action;

        await AppendGate.WaitAsync(cancellationToken);
        try
        {
            var previousRowHash = await dbContext.ActivityEvents
                .AsNoTracking()
                .OrderByDescending(activityEvent => activityEvent.SequenceNumber)
                .Select(activityEvent => activityEvent.CurrentRowHash)
                .FirstOrDefaultAsync(cancellationToken)
                ?? AuditHashChainCalculator.GenesisHash;

            var currentRowHash = AuditHashChainCalculator.ComputeRowHash(
                previousRowHash,
                eventId,
                timestampUtc,
                request.ActorUserId,
                request.ActorEmail,
                request.ActorRoleSnapshot,
                request.ClientIp,
                request.CorrelationId,
                domainCategory,
                domainAction,
                request.EntityType,
                request.EntityId,
                request.EntityDisplayName,
                request.Reason,
                diffs);

            var entity = ActivityEventEntity.Create(
                eventId,
                timestampUtc,
                request.ActorUserId,
                request.ActorEmail,
                request.ActorRoleSnapshot,
                request.ClientIp,
                request.CorrelationId,
                domainCategory,
                domainAction,
                request.EntityType,
                request.EntityId,
                request.EntityDisplayName,
                request.Reason,
                diffs,
                previousRowHash,
                currentRowHash);

            dbContext.ActivityEvents.Add(entity);
            await dbContext.SaveChangesAsync(cancellationToken);

            return Result.Success(eventId);
        }
        finally
        {
            AppendGate.Release();
        }
    }

    public async Task<Result<Guid>> RecordCoalescedDraftCheckpointAsync(
        RecordDraftCheckpointRequest request,
        CancellationToken cancellationToken)
    {
        var coalesceKey = BuildCheckpointCacheKey(
            request.ActorUserId,
            request.EntityType,
            request.EntityId);

        if (!request.IsWizardExit)
        {
            var existingCheckpointId = await distributedCache.GetStringAsync(coalesceKey, cancellationToken);
            if (Guid.TryParse(existingCheckpointId, out var parsedCheckpointId))
            {
                return Result.Success(parsedCheckpointId);
            }
        }

        var checkpointReason = request.IsWizardExit
            ? $"Wizard exit checkpoint at step {request.ActiveStepNumber}"
            : $"Autosave checkpoint at step {request.ActiveStepNumber}";

        var recordResult = await RecordEventAsync(
            new RecordAuditEventRequest(
                request.ActorUserId,
                request.ActorEmail,
                request.ActorRoleSnapshot,
                request.ClientIp,
                request.CorrelationId,
                AuditCategoryCode.ProfileLifecycle,
                AuditActionCode.DraftCheckpoint,
                request.EntityType,
                request.EntityId,
                request.EntityDisplayName,
                checkpointReason,
                request.PreviousSnapshotJson,
                request.CurrentSnapshotJson),
            cancellationToken);

        if (recordResult.IsFailure)
        {
            return recordResult;
        }

        if (request.IsWizardExit)
        {
            await distributedCache.RemoveAsync(coalesceKey, cancellationToken);
        }
        else
        {
            await distributedCache.SetStringAsync(
                coalesceKey,
                recordResult.Value.ToString("D", CultureInfo.InvariantCulture),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = CoalesceWindow },
                cancellationToken);
        }

        return recordResult;
    }

    public string GenerateMdHhsChangeLogSummary(
        string previousSnapshotJson,
        string currentSnapshotJson,
        IReadOnlyList<string> updatedDocumentTypes) =>
        jsonDiffEngine.GenerateMdHhsChangeLogSummary(
            previousSnapshotJson,
            currentSnapshotJson,
            updatedDocumentTypes);

    public async Task<Result<AuditSummaryDto>> GetSummaryAsync(
        Guid currentUserId,
        bool hasFullAuditAccess,
        CancellationToken cancellationToken)
    {
        var query = dbContext.ActivityEvents.AsNoTracking();
        if (!hasFullAuditAccess)
        {
            query = query.Where(activityEvent => activityEvent.ActorUserId == currentUserId);
        }

        var thirtyDaysAgo = dateTimeProvider.UtcNow.AddDays(-30);

        var totalLoggedEvents30d = await query
            .CountAsync(activityEvent => activityEvent.TimestampUtc >= thirtyDaysAgo, cancellationToken);

        var profilesCreatedAndPublished = await query
            .CountAsync(
                activityEvent =>
                    (activityEvent.EntityType == "Practitioner" || activityEvent.EntityType == "Organization") &&
                    (activityEvent.Action == AuditAction.Created || activityEvent.Action == AuditAction.PushSucceeded),
                cancellationToken);

        var pushSucceededCount = await query
            .CountAsync(activityEvent => activityEvent.Action == AuditAction.PushSucceeded, cancellationToken);

        var pushFailedCount = await query
            .CountAsync(activityEvent => activityEvent.Action == AuditAction.PushFailed, cancellationToken);

        var dispatchesCount = pushSucceededCount + pushFailedCount;
        var successRate = dispatchesCount == 0
            ? 100.0
            : Math.Round(pushSucceededCount * 100.0 / dispatchesCount, 1);

        var adminDeletesAndRbacChangesCount = await query
            .CountAsync(
                activityEvent =>
                    activityEvent.Action == AuditAction.SoftDeleted ||
                    activityEvent.Action == AuditAction.DocumentArchived ||
                    activityEvent.Action == AuditAction.RolePermissionUpdated ||
                    activityEvent.Action == AuditAction.UserStatusChanged ||
                    activityEvent.Action == AuditAction.UserRoleChanged,
                cancellationToken);

        return Result.Success(new AuditSummaryDto(
            totalLoggedEvents30d,
            profilesCreatedAndPublished,
            dispatchesCount,
            successRate,
            adminDeletesAndRbacChangesCount));
    }

    public async Task<Result<PagedResult<AuditEventSummaryDto>>> GetPagedAuditEventsAsync(
        AuditQueryParameters query,
        Guid currentUserId,
        bool hasFullAuditAccess,
        CancellationToken cancellationToken)
    {
        var normalizedPage = Math.Max(1, query.Page);
        var normalizedPageSize = Math.Clamp(query.PageSize, 1, 200);

        var filteredQuery = BuildFilteredQuery(query, currentUserId, hasFullAuditAccess);
        var sortedQuery = ApplySort(filteredQuery, query.SortBy, query.SortDir);

        var totalCount = await sortedQuery.CountAsync(cancellationToken);

        var rows = await sortedQuery
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(row => new AuditEventSummaryDto(
            row.SequenceNumber,
            row.EventId,
            row.TimestampUtc,
            row.ActorUserId,
            row.ActorEmail,
            row.ActorRoleSnapshot,
            row.CorrelationId,
            (AuditCategoryCode)row.Category,
            (AuditActionCode)row.Action,
            row.EntityType,
            row.EntityId,
            row.EntityDisplayName,
            row.Reason,
            row.BeforeAfterDiff?.Count ?? 0,
            row.CurrentRowHash)).ToArray();

        return Result.Success(new PagedResult<AuditEventSummaryDto>(
            items,
            normalizedPage,
            normalizedPageSize,
            totalCount));
    }

    public async Task<Result<AuditEventDetailResponse>> GetAuditEventByIdAsync(
        Guid eventId,
        Guid currentUserId,
        bool hasFullAuditAccess,
        CancellationToken cancellationToken)
    {
        var row = await BuildReadQuery()
            .Where(activityEvent => activityEvent.EventId == eventId)
            .Where(activityEvent => hasFullAuditAccess || activityEvent.ActorUserId == currentUserId)
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return Error.NotFound("ActivityAudit.EventNotFound", $"Audit event '{eventId}' was not found.");
        }

        var diffList = row.BeforeAfterDiff ?? [];
        var diffDtos = diffList
            .Select(diff => new AuditFieldDiffDto(
                diff.FieldPath,
                diff.FieldLabel,
                diff.BeforeValue,
                diff.AfterValue))
            .ToArray();

        var changeLogPreview = jsonDiffEngine.GenerateChangeLogPreview(
            diffList,
            row.EntityDisplayName,
            row.Action.ToString(),
            row.Reason);

        return Result.Success(new AuditEventDetailResponse(
            row.SequenceNumber,
            row.EventId,
            row.TimestampUtc,
            row.ActorUserId,
            row.ActorEmail,
            row.ActorRoleSnapshot,
            row.ClientIp,
            row.CorrelationId,
            (AuditCategoryCode)row.Category,
            (AuditActionCode)row.Action,
            row.EntityType,
            row.EntityId,
            row.EntityDisplayName,
            row.Reason,
            diffDtos,
            row.PreviousRowHash,
            row.CurrentRowHash,
            changeLogPreview));
    }

    public async Task<Result<AuditChainVerificationResponse>> VerifyHashChainAsync(
        CancellationToken cancellationToken)
    {
        IQueryable<ActivityEventEntity> query = dbContext.Database.IsRelational()
            ? dbContext.ActivityEvents.AsNoTracking()
            : dbContext.ActivityEvents;

        var orderedRows = await query
            .OrderBy(activityEvent => activityEvent.SequenceNumber)
            .ToListAsync(cancellationToken);

        var expectedPreviousHash = AuditHashChainCalculator.GenesisHash;
        long verifiedCount = 0;

        foreach (var row in orderedRows)
        {
            if (!string.Equals(row.PreviousRowHash, expectedPreviousHash, StringComparison.Ordinal))
            {
                return Result.Success(new AuditChainVerificationResponse(
                    IsValid: false,
                    VerifiedCount: verifiedCount,
                    BrokenAtSequenceNumber: row.SequenceNumber));
            }

            var recomputedHash = AuditHashChainCalculator.ComputeEntityHash(row);
            if (!string.Equals(row.CurrentRowHash, recomputedHash, StringComparison.Ordinal))
            {
                return Result.Success(new AuditChainVerificationResponse(
                    IsValid: false,
                    VerifiedCount: verifiedCount,
                    BrokenAtSequenceNumber: row.SequenceNumber));
            }

            verifiedCount++;
            expectedPreviousHash = row.CurrentRowHash;
        }

        return Result.Success(new AuditChainVerificationResponse(
            IsValid: true,
            VerifiedCount: verifiedCount,
            BrokenAtSequenceNumber: null));
    }

    public async Task<Result<byte[]>> ExportFilteredCsvAsync(
        AuditQueryParameters query,
        Guid currentUserId,
        bool hasFullAuditAccess,
        CancellationToken cancellationToken)
    {
        var rows = await BuildFilteredQuery(query, currentUserId, hasFullAuditAccess)
            .OrderByDescending(activityEvent => activityEvent.SequenceNumber)
            .Take(5000)
            .ToListAsync(cancellationToken);

        var csvBuilder = new StringBuilder();
        csvBuilder.AppendLine(
            "SequenceNumber,EventId,TimestampUtc,ActorEmail,ActorRoleSnapshot,ClientIp,CorrelationId,Category,Action,EntityType,EntityId,EntityDisplayName,Reason,DiffCount,PreviousRowHash,CurrentRowHash");

        foreach (var row in rows)
        {
            var fields = new[]
            {
                row.SequenceNumber.ToString(CultureInfo.InvariantCulture),
                row.EventId.ToString("D", CultureInfo.InvariantCulture),
                row.TimestampUtc.ToString("O", CultureInfo.InvariantCulture),
                row.ActorEmail,
                row.ActorRoleSnapshot,
                row.ClientIp,
                row.CorrelationId,
                row.Category.ToString(),
                row.Action.ToString(),
                row.EntityType,
                row.EntityId.ToString("D", CultureInfo.InvariantCulture),
                row.EntityDisplayName,
                row.Reason ?? string.Empty,
                (row.BeforeAfterDiff?.Count ?? 0).ToString(CultureInfo.InvariantCulture),
                row.PreviousRowHash,
                row.CurrentRowHash,
            };

            csvBuilder.AppendLine(string.Join(',', fields.Select(EscapeCsvCell)));
        }

        return Result.Success(Encoding.UTF8.GetBytes(csvBuilder.ToString()));
    }

    private IQueryable<ActivityEventEntity> BuildFilteredQuery(
        AuditQueryParameters query,
        Guid currentUserId,
        bool hasFullAuditAccess)
    {
        var queryable = BuildReadQuery();

        if (!hasFullAuditAccess)
        {
            queryable = queryable.Where(activityEvent => activityEvent.ActorUserId == currentUserId);
        }

        if (query.Category.HasValue)
        {
            var domainCategory = (AuditCategory)query.Category.Value;
            queryable = queryable.Where(activityEvent => activityEvent.Category == domainCategory);
        }

        if (query.Action.HasValue)
        {
            var domainAction = (AuditAction)query.Action.Value;
            queryable = queryable.Where(activityEvent => activityEvent.Action == domainAction);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            var normalizedEntityType = query.EntityType.Trim();
            queryable = queryable.Where(activityEvent => activityEvent.EntityType == normalizedEntityType);
        }

        if (query.EntityId.HasValue)
        {
            queryable = queryable.Where(activityEvent => activityEvent.EntityId == query.EntityId.Value);
        }

        if (query.FromUtc.HasValue)
        {
            queryable = queryable.Where(activityEvent => activityEvent.TimestampUtc >= query.FromUtc.Value);
        }

        if (query.ToUtc.HasValue)
        {
            queryable = queryable.Where(activityEvent => activityEvent.TimestampUtc <= query.ToUtc.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var searchTerm = query.Search.Trim();
            queryable = queryable.Where(activityEvent =>
                activityEvent.ActorEmail.Contains(searchTerm) ||
                activityEvent.EntityDisplayName.Contains(searchTerm) ||
                activityEvent.CorrelationId.Contains(searchTerm) ||
                (activityEvent.Reason != null && activityEvent.Reason.Contains(searchTerm)));
        }

        return queryable;
    }

    private IQueryable<ActivityEventEntity> BuildReadQuery() =>
        dbContext.Database.IsRelational()
            ? dbContext.ActivityEvents.AsNoTracking()
            : dbContext.ActivityEvents;

    private static IQueryable<ActivityEventEntity> ApplySort(
        IQueryable<ActivityEventEntity> queryable,
        string? sortBy,
        string? sortDir)
    {
        var isAscending = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);
        return (sortBy?.ToLowerInvariant()) switch
        {
            "timestamputc" => isAscending
                ? queryable.OrderBy(e => e.TimestampUtc)
                : queryable.OrderByDescending(e => e.TimestampUtc),
            "actoremail" => isAscending
                ? queryable.OrderBy(e => e.ActorEmail)
                : queryable.OrderByDescending(e => e.ActorEmail),
            "category" => isAscending
                ? queryable.OrderBy(e => e.Category)
                : queryable.OrderByDescending(e => e.Category),
            "action" => isAscending
                ? queryable.OrderBy(e => e.Action)
                : queryable.OrderByDescending(e => e.Action),
            "entitytype" => isAscending
                ? queryable.OrderBy(e => e.EntityType)
                : queryable.OrderByDescending(e => e.EntityType),
            "entitydisplayname" => isAscending
                ? queryable.OrderBy(e => e.EntityDisplayName)
                : queryable.OrderByDescending(e => e.EntityDisplayName),
            _ => isAscending
                ? queryable.OrderBy(e => e.SequenceNumber)
                : queryable.OrderByDescending(e => e.SequenceNumber),
        };
    }

    private IReadOnlyList<AuditFieldDiff> BuildFieldDiffList(RecordAuditEventRequest request)
    {
        var resultList = new List<AuditFieldDiff>();

        if (request.ExplicitDiffs is { Count: > 0 })
        {
            resultList.AddRange(request.ExplicitDiffs.Select(diffDto => new AuditFieldDiff
            {
                FieldPath = diffDto.FieldPath,
                FieldLabel = diffDto.FieldLabel,
                BeforeValue = diffDto.BeforeValue,
                AfterValue = diffDto.AfterValue,
            }));
        }

        if (!string.IsNullOrWhiteSpace(request.PreviousSnapshotJson) ||
            !string.IsNullOrWhiteSpace(request.CurrentSnapshotJson))
        {
            resultList.AddRange(jsonDiffEngine.ComputeDiffs(
                request.PreviousSnapshotJson,
                request.CurrentSnapshotJson));
        }

        return resultList;
    }

    private static string BuildCheckpointCacheKey(Guid actorUserId, string entityType, Guid entityId) =>
        $"audit:draft-checkpoint:{actorUserId:D}:{entityType}:{entityId:D}";

    private static string EscapeCsvCell(string rawValue)
    {
        if (rawValue.Contains(',', StringComparison.Ordinal) ||
            rawValue.Contains('"', StringComparison.Ordinal) ||
            rawValue.Contains('\n', StringComparison.Ordinal) ||
            rawValue.Contains('\r', StringComparison.Ordinal))
        {
            return $"\"{rawValue.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        return rawValue;
    }
}
