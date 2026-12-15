namespace Modules.Organization.Domain.ValueObjects;

public sealed class OrganizationProfileDocument
{
    public OrganizationSubmissionDetails SubmissionDetails { get; set; } = new();

    public OrganizationDetailsSection OrganizationDetails { get; set; } = new();

    public OrganizationAddressDetails OfficeAddress { get; set; } = new();

    public List<CredentialingContactRecord> CredentialingContacts { get; set; } = [];

    public List<ServiceLocationRecord> ServiceLocations { get; set; } = [];

    public OrganizationAccreditationSection AccreditationInfo { get; set; } = new();

    public OrganizationDocumentsSection OrganizationDocuments { get; set; } = new();

    public OrganizationDisclosuresSection OrganizationDisclosuresAndAttestation { get; set; } = new();

    public OrganizationPsvSection OrganizationPsvDetails { get; set; } = new();
}

public sealed class OrganizationSubmissionDetails
{
    public DateOnly? SubmissionDate { get; set; }

    public string? SubmittedByEmail { get; set; }

    public string? SalesforceProfileId { get; set; }
}

public sealed class OrganizationDetailsSection
{
    public string? LegalOrganizationName { get; set; }

    public string? SalesforceProfileId { get; set; }

    public string? TaxIdLast4 { get; set; }

    public string? OrganizationNpi { get; set; }

    public string? GroupAffiliation { get; set; }

    public string? Website { get; set; }

    public string? PrimaryEmail { get; set; }

    public bool CulturalCompetencyTrained { get; set; }

    public List<string> LanguagesSpoken { get; set; } = [];

    public bool MedicaidEnrolled { get; set; }

    public bool MedicareEnrolled { get; set; }

    public bool InterpretationServicesOffered { get; set; }

    public bool IsOrganizationAccredited { get; set; }

    public bool HasSpecialtyKnownFor { get; set; }

    public List<string> Specialties { get; set; } = [];

    public string? SpecialtyOther { get; set; }

    public string? OfficeSecondaryPhone { get; set; }

    public string? OfficePhone { get; set; }

    public string? OfficeFax { get; set; }
}

public sealed class OrganizationAddressDetails
{
    public string? Street1 { get; set; }

    public string? Street2 { get; set; }

    public string? City { get; set; }

    public string? State { get; set; }

    public string? ZipCode { get; set; }

    public string? County { get; set; }
}

public sealed class CredentialingContactRecord
{
    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    public string? Role { get; set; }

    public string? Email { get; set; }

    public string? Phone { get; set; }

    public bool IsPrimary { get; set; }
}

public sealed class ServiceLocationRecord
{
    public string? AccountSiteId { get; set; }

    public string? AccountSiteLabel { get; set; }

    public string? HoursOfOperation { get; set; }

    public List<string> AccessibilityAccommodations { get; set; } = [];

    public string? AccessibilityOther { get; set; }

    public bool LicensedFacility { get; set; }

    public bool FacilityLicenseConfirmed { get; set; }

    public string? FacilityLicenseNumber { get; set; }

    public DateOnly? FacilityLicenseExpiration { get; set; }

    public string? FacilityLicenseStatus { get; set; }

    public OrganizationDocumentReference? FacilityLicenseDocumentRef { get; set; }

    public List<DirectServiceRecord> DirectServices { get; set; } = [];
}

public sealed class DirectServiceRecord
{
    public string? ServiceListingId { get; set; }

    public string? ServiceName { get; set; }

    public bool IsCertification { get; set; }

    public string? ServiceLocationLicenseNumber { get; set; }

    public DateOnly? ServiceLocationLicenseExpiration { get; set; }

    public string? ServiceLocationLicenseStatus { get; set; }
}

public sealed class OrganizationAccreditationSection
{
    public bool IsOrganizationAccredited { get; set; }

    public string? AccreditingBody { get; set; }

    public string? AccreditingBodyOther { get; set; }

    public DateOnly? LastAccreditationSurveyDate { get; set; }

    public DateOnly? AccreditationStartDate { get; set; }

    public DateOnly? AccreditationEndDate { get; set; }

    public bool ProofOfAccreditation { get; set; }

    public DateOnly? ProofOfAccreditationExpiration { get; set; }

    public string? ProofOfAccreditationStatus { get; set; }

    public OrganizationDocumentReference? ProofOfAccreditationDocumentRef { get; set; }
}

public sealed class OrganizationDocumentsSection
{
    public OrganizationDocumentSlot W9 { get; set; } = new();

