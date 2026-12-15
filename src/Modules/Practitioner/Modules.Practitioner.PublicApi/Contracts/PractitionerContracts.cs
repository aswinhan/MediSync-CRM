namespace Modules.Practitioner.PublicApi.Contracts;

public enum PractitionerProfileStatusCode
{
    Draft = 0,
    InReview = 1,
    Completed = 2,
    Syncing = 3,
    Published = 4,
    AmendmentDraft = 5,
}

public enum PractitionerPsvStatusCode
{
    NotStarted = 0,
    InProgress = 1,
    Complete = 2,
    ExpiredLicensure = 3,
    Expired = 4,
}

public enum PractitionerSyncStatusCode
{
    NotSynced = 0,
    Queued = 1,
    Synced = 2,
    SyncFailed = 3,
    EditLockedInCrm = 4,
}

public enum LicenseCertificationTypeCode
{
    License = 0,
    Certification = 1,
    NursingCertification = 2,
}

public sealed record PractitionerDocumentReferenceDto(
    Guid? DocumentId,
    string? FileName,
    DateOnly? ExpirationDate,
    string? Status,
    long? SizeBytes = null)
{
    public long? FileSizeBytes => SizeBytes;
}

public sealed record SubmissionDetailsDto(
    DateOnly? SubmissionDate,
    string? SubmittedByEmail,
    string? SalesforceProfileId);

public sealed record PractitionerIdentityDto(
    string FirstName,
    string? MiddleName,
    string LastName,
    string? PreferredName,
    DateOnly? DateOfBirth,
    string? TaxIdRaw,
    string? IndividualNpi,
    bool IsMedicareProvider,
    string? MedicareNumber,
    string? CaqhId,
    string? PrimaryEmail,
    string? PhoneNumber);

public sealed record AddressDetailsDto(
    string? Street1,
    string? Street2,
    string? City,
    string? State,
    string? ZipCode,
    string? County);

public sealed record EducationRecordDto(
    string? Degree,
    string? CollegeName,
    string? CollegeAddress,
    DateOnly? GraduationDate);

public sealed record PostGraduateTrainingDto(
    string? ProgramName,
    string? InstitutionName,
    string? TrainingType,
    string? Specialty,
    DateOnly? StartDate,
    DateOnly? EndDate);

public sealed record HospitalAffiliationDto(
    string? HospitalName,
    string? HospitalAddress,
    string? Category,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool IsCurrentAffiliation);

public sealed record LicenseCertificationDto(
    LicenseCertificationTypeCode LicenseCertificationType,
    string? LaraLicenseType,
    string? OtherLicenseType,
    string? BoardCertification,
    string? OtherBoardCertification,
    string? NursingCertification,
    string? LicenseNumber,
    DateOnly? IssueDate,
    DateOnly? ExpirationDate,
    string? IssuingState,
    string? Status,
    PractitionerDocumentReferenceDto? DocumentRef);

public sealed record ProfessionalBackgroundDto(
    IReadOnlyList<string> Specialties,
    string? OtherSpecialty,
    IReadOnlyList<string> LanguagesSpoken,
    string? CulturalCompetencyTrained,
    bool CertificateOfLiability,
    DateOnly? CertificateOfLiabilityExpirationDate,
    PractitionerDocumentReferenceDto? CertificateOfLiabilityDocumentRef,
    string? CurrentMalpracticeInsuranceCoverage,
    DateOnly? MalpracticeExpirationDate,
    PractitionerDocumentReferenceDto? MalpracticeDocumentRef,
    string? MalpracticeExplanation,
    string? MalpracticeCarrier,
    string? MalpracticePolicyNumber,
    string? MalpracticeCoverageAmount,
    string? CulturalCompetencyDetails = null);

public sealed record WorkHistoryDto(
    bool FiveYearWorkHistory,
    PractitionerDocumentReferenceDto? FiveYearWorkHistoryDocumentRef,
    string? SixMonthEmploymentGap,
    DateOnly? GapStartDate,
    DateOnly? GapEndDate,
    string? GapActivity,
    string? GapReason);

public sealed record DisclosuresAndAttestationsDto(
    string? CanPerformEssentialDuties,
    string? CanPerformEssentialDutiesReason,
    string? LackOfPresentIllegalDrugUse,
    string? LackOfPresentIllegalDrugUseExplanation,
    string? HistoryOfLossOfLicense,
    string? HistoryOfLossOfLicenseExplanation,
    string? HistoryOfFelonyConvictions,
    string? HistoryOfFelonyConvictionsExplanation,
    string? HistoryOfLossOrLimitationsOfPrivileges,
    string? HistoryOfLossOrLimitationsOfPrivilegesExplanation,
    bool AppealNoticeAcknowledged,
    bool CredentialingAcknowledgement,
    string? AttestationSignature,
    DateTime? AttestationSignedAtUtc);

