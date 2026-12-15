namespace Modules.Organization.Infrastructure.Services;

public sealed class OrganizationWorkflowAndApiService(
    OrganizationDbContext dbContext,
    OrganizationTaxIdProtector taxIdProtector,
    IAuditModuleApi auditModuleApi,
    IDocumentsModuleApi documentsModuleApi,
    IDateTimeProvider dateTimeProvider,
    IValidator<PatchOrganizationDraftRequest> draftValidator,
    IValidator<OrganizationDocumentDto> completeValidator)
    : IOrganizationModuleApi, IOrganizationWorkflowService, IOrganizationReadService
{
    public Task<Result<OrganizationModuleStatusResponse>> GetStatusAsync(
        CancellationToken cancellationToken) =>
        ReadModuleStatusAsync(cancellationToken);

    public Task<Result<OrganizationModuleStatusResponse>> ReadModuleStatusAsync(
        CancellationToken cancellationToken)
    {
        var response = new OrganizationModuleStatusResponse(
            "Organization",
            OrganizationDbContext.SchemaName,
            true,
            dateTimeProvider.UtcNow);

        return Task.FromResult(Result.Success(response));
    }

    public async Task<Result<PagedOrganizationsResponse>> QueryPagedAsync(
        OrganizationQueryParameters query,
        CancellationToken cancellationToken)
    {
        var normalizedPage = Math.Max(1, query.Page);
        var normalizedPageSize = Math.Clamp(query.PageSize, 1, 200);

        IQueryable<OrganizationProfileEntity> queryable = dbContext.OrganizationProfiles.AsNoTracking();

        if (query.ProfileStatus.HasValue)
        {
            var status = (OrganizationProfileStatus)query.ProfileStatus.Value;
            queryable = queryable.Where(profile => profile.ProfileStatus == status);
        }

        if (query.PsvStatus.HasValue)
        {
            var psvStatus = (OrganizationPsvStatus)query.PsvStatus.Value;
            queryable = queryable.Where(profile => profile.PsvStatus == psvStatus);
        }

        if (query.SyncStatus.HasValue)
        {
            var syncStatus = (OrganizationSyncStatus)query.SyncStatus.Value;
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

        IEnumerable<OrganizationProfileEntity> filtered = candidateEntities;

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var rawSearch = query.Search.Trim();
            var normalizedDigits = OrganizationTaxIdProtector.ExtractDigits(rawSearch);
            var candidateTaxHash = normalizedDigits.Length == 9
                ? taxIdProtector.ComputeDeterministicHash(normalizedDigits)
                : string.Empty;

            filtered = filtered.Where(profile =>
                profile.LegalOrganizationName.Contains(rawSearch, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(profile.OrganizationNpi) &&
                    profile.OrganizationNpi.Contains(rawSearch, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(profile.SalesforceProfileId) &&
                    profile.SalesforceProfileId.Contains(rawSearch, StringComparison.OrdinalIgnoreCase)) ||
                profile.PrimaryContactName.Contains(rawSearch, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(candidateTaxHash) &&
                    string.Equals(profile.TaxIdHash, candidateTaxHash, StringComparison.OrdinalIgnoreCase)) ||
                profile.ProfileDocument.ServiceLocations.Any(location =>
                    (!string.IsNullOrWhiteSpace(location.AccountSiteLabel) &&
                        location.AccountSiteLabel.Contains(rawSearch, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrWhiteSpace(location.FacilityLicenseNumber) &&
                        location.FacilityLicenseNumber.Contains(rawSearch, StringComparison.OrdinalIgnoreCase))));
        }

        var isDescending = string.Equals(query.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        filtered = (query.SortBy?.ToLowerInvariant()) switch
        {
            "legalorganizationname" => isDescending
                ? filtered.OrderByDescending(profile => profile.LegalOrganizationName)
                : filtered.OrderBy(profile => profile.LegalOrganizationName),
            "primarycontactname" => isDescending
                ? filtered.OrderByDescending(profile => profile.PrimaryContactName)
                : filtered.OrderBy(profile => profile.PrimaryContactName),
            "organizationnpi" => isDescending
                ? filtered.OrderByDescending(profile => profile.OrganizationNpi ?? string.Empty)
                : filtered.OrderBy(profile => profile.OrganizationNpi ?? string.Empty),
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

        return Result.Success(new PagedOrganizationsResponse(
            pageItems,
            normalizedPage,
            normalizedPageSize,
            totalCount));
    }

    public async Task<Result<OrganizationDetailDto>> GetByIdAsync(
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.OrganizationProfiles
            .AsNoTracking()
            .SingleOrDefaultAsync(profile => profile.Id == organizationId, cancellationToken);

        if (entity is null)
        {
            return Error.NotFound(
                "Organization.NotFound",
                $"Organization '{organizationId}' was not found.");
        }

        IReadOnlyDictionary<Guid, long>? documentSizesById = null;
        var docsResult = await documentsModuleApi.GetDocumentsByEntityAsync(
            CredentialingEntityType.Organization,
            organizationId,
            cancellationToken);
        if (docsResult is { IsSuccess: true } && docsResult.Value.Count > 0)
        {
            documentSizesById = docsResult.Value.ToDictionary(doc => doc.DocumentId, doc => doc.SizeBytes);
        }

        return Result.Success(entity.ToDetailDto(documentSizesById));
    }

    public async Task<Result<OrganizationDetailDto>> CreateDraftAsync(
        CreateOrganizationDraftRequest request,
        OrganizationActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var domainDocument = request.ProfileDocument.ToDomainDocument();
        var rawTaxId = request.ProfileDocument.OrganizationDetails.TaxIdRaw;
        var (encryptedTaxId, last4, taxIdHash) = !string.IsNullOrWhiteSpace(rawTaxId) &&
            !rawTaxId.Contains('*', StringComparison.Ordinal)
                ? taxIdProtector.Protect(rawTaxId)
                : (string.Empty, string.Empty, string.Empty);

        var entity = OrganizationProfileEntity.CreateDraft(
            Guid.NewGuid(),
            domainDocument,
            encryptedTaxId,
            last4,
            taxIdHash);

        dbContext.OrganizationProfiles.Add(entity);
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
                "Organization",
                entity.Id,
                entity.LegalOrganizationName,
                "Created Organization CVO draft",
                CurrentSnapshotJson: JsonSerializer.Serialize(entity.ProfileDocument)),
            cancellationToken);

        return Result.Success(entity.ToDetailDto());
    }

    public async Task<Result<OrganizationDetailDto>> PatchDraftAsync(
        Guid organizationId,
        PatchOrganizationDraftRequest request,
        string? ifMatchRowVersion,
        int activeStepNumber,
        bool isWizardExit,
        OrganizationActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var validationResult = await draftValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var validationErrors = validationResult.Errors
                .Select(failure => Error.Validation(failure.PropertyName, failure.ErrorMessage))
                .ToArray();

            return Error.Validation(
                "Organization.DraftValidationFailed",
                "Draft payload violated schema or length constraints.",
                validationErrors);
        }

        var entity = await dbContext.OrganizationProfiles
            .SingleOrDefaultAsync(profile => profile.Id == organizationId, cancellationToken);

        if (entity is null)
        {
            return Error.NotFound(
                "Organization.NotFound",
                $"Organization '{organizationId}' was not found.");
        }

        if (HasConcurrencyConflict(entity.RowVersion, ifMatchRowVersion))
        {
            return Error.Conflict(
                "Organization.ConcurrencyConflict",
                "The organization profile was modified by another user. Refresh before saving.");
        }

        var previousJson = JsonSerializer.Serialize(entity.ProfileDocument);
        var updatedDomainDocument = request.ProfileDocument.ToDomainDocument();

        string? encryptedTaxId = null;
        string? last4 = null;
        string? taxIdHash = null;
        if (!string.IsNullOrWhiteSpace(request.ProfileDocument.OrganizationDetails.TaxIdRaw) &&
            !request.ProfileDocument.OrganizationDetails.TaxIdRaw.Contains('*', StringComparison.Ordinal))
        {
            (encryptedTaxId, last4, taxIdHash) = taxIdProtector.Protect(
                request.ProfileDocument.OrganizationDetails.TaxIdRaw);
        }

        entity.ApplyDraftPatch(updatedDomainDocument, encryptedTaxId, last4, taxIdHash);

        var nearestDocumentExpiry = await documentsModuleApi.GetNearestExpirationDateAsync(
            CredentialingEntityType.Organization,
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
                "Organization.ConcurrencyConflict",
                "The organization profile was updated concurrently.");
        }

        var currentJson = JsonSerializer.Serialize(entity.ProfileDocument);

        await auditModuleApi.RecordCoalescedDraftCheckpointAsync(
            new RecordDraftCheckpointRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                "Organization",
                entity.Id,
                entity.LegalOrganizationName,
                activeStepNumber,
                isWizardExit,
                previousJson,
                currentJson),
            cancellationToken);

        return Result.Success(entity.ToDetailDto());
    }

    public async Task<Result<OrganizationDetailDto>> PatchPsvAsync(
        Guid organizationId,
        PatchOrganizationPsvRequest request,
        string? ifMatchRowVersion,
        OrganizationActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.OrganizationProfiles
            .SingleOrDefaultAsync(profile => profile.Id == organizationId, cancellationToken);

        if (entity is null)
        {
            return Error.NotFound(
                "Organization.NotFound",
                $"Organization '{organizationId}' was not found.");
        }

        if (entity.SyncStatus == OrganizationSyncStatus.EditLockedInCrm)
        {
            return Error.Locked(
                "Organization.EditLockedInCrm",
                "PSV and CVO records are currently edit-locked during an active Salesforce CRM transaction.");
        }

        if (HasConcurrencyConflict(entity.RowVersion, ifMatchRowVersion))
        {
            return Error.Conflict(
                "Organization.ConcurrencyConflict",
                "The organization profile was modified by another user.");
        }

        var previousJson = JsonSerializer.Serialize(entity.ProfileDocument.OrganizationPsvDetails);
        var updatedPsv = request.OrganizationPsvDetails.ToDomainPsvDetails();
        entity.ApplyPsvUpdate(updatedPsv);

        await dbContext.SaveChangesAsync(cancellationToken);

        var currentJson = JsonSerializer.Serialize(entity.ProfileDocument.OrganizationPsvDetails);

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategoryCode.ProfileLifecycle,
                AuditActionCode.Updated,
                "Organization",
                entity.Id,
                entity.LegalOrganizationName,
                $"Updated Step 5 Organization PSV verification ({entity.PsvStatus})",
                previousJson,
                currentJson),
            cancellationToken);

        return Result.Success(entity.ToDetailDto());
    }

    public async Task<Result<OrganizationDetailDto>> CompleteAsync(
        Guid organizationId,
        OrganizationActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.OrganizationProfiles
            .SingleOrDefaultAsync(profile => profile.Id == organizationId, cancellationToken);

        if (entity is null)
        {
            return Error.NotFound(
                "Organization.NotFound",
                $"Organization '{organizationId}' was not found.");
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
                "Organization.CompleteValidationFailed",
                "Organization profile did not pass strict MDHHS credentialing rules.",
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
                "Organization",
                entity.Id,
                entity.LegalOrganizationName,
                "Marked Organization profile Completed and ready for Salesforce sync",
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

    public async Task<Result<OrganizationDetailDto>> AmendAsync(
        Guid organizationId,
        OrganizationActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.OrganizationProfiles
            .SingleOrDefaultAsync(profile => profile.Id == organizationId, cancellationToken);

        if (entity is null)
        {
            return Error.NotFound(
                "Organization.NotFound",
                $"Organization '{organizationId}' was not found.");
        }

        var previousStatus = entity.ProfileStatus;
        var frozenSnapshot = JsonSerializer.Deserialize<OrganizationProfileDocument>(
            JsonSerializer.Serialize(entity.ProfileDocument)) ?? new OrganizationProfileDocument();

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
                "Organization",
                entity.Id,
                entity.LegalOrganizationName,
                "Initiated post-publish Organization amendment draft",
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
        Guid organizationId,
        DeleteOrganizationRequest request,
        OrganizationActorContext actorContext,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return Result.Failure(Error.Validation(
                "Organization.DeleteReasonRequired",
                "A mandatory administrative deletion reason is required."));
        }

        var entity = await dbContext.OrganizationProfiles
            .SingleOrDefaultAsync(profile => profile.Id == organizationId, cancellationToken);

        if (entity is null)
        {
            return Result.Failure(Error.NotFound(
                "Organization.NotFound",
                $"Organization '{organizationId}' was not found."));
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
                "Organization",
                entity.Id,
                entity.LegalOrganizationName,
                request.Reason.Trim()),
            cancellationToken);

        return Result.Success();
    }

    public async Task<Result<OrganizationSnapshotForSyncDto>> GetCanonicalSnapshotAsync(
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.OrganizationProfiles
            .AsNoTracking()
            .SingleOrDefaultAsync(profile => profile.Id == organizationId, cancellationToken);

        if (entity is null)
        {
            return Error.NotFound(
                "Organization.NotFound",
                $"Organization '{organizationId}' was not found.");
        }

        var decryptedTaxId = taxIdProtector.Unprotect(entity.TaxIdEncrypted);

        return Result.Success(new OrganizationSnapshotForSyncDto(
            entity.Id,
            entity.SalesforceProfileId,
            entity.LegalOrganizationName,
            decryptedTaxId,
            entity.TaxIdLast4,
            entity.OrganizationNpi,
            (OrganizationProfileStatusCode)entity.ProfileStatus,
            (OrganizationPsvStatusCode)entity.PsvStatus,
            (OrganizationSyncStatusCode)entity.SyncStatus,
            entity.ProfileDocument.ToContractDto(decryptedTaxId),
            entity.LastPublishedSnapshot?.ToContractDto(decryptedTaxId)));
    }

    public async Task<Result> UpdateSyncOutcomeAsync(
        Guid organizationId,
        ApplyOrganizationSyncResultRequest request,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.OrganizationProfiles
            .SingleOrDefaultAsync(profile => profile.Id == organizationId, cancellationToken);

        if (entity is null)
        {
            return Result.Failure(Error.NotFound(
                "Organization.NotFound",
                $"Organization '{organizationId}' was not found."));
        }

        OrganizationProfileDocument? snapshot = null;
        if (request.CapturePublishedSnapshot)
        {
            snapshot = JsonSerializer.Deserialize<OrganizationProfileDocument>(
                JsonSerializer.Serialize(entity.ProfileDocument));
        }

        entity.ApplySyncOutcome(
            (OrganizationSyncStatus)request.SyncStatus,
            request.SalesforceProfileId,
            snapshot,
            dateTimeProvider.UtcNow);

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<OrganizationSyncQueueCandidateDto>>> GetSyncQueueCandidatesAsync(
        CancellationToken cancellationToken)
    {
        var candidates = await dbContext.OrganizationProfiles
            .AsNoTracking()
            .Where(profile =>
                profile.ProfileStatus == OrganizationProfileStatus.Completed ||
                profile.ProfileStatus == OrganizationProfileStatus.AmendmentDraft ||
                profile.ProfileStatus == OrganizationProfileStatus.Syncing ||
                profile.SyncStatus == OrganizationSyncStatus.Queued ||
                profile.SyncStatus == OrganizationSyncStatus.SyncFailed)
            .OrderByDescending(profile => profile.UpdatedAtUtc ?? profile.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        IReadOnlyList<OrganizationSyncQueueCandidateDto> result = candidates
            .Select(profile => new OrganizationSyncQueueCandidateDto(
                profile.Id,
                profile.SalesforceProfileId,
                profile.LegalOrganizationName,
                (OrganizationProfileStatusCode)profile.ProfileStatus,
                (OrganizationPsvStatusCode)profile.PsvStatus,
                (OrganizationSyncStatusCode)profile.SyncStatus,
                profile.CompletionPercentage,
                profile.ProfileStatus == OrganizationProfileStatus.AmendmentDraft || profile.LastPublishedSnapshot is not null,
                profile.ProfileDocument.CredentialingContacts.Count +
                    profile.ProfileDocument.ServiceLocations.Count +
                    profile.ProfileDocument.ServiceLocations.Sum(location =>
                        location.DirectServices.Count +
                        (location.LicensedFacility ? 1 : 0) +
                        location.DirectServices.Count(service => !string.IsNullOrWhiteSpace(service.ServiceLocationLicenseNumber))),
                profile.UpdatedAtUtc,
                profile.CreatedAtUtc))
            .ToArray();

        return Result.Success(result);
    }

    public async Task<Result<OrganizationDetailDto>> ApplySalesforcePullAsync(
        ApplyOrganizationPullRequest request,
        CancellationToken cancellationToken)
    {
        var trimmedSfId = request.SalesforceProfileId.Trim();
        OrganizationProfileEntity? existingEntity = null;

        if (request.TargetProfileId.HasValue)
        {
            existingEntity = await dbContext.OrganizationProfiles
                .SingleOrDefaultAsync(
                    profile => profile.Id == request.TargetProfileId.Value,
                    cancellationToken);
        }

        existingEntity ??= await dbContext.OrganizationProfiles
            .SingleOrDefaultAsync(
                profile => profile.SalesforceProfileId == trimmedSfId,
                cancellationToken);

        var populated = request.PopulatedFields is null
            ? null
            : new HashSet<string>(request.PopulatedFields, StringComparer.OrdinalIgnoreCase);

        var rawTaxId = request.PulledDocument.OrganizationDetails.TaxIdRaw;
        var hasValidPulledTaxId = !string.IsNullOrWhiteSpace(rawTaxId) &&
            !rawTaxId.Contains('*', StringComparison.Ordinal) &&
            OrganizationTaxIdProtector.ExtractDigits(rawTaxId).Length > 0 &&
            (populated is null || populated.Contains("OrganizationDetails.TaxIdRaw"));

        var (encryptedTaxId, last4, taxIdHash) = hasValidPulledTaxId
            ? taxIdProtector.Protect(rawTaxId)
            : (string.Empty, string.Empty, string.Empty);

        if (existingEntity is null)
        {
            var domainDoc = request.PulledDocument.ToDomainDocument();
            domainDoc.SubmissionDetails.SalesforceProfileId = trimmedSfId;

            var createdEntity = OrganizationProfileEntity.CreateDraft(
                Guid.NewGuid(),
                domainDoc,
                encryptedTaxId,
                last4,
                taxIdHash);

            createdEntity.ApplySyncOutcome(OrganizationSyncStatus.Synced, trimmedSfId, domainDoc);
            dbContext.OrganizationProfiles.Add(createdEntity);
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success(createdEntity.ToDetailDto());
        }

        var mergedDoc = MergePulledOrganizationDocument(
            existingEntity.ProfileDocument,
            request.PulledDocument.ToDomainDocument(),
            trimmedSfId,
            populated);

        var wasPublished = existingEntity.ProfileStatus == OrganizationProfileStatus.Published;
        existingEntity.ApplyDraftPatch(
            mergedDoc,
            hasValidPulledTaxId ? encryptedTaxId : null,
            hasValidPulledTaxId ? last4 : null,
            hasValidPulledTaxId ? taxIdHash : null);

        if (wasPublished)
        {
            existingEntity.ApplySyncOutcome(OrganizationSyncStatus.Synced, trimmedSfId, mergedDoc);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(existingEntity.ToDetailDto());
    }

    public async Task<Result<IReadOnlyDictionary<Guid, string>>> GetDisplayNamesByIdsAsync(
        IEnumerable<Guid> organizationIds,
        CancellationToken cancellationToken)
    {
        var distinctIds = organizationIds.Distinct().ToArray();
        if (distinctIds.Length == 0)
        {
            return Result.Success<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        }

        var namesById = await dbContext.OrganizationProfiles
            .AsNoTracking()
            .Where(profile => distinctIds.Contains(profile.Id))
            .Select(profile => new { profile.Id, profile.LegalOrganizationName })
            .ToDictionaryAsync(item => item.Id, item => item.LegalOrganizationName, cancellationToken);

        return Result.Success<IReadOnlyDictionary<Guid, string>>(namesById);
    }

    public async Task<Result<string?>> GetSalesforceProfileIdAsync(
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.OrganizationProfiles
            .AsNoTracking()
            .SingleOrDefaultAsync(profile => profile.Id == organizationId, cancellationToken);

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
        Guid organizationId,
        Guid priorDocumentId,
        Guid newDocumentId,
        string newFileName,
        DateOnly? newExpirationDate,
        string newStatus,
        DateOnly? nearestExpirationDate,
        CancellationToken cancellationToken,
        long? newSizeBytes = null)
    {
        var entity = await dbContext.OrganizationProfiles
            .SingleOrDefaultAsync(profile => profile.Id == organizationId, cancellationToken);

        if (entity is null)
        {
            return Result.Success();
        }

        OrganizationProfileDocument? frozenSnapshot = null;
        if (entity.ProfileStatus == OrganizationProfileStatus.Published &&
            entity.LastPublishedSnapshot is null)
        {
            frozenSnapshot = JsonSerializer.Deserialize<OrganizationProfileDocument>(
                JsonSerializer.Serialize(entity.ProfileDocument));
        }

        var workingDocumentCopy = JsonSerializer.Deserialize<OrganizationProfileDocument>(
            JsonSerializer.Serialize(entity.ProfileDocument)) ?? entity.ProfileDocument;

        if (entity.ProfileStatus == OrganizationProfileStatus.Published)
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

    private static OrganizationProfileDocument MergePulledOrganizationDocument(
        OrganizationProfileDocument existing,
        OrganizationProfileDocument pulled,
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

        OrganizationDocumentSlot MergeSlot(string prefix, OrganizationDocumentSlot pulledSlot, OrganizationDocumentSlot existingSlot) =>
            new()
            {
                DocumentRef = existingSlot.DocumentRef,
                ExpirationDate = MergeDate($"{prefix}.ExpirationDate", pulledSlot.ExpirationDate, existingSlot.ExpirationDate),
                Status = MergeString($"{prefix}.Status", pulledSlot.Status, existingSlot.Status),
                SizeBytes = existingSlot.SizeBytes,
            };

        ThreeOptionDisclosureAnswer MergeThreeOption(string key, ThreeOptionDisclosureAnswer pulledVal, ThreeOptionDisclosureAnswer existingVal) =>
            HasField(key) ? pulledVal : existingVal;

        YesNoDisclosureAnswer MergeYesNo(string key, YesNoDisclosureAnswer pulledVal, YesNoDisclosureAnswer existingVal) =>
            HasField(key) ? pulledVal : existingVal;

        var existingDisclosures = existing.OrganizationDisclosuresAndAttestation;
        var pulledDisclosures = pulled.OrganizationDisclosuresAndAttestation;
        var existingPsv = existing.OrganizationPsvDetails;
        var pulledPsv = pulled.OrganizationPsvDetails;

        return new OrganizationProfileDocument
        {
            SubmissionDetails = new OrganizationSubmissionDetails
            {
                SubmittedByEmail = MergeString("SubmissionDetails.SubmittedByEmail", pulled.SubmissionDetails.SubmittedByEmail, existing.SubmissionDetails.SubmittedByEmail),
                SalesforceProfileId = salesforceProfileId,
                SalesforceRecordTypeId = MergeString("SubmissionDetails.SalesforceRecordTypeId", pulled.SubmissionDetails.SalesforceRecordTypeId, existing.SubmissionDetails.SalesforceRecordTypeId),
            },
            OrganizationDetails = new OrganizationDetailsSection
            {
                LegalOrganizationName = MergeString("OrganizationDetails.LegalOrganizationName", pulled.OrganizationDetails.LegalOrganizationName, existing.OrganizationDetails.LegalOrganizationName),
                TaxIdLast4 = existing.OrganizationDetails.TaxIdLast4,
                OrganizationNpi = MergeString("OrganizationDetails.OrganizationNpi", pulled.OrganizationDetails.OrganizationNpi, existing.OrganizationDetails.OrganizationNpi),
                GroupAffiliation = MergeString("OrganizationDetails.GroupAffiliation", pulled.OrganizationDetails.GroupAffiliation, existing.OrganizationDetails.GroupAffiliation),
                Website = MergeString("OrganizationDetails.Website", pulled.OrganizationDetails.Website, existing.OrganizationDetails.Website),
                PrimaryEmail = MergeString("OrganizationDetails.PrimaryEmail", pulled.OrganizationDetails.PrimaryEmail, existing.OrganizationDetails.PrimaryEmail),
                CulturalCompetencyTrained = MergeBool("OrganizationDetails.CulturalCompetencyTrained", pulled.OrganizationDetails.CulturalCompetencyTrained, existing.OrganizationDetails.CulturalCompetencyTrained),
                LanguagesSpoken = MergeList("OrganizationDetails.LanguagesSpoken", pulled.OrganizationDetails.LanguagesSpoken, existing.OrganizationDetails.LanguagesSpoken),
                MedicaidEnrolled = MergeBool("OrganizationDetails.MedicaidEnrolled", pulled.OrganizationDetails.MedicaidEnrolled, existing.OrganizationDetails.MedicaidEnrolled),
                MedicareEnrolled = MergeBool("OrganizationDetails.MedicareEnrolled", pulled.OrganizationDetails.MedicareEnrolled, existing.OrganizationDetails.MedicareEnrolled),
                InterpretationServicesOffered = MergeBool("OrganizationDetails.InterpretationServicesOffered", pulled.OrganizationDetails.InterpretationServicesOffered, existing.OrganizationDetails.InterpretationServicesOffered),
                IsOrganizationAccredited = MergeBool("OrganizationDetails.IsOrganizationAccredited", pulled.OrganizationDetails.IsOrganizationAccredited, existing.OrganizationDetails.IsOrganizationAccredited),
                HasSpecialtyKnownFor = MergeBool("OrganizationDetails.HasSpecialtyKnownFor", pulled.OrganizationDetails.HasSpecialtyKnownFor, existing.OrganizationDetails.HasSpecialtyKnownFor),
                Specialties = MergeList("OrganizationDetails.Specialties", pulled.OrganizationDetails.Specialties, existing.OrganizationDetails.Specialties),
                SpecialtyOther = MergeString("OrganizationDetails.SpecialtyOther", pulled.OrganizationDetails.SpecialtyOther, existing.OrganizationDetails.SpecialtyOther),
                OfficeSecondaryPhone = MergeString("OrganizationDetails.OfficeSecondaryPhone", pulled.OrganizationDetails.OfficeSecondaryPhone, existing.OrganizationDetails.OfficeSecondaryPhone),
                OfficePhone = MergeString("OrganizationDetails.OfficePhone", pulled.OrganizationDetails.OfficePhone, existing.OrganizationDetails.OfficePhone),
                OfficeFax = MergeString("OrganizationDetails.OfficeFax", pulled.OrganizationDetails.OfficeFax, existing.OrganizationDetails.OfficeFax),
            },
            OfficeAddress = new OrganizationAddressDetails
            {
                Street1 = MergeString("OfficeAddress.Street1", pulled.OfficeAddress.Street1, existing.OfficeAddress.Street1),
                Street2 = MergeString("OfficeAddress.Street2", pulled.OfficeAddress.Street2, existing.OfficeAddress.Street2),
                City = MergeString("OfficeAddress.City", pulled.OfficeAddress.City, existing.OfficeAddress.City),
                State = UsStateNormalizer.Normalize(MergeString("OfficeAddress.State", pulled.OfficeAddress.State, existing.OfficeAddress.State)),
                ZipCode = MergeString("OfficeAddress.ZipCode", pulled.OfficeAddress.ZipCode, existing.OfficeAddress.ZipCode),
                County = MergeString("OfficeAddress.County", pulled.OfficeAddress.County, existing.OfficeAddress.County),
            },
            CredentialingContacts = pulled.CredentialingContacts.Count > 0
                ? pulled.CredentialingContacts.ToList()
                : existing.CredentialingContacts.ToList(),
            ServiceLocations = pulled.ServiceLocations.Count > 0
                ? pulled.ServiceLocations.ToList()
                : existing.ServiceLocations.ToList(),
            AccreditationInfo = new OrganizationAccreditationSection
            {
                IsOrganizationAccredited = MergeBool("AccreditationInfo.IsOrganizationAccredited", pulled.AccreditationInfo.IsOrganizationAccredited, existing.AccreditationInfo.IsOrganizationAccredited),
                AccreditingBody = MergeString("AccreditationInfo.AccreditingBody", pulled.AccreditationInfo.AccreditingBody, existing.AccreditationInfo.AccreditingBody),
                AccreditingBodyOther = MergeString("AccreditationInfo.AccreditingBodyOther", pulled.AccreditationInfo.AccreditingBodyOther, existing.AccreditationInfo.AccreditingBodyOther),
                LastAccreditationSurveyDate = MergeDate("AccreditationInfo.LastAccreditationSurveyDate", pulled.AccreditationInfo.LastAccreditationSurveyDate, existing.AccreditationInfo.LastAccreditationSurveyDate),
                AccreditationStartDate = MergeDate("AccreditationInfo.AccreditationStartDate", pulled.AccreditationInfo.AccreditationStartDate, existing.AccreditationInfo.AccreditationStartDate),
                AccreditationEndDate = MergeDate("AccreditationInfo.AccreditationEndDate", pulled.AccreditationInfo.AccreditationEndDate, existing.AccreditationInfo.AccreditationEndDate),
                ProofOfAccreditation = MergeBool("AccreditationInfo.ProofOfAccreditation", pulled.AccreditationInfo.ProofOfAccreditation, existing.AccreditationInfo.ProofOfAccreditation),
                ProofOfAccreditationExpiration = MergeDate("AccreditationInfo.ProofOfAccreditationExpiration", pulled.AccreditationInfo.ProofOfAccreditationExpiration, existing.AccreditationInfo.ProofOfAccreditationExpiration),
                ProofOfAccreditationStatus = MergeString("AccreditationInfo.ProofOfAccreditationStatus", pulled.AccreditationInfo.ProofOfAccreditationStatus, existing.AccreditationInfo.ProofOfAccreditationStatus),
                ProofOfAccreditationDocumentRef = existing.AccreditationInfo.ProofOfAccreditationDocumentRef,
            },
            OrganizationDocuments = new OrganizationDocumentsSection
            {
                W9 = MergeSlot("OrganizationDocuments.W9", pulled.OrganizationDocuments.W9, existing.OrganizationDocuments.W9),
                DisclosureForm = MergeSlot("OrganizationDocuments.DisclosureForm", pulled.OrganizationDocuments.DisclosureForm, existing.OrganizationDocuments.DisclosureForm),
                ProfessionalLiability = MergeSlot("OrganizationDocuments.ProfessionalLiability", pulled.OrganizationDocuments.ProfessionalLiability, existing.OrganizationDocuments.ProfessionalLiability),
                CommercialLiability = MergeSlot("OrganizationDocuments.CommercialLiability", pulled.OrganizationDocuments.CommercialLiability, existing.OrganizationDocuments.CommercialLiability),
                WorkersCompensation = MergeSlot("OrganizationDocuments.WorkersCompensation", pulled.OrganizationDocuments.WorkersCompensation, existing.OrganizationDocuments.WorkersCompensation),
                CyberLiabilityApplicable = MergeBool("OrganizationDocuments.CyberLiabilityApplicable", pulled.OrganizationDocuments.CyberLiabilityApplicable, existing.OrganizationDocuments.CyberLiabilityApplicable),
                CyberLiability = MergeSlot("OrganizationDocuments.CyberLiability", pulled.OrganizationDocuments.CyberLiability, existing.OrganizationDocuments.CyberLiability),
            },
            OrganizationDisclosuresAndAttestation = new OrganizationDisclosuresSection
            {
                AppealNoticeAcknowledged = MergeBool("OrganizationDisclosuresAndAttestation.AppealNoticeAcknowledged", pulledDisclosures.AppealNoticeAcknowledged, existingDisclosures.AppealNoticeAcknowledged),
                FiveYearOrgLiabilityClaims = MergeThreeOption("OrganizationDisclosuresAndAttestation.FiveYearOrgLiabilityClaims", pulledDisclosures.FiveYearOrgLiabilityClaims, existingDisclosures.FiveYearOrgLiabilityClaims),
                FiveYearOrgLiabilityClaimsExplanation = MergeString("OrganizationDisclosuresAndAttestation.FiveYearOrgLiabilityClaimsExplanation", pulledDisclosures.FiveYearOrgLiabilityClaimsExplanation, existingDisclosures.FiveYearOrgLiabilityClaimsExplanation),
                OrgAccreditationRevokedOrLimited = MergeThreeOption("OrganizationDisclosuresAndAttestation.OrgAccreditationRevokedOrLimited", pulledDisclosures.OrgAccreditationRevokedOrLimited, existingDisclosures.OrgAccreditationRevokedOrLimited),
                OrgAccreditationRevokedOrLimitedExplanation = MergeString("OrganizationDisclosuresAndAttestation.OrgAccreditationRevokedOrLimitedExplanation", pulledDisclosures.OrgAccreditationRevokedOrLimitedExplanation, existingDisclosures.OrgAccreditationRevokedOrLimitedExplanation),
                ActionPendingCurrentAccreditation = MergeThreeOption("OrganizationDisclosuresAndAttestation.ActionPendingCurrentAccreditation", pulledDisclosures.ActionPendingCurrentAccreditation, existingDisclosures.ActionPendingCurrentAccreditation),
                ActionPendingCurrentAccreditationExplanation = MergeString("OrganizationDisclosuresAndAttestation.ActionPendingCurrentAccreditationExplanation", pulledDisclosures.ActionPendingCurrentAccreditationExplanation, existingDisclosures.ActionPendingCurrentAccreditationExplanation),
                ActionPendingOrgLicense = MergeYesNo("OrganizationDisclosuresAndAttestation.ActionPendingOrgLicense", pulledDisclosures.ActionPendingOrgLicense, existingDisclosures.ActionPendingOrgLicense),
                ActionPendingOrgLicenseExplanation = MergeString("OrganizationDisclosuresAndAttestation.ActionPendingOrgLicenseExplanation", pulledDisclosures.ActionPendingOrgLicenseExplanation, existingDisclosures.ActionPendingOrgLicenseExplanation),
                OrgMedicaidSanctions = MergeYesNo("OrganizationDisclosuresAndAttestation.OrgMedicaidSanctions", pulledDisclosures.OrgMedicaidSanctions, existingDisclosures.OrgMedicaidSanctions),
                OrgMedicaidSanctionsExplanation = MergeString("OrganizationDisclosuresAndAttestation.OrgMedicaidSanctionsExplanation", pulledDisclosures.OrgMedicaidSanctionsExplanation, existingDisclosures.OrgMedicaidSanctionsExplanation),
                OrgMedicareSanctions = MergeYesNo("OrganizationDisclosuresAndAttestation.OrgMedicareSanctions", pulledDisclosures.OrgMedicareSanctions, existingDisclosures.OrgMedicareSanctions),
                OrgMedicareSanctionsExplanation = MergeString("OrganizationDisclosuresAndAttestation.OrgMedicareSanctionsExplanation", pulledDisclosures.OrgMedicareSanctionsExplanation, existingDisclosures.OrgMedicareSanctionsExplanation),
                OrgInsuranceInitiallyRefused = MergeYesNo("OrganizationDisclosuresAndAttestation.OrgInsuranceInitiallyRefused", pulledDisclosures.OrgInsuranceInitiallyRefused, existingDisclosures.OrgInsuranceInitiallyRefused),
                OrgInsuranceInitiallyRefusedExplanation = MergeString("OrganizationDisclosuresAndAttestation.OrgInsuranceInitiallyRefusedExplanation", pulledDisclosures.OrgInsuranceInitiallyRefusedExplanation, existingDisclosures.OrgInsuranceInitiallyRefusedExplanation),
                OrgDefendantSudPayment50k = MergeYesNo("OrganizationDisclosuresAndAttestation.OrgDefendantSudPayment50k", pulledDisclosures.OrgDefendantSudPayment50k, existingDisclosures.OrgDefendantSudPayment50k),
                OrgDefendantSudPayment50kExplanation = MergeString("OrganizationDisclosuresAndAttestation.OrgDefendantSudPayment50kExplanation", pulledDisclosures.OrgDefendantSudPayment50kExplanation, existingDisclosures.OrgDefendantSudPayment50kExplanation),
                OrgMalpracticeClaimsSud = MergeYesNo("OrganizationDisclosuresAndAttestation.OrgMalpracticeClaimsSud", pulledDisclosures.OrgMalpracticeClaimsSud, existingDisclosures.OrgMalpracticeClaimsSud),
                OrgMalpracticeClaimsSudExplanation = MergeString("OrganizationDisclosuresAndAttestation.OrgMalpracticeClaimsSudExplanation", pulledDisclosures.OrgMalpracticeClaimsSudExplanation, existingDisclosures.OrgMalpracticeClaimsSudExplanation),
                AttestationSignature = MergeString("OrganizationDisclosuresAndAttestation.AttestationSignature", pulledDisclosures.AttestationSignature, existingDisclosures.AttestationSignature),
                AttestationSignedAtUtc = existingDisclosures.AttestationSignedAtUtc ?? pulledDisclosures.AttestationSignedAtUtc,
            },
            OrganizationPsvDetails = new OrganizationPsvSection
            {
                PsvId = MergeString("OrganizationPsvDetails.PsvId", pulledPsv.PsvId, existingPsv.PsvId),
                PsvType = MergeString("OrganizationPsvDetails.PsvType", pulledPsv.PsvType, existingPsv.PsvType),
                PsvExpirationDate = MergeDate("OrganizationPsvDetails.PsvExpirationDate", pulledPsv.PsvExpirationDate, existingPsv.PsvExpirationDate),
                OneHundredEightyDaysPassed = MergeBool("OrganizationPsvDetails.OneHundredEightyDaysPassed", pulledPsv.OneHundredEightyDaysPassed, existingPsv.OneHundredEightyDaysPassed),
                PsvSubscriptionDeadline = MergeDate("OrganizationPsvDetails.PsvSubscriptionDeadline", pulledPsv.PsvSubscriptionDeadline, existingPsv.PsvSubscriptionDeadline),
                DaysUntilSubscriptionDeadline = HasField("OrganizationPsvDetails.DaysUntilSubscriptionDeadline") && pulledPsv.DaysUntilSubscriptionDeadline.HasValue
                    ? pulledPsv.DaysUntilSubscriptionDeadline
                    : existingPsv.DaysUntilSubscriptionDeadline,
                PsvRecordStatus = HasField("OrganizationPsvDetails.PsvRecordStatus") && pulledPsv.PsvRecordStatus != OrganizationPsvStatus.NotStarted
                    ? pulledPsv.PsvRecordStatus
                    : existingPsv.PsvRecordStatus,
                PsvCreationDate = MergeDate("OrganizationPsvDetails.PsvCreationDate", pulledPsv.PsvCreationDate, existingPsv.PsvCreationDate),
                PsvCompletionDate = MergeDate("OrganizationPsvDetails.PsvCompletionDate", pulledPsv.PsvCompletionDate, existingPsv.PsvCompletionDate),
                PrimarySourceVerifier = MergeString("OrganizationPsvDetails.PrimarySourceVerifier", pulledPsv.PrimarySourceVerifier, existingPsv.PrimarySourceVerifier),
                PsvOwner = MergeString("OrganizationPsvDetails.PsvOwner", pulledPsv.PsvOwner, existingPsv.PsvOwner),
                VerifierAccreditingOrganization = MergeString("OrganizationPsvDetails.VerifierAccreditingOrganization", pulledPsv.VerifierAccreditingOrganization, existingPsv.VerifierAccreditingOrganization),
                OtherAccreditingOrganization = MergeString("OrganizationPsvDetails.OtherAccreditingOrganization", pulledPsv.OtherAccreditingOrganization, existingPsv.OtherAccreditingOrganization),
                MdhhsSanctionedProviderCheck = MergeBool("OrganizationPsvDetails.MdhhsSanctionedProviderCheck", pulledPsv.MdhhsSanctionedProviderCheck, existingPsv.MdhhsSanctionedProviderCheck),
                MdhhsSanctionedDocumentRef = existingPsv.MdhhsSanctionedDocumentRef,
                OfficeOfInspectorGeneralCheck = MergeBool("OrganizationPsvDetails.OfficeOfInspectorGeneralCheck", pulledPsv.OfficeOfInspectorGeneralCheck, existingPsv.OfficeOfInspectorGeneralCheck),
                OigDocumentRef = existingPsv.OigDocumentRef,
                SamGovCheck = MergeBool("OrganizationPsvDetails.SamGovCheck", pulledPsv.SamGovCheck, existingPsv.SamGovCheck),
                SamGovDocumentRef = existingPsv.SamGovDocumentRef,
                LaraUploaded = MergeBool("OrganizationPsvDetails.LaraUploaded", pulledPsv.LaraUploaded, existingPsv.LaraUploaded),
                LaraLicenseType = MergeString("OrganizationPsvDetails.LaraLicenseType", pulledPsv.LaraLicenseType, existingPsv.LaraLicenseType),
                LaraDocumentRef = existingPsv.LaraDocumentRef,
                ProofOfAccreditationVerified = MergeBool("OrganizationPsvDetails.ProofOfAccreditationVerified", pulledPsv.ProofOfAccreditationVerified, existingPsv.ProofOfAccreditationVerified),
                DisciplinaryStatusChecked = MergeBool("OrganizationPsvDetails.DisciplinaryStatusChecked", pulledPsv.DisciplinaryStatusChecked, existingPsv.DisciplinaryStatusChecked),
                OrgLiabilityClaimsVerified = MergeBool("OrganizationPsvDetails.OrgLiabilityClaimsVerified", pulledPsv.OrgLiabilityClaimsVerified, existingPsv.OrgLiabilityClaimsVerified),
                OnSiteQualityAssessmentCompleted = MergeBool("OrganizationPsvDetails.OnSiteQualityAssessmentCompleted", pulledPsv.OnSiteQualityAssessmentCompleted, existingPsv.OnSiteQualityAssessmentCompleted),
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
