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

        var authorizedBridges = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in orderedRows)
        {
            if (row.Action == AuditAction.AuditLogsPurged && row.BeforeAfterDiff is { Count: > 0 })
            {
                var recomputedPurgeRowHash = AuditHashChainCalculator.ComputeEntityHash(row);
                if (!string.Equals(row.CurrentRowHash, recomputedPurgeRowHash, StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (var diff in row.BeforeAfterDiff)
                {
                    if (string.Equals(diff.FieldPath, "AuthorizedChainBridge", StringComparison.Ordinal) &&
                        !string.IsNullOrWhiteSpace(diff.AfterValue))
                    {
                        authorizedBridges.Add(diff.AfterValue);
                    }
                }
            }
        }

        var expectedPreviousHash = AuditHashChainCalculator.GenesisHash;
        long verifiedCount = 0;

        foreach (var row in orderedRows)
        {
            var bridgeToken = $"{row.SequenceNumber.ToString(CultureInfo.InvariantCulture)}:{row.PreviousRowHash}";
            var isExpectedLink = string.Equals(row.PreviousRowHash, expectedPreviousHash, StringComparison.Ordinal)
                || authorizedBridges.Contains(bridgeToken);

            if (!isExpectedLink)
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

    public async Task<Result<PurgeAuditLogsResponse>> PurgeAuditLogsAsync(
        PurgeAuditLogsRequest request,
        AuditActorContext actorContext,
        CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Reason))
        {
            return Error.Validation(
                "ActivityAudit.PurgeReasonRequired",
                "A mandatory purge reason is required for audit compliance.");
        }

        var hasCutoff = request.OlderThanUtc.HasValue;
        var hasIds = request.EventIds is { Count: > 0 };
        if (!hasCutoff && !hasIds)
        {
            return Error.Validation(
                "ActivityAudit.PurgeCriteriaRequired",
                "Specify either a cutoff date (OlderThanUtc) or one or more EventIds to purge.");
        }

        var trimmedReason = request.Reason.Trim();
        var normalizedCutoffUtc = request.OlderThanUtc.HasValue
            ? (request.OlderThanUtc.Value.Kind == DateTimeKind.Utc
                ? request.OlderThanUtc.Value
                : request.OlderThanUtc.Value.ToUniversalTime())
            : (DateTime?)null;
        var targetIdSet = request.EventIds is { Count: > 0 }
            ? request.EventIds.ToHashSet()
            : null;

        await AppendGate.WaitAsync(cancellationToken);
        try
        {
            var allEvents = await dbContext.ActivityEvents
                .OrderBy(activityEvent => activityEvent.SequenceNumber)
                .ToListAsync(cancellationToken);

            var toDelete = allEvents
                .Where(activityEvent =>
                    (normalizedCutoffUtc.HasValue && activityEvent.TimestampUtc < normalizedCutoffUtc.Value) ||
                    (targetIdSet is not null && targetIdSet.Contains(activityEvent.EventId)))
                .ToList();

            if (toDelete.Count == 0)
            {
                return Error.Validation(
                    "ActivityAudit.NoMatchingEvents",
                    "No activity log events matched the specified purge criteria.");
            }

            var deleteIds = toDelete.Select(e => e.EventId).ToHashSet();
            var remaining = allEvents
                .Where(e => !deleteIds.Contains(e.EventId))
                .ToList();

            var purgeDiffs = new List<AuditFieldDiff>
            {
                new()
                {
                    FieldPath = "PurgedCount",
                    FieldLabel = "Purged Events Count",
                    BeforeValue = allEvents.Count.ToString(CultureInfo.InvariantCulture),
                    AfterValue = remaining.Count.ToString(CultureInfo.InvariantCulture),
                },
                new()
                {
                    FieldPath = "PurgeCriteria",
                    FieldLabel = "Purge Criteria",
                    BeforeValue = string.Empty,
                    AfterValue = normalizedCutoffUtc.HasValue
                        ? $"OlderThanUtc < {normalizedCutoffUtc.Value:O}"
                        : $"Selected EventIds ({toDelete.Count})",
                },
            };

            if (remaining.Count > 0 &&
                !string.Equals(remaining[0].PreviousRowHash, AuditHashChainCalculator.GenesisHash, StringComparison.Ordinal))
            {
                purgeDiffs.Add(new AuditFieldDiff
                {
                    FieldPath = "AuthorizedChainBridge",
                    FieldLabel = $"Retained Chain Start #{remaining[0].SequenceNumber}",
                    BeforeValue = "Purged",
                    AfterValue = $"{remaining[0].SequenceNumber.ToString(CultureInfo.InvariantCulture)}:{remaining[0].PreviousRowHash}",
                });
            }

            for (var index = 1; index < remaining.Count; index++)
            {
                if (!string.Equals(remaining[index].PreviousRowHash, remaining[index - 1].CurrentRowHash, StringComparison.Ordinal))
                {
                    purgeDiffs.Add(new AuditFieldDiff
                    {
                        FieldPath = "AuthorizedChainBridge",
                        FieldLabel = $"Retained Chain Bridge #{remaining[index].SequenceNumber}",
                        BeforeValue = "Purged",
                        AfterValue = $"{remaining[index].SequenceNumber.ToString(CultureInfo.InvariantCulture)}:{remaining[index].PreviousRowHash}",
                    });
                }
            }

            dbContext.ActivityEvents.RemoveRange(toDelete);
            await dbContext.SaveChangesAsync(cancellationToken);

            var previousRowHash = remaining.Count > 0
                ? remaining[^1].CurrentRowHash
                : AuditHashChainCalculator.GenesisHash;

            var purgeEventId = Guid.NewGuid();
            var timestampUtc = dateTimeProvider.UtcNow;
            var displayName = $"Purged {toDelete.Count} Audit Event(s)";
            var currentRowHash = AuditHashChainCalculator.ComputeRowHash(
                previousRowHash,
                purgeEventId,
                timestampUtc,
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategory.DatabaseMaintenance,
                AuditAction.AuditLogsPurged,
                "ActivityAudit",
                purgeEventId,
                displayName,
                trimmedReason,
                purgeDiffs);

            var purgeAuditEntity = ActivityEventEntity.Create(
                purgeEventId,
                timestampUtc,
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategory.DatabaseMaintenance,
                AuditAction.AuditLogsPurged,
                "ActivityAudit",
                purgeEventId,
                displayName,
                trimmedReason,
                purgeDiffs,
                previousRowHash,
                currentRowHash);

            dbContext.ActivityEvents.Add(purgeAuditEntity);
            await dbContext.SaveChangesAsync(cancellationToken);

            return Result.Success(new PurgeAuditLogsResponse(toDelete.Count, purgeEventId));
        }
        finally
        {
            AppendGate.Release();
        }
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
                DateTime.SpecifyKind(row.TimestampUtc, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture),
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

        if (query.EventId.HasValue)
        {
            queryable = queryable.Where(activityEvent => activityEvent.EventId == query.EventId.Value);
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
