using Modules.Common.Domain.Primitives;
using Modules.Documents.PublicApi.Contracts;

namespace Modules.Documents.PublicApi.Abstractions;

public interface IDocumentsModuleApi
{
    Task<Result<DocumentReferenceDto>> GetDocumentReferenceAsync(
        Guid documentId,
        CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<DocumentReferenceDto>>> GetDocumentsByEntityAsync(
        CredentialingEntityType entityType,
        Guid entityId,
        CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<HydratedBase64DocumentDto>>> GetHydratedBase64DocumentsAsync(
        CredentialingEntityType entityType,
        Guid entityId,
        CancellationToken cancellationToken);

    Task<Result<DateOnly?>> GetNearestExpirationDateAsync(
        CredentialingEntityType entityType,
        Guid entityId,
        CancellationToken cancellationToken);

    Task<Result> MarkDocumentsSyncedAsync(
        IReadOnlyDictionary<Guid, string> documentToContentVersionIdMap,
        CancellationToken cancellationToken);

    Task<Result<DocumentVaultSummaryDto>> GetDocumentVaultSummaryAsync(
        CancellationToken cancellationToken);
}
