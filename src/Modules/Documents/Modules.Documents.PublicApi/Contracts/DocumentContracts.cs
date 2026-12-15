namespace Modules.Documents.PublicApi.Contracts;

public enum CredentialingEntityType
{
    Practitioner = 0,
    Organization = 1,
}

public enum DocumentStatusCode
{
    Active = 0,
    Expired = 1,
}

public enum DocumentCategoryCode
{
    CvoApplication = 1,
    PsvVerification = 2,
}

public enum DocumentSyncStatusCode
{
    PendingSync = 1,
    Synced = 2,
    Superseded = 3,
}

public enum UcDocumentTypeCode
{
    CertificateOfLiability = 0,
    CurrentMalpracticeInsuranceCoverage = 1,
    FiveYearWorkHistory = 2,
    IchatBackgroundCheck = 3,
    WorkforceBackgroundCheck = 4,
    LaraLicense = 6,
    OfficialTranscriptFromAccreditedSchool = 7,
    MdhhsSanctionedProviderCheck = 8,
    OfficeOfInspectorGeneralCheck = 9,
    SamGovCheck = 10,
    MiPublicSexOffenderRegistryCheck = 11,
    NationalSexOffenderRegistryCheck = 12,
    W9 = 13,
    DisclosureForm = 14,
    ProfessionalLiability = 15,
    CommercialLiability = 16,
    WorkersCompensation = 17,
    CyberLiabilityIfApplicable = 18,
    McbapVerification = 19,
    Certification = 20,
    NursingCertification = 21,
}

public sealed record DocumentReferenceDto(
    Guid DocumentId,
    CredentialingEntityType OwnerEntityType,
    Guid OwnerEntityId,
    string? ChildItemKey,
    UcDocumentTypeCode UcDocumentType,
    string UcDocumentTypeApiName,
    string FileName,
    long SizeBytes,
    string Sha256Hash,
    DateOnly? ExpirationDate,
    DocumentStatusCode DocumentStatus,
    bool IsSuperseded,
    Guid? SupersededById,
    DateTime CreatedAtUtc,
    DocumentCategoryCode DocumentCategory = DocumentCategoryCode.CvoApplication,
    DocumentSyncStatusCode SyncStatus = DocumentSyncStatusCode.PendingSync,
    string? SalesforceContentVersionId = null,
    Guid UploadedByUserId = default,
    string UploadedByEmail = "")
{
    public long FileSizeBytes => SizeBytes;
}

public sealed record DocumentVaultSummaryDto(
    int TotalActivePdfs,
    long TotalStoredBytes,
    int ExpiringWithin30Days,
    int ExpiringIn60To90Days,
    int ExpiredCount);

public sealed record DocumentVaultRowDto(
    Guid DocumentId,
    CredentialingEntityType OwnerEntityType,
    Guid OwnerEntityId,
    string OwnerDisplayName,
    string? ChildItemKey,
    UcDocumentTypeCode UcDocumentType,
    string UcDocumentTypeApiName,
    DocumentCategoryCode DocumentCategory,
    string FileName,
    long SizeBytes,
    string Sha256Hash,
    DateOnly? ExpirationDate,
    DocumentStatusCode DocumentStatus,
    DocumentSyncStatusCode SyncStatus,
    string? SalesforceContentVersionId,
    Guid UploadedByUserId,
    string UploadedByEmail,
    bool IsSuperseded,
    Guid? SupersededById,
    DateTime CreatedAtUtc)
{
    public long FileSizeBytes => SizeBytes;
}

public sealed record DocumentsVaultQuery(
    string? Search = null,
    string? EntityType = null,
    string? DocumentCategory = null,
    string? ExpirationStatus = null,
    string? SyncStatus = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 25);

public sealed record ArchiveDocumentRequest(
    string Reason);

public sealed record HydratedBase64DocumentDto(
    Guid DocumentId,
    string UcDocumentTypeApiName,
    string Title,
    string PathOnClient,
    string Base64VersionData,
    long RawBytesLength,
    DocumentCategoryCode DocumentCategory = DocumentCategoryCode.CvoApplication,
    bool IsBlobMissing = false,
    string? MissingBlobError = null,
    UcDocumentTypeCode? UcDocumentType = null,
    string? ChildItemKey = null);

public sealed record ExpiringDocumentDto(
    Guid DocumentId,
    CredentialingEntityType OwnerEntityType,
    Guid OwnerEntityId,
    UcDocumentTypeCode UcDocumentType,
    string UcDocumentTypeApiName,
    string FileName,
    DateOnly ExpirationDate,
    DocumentStatusCode DocumentStatus,
    int DaysRemaining);

public sealed record UpdateDocumentMetadataRequest(
    DateOnly? ExpirationDate,
    DocumentStatusCode? DocumentStatus);
