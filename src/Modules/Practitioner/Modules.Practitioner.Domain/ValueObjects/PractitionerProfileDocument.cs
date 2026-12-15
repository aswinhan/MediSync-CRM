namespace Modules.Practitioner.Domain.ValueObjects;

public sealed class PractitionerDocumentReference
{
    public Guid? DocumentId { get; set; }

    public string? FileName { get; set; }

    public DateOnly? ExpirationDate { get; set; }

    public string? Status { get; set; }

    public long? SizeBytes { get; set; }
}

public sealed class SubmissionDetailsSection
{
    public DateOnly? SubmissionDate { get; set; }

    public string? SubmittedByEmail { get; set; }

    public string? SalesforceProfileId { get; set; }
}

public sealed class PractitionerIdentitySection
{
    public string FirstName { get; set; } = string.Empty;

    public string? MiddleName { get; set; }

    public string LastName { get; set; } = string.Empty;

    public string? PreferredName { get; set; }

    public DateOnly? DateOfBirth { get; set; }

    public string? TaxIdLast4 { get; set; }

    public string? IndividualNpi { get; set; }

    public bool IsMedicareProvider { get; set; }

    public string? MedicareNumber { get; set; }

    public string? CaqhId { get; set; }

    public string? PrimaryEmail { get; set; }

    public string? PhoneNumber { get; set; }
}

public sealed class AddressDetailsSection
{
    public string? Street1 { get; set; }

    public string? Street2 { get; set; }

    public string? City { get; set; }

    public string? State { get; set; }

    public string? ZipCode { get; set; }

    public string? County { get; set; }
}

public sealed class EducationRecordItem
{
    public string? Degree { get; set; }

    public string? CollegeName { get; set; }

    public string? CollegeAddress { get; set; }

    public DateOnly? GraduationDate { get; set; }
}

public sealed class PostGraduateTrainingItem
{
    public string? ProgramName { get; set; }

    public string? InstitutionName { get; set; }

    public string? TrainingType { get; set; }

    public string? Specialty { get; set; }

    public DateOnly? StartDate { get; set; }

    public DateOnly? EndDate { get; set; }
}

public sealed class HospitalAffiliationItem
{
    public string? HospitalName { get; set; }

    public string? HospitalAddress { get; set; }

    public string? Category { get; set; }

    public DateOnly? StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    public bool IsCurrentAffiliation { get; set; }
}

public sealed class LicenseCertificationItem
{
    public LicenseCertificationType LicenseCertificationType { get; set; } = LicenseCertificationType.License;

    public string? LaraLicenseType { get; set; }

    public string? OtherLicenseType { get; set; }

    public string? BoardCertification { get; set; }

    public string? OtherBoardCertification { get; set; }

    public string? NursingCertification { get; set; }

    public string? LicenseNumber { get; set; }

    public DateOnly? IssueDate { get; set; }

    public DateOnly? ExpirationDate { get; set; }

    public string? IssuingState { get; set; }

    public string? Status { get; set; }

    public PractitionerDocumentReference? DocumentRef { get; set; }
}

public sealed class ProfessionalBackgroundSection
{
    public List<string> Specialties { get; set; } = [];

    public string? OtherSpecialty { get; set; }

    public List<string> LanguagesSpoken { get; set; } = [];

    public string? CulturalCompetencyTrained { get; set; }

    public string? CulturalCompetencyDetails { get; set; }

    public bool CertificateOfLiability { get; set; }

    public DateOnly? CertificateOfLiabilityExpirationDate { get; set; }

    public PractitionerDocumentReference? CertificateOfLiabilityDocumentRef { get; set; }

    public string? CurrentMalpracticeInsuranceCoverage { get; set; }

    public DateOnly? MalpracticeExpirationDate { get; set; }

    public PractitionerDocumentReference? MalpracticeDocumentRef { get; set; }

    public string? MalpracticeExplanation { get; set; }

    public string? MalpracticeCarrier { get; set; }

    public string? MalpracticePolicyNumber { get; set; }

    public string? MalpracticeCoverageAmount { get; set; }
}

public sealed class WorkHistorySection
{
    public bool FiveYearWorkHistory { get; set; }

    public PractitionerDocumentReference? FiveYearWorkHistoryDocumentRef { get; set; }

    public string? SixMonthEmploymentGap { get; set; }

    public DateOnly? GapStartDate { get; set; }

    public DateOnly? GapEndDate { get; set; }

    public string? GapActivity { get; set; }

    public string? GapReason { get; set; }
}

public sealed class DisclosuresAndAttestationsSection
{
    public string? CanPerformEssentialDuties { get; set; }

