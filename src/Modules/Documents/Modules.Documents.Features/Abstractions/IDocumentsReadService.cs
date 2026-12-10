using Modules.Common.Domain.Primitives;
using Modules.Documents.PublicApi.Contracts;

namespace Modules.Documents.Features.Abstractions;

public interface IDocumentsReadService
{
    Task<Result<DocumentsModuleStatusResponse>> ReadModuleStatusAsync(
        CancellationToken cancellationToken);
}

public interface IDocumentBinaryStore
{
    Task UploadEncryptedAsync(
        string blobPath,
        Stream plaintextStream,
        CancellationToken cancellationToken);

    Task<byte[]> ReadDecryptedBytesAsync(
        string blobPath,
        CancellationToken cancellationToken);

    Task<Stream> OpenDecryptedReadAsync(
        string blobPath,
        CancellationToken cancellationToken);
}

public sealed record DocumentActorContext(
    Guid ActorUserId,
    string ActorEmail,
    string ActorRoleSnapshot,
    string ClientIp,
    string CorrelationId);

public sealed record DocumentStreamPayload(
    string FileName,
    Stream ContentStream);

public interface IDocumentWorkflowService
{
    Task<Result<DocumentReferenceDto>> UploadPdfAsync(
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
        DocumentCategoryCode? documentCategory = null);

    Task<Result<DocumentReferenceDto>> ReplaceDocumentAsync(
        Guid documentId,
        DateOnly? expirationDate,
        DocumentStatusCode? documentStatus,
        string fileName,
        long fileSizeBytes,
        Stream contentStream,
        DocumentActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result> ArchiveDocumentAsync(
        Guid documentId,
        ArchiveDocumentRequest request,
        DocumentActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<DocumentStreamPayload>> OpenPreviewStreamAsync(
        Guid documentId,
        DocumentActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<DocumentReferenceDto>> UpdateMetadataAsync(
        Guid documentId,
        UpdateDocumentMetadataRequest request,
        DocumentActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<ExpiringDocumentDto>>> GetExpiringDocumentsAsync(
        int withinDays,
        bool includeExpired,
        CancellationToken cancellationToken);

    Task<Result<DocumentVaultSummaryDto>> GetVaultSummaryAsync(
        CancellationToken cancellationToken);

    Task<Result<PagedResult<DocumentVaultRowDto>>> GetVaultDocumentsAsync(
        DocumentsVaultQuery query,
        CancellationToken cancellationToken);
}
