using System.Globalization;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.ActivityAudit.PublicApi.Contracts;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Primitives;
using Modules.Documents.Domain.Entities;
using Modules.Documents.Domain.Enums;
using Modules.Documents.Domain.Services;
using Modules.Documents.Features.Abstractions;
using Modules.Documents.Infrastructure.Persistence;
using Modules.Documents.PublicApi.Abstractions;
using Modules.Documents.PublicApi.Contracts;

namespace Modules.Documents.Infrastructure.Services;

public sealed class DocumentsWorkflowAndApiService(
    DocumentsDbContext dbContext,
    IDocumentBinaryStore binaryStore,
    IAuditModuleApi auditModuleApi,
    IDateTimeProvider dateTimeProvider,
    IHostEnvironment hostEnvironment)
    : IDocumentsModuleApi, IDocumentWorkflowService, IDocumentsReadService
{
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
        var domainOwnerType = (OwnerEntityType)ownerEntityType;
        var domainDocType = (UcDocumentType)ucDocumentType;
        var normalizedChildKey = string.IsNullOrWhiteSpace(childItemKey) ? null : childItemKey.Trim();
        var sanitizedFileName = Path.GetFileName(fileName.Trim());
        var documentId = Guid.NewGuid();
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
            priorDocument.MarkSuperseded(documentId);
        }

        var currentDate = DateOnly.FromDateTime(dateTimeProvider.UtcNow);
        var newDocument = CredentialingDocumentEntity.Create(
            documentId,
            domainOwnerType,
            ownerEntityId,
            normalizedChildKey,
            domainDocType,
            sanitizedFileName,
            totalBytesRead,
            sha256Hex,
            blobPath,
            expirationDate,
            currentDate);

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
                sanitizedFileName,
                priorActiveDocuments.Count > 0
                    ? $"Replaced {domainDocType.ToSalesforceApiName()} PDF (superseded {priorActiveDocuments[0].Id:D})"
                    : $"Uploaded {domainDocType.ToSalesforceApiName()} PDF",
                ExplicitDiffs:
                [
                    new AuditFieldDiffDto(
                        "documentId",
                        "Document ID",
                        priorActiveDocuments.Count > 0 ? priorActiveDocuments[0].Id.ToString("D") : "—",
                        documentId.ToString("D")),
                    new AuditFieldDiffDto(
                        "ucDocumentType",
                        "UC Document Type",
                        "—",
                        domainDocType.ToSalesforceApiName()),
                    new AuditFieldDiffDto(
                        "sha256Hash",
                        "SHA-256 Digest",
                        priorActiveDocuments.Count > 0 ? priorActiveDocuments[0].Sha256Hash : "—",
                        sha256Hex),
                ]),
            cancellationToken);

        return Result.Success(MapToReferenceDto(newDocument));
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

        var decryptedStream = await binaryStore.OpenDecryptedReadAsync(document.BlobPath, cancellationToken);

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
            var rawBytes = await binaryStore.ReadDecryptedBytesAsync(document.BlobPath, cancellationToken);
            var base64Data = Convert.ToBase64String(rawBytes);

            hydratedList.Add(new HydratedBase64DocumentDto(
                document.Id,
                document.UcDocumentType.ToSalesforceApiName(),
                Path.GetFileNameWithoutExtension(document.FileName),
                document.FileName,
                base64Data,
                rawBytes.LongLength));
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

    private static DocumentReferenceDto MapToReferenceDto(CredentialingDocumentEntity document) =>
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
            document.CreatedAtUtc);

    private static string NormalizeEnvironmentSegment(string environmentName) =>
        string.IsNullOrWhiteSpace(environmentName)
            ? "development"
            : environmentName.Trim().ToLowerInvariant();
}
