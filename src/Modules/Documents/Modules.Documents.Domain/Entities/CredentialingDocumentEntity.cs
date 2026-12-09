using Modules.Common.Domain.Abstractions;
using Modules.Documents.Domain.Abstractions;
using Modules.Documents.Domain.Enums;

namespace Modules.Documents.Domain.Entities;

public sealed class CredentialingDocumentEntity
    : IDocumentsDomainEntity, IAuditableEntity, ISoftDeletable
{
    public Guid Id { get; init; }

    public OwnerEntityType OwnerEntityType { get; init; }

    public Guid OwnerEntityId { get; init; }

    public string? ChildItemKey { get; init; }

    public UcDocumentType UcDocumentType { get; init; }

    public DocumentCategory DocumentCategory { get; private set; }

    public string FileName { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    public string Sha256Hash { get; init; } = string.Empty;

    public string BlobPath { get; init; } = string.Empty;

    public DateOnly? ExpirationDate { get; private set; }

    public CredentialingDocumentStatus DocumentStatus { get; private set; }

    public DocumentSyncStatus SyncStatus { get; private set; }

    public string? SalesforceContentVersionId { get; private set; }

    public Guid UploadedByUserId { get; private set; }

    public string UploadedByEmail { get; private set; } = string.Empty;

    public bool IsSuperseded { get; private set; }

    public Guid? SupersededById { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public string? CreatedBy { get; private set; }

    public DateTime? UpdatedAtUtc { get; private set; }

    public string? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTime? DeletedAtUtc { get; private set; }

    public string? DeletedBy { get; private set; }

    public string? DeletionReason { get; private set; }

    private CredentialingDocumentEntity()
    {
    }

    public static CredentialingDocumentEntity Create(
        Guid id,
        OwnerEntityType ownerEntityType,
        Guid ownerEntityId,
        string? childItemKey,
        UcDocumentType ucDocumentType,
        string fileName,
        long sizeBytes,
        string sha256Hash,
        string blobPath,
        DateOnly? expirationDate,
        DateOnly currentDate,
        Guid uploadedByUserId,
        string uploadedByEmail,
        DocumentCategory? explicitCategory = null)
    {
        var computedStatus = expirationDate.HasValue && expirationDate.Value < currentDate
            ? CredentialingDocumentStatus.Expired
            : CredentialingDocumentStatus.Active;

        return new CredentialingDocumentEntity
        {
            Id = id,
            OwnerEntityType = ownerEntityType,
            OwnerEntityId = ownerEntityId,
            ChildItemKey = string.IsNullOrWhiteSpace(childItemKey) ? null : childItemKey.Trim(),
            UcDocumentType = ucDocumentType,
            DocumentCategory = explicitCategory ?? ucDocumentType.ResolveDefaultCategory(),
            FileName = fileName,
            SizeBytes = sizeBytes,
            Sha256Hash = sha256Hash,
            BlobPath = blobPath,
            ExpirationDate = expirationDate,
            DocumentStatus = computedStatus,
            SyncStatus = DocumentSyncStatus.PendingSync,
            SalesforceContentVersionId = null,
            UploadedByUserId = uploadedByUserId,
            UploadedByEmail = string.IsNullOrWhiteSpace(uploadedByEmail)
                ? "system@medisync.local"
                : uploadedByEmail.Trim(),
            IsSuperseded = false,
            SupersededById = null,
        };
    }

    public void MarkSuperseded(Guid replacementDocumentId)
    {
        IsSuperseded = true;
        SupersededById = replacementDocumentId;
        SyncStatus = DocumentSyncStatus.Superseded;
    }

    public void MarkSynced(string contentVersionId)
    {
        if (string.IsNullOrWhiteSpace(contentVersionId))
        {
            return;
        }

        SalesforceContentVersionId = contentVersionId.Trim();
        SyncStatus = DocumentSyncStatus.Synced;
    }

    public void UpdateMetadata(
        DateOnly? expirationDate,
        CredentialingDocumentStatus? explicitStatus,
        DateOnly currentDate)
    {
        ExpirationDate = expirationDate;

        if (explicitStatus.HasValue)
        {
            DocumentStatus = explicitStatus.Value;
        }
        else if (expirationDate.HasValue && expirationDate.Value < currentDate)
        {
            DocumentStatus = CredentialingDocumentStatus.Expired;
        }
        else
        {
            DocumentStatus = CredentialingDocumentStatus.Active;
        }
    }

    public void SetCreatedAudit(DateTime createdAtUtc, string? createdBy)
    {
        CreatedAtUtc = createdAtUtc;
        CreatedBy = createdBy;
    }

    public void SetUpdatedAudit(DateTime updatedAtUtc, string? updatedBy)
    {
        UpdatedAtUtc = updatedAtUtc;
        UpdatedBy = updatedBy;
    }

    public void MarkDeleted(DateTime deletedAtUtc, string? deletedBy, string? deletionReason)
    {
        IsDeleted = true;
        DeletedAtUtc = deletedAtUtc;
        DeletedBy = deletedBy;
        DeletionReason = deletionReason;
    }
}
