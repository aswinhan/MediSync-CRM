namespace Modules.Documents.Infrastructure.Services;

public sealed class DocumentsModuleApi(
    DocumentsDbContext dbContext,
    IDocumentBinaryStore binaryStore,
    IDateTimeProvider dateTimeProvider)
    : IDocumentsModuleApi
{
    public async Task<Result<DocumentReferenceDto>> GetDocumentReferenceAsync(
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var document = await dbContext.CredentialingDocuments
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == documentId, cancellationToken);

        if (document is null)
        {
            return Error.NotFound("Documents.NotFound", $"Document '{documentId}' was not found.");
        }

        return Result.Success(MapToReferenceDto(document));
    }

    public async Task<Result<IReadOnlyList<DocumentReferenceDto>>> GetDocumentsByEntityAsync(
        CredentialingEntityType entityType,
        Guid entityId,
        CancellationToken cancellationToken)
    {
        var domainEntityType = (OwnerEntityType)entityType;

        var documents = await dbContext.CredentialingDocuments
            .AsNoTracking()
            .Where(document =>
                document.OwnerEntityType == domainEntityType &&
                document.OwnerEntityId == entityId &&
                !document.IsSuperseded)
            .OrderBy(document => document.UcDocumentType)
            .ThenBy(document => document.ChildItemKey)
            .ToListAsync(cancellationToken);

        var references = documents.Select(MapToReferenceDto).ToArray();
        return Result.Success<IReadOnlyList<DocumentReferenceDto>>(references);
    }

    public async Task<Result<IReadOnlyList<HydratedBase64DocumentDto>>> GetHydratedBase64DocumentsAsync(
        CredentialingEntityType entityType,
        Guid entityId,
        CancellationToken cancellationToken)
    {
        var domainEntityType = (OwnerEntityType)entityType;

        var documents = await dbContext.CredentialingDocuments
            .AsNoTracking()
            .Where(document =>
                document.OwnerEntityType == domainEntityType &&
                document.OwnerEntityId == entityId &&
                !document.IsSuperseded)
            .OrderBy(document => document.UcDocumentType)
            .ToListAsync(cancellationToken);

        var hydratedList = new List<HydratedBase64DocumentDto>(documents.Count);
        foreach (var document in documents)
        {
            var docTypeApiName = document.UcDocumentType.ToSalesforceApiName();
            byte[] rawBytes;
            try
            {
                rawBytes = await binaryStore.ReadDecryptedBytesAsync(document.BlobPath, cancellationToken);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                hydratedList.Add(new HydratedBase64DocumentDto(
                    document.Id,
                    docTypeApiName,
                    document.FileName,
                    document.FileName,
                    string.Empty,
                    0,
                    (DocumentCategoryCode)document.DocumentCategory,
                    IsBlobMissing: true,
                    MissingBlobError:
                        $"Stored PDF file is missing on server for '{docTypeApiName}' ({document.FileName}). Please re-upload or replace the file.",
                    UcDocumentType: (UcDocumentTypeCode)document.UcDocumentType,
                    ChildItemKey: document.ChildItemKey));
                continue;
            }

            var base64Data = Convert.ToBase64String(rawBytes);

            hydratedList.Add(new HydratedBase64DocumentDto(
                document.Id,
                docTypeApiName,
                document.FileName,
                document.FileName,
                base64Data,
                rawBytes.LongLength,
                (DocumentCategoryCode)document.DocumentCategory,
                UcDocumentType: (UcDocumentTypeCode)document.UcDocumentType,
                ChildItemKey: document.ChildItemKey));
        }

        return Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(hydratedList);
    }

    public async Task<Result<DateOnly?>> GetNearestExpirationDateAsync(
        CredentialingEntityType entityType,
        Guid entityId,
        CancellationToken cancellationToken)
    {
        var domainEntityType = (OwnerEntityType)entityType;

        var nearestDate = await dbContext.CredentialingDocuments
            .AsNoTracking()
            .Where(document =>
                document.OwnerEntityType == domainEntityType &&
                document.OwnerEntityId == entityId &&
                !document.IsSuperseded &&
                document.DocumentStatus == CredentialingDocumentStatus.Active &&
                document.ExpirationDate != null)
            .OrderBy(document => document.ExpirationDate)
            .Select(document => document.ExpirationDate)
            .FirstOrDefaultAsync(cancellationToken);

        return Result.Success(nearestDate);
    }

    public async Task<Result> MarkDocumentsSyncedAsync(
        IReadOnlyDictionary<Guid, string> documentToContentVersionIdMap,
        CancellationToken cancellationToken)
    {
        if (documentToContentVersionIdMap.Count == 0)
        {
            return Result.Success();
        }

        var targetIds = documentToContentVersionIdMap.Keys.ToArray();
        var documents = await dbContext.CredentialingDocuments
            .Where(doc => targetIds.Contains(doc.Id))
            .ToListAsync(cancellationToken);

        foreach (var document in documents)
        {
            if (documentToContentVersionIdMap.TryGetValue(document.Id, out var contentVersionId) &&
                !string.IsNullOrWhiteSpace(contentVersionId))
            {
                document.MarkSynced(contentVersionId);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<DocumentVaultSummaryDto>> GetDocumentVaultSummaryAsync(
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow);
        var plus30 = today.AddDays(30);
        var plus90 = today.AddDays(90);

        var activeDocs = await dbContext.CredentialingDocuments
            .AsNoTracking()
            .Where(document => !document.IsSuperseded)
            .Select(document => new
            {
                document.SizeBytes,
                document.DocumentStatus,
                document.ExpirationDate,
            })
            .ToListAsync(cancellationToken);

        var totalActivePdfs = activeDocs.Count;
        var totalStoredBytes = activeDocs.Sum(doc => doc.SizeBytes);

        var expiredCount = activeDocs.Count(doc =>
            doc.DocumentStatus == CredentialingDocumentStatus.Expired ||
            (doc.ExpirationDate.HasValue && doc.ExpirationDate.Value < today));

        var expiringWithin30 = activeDocs.Count(doc =>
            doc.DocumentStatus == CredentialingDocumentStatus.Active &&
            doc.ExpirationDate.HasValue &&
            doc.ExpirationDate.Value >= today &&
            doc.ExpirationDate.Value <= plus30);

        var expiring60To90 = activeDocs.Count(doc =>
            doc.DocumentStatus == CredentialingDocumentStatus.Active &&
            doc.ExpirationDate.HasValue &&
            doc.ExpirationDate.Value > plus30 &&
            doc.ExpirationDate.Value <= plus90);

        return Result.Success(new DocumentVaultSummaryDto(
            totalActivePdfs,
            totalStoredBytes,
            expiringWithin30,
            expiring60To90,
            expiredCount));
    }

    internal static DocumentReferenceDto MapToReferenceDto(CredentialingDocumentEntity document) =>
        new(
            document.Id,
            (CredentialingEntityType)document.OwnerEntityType,
            document.OwnerEntityId,
            document.ChildItemKey,
            (UcDocumentTypeCode)document.UcDocumentType,
            document.UcDocumentType.ToSalesforceApiName(),
            document.FileName,
            document.SizeBytes,
            document.Sha256Hash,
            document.ExpirationDate,
            (DocumentStatusCode)document.DocumentStatus,
            document.IsSuperseded,
            document.SupersededById,
            document.CreatedAtUtc,
            (DocumentCategoryCode)document.DocumentCategory,
            (DocumentSyncStatusCode)document.SyncStatus,
            document.SalesforceContentVersionId,
            document.UploadedByUserId,
            document.UploadedByEmail);
}
