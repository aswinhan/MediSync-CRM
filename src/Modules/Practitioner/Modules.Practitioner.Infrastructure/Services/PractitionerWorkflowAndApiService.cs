namespace Modules.Practitioner.Infrastructure.Services;

public sealed class PractitionerWorkflowAndApiService(
    PractitionerDbContext dbContext,
    TaxIdProtector taxIdProtector,
    IAuditModuleApi auditModuleApi,
    IDocumentsModuleApi documentsModuleApi,
    IDateTimeProvider dateTimeProvider,
    IValidator<PatchPractitionerDraftRequest> draftValidator,
    IValidator<PractitionerDocumentDto> completeValidator)
    : IPractitionerModuleApi, IPractitionerWorkflowService, IPractitionerReadService
{
    public Task<Result<PractitionerModuleStatusResponse>> ReadModuleStatusAsync(
        CancellationToken cancellationToken)
    {
        var response = new PractitionerModuleStatusResponse(
            "Practitioner",
            PractitionerDbContext.SchemaName,
            true,
            dateTimeProvider.UtcNow);

        return Task.FromResult(Result.Success(response));
    }

    public async Task<Result<PagedPractitionersResponse>> QueryPagedAsync(
        PractitionerQueryParameters query,
        CancellationToken cancellationToken)
    {
        var normalizedPage = Math.Max(1, query.Page);
        var normalizedPageSize = Math.Clamp(query.PageSize, 1, 200);

        IQueryable<PractitionerProfileEntity> queryable = dbContext.PractitionerProfiles.AsNoTracking();

        if (query.ProfileStatus.HasValue)
        {
            var status = (PractitionerProfileStatus)query.ProfileStatus.Value;
            queryable = queryable.Where(profile => profile.ProfileStatus == status);
        }

        if (query.PsvStatus.HasValue)
        {
            var psvStatus = (PractitionerPsvStatus)query.PsvStatus.Value;
            queryable = queryable.Where(profile => profile.PsvStatus == psvStatus);
        }

        if (query.SyncStatus.HasValue)
        {
            var syncStatus = (PractitionerSyncStatus)query.SyncStatus.Value;
            queryable = queryable.Where(profile => profile.SyncStatus == syncStatus);
        }

        if (!string.IsNullOrWhiteSpace(query.ExpiryWindowDays) &&
            !string.Equals(query.ExpiryWindowDays.Trim(), "all", StringComparison.OrdinalIgnoreCase))
        {
            var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow);
            var trimmedWindow = query.ExpiryWindowDays.Trim();
            if (string.Equals(trimmedWindow, "expired", StringComparison.OrdinalIgnoreCase))
            {
                queryable = queryable.Where(profile =>
                    profile.NearestDocumentExpiryUtc != null &&
                    profile.NearestDocumentExpiryUtc < today);
            }
            else if (int.TryParse(trimmedWindow, out var parsedDays))
            {
                if (parsedDays <= 0)
                {
                    queryable = queryable.Where(profile =>
                        profile.NearestDocumentExpiryUtc != null &&
                        profile.NearestDocumentExpiryUtc < today);
                }
                else
                {
                    var threshold = today.AddDays(Math.Clamp(parsedDays, 1, 365));
                    queryable = queryable.Where(profile =>
                        profile.NearestDocumentExpiryUtc != null &&
                        profile.NearestDocumentExpiryUtc <= threshold);
                }
            }
        }

        var candidateEntities = await queryable.ToListAsync(cancellationToken);

        IEnumerable<PractitionerProfileEntity> filtered = candidateEntities;

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var rawSearch = query.Search.Trim();
            var normalizedDigits = TaxIdProtector.ExtractDigits(rawSearch);
            var candidateTaxHash = normalizedDigits.Length == 9
                ? taxIdProtector.ComputeDeterministicHash(normalizedDigits)
                : string.Empty;

            filtered = filtered.Where(profile =>
                profile.DisplayName.Contains(rawSearch, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(profile.NpiNumber) &&
                    profile.NpiNumber.Contains(rawSearch, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(profile.SalesforceProfileId) &&
                    profile.SalesforceProfileId.Contains(rawSearch, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(candidateTaxHash) &&
                    string.Equals(profile.TaxIdHash, candidateTaxHash, StringComparison.OrdinalIgnoreCase)));
        }

        var isDescending = string.Equals(query.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        filtered = (query.SortBy?.ToLowerInvariant()) switch
        {
            "displayname" => isDescending
                ? filtered.OrderByDescending(profile => profile.DisplayName)
                : filtered.OrderBy(profile => profile.DisplayName),
            "npinumber" => isDescending
                ? filtered.OrderByDescending(profile => profile.NpiNumber ?? string.Empty)
                : filtered.OrderBy(profile => profile.NpiNumber ?? string.Empty),
            "completionpercentage" => isDescending
                ? filtered.OrderByDescending(profile => profile.CompletionPercentage)
                : filtered.OrderBy(profile => profile.CompletionPercentage),
            "profilestatus" => isDescending
                ? filtered.OrderByDescending(profile => profile.ProfileStatus.ToString())
                : filtered.OrderBy(profile => profile.ProfileStatus.ToString()),
            "psvstatus" => isDescending
                ? filtered.OrderByDescending(profile => profile.PsvStatus.ToString())
                : filtered.OrderBy(profile => profile.PsvStatus.ToString()),
            "syncstatus" => isDescending
                ? filtered.OrderByDescending(profile => profile.SyncStatus.ToString())
                : filtered.OrderBy(profile => profile.SyncStatus.ToString()),
            "lastsyncedatutc" => isDescending
                ? filtered.OrderByDescending(profile => profile.LastSyncedAtUtc)
                : filtered.OrderBy(profile => profile.LastSyncedAtUtc),
            "nearestdocumentexpiryutc" => isDescending
                ? filtered.OrderByDescending(profile => profile.NearestDocumentExpiryUtc)
                : filtered.OrderBy(profile => profile.NearestDocumentExpiryUtc),
            _ => isDescending
                ? filtered.OrderByDescending(profile => profile.UpdatedAtUtc ?? profile.CreatedAtUtc)
                : filtered.OrderBy(profile => profile.UpdatedAtUtc ?? profile.CreatedAtUtc),
        };

        var materialised = filtered.ToList();
        var totalCount = materialised.Count;
        var pageItems = materialised
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(profile => profile.ToSummaryDto())
            .ToArray();

        return Result.Success(new PagedPractitionersResponse(
            pageItems,
            normalizedPage,
            normalizedPageSize,
            totalCount));
    }

    public async Task<Result<PractitionerDetailDto>> GetByIdAsync(
        Guid practitionerId,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.PractitionerProfiles
            .AsNoTracking()
            .SingleOrDefaultAsync(profile => profile.Id == practitionerId, cancellationToken);

        if (entity is null)
        {
            return Error.NotFound(
                "Practitioner.NotFound",
                $"Practitioner '{practitionerId}' was not found.");
        }

        IReadOnlyDictionary<Guid, long>? documentSizesById = null;
        var docsResult = await documentsModuleApi.GetDocumentsByEntityAsync(
            CredentialingEntityType.Practitioner,
            practitionerId,
            cancellationToken);
        if (docsResult is { IsSuccess: true } && docsResult.Value.Count > 0)
        {
            documentSizesById = docsResult.Value.ToDictionary(doc => doc.DocumentId, doc => doc.SizeBytes);
        }

        return Result.Success(entity.ToDetailDto(
            documentSizesById,
            DateOnly.FromDateTime(dateTimeProvider.UtcNow)));
    }

    public async Task<Result<PractitionerDetailDto>> CreateDraftAsync(
        CreatePractitionerDraftRequest request,
        PractitionerActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow);
        var domainDocument = request.ProfileDocument.ToDomainDocument(today);
        var rawTaxId = request.ProfileDocument.PractitionerIdentity.TaxIdRaw;
        var (encryptedTaxId, last4, taxIdHash) = !string.IsNullOrWhiteSpace(rawTaxId) &&
            !rawTaxId.Contains('*', StringComparison.Ordinal)
                ? taxIdProtector.Protect(rawTaxId)
                : (string.Empty, string.Empty, string.Empty);

        var entity = PractitionerProfileEntity.CreateDraft(
            Guid.NewGuid(),
            domainDocument,
            encryptedTaxId,
            last4,
            taxIdHash);

        dbContext.PractitionerProfiles.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategoryCode.ProfileLifecycle,
                AuditActionCode.Created,
                "Practitioner",
                entity.Id,
                entity.DisplayName,
                "Created Practitioner CVO draft",
                CurrentSnapshotJson: JsonSerializer.Serialize(entity.ProfileDocument)),
            cancellationToken);

        return Result.Success(entity.ToDetailDto(today: today));
    }

    public async Task<Result<PractitionerDetailDto>> PatchDraftAsync(
        Guid practitionerId,
        PatchPractitionerDraftRequest request,
        string? ifMatchRowVersion,
        int activeStepNumber,
        bool isWizardExit,
        PractitionerActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var validationResult = await draftValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var validationErrors = validationResult.Errors
                .Select(failure => Error.Validation(failure.PropertyName, failure.ErrorMessage))
                .ToArray();

            return Error.Validation(
                "Practitioner.DraftValidationFailed",
                "Draft payload violated schema or length constraints.",
                validationErrors);
        }

        var entity = await dbContext.PractitionerProfiles
            .SingleOrDefaultAsync(profile => profile.Id == practitionerId, cancellationToken);

        if (entity is null)
        {
            return Error.NotFound(
                "Practitioner.NotFound",
                $"Practitioner '{practitionerId}' was not found.");
        }

        if (HasConcurrencyConflict(entity.RowVersion, ifMatchRowVersion))
        {
            return Error.Conflict(
                "Practitioner.ConcurrencyConflict",
                "The practitioner profile was modified by another user. Refresh before saving.");
        }

        var previousJson = JsonSerializer.Serialize(entity.ProfileDocument);
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow);
        var updatedDomainDocument = request.ProfileDocument.ToDomainDocument(today);

        string? encryptedTaxId = null;
        string? last4 = null;
        string? taxIdHash = null;
        if (!string.IsNullOrWhiteSpace(request.ProfileDocument.PractitionerIdentity.TaxIdRaw) &&
            !request.ProfileDocument.PractitionerIdentity.TaxIdRaw.Contains('*', StringComparison.Ordinal))
        {
            (encryptedTaxId, last4, taxIdHash) = taxIdProtector.Protect(
                request.ProfileDocument.PractitionerIdentity.TaxIdRaw);
        }

        entity.ApplyDraftPatch(updatedDomainDocument, encryptedTaxId, last4, taxIdHash);

        var nearestDocumentExpiry = await documentsModuleApi.GetNearestExpirationDateAsync(
            CredentialingEntityType.Practitioner,
            entity.Id,
            cancellationToken);

        if (nearestDocumentExpiry.IsSuccess && nearestDocumentExpiry.Value.HasValue)
        {
            var currentNearest = entity.NearestDocumentExpiryUtc;
            var mergedNearest = !currentNearest.HasValue || nearestDocumentExpiry.Value.Value < currentNearest.Value
                ? nearestDocumentExpiry.Value
                : currentNearest;
            entity.SetNearestDocumentExpiry(mergedNearest);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Error.Conflict(
                "Practitioner.ConcurrencyConflict",
                "The practitioner profile was updated concurrently.");
        }

        var currentJson = JsonSerializer.Serialize(entity.ProfileDocument);

        await auditModuleApi.RecordCoalescedDraftCheckpointAsync(
            new RecordDraftCheckpointRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                "Practitioner",
                entity.Id,
                entity.DisplayName,
                activeStepNumber,
                isWizardExit,
                previousJson,
                currentJson),
            cancellationToken);

        return Result.Success(entity.ToDetailDto(today: today));
    }

    public async Task<Result<PractitionerDetailDto>> PatchPsvAsync(
        Guid practitionerId,
        PatchPractitionerPsvRequest request,
        string? ifMatchRowVersion,
        PractitionerActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.PractitionerProfiles
            .SingleOrDefaultAsync(profile => profile.Id == practitionerId, cancellationToken);

        if (entity is null)
        {
            return Error.NotFound(
                "Practitioner.NotFound",
                $"Practitioner '{practitionerId}' was not found.");
        }

        if (entity.SyncStatus == PractitionerSyncStatus.EditLockedInCrm)
        {
            return Error.Locked(
                "Practitioner.EditLockedInCrm",
                "PSV and CVO records are currently edit-locked during an active Salesforce CRM transaction.");
        }

        if (HasConcurrencyConflict(entity.RowVersion, ifMatchRowVersion))
        {
            return Error.Conflict(
                "Practitioner.ConcurrencyConflict",
                "The practitioner profile was modified by another user.");
        }

        var previousJson = JsonSerializer.Serialize(entity.ProfileDocument.PsvDetails);
        var updatedPsv = request.PsvDetails.ToDomainPsvDetails();
        entity.ApplyPsvUpdate(updatedPsv);

        await dbContext.SaveChangesAsync(cancellationToken);

        var currentJson = JsonSerializer.Serialize(entity.ProfileDocument.PsvDetails);

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategoryCode.ProfileLifecycle,
                AuditActionCode.Updated,
                "Practitioner",
                entity.Id,
                entity.DisplayName,
                $"Updated Step 5 PSV verification ({entity.PsvStatus})",
                previousJson,
                currentJson),
            cancellationToken);

        return Result.Success(entity.ToDetailDto(today: DateOnly.FromDateTime(dateTimeProvider.UtcNow)));
    }

    public async Task<Result<PractitionerDetailDto>> CompleteAsync(
        Guid practitionerId,
        PractitionerActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.PractitionerProfiles
            .SingleOrDefaultAsync(profile => profile.Id == practitionerId, cancellationToken);

        if (entity is null)
        {
            return Error.NotFound(
                "Practitioner.NotFound",
                $"Practitioner '{practitionerId}' was not found.");
        }

        var decryptedTaxId = taxIdProtector.Unprotect(entity.TaxIdEncrypted);
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow);
        var documentForValidation = entity.ProfileDocument.ToContractDto(decryptedTaxId, today: today);

        var strictValidationResult = await completeValidator.ValidateAsync(
            documentForValidation,
            cancellationToken);

        if (!strictValidationResult.IsValid)
        {
            var errors = strictValidationResult.Errors
                .Select(failure => Error.Validation(failure.PropertyName, failure.ErrorMessage))
                .ToArray();

            return Error.Validation(
                "Practitioner.CompleteValidationFailed",
                "Practitioner profile did not pass strict MDHHS credentialing rules.",
                errors);
        }

        var previousStatus = entity.ProfileStatus;
        entity.MarkCompleted();
        await dbContext.SaveChangesAsync(cancellationToken);

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategoryCode.ProfileLifecycle,
                AuditActionCode.StatusChanged,
                "Practitioner",
                entity.Id,
                entity.DisplayName,
                "Marked Practitioner profile Completed and ready for Salesforce sync",
                ExplicitDiffs:
                [
                    new AuditFieldDiffDto(
                        "profileStatus",
                        "Profile Status",
                        previousStatus.ToString(),
                        entity.ProfileStatus.ToString()),
                ]),
            cancellationToken);

        return Result.Success(entity.ToDetailDto(today: today));
    }

    public async Task<Result<PractitionerDetailDto>> AmendAsync(
        Guid practitionerId,
        PractitionerActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.PractitionerProfiles
            .SingleOrDefaultAsync(profile => profile.Id == practitionerId, cancellationToken);

        if (entity is null)
        {
            return Error.NotFound(
                "Practitioner.NotFound",
                $"Practitioner '{practitionerId}' was not found.");
        }

        var previousStatus = entity.ProfileStatus;
        var frozenSnapshot = JsonSerializer.Deserialize<PractitionerProfileDocument>(
            JsonSerializer.Serialize(entity.ProfileDocument)) ?? new PractitionerProfileDocument();

        entity.BeginAmendment(frozenSnapshot);
        await dbContext.SaveChangesAsync(cancellationToken);

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategoryCode.ProfileLifecycle,
                AuditActionCode.StatusChanged,
                "Practitioner",
                entity.Id,
                entity.DisplayName,
                "Initiated post-publish amendment draft",
                ExplicitDiffs:
                [
                    new AuditFieldDiffDto(
                        "profileStatus",
                        "Profile Status",
                        previousStatus.ToString(),
                        entity.ProfileStatus.ToString()),
                ]),
            cancellationToken);

        return Result.Success(entity.ToDetailDto(today: DateOnly.FromDateTime(dateTimeProvider.UtcNow)));
    }

    public async Task<Result> SoftDeleteAsync(
        Guid practitionerId,
        DeletePractitionerRequest request,
        PractitionerActorContext actorContext,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return Result.Failure(Error.Validation(
                "Practitioner.DeleteReasonRequired",
                "A mandatory administrative deletion reason is required."));
        }

        var entity = await dbContext.PractitionerProfiles
            .SingleOrDefaultAsync(profile => profile.Id == practitionerId, cancellationToken);

        if (entity is null)
        {
            return Result.Failure(Error.NotFound(
                "Practitioner.NotFound",
                $"Practitioner '{practitionerId}' was not found."));
        }

        entity.MarkDeleted(dateTimeProvider.UtcNow, actorContext.ActorEmail, request.Reason.Trim());
        await dbContext.SaveChangesAsync(cancellationToken);

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategoryCode.ProfileLifecycle,
                AuditActionCode.SoftDeleted,
                "Practitioner",
                entity.Id,
                entity.DisplayName,
                request.Reason.Trim()),
            cancellationToken);

        return Result.Success();
    }

    public async Task<Result<PractitionerSnapshotForSyncDto>> GetCanonicalSnapshotAsync(
        Guid practitionerId,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.PractitionerProfiles
            .AsNoTracking()
            .SingleOrDefaultAsync(profile => profile.Id == practitionerId, cancellationToken);

        if (entity is null)
        {
            return Error.NotFound(
                "Practitioner.NotFound",
                $"Practitioner '{practitionerId}' was not found.");
        }

        var decryptedTaxId = taxIdProtector.Unprotect(entity.TaxIdEncrypted);

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow);
        return Result.Success(new PractitionerSnapshotForSyncDto(
            entity.Id,
            entity.SalesforceProfileId,
            entity.DisplayName,
            decryptedTaxId,
            entity.TaxIdLast4,
            entity.NpiNumber,
            (PractitionerProfileStatusCode)entity.ProfileStatus,
            (PractitionerPsvStatusCode)entity.PsvStatus,
            (PractitionerSyncStatusCode)entity.SyncStatus,
            entity.ProfileDocument.ToContractDto(decryptedTaxId, today: today),
            entity.LastPublishedSnapshot?.ToContractDto(decryptedTaxId, today: today)));
    }

    public async Task<Result> UpdateSyncOutcomeAsync(
        Guid practitionerId,
        ApplySalesforceSyncResultRequest request,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.PractitionerProfiles
            .SingleOrDefaultAsync(profile => profile.Id == practitionerId, cancellationToken);

        if (entity is null)
        {
            return Result.Failure(Error.NotFound(
                "Practitioner.NotFound",
                $"Practitioner '{practitionerId}' was not found."));
        }

        PractitionerProfileDocument? snapshot = null;
        if (request.CapturePublishedSnapshot)
        {
            snapshot = JsonSerializer.Deserialize<PractitionerProfileDocument>(
                JsonSerializer.Serialize(entity.ProfileDocument));
        }

        entity.ApplySyncOutcome(
            (PractitionerSyncStatus)request.SyncStatus,
            request.SalesforceProfileId,
            snapshot,
            dateTimeProvider.UtcNow);

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<PractitionerSyncQueueCandidateDto>>> GetSyncQueueCandidatesAsync(
        CancellationToken cancellationToken)
    {
        var candidates = await dbContext.PractitionerProfiles
            .AsNoTracking()
            .Where(profile =>
                profile.ProfileStatus == PractitionerProfileStatus.Completed ||
                profile.ProfileStatus == PractitionerProfileStatus.AmendmentDraft ||
                profile.ProfileStatus == PractitionerProfileStatus.Syncing ||
                profile.SyncStatus == PractitionerSyncStatus.Queued ||
                profile.SyncStatus == PractitionerSyncStatus.SyncFailed)
            .OrderByDescending(profile => profile.UpdatedAtUtc ?? profile.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        IReadOnlyList<PractitionerSyncQueueCandidateDto> result = candidates
            .Select(profile => new PractitionerSyncQueueCandidateDto(
                profile.Id,
                profile.SalesforceProfileId,
                profile.DisplayName,
                (PractitionerProfileStatusCode)profile.ProfileStatus,
                (PractitionerPsvStatusCode)profile.PsvStatus,
                (PractitionerSyncStatusCode)profile.SyncStatus,
                profile.CompletionPercentage,
                profile.ProfileStatus == PractitionerProfileStatus.AmendmentDraft || profile.LastPublishedSnapshot is not null,
                profile.ProfileDocument.EducationRecords.Count +
                    profile.ProfileDocument.PostGraduateMedicalTrainingRecords.Count +
                    profile.ProfileDocument.HospitalAffiliations.Count +
                    profile.ProfileDocument.LicensesAndCertifications.Count,
                profile.UpdatedAtUtc,
                profile.CreatedAtUtc))
            .ToArray();

        return Result.Success(result);
    }

    public async Task<Result<PractitionerDetailDto>> ApplySalesforcePullAsync(
        ApplySalesforcePullRequest request,
        CancellationToken cancellationToken)
    {
        var trimmedSfId = request.SalesforceProfileId.Trim();
        PractitionerProfileEntity? existingEntity = null;

        if (request.TargetProfileId.HasValue)
        {
            existingEntity = await dbContext.PractitionerProfiles
                .SingleOrDefaultAsync(
                    profile => profile.Id == request.TargetProfileId.Value,
                    cancellationToken);
        }

        existingEntity ??= await dbContext.PractitionerProfiles
            .SingleOrDefaultAsync(
                profile => profile.SalesforceProfileId == trimmedSfId,
                cancellationToken);

        var populated = request.PopulatedFields is null
            ? null
            : new HashSet<string>(request.PopulatedFields, StringComparer.OrdinalIgnoreCase);

        var rawTaxId = request.PulledDocument.PractitionerIdentity.TaxIdRaw;
        var hasValidPulledTaxId = !string.IsNullOrWhiteSpace(rawTaxId) &&
            !rawTaxId.Contains('*', StringComparison.Ordinal) &&
            TaxIdProtector.ExtractDigits(rawTaxId).Length > 0 &&
            (populated is null || populated.Contains("PractitionerIdentity.TaxIdRaw"));

        var (encryptedTaxId, last4, taxIdHash) = hasValidPulledTaxId
            ? taxIdProtector.Protect(rawTaxId)
            : (string.Empty, string.Empty, string.Empty);

        if (existingEntity is null)
        {
            var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow);
            var domainDoc = request.PulledDocument.ToDomainDocument(today);
            domainDoc.SubmissionDetails.SalesforceProfileId = trimmedSfId;

            var createdEntity = PractitionerProfileEntity.CreateDraft(
                Guid.NewGuid(),
                domainDoc,
                encryptedTaxId,
                last4,
                taxIdHash);

            createdEntity.ApplySyncOutcome(PractitionerSyncStatus.Synced, trimmedSfId, domainDoc);
            dbContext.PractitionerProfiles.Add(createdEntity);
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success(createdEntity.ToDetailDto(today: today));
        }

        var mergedToday = DateOnly.FromDateTime(dateTimeProvider.UtcNow);
        var mergedDoc = MergePulledPractitionerDocument(
            existingEntity.ProfileDocument,
            request.PulledDocument.ToDomainDocument(mergedToday),
            trimmedSfId,
            populated);

        var wasPublished = existingEntity.ProfileStatus == PractitionerProfileStatus.Published;
        existingEntity.ApplyDraftPatch(
            mergedDoc,
            hasValidPulledTaxId ? encryptedTaxId : null,
            hasValidPulledTaxId ? last4 : null,
            hasValidPulledTaxId ? taxIdHash : null);

        if (wasPublished)
        {
            existingEntity.ApplySyncOutcome(PractitionerSyncStatus.Synced, trimmedSfId, mergedDoc);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(existingEntity.ToDetailDto(today: mergedToday));
    }

    public async Task<Result<IReadOnlyDictionary<Guid, string>>> GetDisplayNamesByIdsAsync(
        IEnumerable<Guid> practitionerIds,
        CancellationToken cancellationToken)
    {
        var distinctIds = practitionerIds.Distinct().ToArray();
        if (distinctIds.Length == 0)
        {
            return Result.Success<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        }

        var namesById = await dbContext.PractitionerProfiles
            .AsNoTracking()
            .Where(profile => distinctIds.Contains(profile.Id))
            .Select(profile => new { profile.Id, profile.DisplayName })
            .ToDictionaryAsync(item => item.Id, item => item.DisplayName, cancellationToken);

        return Result.Success<IReadOnlyDictionary<Guid, string>>(namesById);
    }

    public async Task<Result<string?>> GetSalesforceProfileIdAsync(
        Guid practitionerId,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.PractitionerProfiles
            .AsNoTracking()
            .SingleOrDefaultAsync(profile => profile.Id == practitionerId, cancellationToken);

        if (entity is null)
        {
            return Result.Success<string?>(null);
        }

        var sfProfileId = !string.IsNullOrWhiteSpace(entity.SalesforceProfileId)
            ? entity.SalesforceProfileId.Trim()
            : entity.ProfileDocument.SubmissionDetails.SalesforceProfileId?.Trim();

        return Result.Success(string.IsNullOrWhiteSpace(sfProfileId) ? null : sfProfileId);
    }

    public async Task<Result> SyncReplacedDocumentAsync(
        Guid practitionerId,
        Guid priorDocumentId,
        Guid newDocumentId,
        string newFileName,
        DateOnly? newExpirationDate,
        string newStatus,
        DateOnly? nearestExpirationDate,
        CancellationToken cancellationToken,
        long? newSizeBytes = null)
    {
        var entity = await dbContext.PractitionerProfiles
            .SingleOrDefaultAsync(profile => profile.Id == practitionerId, cancellationToken);

        if (entity is null)
        {
            return Result.Success();
        }

        PractitionerProfileDocument? frozenSnapshot = null;
        if (entity.ProfileStatus == PractitionerProfileStatus.Published &&
            entity.LastPublishedSnapshot is null)
        {
            frozenSnapshot = JsonSerializer.Deserialize<PractitionerProfileDocument>(
                JsonSerializer.Serialize(entity.ProfileDocument));
        }

        var workingDocumentCopy = JsonSerializer.Deserialize<PractitionerProfileDocument>(
            JsonSerializer.Serialize(entity.ProfileDocument)) ?? entity.ProfileDocument;

        if (entity.ProfileStatus == PractitionerProfileStatus.Published)
        {
            entity.BeginAmendment(frozenSnapshot ?? workingDocumentCopy);
        }

        entity.ApplyReplacedDocumentReference(
            priorDocumentId,
            newDocumentId,
            newFileName,
            newExpirationDate,
            newStatus,
            nearestExpirationDate,
            frozenSnapshot,
            newSizeBytes);

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private static PractitionerProfileDocument MergePulledPractitionerDocument(
        PractitionerProfileDocument existing,
        PractitionerProfileDocument pulled,
        string salesforceProfileId,
        HashSet<string>? populated)
    {
        bool HasField(string key) => populated is null || populated.Contains(key);

        string? MergeString(string key, string? pulledValue, string? existingValue)
        {
            if (!string.IsNullOrWhiteSpace(pulledValue) && (HasField(key) || string.IsNullOrWhiteSpace(existingValue)))
            {
                return pulledValue.Trim();
            }

            return existingValue;
        }

        string MergeRequiredString(string key, string? pulledValue, string existingValue)
        {
            if (!string.IsNullOrWhiteSpace(pulledValue) && (HasField(key) || string.IsNullOrWhiteSpace(existingValue)))
            {
                return pulledValue.Trim();
            }

            return existingValue;
        }

        DateOnly? MergeDate(string key, DateOnly? pulledValue, DateOnly? existingValue) =>
            pulledValue.HasValue && (HasField(key) || !existingValue.HasValue)
                ? pulledValue.Value
                : existingValue;

        bool MergeBool(string key, bool pulledValue, bool existingValue) =>
            populated is not null
                ? (populated.Contains(key) ? pulledValue : existingValue)
                : (pulledValue || existingValue);

        List<string> MergeList(string key, List<string> pulledValues, List<string> existingValues) =>
            pulledValues.Count > 0 && (HasField(key) || existingValues.Count == 0)
                ? pulledValues.ToList()
                : existingValues.ToList();

        var existingAttestationSignature = existing.DisclosuresAndAttestations.AttestationSignature;
        var mergedAttestationSignature = MergeString(
            "DisclosuresAndAttestations.AttestationSignature",
            pulled.DisclosuresAndAttestations.AttestationSignature,
            existingAttestationSignature);

        return new PractitionerProfileDocument
        {
            SubmissionDetails = new SubmissionDetailsSection
            {
                SubmissionDate = MergeDate("SubmissionDetails.SubmissionDate", pulled.SubmissionDetails.SubmissionDate, existing.SubmissionDetails.SubmissionDate),
                SubmittedByEmail = MergeString("SubmissionDetails.SubmittedByEmail", pulled.SubmissionDetails.SubmittedByEmail, existing.SubmissionDetails.SubmittedByEmail),
                SalesforceProfileId = salesforceProfileId,
                SalesforceRecordTypeId = MergeString("SubmissionDetails.SalesforceRecordTypeId", pulled.SubmissionDetails.SalesforceRecordTypeId, existing.SubmissionDetails.SalesforceRecordTypeId),
            },
            PractitionerIdentity = new PractitionerIdentitySection
            {
                FirstName = MergeRequiredString("PractitionerIdentity.FirstName", pulled.PractitionerIdentity.FirstName, existing.PractitionerIdentity.FirstName),
                MiddleName = MergeString("PractitionerIdentity.MiddleName", pulled.PractitionerIdentity.MiddleName, existing.PractitionerIdentity.MiddleName),
                LastName = MergeRequiredString("PractitionerIdentity.LastName", pulled.PractitionerIdentity.LastName, existing.PractitionerIdentity.LastName),
                FormerLastName = MergeString("PractitionerIdentity.FormerLastName", pulled.PractitionerIdentity.FormerLastName, existing.PractitionerIdentity.FormerLastName),
                DateOfBirth = MergeDate("PractitionerIdentity.DateOfBirth", pulled.PractitionerIdentity.DateOfBirth, existing.PractitionerIdentity.DateOfBirth),
                TaxIdLast4 = existing.PractitionerIdentity.TaxIdLast4,
                IndividualNpi = MergeString("PractitionerIdentity.IndividualNpi", pulled.PractitionerIdentity.IndividualNpi, existing.PractitionerIdentity.IndividualNpi),
                IsMedicareProvider = MergeBool("PractitionerIdentity.IsMedicareProvider", pulled.PractitionerIdentity.IsMedicareProvider, existing.PractitionerIdentity.IsMedicareProvider),
                MedicareNumber = MergeString("PractitionerIdentity.MedicareNumber", pulled.PractitionerIdentity.MedicareNumber, existing.PractitionerIdentity.MedicareNumber),
            },
            OfficeAddress = new AddressDetailsSection
            {
                Street1 = MergeString("OfficeAddress.Street1", pulled.OfficeAddress.Street1, existing.OfficeAddress.Street1),
                Street2 = MergeString("OfficeAddress.Street2", pulled.OfficeAddress.Street2, existing.OfficeAddress.Street2),
                City = MergeString("OfficeAddress.City", pulled.OfficeAddress.City, existing.OfficeAddress.City),
                State = UsStateNormalizer.Normalize(MergeString("OfficeAddress.State", pulled.OfficeAddress.State, existing.OfficeAddress.State)),
                ZipCode = MergeString("OfficeAddress.ZipCode", pulled.OfficeAddress.ZipCode, existing.OfficeAddress.ZipCode),
                County = MergeString("OfficeAddress.County", pulled.OfficeAddress.County, existing.OfficeAddress.County),
            },
            HomeAddress = new AddressDetailsSection
            {
                Street1 = MergeString("HomeAddress.Street1", pulled.HomeAddress.Street1, existing.HomeAddress.Street1),
                Street2 = MergeString("HomeAddress.Street2", pulled.HomeAddress.Street2, existing.HomeAddress.Street2),
                City = MergeString("HomeAddress.City", pulled.HomeAddress.City, existing.HomeAddress.City),
                State = UsStateNormalizer.Normalize(MergeString("HomeAddress.State", pulled.HomeAddress.State, existing.HomeAddress.State)),
                ZipCode = MergeString("HomeAddress.ZipCode", pulled.HomeAddress.ZipCode, existing.HomeAddress.ZipCode),
                County = MergeString("HomeAddress.County", pulled.HomeAddress.County, existing.HomeAddress.County),
            },
            SameAsOfficeAddress = populated is not null
                ? (populated.Contains("SameAsOfficeAddress") ? pulled.SameAsOfficeAddress : existing.SameAsOfficeAddress)
                : existing.SameAsOfficeAddress,
            EducationRecords = pulled.EducationRecords.Count > 0 ? pulled.EducationRecords.ToList() : existing.EducationRecords.ToList(),
            PostGraduateMedicalTrainingRecords = pulled.PostGraduateMedicalTrainingRecords.Count > 0 ? pulled.PostGraduateMedicalTrainingRecords.ToList() : existing.PostGraduateMedicalTrainingRecords.ToList(),
            HospitalAffiliations = pulled.HospitalAffiliations.Count > 0 ? pulled.HospitalAffiliations.ToList() : existing.HospitalAffiliations.ToList(),
            LicensesAndCertifications = pulled.LicensesAndCertifications.Count > 0 ? pulled.LicensesAndCertifications.ToList() : existing.LicensesAndCertifications.ToList(),
            ProfessionalBackground = new ProfessionalBackgroundSection
            {
                Specialties = MergeList("ProfessionalBackground.Specialties", pulled.ProfessionalBackground.Specialties, existing.ProfessionalBackground.Specialties),
                OtherSpecialty = MergeString("ProfessionalBackground.OtherSpecialty", pulled.ProfessionalBackground.OtherSpecialty, existing.ProfessionalBackground.OtherSpecialty),
                LanguagesSpoken = MergeList("ProfessionalBackground.LanguagesSpoken", pulled.ProfessionalBackground.LanguagesSpoken, existing.ProfessionalBackground.LanguagesSpoken),
                CulturalCompetencyTrained = MergeString("ProfessionalBackground.CulturalCompetencyTrained", pulled.ProfessionalBackground.CulturalCompetencyTrained, existing.ProfessionalBackground.CulturalCompetencyTrained),
                CulturalCompetencyDetails = MergeString("ProfessionalBackground.CulturalCompetencyDetails", pulled.ProfessionalBackground.CulturalCompetencyDetails, existing.ProfessionalBackground.CulturalCompetencyDetails),
                CertificateOfLiability = MergeBool("ProfessionalBackground.CertificateOfLiability", pulled.ProfessionalBackground.CertificateOfLiability, existing.ProfessionalBackground.CertificateOfLiability),
                CertificateOfLiabilityExpirationDate = MergeDate("ProfessionalBackground.CertificateOfLiabilityExpirationDate", pulled.ProfessionalBackground.CertificateOfLiabilityExpirationDate, existing.ProfessionalBackground.CertificateOfLiabilityExpirationDate),
                CertificateOfLiabilityDocumentRef = existing.ProfessionalBackground.CertificateOfLiabilityDocumentRef,
                CurrentMalpracticeInsuranceCoverage = MergeString("ProfessionalBackground.CurrentMalpracticeInsuranceCoverage", pulled.ProfessionalBackground.CurrentMalpracticeInsuranceCoverage, existing.ProfessionalBackground.CurrentMalpracticeInsuranceCoverage),
                MalpracticeExpirationDate = MergeDate("ProfessionalBackground.MalpracticeExpirationDate", pulled.ProfessionalBackground.MalpracticeExpirationDate, existing.ProfessionalBackground.MalpracticeExpirationDate),
                MalpracticeDocumentRef = existing.ProfessionalBackground.MalpracticeDocumentRef,
                MalpracticeExplanation = MergeString("ProfessionalBackground.MalpracticeExplanation", pulled.ProfessionalBackground.MalpracticeExplanation, existing.ProfessionalBackground.MalpracticeExplanation),
            },
            WorkHistory = new WorkHistorySection
            {
                FiveYearWorkHistory = MergeBool("WorkHistory.FiveYearWorkHistory", pulled.WorkHistory.FiveYearWorkHistory, existing.WorkHistory.FiveYearWorkHistory),
                FiveYearWorkHistoryDocumentRef = existing.WorkHistory.FiveYearWorkHistoryDocumentRef,
                SixMonthEmploymentGap = MergeString("WorkHistory.SixMonthEmploymentGap", pulled.WorkHistory.SixMonthEmploymentGap, existing.WorkHistory.SixMonthEmploymentGap),
                GapStartDate = MergeDate("WorkHistory.GapStartDate", pulled.WorkHistory.GapStartDate, existing.WorkHistory.GapStartDate),
                GapEndDate = MergeDate("WorkHistory.GapEndDate", pulled.WorkHistory.GapEndDate, existing.WorkHistory.GapEndDate),
                GapActivity = MergeString("WorkHistory.GapActivity", pulled.WorkHistory.GapActivity, existing.WorkHistory.GapActivity),
                GapReason = MergeString("WorkHistory.GapReason", pulled.WorkHistory.GapReason, existing.WorkHistory.GapReason),
            },
            DisclosuresAndAttestations = new DisclosuresAndAttestationsSection
            {
                CanPerformEssentialDuties = MergeString("DisclosuresAndAttestations.CanPerformEssentialDuties", pulled.DisclosuresAndAttestations.CanPerformEssentialDuties, existing.DisclosuresAndAttestations.CanPerformEssentialDuties),
                CanPerformEssentialDutiesReason = MergeString("DisclosuresAndAttestations.CanPerformEssentialDutiesReason", pulled.DisclosuresAndAttestations.CanPerformEssentialDutiesReason, existing.DisclosuresAndAttestations.CanPerformEssentialDutiesReason),
                LackOfPresentIllegalDrugUse = MergeString("DisclosuresAndAttestations.LackOfPresentIllegalDrugUse", pulled.DisclosuresAndAttestations.LackOfPresentIllegalDrugUse, existing.DisclosuresAndAttestations.LackOfPresentIllegalDrugUse),
                LackOfPresentIllegalDrugUseExplanation = MergeString("DisclosuresAndAttestations.LackOfPresentIllegalDrugUseExplanation", pulled.DisclosuresAndAttestations.LackOfPresentIllegalDrugUseExplanation, existing.DisclosuresAndAttestations.LackOfPresentIllegalDrugUseExplanation),
                HistoryOfLossOfLicense = MergeString("DisclosuresAndAttestations.HistoryOfLossOfLicense", pulled.DisclosuresAndAttestations.HistoryOfLossOfLicense, existing.DisclosuresAndAttestations.HistoryOfLossOfLicense),
                HistoryOfLossOfLicenseExplanation = MergeString("DisclosuresAndAttestations.HistoryOfLossOfLicenseExplanation", pulled.DisclosuresAndAttestations.HistoryOfLossOfLicenseExplanation, existing.DisclosuresAndAttestations.HistoryOfLossOfLicenseExplanation),
                HistoryOfFelonyConvictions = MergeString("DisclosuresAndAttestations.HistoryOfFelonyConvictions", pulled.DisclosuresAndAttestations.HistoryOfFelonyConvictions, existing.DisclosuresAndAttestations.HistoryOfFelonyConvictions),
                HistoryOfFelonyConvictionsExplanation = MergeString("DisclosuresAndAttestations.HistoryOfFelonyConvictionsExplanation", pulled.DisclosuresAndAttestations.HistoryOfFelonyConvictionsExplanation, existing.DisclosuresAndAttestations.HistoryOfFelonyConvictionsExplanation),
                HistoryOfLossOrLimitationsOfPrivileges = MergeString("DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivileges", pulled.DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivileges, existing.DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivileges),
                HistoryOfLossOrLimitationsOfPrivilegesExplanation = MergeString("DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivilegesExplanation", pulled.DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivilegesExplanation, existing.DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivilegesExplanation),
                AppealNoticeAcknowledged = MergeBool("DisclosuresAndAttestations.AppealNoticeAcknowledged", pulled.DisclosuresAndAttestations.AppealNoticeAcknowledged, existing.DisclosuresAndAttestations.AppealNoticeAcknowledged),
                AttestationSignature = mergedAttestationSignature,
                AttestationSignedAtUtc = existing.DisclosuresAndAttestations.AttestationSignedAtUtc ?? pulled.DisclosuresAndAttestations.AttestationSignedAtUtc,
            },
            PsvDetails = new PsvDetailsSection
            {
                PsvId = MergeString("PsvDetails.PsvId", pulled.PsvDetails.PsvId, existing.PsvDetails.PsvId),
                PsvType = MergeString("PsvDetails.PsvType", pulled.PsvDetails.PsvType, existing.PsvDetails.PsvType),
                PsvRecordStatus = HasField("PsvDetails.PsvRecordStatus") && pulled.PsvDetails.PsvRecordStatus != PractitionerPsvStatus.NotStarted
                    ? pulled.PsvDetails.PsvRecordStatus
                    : existing.PsvDetails.PsvRecordStatus,
                PsvCreationDate = MergeDate("PsvDetails.PsvCreationDate", pulled.PsvDetails.PsvCreationDate, existing.PsvDetails.PsvCreationDate),
                PsvCompletionDate = MergeDate("PsvDetails.PsvCompletionDate", pulled.PsvDetails.PsvCompletionDate, existing.PsvDetails.PsvCompletionDate),
                PsvExpirationDate = MergeDate("PsvDetails.PsvExpirationDate", pulled.PsvDetails.PsvExpirationDate, existing.PsvDetails.PsvExpirationDate),
                PrimarySourceVerifier = MergeString("PsvDetails.PrimarySourceVerifier", pulled.PsvDetails.PrimarySourceVerifier, existing.PsvDetails.PrimarySourceVerifier),
                PsvOwner = MergeString("PsvDetails.PsvOwner", pulled.PsvDetails.PsvOwner, existing.PsvDetails.PsvOwner),
                VerifierAccreditingOrganization = MergeString("PsvDetails.VerifierAccreditingOrganization", pulled.PsvDetails.VerifierAccreditingOrganization, existing.PsvDetails.VerifierAccreditingOrganization),
                OtherAccreditingOrganization = MergeString("PsvDetails.OtherAccreditingOrganization", pulled.PsvDetails.OtherAccreditingOrganization, existing.PsvDetails.OtherAccreditingOrganization),
                IchatBackgroundCheck = MergeBool("PsvDetails.IchatBackgroundCheck", pulled.PsvDetails.IchatBackgroundCheck, existing.PsvDetails.IchatBackgroundCheck),
                IchatDocumentRef = existing.PsvDetails.IchatDocumentRef,
                WorkforceBackgroundCheck = MergeBool("PsvDetails.WorkforceBackgroundCheck", pulled.PsvDetails.WorkforceBackgroundCheck, existing.PsvDetails.WorkforceBackgroundCheck),
                WorkforceDocumentRef = existing.PsvDetails.WorkforceDocumentRef,
                MedicareBaseEnrollment = MergeBool("PsvDetails.MedicareBaseEnrollment", pulled.PsvDetails.MedicareBaseEnrollment, existing.PsvDetails.MedicareBaseEnrollment),
                MedicareOptOut = MergeBool("PsvDetails.MedicareOptOut", pulled.PsvDetails.MedicareOptOut, existing.PsvDetails.MedicareOptOut),
                LaraUploaded = MergeBool("PsvDetails.LaraUploaded", pulled.PsvDetails.LaraUploaded, existing.PsvDetails.LaraUploaded),
                LaraLicenseType = MergeString("PsvDetails.LaraLicenseType", pulled.PsvDetails.LaraLicenseType, existing.PsvDetails.LaraLicenseType),
                LaraDocumentRef = existing.PsvDetails.LaraDocumentRef,
                OfficialTranscript = MergeBool("PsvDetails.OfficialTranscript", pulled.PsvDetails.OfficialTranscript, existing.PsvDetails.OfficialTranscript),
                OfficialTranscriptDocumentRef = existing.PsvDetails.OfficialTranscriptDocumentRef,
                DegreeVerification = MergeBool("PsvDetails.DegreeVerification", pulled.PsvDetails.DegreeVerification, existing.PsvDetails.DegreeVerification),
                DegreeVerificationDocumentRef = existing.PsvDetails.DegreeVerificationDocumentRef,
                Ecfmg = MergeBool("PsvDetails.Ecfmg", pulled.PsvDetails.Ecfmg, existing.PsvDetails.Ecfmg),
                EcfmgDocumentRef = existing.PsvDetails.EcfmgDocumentRef,
                AmaVerification = MergeBool("PsvDetails.AmaVerification", pulled.PsvDetails.AmaVerification, existing.PsvDetails.AmaVerification),
                AmaDocumentRef = existing.PsvDetails.AmaDocumentRef,
                AoaVerification = MergeBool("PsvDetails.AoaVerification", pulled.PsvDetails.AoaVerification, existing.PsvDetails.AoaVerification),
                AoaDocumentRef = existing.PsvDetails.AoaDocumentRef,
                McbapVerification = MergeBool("PsvDetails.McbapVerification", pulled.PsvDetails.McbapVerification, existing.PsvDetails.McbapVerification),
                McbapDocumentRef = existing.PsvDetails.McbapDocumentRef,
                MdhhsSanctionedProviderCheck = MergeBool("PsvDetails.MdhhsSanctionedProviderCheck", pulled.PsvDetails.MdhhsSanctionedProviderCheck, existing.PsvDetails.MdhhsSanctionedProviderCheck),
                MdhhsSanctionedDocumentRef = existing.PsvDetails.MdhhsSanctionedDocumentRef,
                OfficeOfInspectorGeneralCheck = MergeBool("PsvDetails.OfficeOfInspectorGeneralCheck", pulled.PsvDetails.OfficeOfInspectorGeneralCheck, existing.PsvDetails.OfficeOfInspectorGeneralCheck),
                OigDocumentRef = existing.PsvDetails.OigDocumentRef,
                SamGovCheck = MergeBool("PsvDetails.SamGovCheck", pulled.PsvDetails.SamGovCheck, existing.PsvDetails.SamGovCheck),
                SamGovDocumentRef = existing.PsvDetails.SamGovDocumentRef,
                MiPublicSexOffenderRegistryCheck = MergeBool("PsvDetails.MiPublicSexOffenderRegistryCheck", pulled.PsvDetails.MiPublicSexOffenderRegistryCheck, existing.PsvDetails.MiPublicSexOffenderRegistryCheck),
                MiPsorDocumentRef = existing.PsvDetails.MiPsorDocumentRef,
                NationalSexOffenderRegistryCheck = MergeBool("PsvDetails.NationalSexOffenderRegistryCheck", pulled.PsvDetails.NationalSexOffenderRegistryCheck, existing.PsvDetails.NationalSexOffenderRegistryCheck),
                NationalPsorDocumentRef = existing.PsvDetails.NationalPsorDocumentRef,
            },
        };
    }

    private static bool HasConcurrencyConflict(byte[] entityRowVersion, string? ifMatchHeader)
    {
        if (entityRowVersion.Length == 0 || string.IsNullOrWhiteSpace(ifMatchHeader))
        {
            return false;
        }

        var normalizedHeader = ifMatchHeader.Trim();
        if (normalizedHeader.StartsWith("W/", StringComparison.OrdinalIgnoreCase))
        {
            normalizedHeader = normalizedHeader[2..].Trim();
        }

        normalizedHeader = normalizedHeader.Trim('"');
        var currentRowVersionBase64 = Convert.ToBase64String(entityRowVersion);

        return !string.Equals(normalizedHeader, currentRowVersionBase64, StringComparison.Ordinal);
    }
}