public sealed record PsvDetailsDto(
    string? PsvId,
    string? PsvType,
    PractitionerPsvStatusCode PsvRecordStatus,
    DateOnly? PsvCreationDate,
    DateOnly? PsvCompletionDate,
    DateOnly? PsvExpirationDate,
    string? PrimarySourceVerifier,
    string? PsvOwner,
    string? VerifierAccreditingOrganization,
    string? OtherAccreditingOrganization,
    bool IchatBackgroundCheck,
    PractitionerDocumentReferenceDto? IchatDocumentRef,
    bool WorkforceBackgroundCheck,
    PractitionerDocumentReferenceDto? WorkforceDocumentRef,
    bool MedicareOptOut,
    PractitionerDocumentReferenceDto? MedicareOptOutDocumentRef,
    bool LaraUploaded,
    string? LaraLicenseType,
    PractitionerDocumentReferenceDto? LaraDocumentRef,
    bool OfficialTranscript,
    PractitionerDocumentReferenceDto? OfficialTranscriptDocumentRef,
    bool DegreeVerification,
    PractitionerDocumentReferenceDto? DegreeVerificationDocumentRef,
    bool Ecfmg,
    PractitionerDocumentReferenceDto? EcfmgDocumentRef,
    bool AmaVerification,
    PractitionerDocumentReferenceDto? AmaDocumentRef,
    bool AoaVerification,
    PractitionerDocumentReferenceDto? AoaDocumentRef,
    bool MdhhsSanctionedProviderCheck,
    PractitionerDocumentReferenceDto? MdhhsSanctionedDocumentRef,
    bool OfficeOfInspectorGeneralCheck,
    PractitionerDocumentReferenceDto? OigDocumentRef,
    bool SamGovCheck,
    PractitionerDocumentReferenceDto? SamGovDocumentRef,
    bool MiPublicSexOffenderRegistryCheck,
    PractitionerDocumentReferenceDto? MiPsorDocumentRef,
    bool NationalSexOffenderRegistryCheck,
    PractitionerDocumentReferenceDto? NationalPsorDocumentRef,
    bool McbapVerification = false,
    PractitionerDocumentReferenceDto? McbapDocumentRef = null);

public sealed record PractitionerDocumentDto(
    SubmissionDetailsDto SubmissionDetails,
    PractitionerIdentityDto PractitionerIdentity,
    AddressDetailsDto OfficeAddress,
    AddressDetailsDto HomeAddress,
    bool SameAsOfficeAddress,
    IReadOnlyList<EducationRecordDto> EducationRecords,
    IReadOnlyList<PostGraduateTrainingDto> PostGraduateMedicalTrainingRecords,
    IReadOnlyList<HospitalAffiliationDto> HospitalAffiliations,
    IReadOnlyList<LicenseCertificationDto> LicensesAndCertifications,
    ProfessionalBackgroundDto ProfessionalBackground,
    WorkHistoryDto WorkHistory,
    DisclosuresAndAttestationsDto DisclosuresAndAttestations,
    PsvDetailsDto PsvDetails);

public sealed record PractitionerSummaryDto(
    Guid Id,
    string? SalesforceProfileId,
    string DisplayName,
    string Email,
    string? NpiNumber,
    string TaxIdLast4,
    byte CompletionPercentage,
    string ProfileStatus,
    string PsvStatus,
    string SyncStatus,
    DateTime? LastSyncedAtUtc,
    DateOnly? NearestDocumentExpiryUtc,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    string RowVersionBase64);

public sealed record PractitionerDetailDto(
    Guid Id,
    string? SalesforceProfileId,
    string DisplayName,
    string TaxIdLast4,
    string? NpiNumber,
    PractitionerProfileStatusCode ProfileStatus,
    PractitionerPsvStatusCode PsvStatus,
    PractitionerSyncStatusCode SyncStatus,
    byte CompletionPercentage,
    DateOnly? NearestDocumentExpiryUtc,
    string RowVersionBase64,
    PractitionerDocumentDto ProfileDocument,
    PractitionerDocumentDto? LastPublishedSnapshot,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record PagedPractitionersResponse(
    IReadOnlyList<PractitionerSummaryDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreatePractitionerDraftRequest(
    PractitionerDocumentDto ProfileDocument);

public sealed record PatchPractitionerDraftRequest(
    PractitionerDocumentDto ProfileDocument);

public sealed record PatchPractitionerPsvRequest(
    PsvDetailsDto PsvDetails);

public sealed record DeletePractitionerRequest(
    string Reason);

public sealed record ApplySalesforceSyncResultRequest(
    PractitionerSyncStatusCode SyncStatus,
    string? SalesforceProfileId,
    bool CapturePublishedSnapshot);

public sealed record ApplySalesforcePullRequest(
    string SalesforceProfileId,
    PractitionerDocumentDto PulledDocument);

public sealed record PractitionerSnapshotForSyncDto(
    Guid Id,
    string? SalesforceProfileId,
    string DisplayName,
    string TaxIdDecrypted,
    string TaxIdLast4,
    string? NpiNumber,
    PractitionerProfileStatusCode ProfileStatus,
    PractitionerPsvStatusCode PsvStatus,
    PractitionerSyncStatusCode SyncStatus,
    PractitionerDocumentDto ProfileDocument,
    PractitionerDocumentDto? LastPublishedSnapshot);

public sealed record PractitionerSyncQueueCandidateDto(
    Guid Id,
    string? SalesforceProfileId,
    string DisplayName,
    PractitionerProfileStatusCode ProfileStatus,
    PractitionerPsvStatusCode PsvStatus,
    PractitionerSyncStatusCode SyncStatus,
    byte CompletionPercentage,
    bool IsPostPublishAmendment,
    int ChildRecordCount,
    DateTime? UpdatedAtUtc,
    DateTime CreatedAtUtc);