    public OrganizationDocumentSlot DisclosureForm { get; set; } = new();

    public OrganizationDocumentSlot ProfessionalLiability { get; set; } = new();

    public OrganizationDocumentSlot CommercialLiability { get; set; } = new();

    public OrganizationDocumentSlot WorkersCompensation { get; set; } = new();

    public bool CyberLiabilityApplicable { get; set; }

    public OrganizationDocumentSlot CyberLiability { get; set; } = new();
}

public sealed class OrganizationDocumentSlot
{
    public OrganizationDocumentReference? DocumentRef { get; set; }

    public DateOnly? ExpirationDate { get; set; }

    public string? Status { get; set; }

    public long? SizeBytes { get; set; }
}

public sealed class OrganizationDisclosuresSection
{
    public bool AppealNoticeAcknowledged { get; set; }

    public ThreeOptionDisclosureAnswer FiveYearOrgLiabilityClaims { get; set; }

    public string? FiveYearOrgLiabilityClaimsExplanation { get; set; }

    public ThreeOptionDisclosureAnswer OrgAccreditationRevokedOrLimited { get; set; }

    public string? OrgAccreditationRevokedOrLimitedExplanation { get; set; }

    public ThreeOptionDisclosureAnswer ActionPendingCurrentAccreditation { get; set; }

    public string? ActionPendingCurrentAccreditationExplanation { get; set; }

    public YesNoDisclosureAnswer ActionPendingOrgLicense { get; set; }

    public string? ActionPendingOrgLicenseExplanation { get; set; }

    public YesNoDisclosureAnswer OrgMedicaidSanctions { get; set; }

    public string? OrgMedicaidSanctionsExplanation { get; set; }

    public YesNoDisclosureAnswer OrgMedicareSanctions { get; set; }

    public string? OrgMedicareSanctionsExplanation { get; set; }

    public YesNoDisclosureAnswer OrgInsuranceInitiallyRefused { get; set; }

    public string? OrgInsuranceInitiallyRefusedExplanation { get; set; }

    public YesNoDisclosureAnswer OrgDefendantSudPayment50k { get; set; }

    public string? OrgDefendantSudPayment50kExplanation { get; set; }

    public YesNoDisclosureAnswer OrgMalpracticeClaimsSud { get; set; }

    public string? OrgMalpracticeClaimsSudExplanation { get; set; }

    public bool CredentialingAcknowledgement { get; set; }

    public string? AttestationSignature { get; set; }

    public DateOnly? AttestationDate { get; set; }
}

public sealed class OrganizationPsvSection
{
    public string? PsvId { get; set; }

    public string? PsvType { get; set; }

    public DateOnly? PsvExpirationDate { get; set; }

    public bool OneHundredEightyDaysPassed { get; set; }

    public DateOnly? PsvSubscriptionDeadline { get; set; }

    public int? DaysUntilSubscriptionDeadline { get; set; }

    public OrganizationPsvStatus PsvRecordStatus { get; set; } = OrganizationPsvStatus.NotStarted;

    public DateOnly? PsvCreationDate { get; set; }

    public DateOnly? PsvCompletionDate { get; set; }

    public string? PrimarySourceVerifier { get; set; }

    public string? PsvOwner { get; set; }

    public string? VerifierAccreditingOrganization { get; set; }

    public string? OtherAccreditingOrganization { get; set; }

    public bool MdhhsSanctionedProviderCheck { get; set; }

    public OrganizationDocumentReference? MdhhsSanctionedDocumentRef { get; set; }

    public bool OfficeOfInspectorGeneralCheck { get; set; }

    public OrganizationDocumentReference? OigDocumentRef { get; set; }

    public bool SamGovCheck { get; set; }

    public OrganizationDocumentReference? SamGovDocumentRef { get; set; }

    public bool LaraUploaded { get; set; }

    public string? LaraLicenseType { get; set; }

    public OrganizationDocumentReference? LaraDocumentRef { get; set; }

    public bool ProofOfAccreditationVerified { get; set; }

    public bool DisciplinaryStatusChecked { get; set; }

    public bool OrgLiabilityClaimsVerified { get; set; }

    public bool OnSiteQualityAssessmentCompleted { get; set; }
}

public sealed class OrganizationDocumentReference
{
    public Guid DocumentId { get; set; }

    public string? FileName { get; set; }

    public DateOnly? ExpirationDate { get; set; }

    public string? Status { get; set; }

    public long? SizeBytes { get; set; }
}
