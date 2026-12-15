namespace Modules.Organization.PublicApi.Contracts;

public enum OrganizationProfileStatusCode
{
    Draft = 0,
    InReview = 1,
    Completed = 2,
    Syncing = 3,
    Published = 4,
    AmendmentDraft = 5,
}

public enum OrganizationPsvStatusCode
{
    NotStarted = 0,
    InProgress = 1,
    Complete = 2,
    ExpiredLicensure = 3,
    Expired = 4,
}

public enum OrganizationSyncStatusCode
{
    NotSynced = 0,
    Queued = 1,
    Synced = 2,
    SyncFailed = 3,
    EditLockedInCrm = 4,
}

public enum ThreeOptionDisclosureChoice
{
    No = 0,
    Yes = 1,
    NotApplicable = 2,
}

public enum YesNoDisclosureChoice
{
    No = 0,
    Yes = 1,
}

public sealed record OrganizationSummaryDto(
    Guid Id,
    string? SalesforceProfileId,
    string LegalOrganizationName,
    string PrimaryContactName,
    string TaxIdLast4,
    string? OrganizationNpi,
    byte CompletionPercentage,
    string ProfileStatus,
    string PsvStatus,
    string SyncStatus,
    DateTime? LastSyncedAtUtc,
    DateOnly? NearestDocumentExpiryUtc,
    string RowVersionBase64,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record PagedOrganizationsResponse(
    IReadOnlyList<OrganizationSummaryDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record OrganizationDetailDto(
    Guid Id,
    string? SalesforceProfileId,
    string LegalOrganizationName,
    string TaxIdLast4,
    string? OrganizationNpi,
    string PrimaryContactName,
    int ServiceLocationCount,
    int DirectServiceCount,
    string AccreditingBodySummary,
    OrganizationProfileStatusCode ProfileStatus,
    OrganizationPsvStatusCode PsvStatus,
    OrganizationSyncStatusCode SyncStatus,
    byte CompletionPercentage,
    DateOnly? NearestDocumentExpiryUtc,
    string RowVersionBase64,
    OrganizationDocumentDto ProfileDocument,
    OrganizationDocumentDto? LastPublishedSnapshot,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record OrganizationDocumentDto(
    OrganizationSubmissionDetailsDto SubmissionDetails,
    OrganizationDetailsSectionDto OrganizationDetails,
    OrganizationAddressDetailsDto OfficeAddress,
    IReadOnlyList<CredentialingContactDto> CredentialingContacts,
    IReadOnlyList<ServiceLocationDto> ServiceLocations,
    OrganizationAccreditationSectionDto AccreditationInfo,
    OrganizationDocumentsSectionDto OrganizationDocuments,
    OrganizationDisclosuresSectionDto OrganizationDisclosuresAndAttestation,
    OrganizationPsvSectionDto OrganizationPsvDetails);

public sealed record OrganizationSubmissionDetailsDto(
    DateOnly? SubmissionDate,
    string? SubmittedByEmail,
    string? SalesforceProfileId);

public sealed record OrganizationDetailsSectionDto(
    string? LegalOrganizationName,
    string? SalesforceProfileId,
    string? TaxIdRaw,
    string? OrganizationNpi,
    string? GroupAffiliation,
    string? Website,
    string? PrimaryEmail,
    bool CulturalCompetencyTrained,
    IReadOnlyList<string> LanguagesSpoken,
    bool MedicaidEnrolled,
    bool MedicareEnrolled,
    bool InterpretationServicesOffered,
    bool IsOrganizationAccredited,
    bool HasSpecialtyKnownFor,
    IReadOnlyList<string> Specialties,
    string? SpecialtyOther,
    string? OfficeSecondaryPhone,
    string? OfficePhone,
    string? OfficeFax);

public sealed record OrganizationAddressDetailsDto(
    string? Street1,
    string? Street2,
    string? City,
    string? State,
    string? ZipCode,
    string? County);

public sealed record CredentialingContactDto(
    string? FirstName,
    string? LastName,
    string? Role,
    string? Email,
    string? Phone,
    bool IsPrimary);

public sealed record ServiceLocationDto(
    string? AccountSiteId,
    string? AccountSiteLabel,
    string? HoursOfOperation,
    IReadOnlyList<string> AccessibilityAccommodations,
    string? AccessibilityOther,
    bool LicensedFacility,
    bool FacilityLicenseConfirmed,
    string? FacilityLicenseNumber,
    DateOnly? FacilityLicenseExpiration,
    string? FacilityLicenseStatus,
    OrganizationDocumentReferenceDto? FacilityLicenseDocumentRef,
    IReadOnlyList<DirectServiceDto> DirectServices);

public sealed record DirectServiceDto(
    string? ServiceListingId,
    string? ServiceName,
    bool IsCertification,
    string? ServiceLocationLicenseNumber,
    DateOnly? ServiceLocationLicenseExpiration,
    string? ServiceLocationLicenseStatus);

public sealed record OrganizationAccreditationSectionDto(
    bool IsOrganizationAccredited,
    string? AccreditingBody,
    string? AccreditingBodyOther,
    DateOnly? LastAccreditationSurveyDate,
    DateOnly? AccreditationStartDate,
    DateOnly? AccreditationEndDate,
    bool ProofOfAccreditation,
    DateOnly? ProofOfAccreditationExpiration,
    string? ProofOfAccreditationStatus,
    OrganizationDocumentReferenceDto? ProofOfAccreditationDocumentRef);

public sealed record OrganizationDocumentsSectionDto(
    OrganizationDocumentSlotDto W9,
    OrganizationDocumentSlotDto DisclosureForm,
    OrganizationDocumentSlotDto ProfessionalLiability,
    OrganizationDocumentSlotDto CommercialLiability,
    OrganizationDocumentSlotDto WorkersCompensation,
    bool CyberLiabilityApplicable,
    OrganizationDocumentSlotDto CyberLiability);

public sealed record OrganizationDocumentSlotDto(
    OrganizationDocumentReferenceDto? DocumentRef,
    DateOnly? ExpirationDate,
    string? Status);

public sealed record OrganizationDisclosuresSectionDto(
    bool AppealNoticeAcknowledged,
    ThreeOptionDisclosureChoice FiveYearOrgLiabilityClaims,
    string? FiveYearOrgLiabilityClaimsExplanation,
    ThreeOptionDisclosureChoice OrgAccreditationRevokedOrLimited,
    string? OrgAccreditationRevokedOrLimitedExplanation,
    ThreeOptionDisclosureChoice ActionPendingCurrentAccreditation,
    string? ActionPendingCurrentAccreditationExplanation,
    YesNoDisclosureChoice ActionPendingOrgLicense,
    string? ActionPendingOrgLicenseExplanation,
    YesNoDisclosureChoice OrgMedicaidSanctions,
    string? OrgMedicaidSanctionsExplanation,
    YesNoDisclosureChoice OrgMedicareSanctions,
    string? OrgMedicareSanctionsExplanation,
    YesNoDisclosureChoice OrgInsuranceInitiallyRefused,
    string? OrgInsuranceInitiallyRefusedExplanation,
    YesNoDisclosureChoice OrgDefendantSudPayment50k,
    string? OrgDefendantSudPayment50kExplanation,
    YesNoDisclosureChoice OrgMalpracticeClaimsSud,
    string? OrgMalpracticeClaimsSudExplanation,
    bool CredentialingAcknowledgement,
    string? AttestationSignature,
    DateOnly? AttestationDate);

public sealed record OrganizationPsvSectionDto(
    string? PsvId,
    string? PsvType,
    DateOnly? PsvExpirationDate,
    bool OneHundredEightyDaysPassed,
    DateOnly? PsvSubscriptionDeadline,
    int? DaysUntilSubscriptionDeadline,
    OrganizationPsvStatusCode PsvRecordStatus,
    DateOnly? PsvCreationDate,
    DateOnly? PsvCompletionDate,
    string? PrimarySourceVerifier,
    string? PsvOwner,
    string? VerifierAccreditingOrganization,
    string? OtherAccreditingOrganization,
    bool MdhhsSanctionedProviderCheck,
    OrganizationDocumentReferenceDto? MdhhsSanctionedDocumentRef,
    bool OfficeOfInspectorGeneralCheck,
    OrganizationDocumentReferenceDto? OigDocumentRef,
    bool SamGovCheck,
    OrganizationDocumentReferenceDto? SamGovDocumentRef,
    bool LaraUploaded,
    string? LaraLicenseType,
    OrganizationDocumentReferenceDto? LaraDocumentRef,
    bool ProofOfAccreditationVerified,
    bool DisciplinaryStatusChecked,
    bool OrgLiabilityClaimsVerified,
    bool OnSiteQualityAssessmentCompleted);

public sealed record OrganizationDocumentReferenceDto(
    Guid DocumentId,
    string? FileName,
    DateOnly? ExpirationDate,
    string? Status,
    long? SizeBytes = null)
{
    public long? FileSizeBytes => SizeBytes;
}

public sealed record CreateOrganizationDraftRequest(
    OrganizationDocumentDto ProfileDocument);

public sealed record PatchOrganizationDraftRequest(
    OrganizationDocumentDto ProfileDocument);

public sealed record PatchOrganizationPsvRequest(
    OrganizationPsvSectionDto OrganizationPsvDetails);

public sealed record DeleteOrganizationRequest(
    string Reason);

public sealed record OrganizationSnapshotForSyncDto(
    Guid Id,
    string? SalesforceProfileId,
    string LegalOrganizationName,
    string DecryptedTaxId,
    string TaxIdLast4,
    string? OrganizationNpi,
    OrganizationProfileStatusCode ProfileStatus,
    OrganizationPsvStatusCode PsvStatus,
    OrganizationSyncStatusCode SyncStatus,
    OrganizationDocumentDto ProfileDocument,
    OrganizationDocumentDto? LastPublishedSnapshot);

public sealed record ApplyOrganizationSyncResultRequest(
    OrganizationSyncStatusCode SyncStatus,
    string? SalesforceProfileId,
    bool CapturePublishedSnapshot);

public sealed record ApplyOrganizationPullRequest(
    string SalesforceProfileId,
    OrganizationDocumentDto PulledDocument);

public sealed record OrganizationSyncQueueCandidateDto(
    Guid Id,
    string? SalesforceProfileId,
    string LegalOrganizationName,
    OrganizationProfileStatusCode ProfileStatus,
    OrganizationPsvStatusCode PsvStatus,
    OrganizationSyncStatusCode SyncStatus,
    byte CompletionPercentage,
    bool IsPostPublishAmendment,
    int ChildRecordCount,
    DateTime? UpdatedAtUtc,
    DateTime CreatedAtUtc);