    public string? CanPerformEssentialDutiesReason { get; set; }

    public string? LackOfPresentIllegalDrugUse { get; set; }

    public string? LackOfPresentIllegalDrugUseExplanation { get; set; }

    public string? HistoryOfLossOfLicense { get; set; }

    public string? HistoryOfLossOfLicenseExplanation { get; set; }

    public string? HistoryOfFelonyConvictions { get; set; }

    public string? HistoryOfFelonyConvictionsExplanation { get; set; }

    public string? HistoryOfLossOrLimitationsOfPrivileges { get; set; }

    public string? HistoryOfLossOrLimitationsOfPrivilegesExplanation { get; set; }

    public bool AppealNoticeAcknowledged { get; set; }

    public bool CredentialingAcknowledgement { get; set; }

    public string? AttestationSignature { get; set; }

    public DateTime? AttestationSignedAtUtc { get; set; }
}

public sealed class PsvDetailsSection
{
    public string? PsvId { get; set; }

    public string? PsvType { get; set; }

    public PractitionerPsvStatus PsvRecordStatus { get; set; } = PractitionerPsvStatus.NotStarted;

    public DateOnly? PsvCreationDate { get; set; }

    public DateOnly? PsvCompletionDate { get; set; }

    public DateOnly? PsvExpirationDate { get; set; }

    public string? PrimarySourceVerifier { get; set; }

    public string? PsvOwner { get; set; }

    public string? VerifierAccreditingOrganization { get; set; }

    public string? OtherAccreditingOrganization { get; set; }

    public bool IchatBackgroundCheck { get; set; }

    public PractitionerDocumentReference? IchatDocumentRef { get; set; }

    public bool WorkforceBackgroundCheck { get; set; }

    public PractitionerDocumentReference? WorkforceDocumentRef { get; set; }

    public bool MedicareOptOut { get; set; }

    public PractitionerDocumentReference? MedicareOptOutDocumentRef { get; set; }

    public bool LaraUploaded { get; set; }

    public string? LaraLicenseType { get; set; }

    public PractitionerDocumentReference? LaraDocumentRef { get; set; }

    public bool OfficialTranscript { get; set; }

    public PractitionerDocumentReference? OfficialTranscriptDocumentRef { get; set; }

    public bool DegreeVerification { get; set; }

    public PractitionerDocumentReference? DegreeVerificationDocumentRef { get; set; }

    public bool Ecfmg { get; set; }

    public PractitionerDocumentReference? EcfmgDocumentRef { get; set; }

    public bool AmaVerification { get; set; }

    public PractitionerDocumentReference? AmaDocumentRef { get; set; }

    public bool AoaVerification { get; set; }

    public PractitionerDocumentReference? AoaDocumentRef { get; set; }

    public bool McbapVerification { get; set; }

    public PractitionerDocumentReference? McbapDocumentRef { get; set; }

    public bool MdhhsSanctionedProviderCheck { get; set; }

    public PractitionerDocumentReference? MdhhsSanctionedDocumentRef { get; set; }

    public bool OfficeOfInspectorGeneralCheck { get; set; }

    public PractitionerDocumentReference? OigDocumentRef { get; set; }

    public bool SamGovCheck { get; set; }

    public PractitionerDocumentReference? SamGovDocumentRef { get; set; }

    public bool MiPublicSexOffenderRegistryCheck { get; set; }

    public PractitionerDocumentReference? MiPsorDocumentRef { get; set; }

    public bool NationalSexOffenderRegistryCheck { get; set; }

    public PractitionerDocumentReference? NationalPsorDocumentRef { get; set; }
}

public sealed class PractitionerProfileDocument
{
    public SubmissionDetailsSection SubmissionDetails { get; set; } = new();

    public PractitionerIdentitySection PractitionerIdentity { get; set; } = new();

    public AddressDetailsSection OfficeAddress { get; set; } = new();

    public AddressDetailsSection HomeAddress { get; set; } = new();

    public bool SameAsOfficeAddress { get; set; }

    public List<EducationRecordItem> EducationRecords { get; set; } = [];

    public List<PostGraduateTrainingItem> PostGraduateMedicalTrainingRecords { get; set; } = [];

    public List<HospitalAffiliationItem> HospitalAffiliations { get; set; } = [];

    public List<LicenseCertificationItem> LicensesAndCertifications { get; set; } = [];

    public ProfessionalBackgroundSection ProfessionalBackground { get; set; } = new();

    public WorkHistorySection WorkHistory { get; set; } = new();

    public DisclosuresAndAttestationsSection DisclosuresAndAttestations { get; set; } = new();

    public PsvDetailsSection PsvDetails { get; set; } = new();
}
