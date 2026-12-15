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
                (!string.IsNullOrWhiteSpace(profile.ProfileDocument.PractitionerIdentity.PrimaryEmail) &&
                    profile.ProfileDocument.PractitionerIdentity.PrimaryEmail.Contains(rawSearch, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(profile.NpiNumber) &&
                    profile.NpiNumber.Contains(rawSearch, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(profile.SalesforceProfileId) &&
                    profile.SalesforceProfileId.Contains(rawSearch, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(candidateTaxHash) &&
                    string.Equals(profile.TaxIdHash, candidateTaxHash, StringComparison.OrdinalIgnoreCase)) ||
                profile.ProfileDocument.LicensesAndCertifications.Any(license =>
                    !string.IsNullOrWhiteSpace(license.LicenseNumber) &&
                    license.LicenseNumber.Contains(rawSearch, StringComparison.OrdinalIgnoreCase)));
        }

        var isDescending = string.Equals(query.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        filtered = (query.SortBy?.ToLowerInvariant()) switch
        {
            "displayname" => isDescending
                ? filtered.OrderByDescending(profile => profile.DisplayName)
                : filtered.OrderBy(profile => profile.DisplayName),
            "email" => isDescending
                ? filtered.OrderByDescending(profile => profile.ProfileDocument.PractitionerIdentity.PrimaryEmail ?? string.Empty)
                : filtered.OrderBy(profile => profile.ProfileDocument.PractitionerIdentity.PrimaryEmail ?? string.Empty),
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

        return Result.Success(entity.ToDetailDto(documentSizesById));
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

        return Result.Success(entity.ToDetailDto());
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

        return Result.Success(entity.ToDetailDto());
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

        return Result.Success(entity.ToDetailDto());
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
        var documentForValidation = entity.ProfileDocument.ToContractDto(decryptedTaxId);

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

        return Result.Success(entity.ToDetailDto());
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

        return Result.Success(entity.ToDetailDto());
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
            entity.ProfileDocument.ToContractDto(decryptedTaxId),
            entity.LastPublishedSnapshot?.ToContractDto(decryptedTaxId)));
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
        var existingEntity = await dbContext.PractitionerProfiles
            .SingleOrDefaultAsync(
                profile => profile.SalesforceProfileId == trimmedSfId,
                cancellationToken);

        var domainDoc = request.PulledDocument.ToDomainDocument();
        domainDoc.SubmissionDetails.SalesforceProfileId = trimmedSfId;

        var (encryptedTaxId, last4, taxIdHash) = taxIdProtector.Protect(
            request.PulledDocument.PractitionerIdentity.TaxIdRaw);

        if (existingEntity is null)
        {
            var createdEntity = PractitionerProfileEntity.CreateDraft(
                Guid.NewGuid(),
                domainDoc,
                encryptedTaxId,
                last4,
                taxIdHash);

            createdEntity.ApplySyncOutcome(PractitionerSyncStatus.Synced, trimmedSfId, domainDoc);
            dbContext.PractitionerProfiles.Add(createdEntity);
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success(createdEntity.ToDetailDto());
        }

        existingEntity.ApplyDraftPatch(domainDoc, encryptedTaxId, last4, taxIdHash);
        existingEntity.ApplySyncOutcome(PractitionerSyncStatus.Synced, trimmedSfId, domainDoc);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(existingEntity.ToDetailDto());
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
