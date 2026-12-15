namespace Modules.Documents.Infrastructure.Services;

public sealed class DocumentsWorkflowAndApiService(
    DocumentsDbContext dbContext,
    IDocumentBinaryStore binaryStore,
    IAuditModuleApi auditModuleApi,
    IPractitionerModuleApi practitionerModuleApi,
    IOrganizationModuleApi organizationModuleApi,
    IDateTimeProvider dateTimeProvider,
    IHostEnvironment hostEnvironment)
    : IDocumentsModuleApi, IDocumentWorkflowService, IDocumentsReadService
{
    private readonly DocumentsModuleApi _moduleApi = new(dbContext, binaryStore, dateTimeProvider);

    public Task<Result<DocumentsModuleStatusResponse>> ReadModuleStatusAsync(
        CancellationToken cancellationToken)
    {
        var response = new DocumentsModuleStatusResponse(
            "Documents",
            DocumentsDbContext.SchemaName,
            true,
            dateTimeProvider.UtcNow);

        return Task.FromResult(Result.Success(response));
    }

    public Task<Result<DocumentVaultSummaryDto>> GetVaultSummaryAsync(
        CancellationToken cancellationToken) =>
        GetDocumentVaultSummaryAsync(cancellationToken);

    public Task<Result<DocumentVaultSummaryDto>> GetDocumentVaultSummaryAsync(
        CancellationToken cancellationToken) =>
        _moduleApi.GetDocumentVaultSummaryAsync(cancellationToken);

    public async Task<Result<PagedResult<DocumentVaultRowDto>>> GetVaultDocumentsAsync(
        DocumentsVaultQuery query,
        CancellationToken cancellationToken)
    {
        IQueryable<CredentialingDocumentEntity> baseQuery = dbContext.CredentialingDocuments
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.EntityType) &&
            !string.Equals(query.EntityType.Trim(), "All", StringComparison.OrdinalIgnoreCase) &&
            Enum.TryParse<OwnerEntityType>(query.EntityType.Trim(), ignoreCase: true, out var parsedEntityType))
        {
            baseQuery = baseQuery.Where(document => document.OwnerEntityType == parsedEntityType);
        }

        if (!string.IsNullOrWhiteSpace(query.DocumentCategory) &&
            !string.Equals(query.DocumentCategory.Trim(), "All", StringComparison.OrdinalIgnoreCase) &&
            Enum.TryParse<DocumentCategory>(query.DocumentCategory.Trim(), ignoreCase: true, out var parsedCategory))
        {
            baseQuery = baseQuery.Where(document => document.DocumentCategory == parsedCategory);
        }

        if (!string.IsNullOrWhiteSpace(query.SyncStatus) &&
            !string.Equals(query.SyncStatus.Trim(), "All", StringComparison.OrdinalIgnoreCase))
        {
            if (Enum.TryParse<DocumentSyncStatus>(query.SyncStatus.Trim(), ignoreCase: true, out var parsedSyncStatus))
            {
                baseQuery = baseQuery.Where(document => document.SyncStatus == parsedSyncStatus);
            }
        }
        else
        {
            baseQuery = baseQuery.Where(document => !document.IsSuperseded);
        }

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow);
        if (!string.IsNullOrWhiteSpace(query.ExpirationStatus) &&
            !string.Equals(query.ExpirationStatus.Trim(), "All", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedExp = query.ExpirationStatus.Trim().ToLowerInvariant();
            baseQuery = normalizedExp switch
            {
                "active" => baseQuery.Where(doc =>
                    doc.DocumentStatus == CredentialingDocumentStatus.Active &&
                    (doc.ExpirationDate == null || doc.ExpirationDate >= today)),
                "expiring30" or "within_30d" => baseQuery.Where(doc =>
                    doc.DocumentStatus == CredentialingDocumentStatus.Active &&
                    doc.ExpirationDate != null &&
                    doc.ExpirationDate >= today &&
                    doc.ExpirationDate <= today.AddDays(30)),
                "expiring60" or "within_60d" => baseQuery.Where(doc =>
                    doc.DocumentStatus == CredentialingDocumentStatus.Active &&
                    doc.ExpirationDate != null &&
                    doc.ExpirationDate >= today &&
                    doc.ExpirationDate <= today.AddDays(60)),
                "expiring90" or "within_90d" => baseQuery.Where(doc =>
                    doc.DocumentStatus == CredentialingDocumentStatus.Active &&
                    doc.ExpirationDate != null &&
                    doc.ExpirationDate >= today &&
                    doc.ExpirationDate <= today.AddDays(90)),
                "expired" => baseQuery.Where(doc =>
                    doc.DocumentStatus == CredentialingDocumentStatus.Expired ||
                    (doc.ExpirationDate != null && doc.ExpirationDate < today)),
                _ => baseQuery,
            };
        }

        var rawDocuments = await baseQuery.ToListAsync(cancellationToken);

        var practitionerIds = rawDocuments
            .Where(doc => doc.OwnerEntityType == OwnerEntityType.Practitioner)
            .Select(doc => doc.OwnerEntityId)
            .Distinct()
            .ToArray();

        var organizationIds = rawDocuments
            .Where(doc => doc.OwnerEntityType == OwnerEntityType.Organization)
            .Select(doc => doc.OwnerEntityId)
            .Distinct()
            .ToArray();

        var practitionerNamesResult = await practitionerModuleApi.GetDisplayNamesByIdsAsync(practitionerIds, cancellationToken);
        var organizationNamesResult = await organizationModuleApi.GetDisplayNamesByIdsAsync(organizationIds, cancellationToken);

        var practitionerNames = practitionerNamesResult is { IsSuccess: true }
            ? practitionerNamesResult.Value
            : new Dictionary<Guid, string>();

        var organizationNames = organizationNamesResult is { IsSuccess: true }
            ? organizationNamesResult.Value
            : new Dictionary<Guid, string>();

        IEnumerable<DocumentVaultRowDto> projectedRows = rawDocuments.Select(doc =>
        {
            var ownerName = doc.OwnerEntityType == OwnerEntityType.Practitioner
                ? practitionerNames.GetValueOrDefault(doc.OwnerEntityId, $"Practitioner {doc.OwnerEntityId:N}"[..20])
                : organizationNames.GetValueOrDefault(doc.OwnerEntityId, $"Organization {doc.OwnerEntityId:N}"[..20]);

            var effectiveStatus = doc.ExpirationDate.HasValue && doc.ExpirationDate.Value < today
                ? DocumentStatusCode.Expired
                : (DocumentStatusCode)doc.DocumentStatus;

            return new DocumentVaultRowDto(
                doc.Id,
                (CredentialingEntityType)doc.OwnerEntityType,
                doc.OwnerEntityId,
                ownerName,
                doc.ChildItemKey,
                (UcDocumentTypeCode)doc.UcDocumentType,
                doc.UcDocumentType.ToSalesforceApiName(),
                (DocumentCategoryCode)doc.DocumentCategory,
                doc.FileName,
                doc.SizeBytes,
                doc.Sha256Hash,
                doc.ExpirationDate,
                effectiveStatus,
                (DocumentSyncStatusCode)doc.SyncStatus,
                doc.SalesforceContentVersionId,
                doc.UploadedByUserId,
                doc.UploadedByEmail,
                doc.IsSuperseded,
                doc.SupersededById,
                doc.CreatedAtUtc);
        });

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var searchTerm = query.Search.Trim();
            projectedRows = projectedRows.Where(row =>
                row.FileName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                row.OwnerDisplayName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                row.UcDocumentTypeApiName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                row.UcDocumentType.ToString().Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                (row.SalesforceContentVersionId?.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var descending = string.Equals(query.SortDir?.Trim(), "desc", StringComparison.OrdinalIgnoreCase);
        var sortBy = query.SortBy?.Trim().ToLowerInvariant();

        projectedRows = (sortBy, descending) switch
        {
            ("filename", false) => projectedRows.OrderBy(row => row.FileName),
            ("filename", true) => projectedRows.OrderByDescending(row => row.FileName),
            ("ucdocumenttype" or "type", false) => projectedRows.OrderBy(row => row.UcDocumentTypeApiName),
            ("ucdocumenttype" or "type", true) => projectedRows.OrderByDescending(row => row.UcDocumentTypeApiName),
            ("owner" or "ownerdisplayname", false) => projectedRows.OrderBy(row => row.OwnerDisplayName),
            ("owner" or "ownerdisplayname", true) => projectedRows.OrderByDescending(row => row.OwnerDisplayName),
            ("expirationdate" or "expiration", false) => projectedRows.OrderBy(row => row.ExpirationDate ?? DateOnly.MaxValue),
            ("expirationdate" or "expiration", true) => projectedRows.OrderByDescending(row => row.ExpirationDate ?? DateOnly.MinValue),
            ("syncstatus", false) => projectedRows.OrderBy(row => row.SyncStatus),
            ("syncstatus", true) => projectedRows.OrderByDescending(row => row.SyncStatus),
            ("createdat" or "createdatutc", false) => projectedRows.OrderBy(row => row.CreatedAtUtc),
            _ => projectedRows.OrderByDescending(row => row.CreatedAtUtc),
        };

        var filteredList = projectedRows.ToList();
        var totalCount = filteredList.Count;
        var normalizedPage = Math.Max(1, query.Page);
        var normalizedPageSize = Math.Clamp(query.PageSize, 1, 200);

        var items = filteredList
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToArray();

        return Result.Success(new PagedResult<DocumentVaultRowDto>(
            items,
            normalizedPage,
            normalizedPageSize,
            totalCount));
    }

    public async Task<Result<DocumentReferenceDto>> UploadPdfAsync(
        CredentialingEntityType ownerEntityType,
        Guid ownerEntityId,
        UcDocumentTypeCode ucDocumentType,
        string? childItemKey,
        DateOnly? expirationDate,
        string fileName,
        long fileSizeBytes,
        Stream contentStream,
        DocumentActorContext actorContext,
        CancellationToken cancellationToken,
        DocumentCategoryCode? documentCategory = null,
        string? documentSlotName = null)
    {
        var domainOwnerType = (OwnerEntityType)ownerEntityType;
        var domainDocType = (UcDocumentType)ucDocumentType;
        var normalizedChildKey = string.IsNullOrWhiteSpace(childItemKey) ? null : childItemKey.Trim();
        var newDocumentId = Guid.NewGuid();

        var binaryResult = await BufferValidateAndStorePdfAsync(
            domainOwnerType,
            ownerEntityId,
            domainDocType,
            newDocumentId,
            fileName,
            fileSizeBytes,
            contentStream,
            cancellationToken);

        if (binaryResult.IsFailure)
        {
            return binaryResult.Error;
        }

        var credentialingProfileId = await ResolveCredentialingProfileIdAsync(
            domainOwnerType,
            ownerEntityId,
            cancellationToken);

        var standardizedFileName = DocumentFileNameBuilder.BuildStandardizedFileName(
            credentialingProfileId,
            ownerEntityId,
            domainDocType,
            documentSlotName,
            normalizedChildKey);

        var priorActiveDocuments = await dbContext.CredentialingDocuments
            .Where(document =>
                document.OwnerEntityType == domainOwnerType &&
                document.OwnerEntityId == ownerEntityId &&
                document.UcDocumentType == domainDocType &&
                document.ChildItemKey == normalizedChildKey &&
                !document.IsSuperseded)
            .ToListAsync(cancellationToken);

        foreach (var priorDocument in priorActiveDocuments)
        {
            priorDocument.MarkSuperseded(newDocumentId);
        }

        var currentDate = DateOnly.FromDateTime(dateTimeProvider.UtcNow);
        var newDocument = CredentialingDocumentEntity.Create(
            newDocumentId,
            domainOwnerType,
            ownerEntityId,
            normalizedChildKey,
            domainDocType,
            standardizedFileName,
            binaryResult.Value.TotalBytesRead,
            binaryResult.Value.Sha256Hex,
            binaryResult.Value.BlobPath,
            expirationDate,
            currentDate,
            actorContext.ActorUserId,
            actorContext.ActorEmail,
            documentCategory.HasValue ? (DocumentCategory)documentCategory.Value : null);

        dbContext.CredentialingDocuments.Add(newDocument);
        await dbContext.SaveChangesAsync(cancellationToken);

        var auditAction = priorActiveDocuments.Count > 0
            ? AuditActionCode.DocumentReplaced
            : AuditActionCode.DocumentUploaded;

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategoryCode.DocumentCustody,
                auditAction,
                domainOwnerType.ToString(),
                ownerEntityId,
                standardizedFileName,
                priorActiveDocuments.Count > 0
                    ? $"Replaced {domainDocType.ToSalesforceApiName()} PDF (superseded {priorActiveDocuments[0].Id:D})"
                    : $"Uploaded {domainDocType.ToSalesforceApiName()} PDF",
                ExplicitDiffs:
                [
                    new AuditFieldDiffDto(
                        "documentId",
                        "Document ID",
                        priorActiveDocuments.Count > 0 ? priorActiveDocuments[0].Id.ToString("D") : "—",
                        newDocumentId.ToString("D")),
                    new AuditFieldDiffDto(
                        "ucDocumentType",
                        "UC Document Type",
                        "—",
                        domainDocType.ToSalesforceApiName()),
                    new AuditFieldDiffDto(
                        "sha256Hash",
                        "SHA-256 Digest",
                        priorActiveDocuments.Count > 0 ? priorActiveDocuments[0].Sha256Hash : "—",
                        binaryResult.Value.Sha256Hex),
                ]),
            cancellationToken);

        return Result.Success(MapToReferenceDto(newDocument));
    }

    public async Task<Result<DocumentReferenceDto>> ReplaceDocumentAsync(
        Guid documentId,
        DateOnly? expirationDate,
        DocumentStatusCode? documentStatus,
        string fileName,
        long fileSizeBytes,
        Stream contentStream,
        DocumentActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var priorDocument = await dbContext.CredentialingDocuments
            .SingleOrDefaultAsync(doc => doc.Id == documentId, cancellationToken);

        if (priorDocument is null)
        {
            return Error.NotFound("Documents.NotFound", $"Document '{documentId}' was not found.");
        }

        var replacementDocumentId = Guid.NewGuid();
        var binaryResult = await BufferValidateAndStorePdfAsync(
            priorDocument.OwnerEntityType,
            priorDocument.OwnerEntityId,
            priorDocument.UcDocumentType,
            replacementDocumentId,
            fileName,
            fileSizeBytes,
            contentStream,
            cancellationToken);

        if (binaryResult.IsFailure)
        {
            return binaryResult.Error;
        }

        var currentDate = DateOnly.FromDateTime(dateTimeProvider.UtcNow);
        var effectiveExpiration = expirationDate ?? priorDocument.ExpirationDate;

        var siblingActives = await dbContext.CredentialingDocuments
            .Where(document =>
                document.OwnerEntityType == priorDocument.OwnerEntityType &&
                document.OwnerEntityId == priorDocument.OwnerEntityId &&
                document.UcDocumentType == priorDocument.UcDocumentType &&
                document.ChildItemKey == priorDocument.ChildItemKey &&
                !document.IsSuperseded)
            .ToListAsync(cancellationToken);

        foreach (var activeDoc in siblingActives)
        {
            activeDoc.MarkSuperseded(replacementDocumentId);
        }

        if (!priorDocument.IsSuperseded)
        {
            priorDocument.MarkSuperseded(replacementDocumentId);
        }

        var credentialingProfileId = await ResolveCredentialingProfileIdAsync(
            priorDocument.OwnerEntityType,
            priorDocument.OwnerEntityId,
            cancellationToken);

        var standardizedFileName = DocumentFileNameBuilder.BuildReplacementFileName(
            credentialingProfileId,
            priorDocument.OwnerEntityId,
            priorDocument.UcDocumentType,
            priorDocument.FileName,
            priorDocument.ChildItemKey);

        var newDocument = CredentialingDocumentEntity.Create(
            replacementDocumentId,
            priorDocument.OwnerEntityType,
            priorDocument.OwnerEntityId,
            priorDocument.ChildItemKey,
            priorDocument.UcDocumentType,
            standardizedFileName,
            binaryResult.Value.TotalBytesRead,
            binaryResult.Value.Sha256Hex,
            binaryResult.Value.BlobPath,
            effectiveExpiration,
            currentDate,
            actorContext.ActorUserId,
            actorContext.ActorEmail,
            priorDocument.DocumentCategory);

        if (documentStatus.HasValue)
        {
            newDocument.UpdateMetadata(
                effectiveExpiration,
                (CredentialingDocumentStatus)documentStatus.Value,
                currentDate);
        }

        dbContext.CredentialingDocuments.Add(newDocument);
        await dbContext.SaveChangesAsync(cancellationToken);

        var nearestResult = await GetNearestExpirationDateAsync(
            (CredentialingEntityType)priorDocument.OwnerEntityType,
            priorDocument.OwnerEntityId,
            cancellationToken);

        var ownerSyncResult = await SyncOwnerDocumentReplacementAsync(
            priorDocument.OwnerEntityType,
            priorDocument.OwnerEntityId,
            priorDocument.Id,
            newDocument.Id,
            newDocument.FileName,
            newDocument.ExpirationDate,
            newDocument.DocumentStatus.ToString(),
            nearestResult.IsSuccess ? nearestResult.Value : effectiveExpiration,
            cancellationToken,
            newDocument.SizeBytes);

        if (ownerSyncResult.IsFailure)
        {
            return ownerSyncResult.Error;
        }

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategoryCode.DocumentCustody,
                AuditActionCode.DocumentReplaced,
                priorDocument.OwnerEntityType.ToString(),
                priorDocument.OwnerEntityId,
                newDocument.FileName,
                $"Replaced {priorDocument.UcDocumentType.ToSalesforceApiName()} PDF (superseded {priorDocument.Id:D})",
                ExplicitDiffs:
                [
                    new AuditFieldDiffDto(
                        "documentId",
                        "Document ID",
                        priorDocument.Id.ToString("D"),
                        newDocument.Id.ToString("D")),
                    new AuditFieldDiffDto(
                        "fileName",
                        "File Name",
                        priorDocument.FileName,
                        newDocument.FileName),
                    new AuditFieldDiffDto(
                        "expirationDate",
                        "Expiration Date",
                        priorDocument.ExpirationDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "—",
                        newDocument.ExpirationDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "—"),
                    new AuditFieldDiffDto(
                        "sha256Hash",
                        "SHA-256 Digest",
                        priorDocument.Sha256Hash,
                        newDocument.Sha256Hash),
                ]),
            cancellationToken);

        return Result.Success(MapToReferenceDto(newDocument));
    }

    public async Task<Result> ArchiveDocumentAsync(
        Guid documentId,
        ArchiveDocumentRequest request,
        DocumentActorContext actorContext,
        CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Reason))
        {
            return Result.Failure(Error.Validation("Documents.ArchiveReasonRequired", "An administrative reason is required to archive a document."));
        }

        var document = await dbContext.CredentialingDocuments
            .SingleOrDefaultAsync(doc => doc.Id == documentId, cancellationToken);

        if (document is null)
        {
            return Result.Failure(Error.NotFound("Documents.NotFound", $"Document '{documentId}' was not found."));
        }

        var trimmedReason = request.Reason.Trim();
        document.MarkDeleted(dateTimeProvider.UtcNow, actorContext.ActorEmail, trimmedReason);
        await dbContext.SaveChangesAsync(cancellationToken);

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategoryCode.DocumentCustody,
                AuditActionCode.DocumentArchived,
                document.OwnerEntityType.ToString(),
                document.OwnerEntityId,
                document.FileName,
                trimmedReason,
                ExplicitDiffs:
                [
                    new AuditFieldDiffDto("documentId", "Document ID", document.Id.ToString("D"), "Archived"),
                    new AuditFieldDiffDto("ucDocumentType", "UC Document Type", document.UcDocumentType.ToSalesforceApiName(), "Archived"),
                ]),
            cancellationToken);

        return Result.Success();
    }

    public async Task<Result<DocumentStreamPayload>> OpenPreviewStreamAsync(
        Guid documentId,
        DocumentActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var document = await dbContext.CredentialingDocuments
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == documentId, cancellationToken);

        if (document is null)
        {
            return Error.NotFound("Documents.NotFound", $"Document '{documentId}' was not found.");
        }

        Stream decryptedStream;
        try
        {
            decryptedStream = await binaryStore.OpenDecryptedReadAsync(document.BlobPath, cancellationToken);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            var docTypeApiName = document.UcDocumentType.ToSalesforceApiName();
            return Error.NotFound(
                "Documents.BlobNotFound",
                $"Stored PDF file is missing on server for '{docTypeApiName}' ({document.FileName}). Please re-upload or replace the file.");
        }

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategoryCode.DocumentCustody,
                AuditActionCode.DocumentPreviewed,
                document.OwnerEntityType.ToString(),
                document.OwnerEntityId,
                document.FileName,
                $"Previewed {document.UcDocumentType.ToSalesforceApiName()} ({document.Id:D})"),
            cancellationToken);

        return Result.Success(new DocumentStreamPayload(document.FileName, decryptedStream));
    }

    public async Task<Result<DocumentReferenceDto>> UpdateMetadataAsync(
        Guid documentId,
        UpdateDocumentMetadataRequest request,
        DocumentActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var document = await dbContext.CredentialingDocuments
            .SingleOrDefaultAsync(item => item.Id == documentId, cancellationToken);

        if (document is null)
        {
            return Error.NotFound("Documents.NotFound", $"Document '{documentId}' was not found.");
        }

        var previousExpiration = document.ExpirationDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "—";
        var previousStatus = document.DocumentStatus.ToString();

        var currentDate = DateOnly.FromDateTime(dateTimeProvider.UtcNow);
        var explicitDomainStatus = request.DocumentStatus.HasValue
            ? (CredentialingDocumentStatus)request.DocumentStatus.Value
            : (CredentialingDocumentStatus?)null;

        document.UpdateMetadata(request.ExpirationDate, explicitDomainStatus, currentDate);
        await dbContext.SaveChangesAsync(cancellationToken);

        var nearestResult = await GetNearestExpirationDateAsync(
            (CredentialingEntityType)document.OwnerEntityType,
            document.OwnerEntityId,
            cancellationToken);

        await SyncOwnerDocumentReplacementAsync(
            document.OwnerEntityType,
            document.OwnerEntityId,
            document.Id,
            document.Id,
            document.FileName,
            document.ExpirationDate,
            document.DocumentStatus.ToString(),
            nearestResult.IsSuccess ? nearestResult.Value : document.ExpirationDate,
            cancellationToken);

        var updatedExpiration = document.ExpirationDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "—";
        var updatedStatus = document.DocumentStatus.ToString();

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategoryCode.DocumentCustody,
                AuditActionCode.Updated,
                document.OwnerEntityType.ToString(),
                document.OwnerEntityId,
                document.FileName,
                $"Updated metadata for {document.UcDocumentType.ToSalesforceApiName()}",
                ExplicitDiffs:
                [
                    new AuditFieldDiffDto("expirationDate", "Expiration Date", previousExpiration, updatedExpiration),
                    new AuditFieldDiffDto("documentStatus", "Document Status", previousStatus, updatedStatus),
                ]),
            cancellationToken);

        return Result.Success(MapToReferenceDto(document));
    }

    public async Task<Result<IReadOnlyList<ExpiringDocumentDto>>> GetExpiringDocumentsAsync(
        int withinDays,
        bool includeExpired,
        CancellationToken cancellationToken)
    {
        var normalizedDays = Math.Clamp(withinDays, 1, 365);
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow);
        var thresholdDate = today.AddDays(normalizedDays);

        var query = dbContext.CredentialingDocuments
            .AsNoTracking()
            .Where(document => !document.IsSuperseded && document.ExpirationDate != null);

        query = includeExpired
            ? query.Where(document => document.ExpirationDate <= thresholdDate)
            : query.Where(document => document.ExpirationDate >= today && document.ExpirationDate <= thresholdDate);

        var documents = await query
            .OrderBy(document => document.ExpirationDate)
            .ToListAsync(cancellationToken);

        var items = documents.Select(document =>
        {
            var expirationDate = document.ExpirationDate!.Value;
            var daysRemaining = expirationDate.DayNumber - today.DayNumber;
            var statusCode = expirationDate < today
                ? DocumentStatusCode.Expired
                : (DocumentStatusCode)document.DocumentStatus;

            return new ExpiringDocumentDto(
                document.Id,
                (CredentialingEntityType)document.OwnerEntityType,
                document.OwnerEntityId,
                (UcDocumentTypeCode)document.UcDocumentType,
                document.UcDocumentType.ToSalesforceApiName(),
                document.FileName,
                expirationDate,
                statusCode,
                daysRemaining);
        }).ToArray();

        return Result.Success<IReadOnlyList<ExpiringDocumentDto>>(items);
    }

    public Task<Result<DocumentReferenceDto>> GetDocumentReferenceAsync(
        Guid documentId,
        CancellationToken cancellationToken) =>
        _moduleApi.GetDocumentReferenceAsync(documentId, cancellationToken);

    public Task<Result<IReadOnlyList<DocumentReferenceDto>>> GetDocumentsByEntityAsync(
        CredentialingEntityType entityType,
        Guid entityId,
        CancellationToken cancellationToken) =>
        _moduleApi.GetDocumentsByEntityAsync(entityType, entityId, cancellationToken);

    public Task<Result<IReadOnlyList<HydratedBase64DocumentDto>>> GetHydratedBase64DocumentsAsync(
        CredentialingEntityType entityType,
        Guid entityId,
        CancellationToken cancellationToken) =>
        _moduleApi.GetHydratedBase64DocumentsAsync(entityType, entityId, cancellationToken);

    public Task<Result<DateOnly?>> GetNearestExpirationDateAsync(
        CredentialingEntityType entityType,
        Guid entityId,
        CancellationToken cancellationToken) =>
        _moduleApi.GetNearestExpirationDateAsync(entityType, entityId, cancellationToken);

    public Task<Result> MarkDocumentsSyncedAsync(
        IReadOnlyDictionary<Guid, string> documentToContentVersionIdMap,
        CancellationToken cancellationToken) =>
        _moduleApi.MarkDocumentsSyncedAsync(documentToContentVersionIdMap, cancellationToken);

    private async Task<Result<StoredPdfArtifact>> BufferValidateAndStorePdfAsync(
        OwnerEntityType domainOwnerType,
        Guid ownerEntityId,
        UcDocumentType domainDocType,
        Guid documentId,
        string fileName,
        long fileSizeBytes,
        Stream contentStream,
        CancellationToken cancellationToken)
    {
        var metadataError = PdfValidationHelper.ValidateFileMetadata(fileName, fileSizeBytes);
        if (metadataError is not null)
        {
            return metadataError;
        }

        using var bufferStream = new MemoryStream();
        using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        var chunkBuffer = new byte[81920];
        var headerProbe = new byte[PdfValidationHelper.PdfMagicHeader.Length];
        var headerBytesCaptured = 0;
        long totalBytesRead = 0;

        while (true)
        {
            var bytesRead = await contentStream.ReadAsync(chunkBuffer, cancellationToken);
            if (bytesRead == 0)
            {
                break;
            }

            totalBytesRead += bytesRead;
            if (totalBytesRead > PdfValidationHelper.MaxPdfFileSizeBytes)
            {
                return Error.Validation(
                    "Documents.FileTooLarge",
                    "Uploaded PDF exceeds the 15 MB maximum single-file size limit.");
            }

            if (headerBytesCaptured < headerProbe.Length)
            {
                var bytesNeeded = Math.Min(bytesRead, headerProbe.Length - headerBytesCaptured);
                Buffer.BlockCopy(chunkBuffer, 0, headerProbe, headerBytesCaptured, bytesNeeded);
                headerBytesCaptured += bytesNeeded;
            }

            sha256.AppendData(chunkBuffer, 0, bytesRead);
            await bufferStream.WriteAsync(chunkBuffer.AsMemory(0, bytesRead), cancellationToken);
        }

        if (totalBytesRead == 0)
        {
            return Error.Validation("Documents.EmptyFile", "Uploaded PDF file cannot be empty.");
        }

        var magicBytesError = PdfValidationHelper.ValidateMagicBytes(headerProbe.AsSpan(0, headerBytesCaptured));
        if (magicBytesError is not null)
        {
            return magicBytesError;
        }

        var sha256Hex = Convert.ToHexString(sha256.GetHashAndReset()).ToLowerInvariant();
        var sanitizedFileName = Path.GetFileName(fileName.Trim());
        var environmentSegment = NormalizeEnvironmentSegment(hostEnvironment.EnvironmentName);

        var blobPath = string.Join(
            '/',
            environmentSegment,
            domainOwnerType.ToString().ToLowerInvariant(),
            ownerEntityId.ToString("D", CultureInfo.InvariantCulture),
            domainDocType.ToString(),
            $"{documentId:D}.pdf");

        bufferStream.Position = 0;
        await binaryStore.UploadEncryptedAsync(blobPath, bufferStream, cancellationToken);

        return Result.Success(new StoredPdfArtifact(
            sanitizedFileName,
            totalBytesRead,
            sha256Hex,
            blobPath));
    }

    private async Task<string?> ResolveCredentialingProfileIdAsync(
        OwnerEntityType ownerEntityType,
        Guid ownerEntityId,
        CancellationToken cancellationToken)
    {
        var result = ownerEntityType == OwnerEntityType.Practitioner
            ? await practitionerModuleApi.GetSalesforceProfileIdAsync(ownerEntityId, cancellationToken)
            : await organizationModuleApi.GetSalesforceProfileIdAsync(ownerEntityId, cancellationToken);

        var profileId = result?.ValueOrDefault;
        return result is { IsSuccess: true } && !string.IsNullOrWhiteSpace(profileId)
            ? profileId.Trim()
            : null;
    }

    private Task<Result> SyncOwnerDocumentReplacementAsync(
        OwnerEntityType ownerEntityType,
        Guid ownerEntityId,
        Guid priorDocumentId,
        Guid newDocumentId,
        string newFileName,
        DateOnly? newExpirationDate,
        string newStatus,
        DateOnly? nearestExpirationDate,
        CancellationToken cancellationToken,
        long? newSizeBytes = null) =>
        ownerEntityType == OwnerEntityType.Practitioner
            ? practitionerModuleApi.SyncReplacedDocumentAsync(
                ownerEntityId,
                priorDocumentId,
                newDocumentId,
                newFileName,
                newExpirationDate,
                newStatus,
                nearestExpirationDate,
                cancellationToken,
                newSizeBytes)
            : organizationModuleApi.SyncReplacedDocumentAsync(
                ownerEntityId,
                priorDocumentId,
                newDocumentId,
                newFileName,
                newExpirationDate,
                newStatus,
                nearestExpirationDate,
                cancellationToken,
                newSizeBytes);

    private static DocumentReferenceDto MapToReferenceDto(CredentialingDocumentEntity document) =>
        DocumentsModuleApi.MapToReferenceDto(document);

    private static string NormalizeEnvironmentSegment(string environmentName) =>
        string.IsNullOrWhiteSpace(environmentName)
            ? "development"
            : environmentName.Trim().ToLowerInvariant();

    private sealed record StoredPdfArtifact(
        string SanitizedFileName,
        long TotalBytesRead,
        string Sha256Hex,
        string BlobPath);
}
