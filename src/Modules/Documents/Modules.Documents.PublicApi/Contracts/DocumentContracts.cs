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

public enum UcDocumentTypeCode
{
    CertificateOfLiability = 0,
    CurrentMalpracticeInsuranceCoverage = 1,
    FiveYearWorkHistory = 2,
    IchatBackgroundCheck = 3,
    WorkforceBackgroundCheck = 4,
    MedicareOptOut = 5,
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
    DateTime CreatedAtUtc);

public sealed record HydratedBase64DocumentDto(
    Guid DocumentId,
    string UcDocumentTypeApiName,
    string Title,
    string PathOnClient,
    string Base64VersionData,
    long RawBytesLength);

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
