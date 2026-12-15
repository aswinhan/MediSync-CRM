namespace Modules.SalesforceIntegration.Infrastructure.Serialization;

// =========================================================================
// Composite / Collections / Composite Graph Envelopes (v59.0)
// =========================================================================

public sealed class SalesforceCompositeRequestEnvelope
{
    [JsonPropertyName("allOrNone")]
    public bool AllOrNone { get; set; } = true;

    [JsonPropertyName("collateSubrequests")]
    public bool CollateSubrequests { get; set; }

    [JsonPropertyName("compositeRequest")]
    public List<SalesforceCompositeSubrequest> CompositeRequest { get; set; } = [];
}

public sealed class SalesforceCompositeSubrequest
{
    [JsonPropertyName("method")]
    public string Method { get; set; } = "POST";

    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;

    [JsonPropertyName("referenceId")]
    public string ReferenceId { get; set; } = string.Empty;

    [JsonPropertyName("body")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SalesforceSObjectPayload? Body { get; set; }
}

public sealed class SalesforceCompositeGraphRequestEnvelope
{
    [JsonPropertyName("graphs")]
    public List<SalesforceCompositeGraphItem> Graphs { get; set; } = [];
}

public sealed class SalesforceCompositeGraphItem
{
    [JsonPropertyName("graphId")]
    public string GraphId { get; set; } = "medisync_graph_1";

    [JsonPropertyName("compositeRequest")]
    public List<SalesforceCompositeSubrequest> CompositeRequest { get; set; } = [];
}

public sealed class SalesforceSObjectTypeDescriptor
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;
}

/// <summary>
/// Base payload allowing strongly-typed Composite, Collections batch, and Graph serialization
/// with zero raw System.Object references.
/// </summary>
[JsonDerivedType(typeof(SalesforceCollectionsBatchPayload))]
[JsonDerivedType(typeof(SalesforceCredentialingProfileSObject))]
[JsonDerivedType(typeof(SalesforceEducationSObject))]
[JsonDerivedType(typeof(SalesforceTrainingSObject))]
[JsonDerivedType(typeof(SalesforceHospitalAffiliationSObject))]
[JsonDerivedType(typeof(SalesforceLicenseCertificationSObject))]
[JsonDerivedType(typeof(SalesforceCredentialingContactSObject))]
[JsonDerivedType(typeof(SalesforceServiceLocationSObject))]
[JsonDerivedType(typeof(SalesforceDirectServiceSObject))]
[JsonDerivedType(typeof(SalesforceServiceLocationLicenseSObject))]
[JsonDerivedType(typeof(SalesforcePrimarySourceVerificationSObject))]
[JsonDerivedType(typeof(SalesforceContentVersionSObject))]
public class SalesforceSObjectPayload
{
    [JsonPropertyName("attributes")]
    [JsonIgnore]
    public SalesforceSObjectTypeDescriptor? Attributes { get; set; }
}

public sealed class SalesforceCollectionsBatchPayload : SalesforceSObjectPayload
{
    [JsonPropertyName("allOrNone")]
    public bool AllOrNone { get; set; } = true;

    [JsonPropertyName("records")]
    public List<SalesforceSObjectPayload> Records { get; set; } = [];
}

// =========================================================================
// Credentialing_Profile__c (Root Practitioner & Organization Payload)
// Exact MDHHS backend field typos & Complete_ChangeLog__c preserved verbatim
// =========================================================================

public sealed class SalesforceCredentialingProfileSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("RecordTypeId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RecordTypeId { get; set; }

    [JsonPropertyName("Provider_Name__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ProviderName { get; set; }

    [JsonPropertyName("Legal_Organization_Name__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegalOrganizationName { get; set; }

    [JsonPropertyName("Tax_ID__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TaxId { get; set; }

    [JsonPropertyName("Individual_NPI__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? IndividualNpi { get; set; }

    [JsonPropertyName("Organization_NPI__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OrganizationNpi { get; set; }

    [JsonPropertyName("CAQH_ID__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CaqhId { get; set; }

    [JsonPropertyName("Email__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Email { get; set; }

    [JsonPropertyName("Phone__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Phone { get; set; }

    [JsonPropertyName("Website__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Website { get; set; }

    [JsonPropertyName("Cultural_Competences__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CulturalCompetences { get; set; }

    [JsonPropertyName("Cultural_Competencies_Picklist__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CulturalCompetenciesPicklist { get; set; }

    [JsonPropertyName("MalpracticeInsurance_Coverage_Expiration__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MalpracticeInsuranceCoverageExpiration { get; set; }

    [JsonPropertyName("ExplanationHistoryoflossoflicense__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ExplanationHistoryOfLossOfLicense { get; set; }

    [JsonPropertyName("Explanation_Lackofpresentillegaldrug__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ExplanationLackOfPresentIllegalDrug { get; set; }

    [JsonPropertyName("ExplanationHistory_of_felony_convictions__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ExplanationHistoryOfFelonyConvictions { get; set; }

    [JsonPropertyName("ExplanationHistory_of_loss__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ExplanationHistoryOfLoss { get; set; }

    [JsonPropertyName("Has_the_organizatio_sanctions_Medicare__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HasTheOrganizationSanctionsMedicare { get; set; }

    [JsonPropertyName("Cyber_Liability_Expiration_if_applicabl__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CyberLiabilityExpirationIfApplicable { get; set; }

    [JsonPropertyName("Complete_ChangeLog__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CompleteChangeLog { get; set; }

    [JsonPropertyName("Office_Street_1__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OfficeStreet1 { get; set; }

    [JsonPropertyName("Office_City__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OfficeCity { get; set; }

    [JsonPropertyName("Office_State__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OfficeState { get; set; }

    [JsonPropertyName("Office_Zip__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OfficeZip { get; set; }

    [JsonPropertyName("Office_County__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OfficeCounty { get; set; }

    [JsonExtensionData]
    public Dictionary<string, System.Text.Json.JsonElement> AdditionalFields { get; set; } = new(StringComparer.Ordinal);
}

// =========================================================================
// Practitioner Child Objects (Exact Per-Object Parent FK Casing)
// =========================================================================

public sealed class SalesforceEducationSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Credentialing_Profile_ID__c")]
    public string CredentialingProfileFk { get; set; } = string.Empty;

    [JsonPropertyName("Degree__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Degree { get; set; }

    [JsonPropertyName("Institution_Name__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? InstitutionName { get; set; }

    [JsonPropertyName("Institution_Location__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? InstitutionLocation { get; set; }

    [JsonPropertyName("Date_Completed__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DateCompleted { get; set; }
}

public sealed class SalesforceTrainingSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Credentialing_Profile_Id__c")]
    public string CredentialingProfileFk { get; set; } = string.Empty;

    [JsonPropertyName("Training_Type__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TrainingType { get; set; }

    [JsonPropertyName("Facility_Name__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FacilityName { get; set; }

    [JsonPropertyName("Address__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Address { get; set; }

    [JsonPropertyName("Specialty__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Specialty { get; set; }

    [JsonPropertyName("Start_Date__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StartDate { get; set; }

    [JsonPropertyName("Completion_Date__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CompletionDate { get; set; }
}

public sealed class SalesforceHospitalAffiliationSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Credentialing_Profile_Id__c")]
    public string CredentialingProfileFk { get; set; } = string.Empty;

    [JsonPropertyName("Hospital_Name__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HospitalName { get; set; }

    [JsonPropertyName("Location__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Location { get; set; }

    [JsonPropertyName("Privilege_Status__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PrivilegeStatus { get; set; }

    [JsonPropertyName("Start_Date__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StartDate { get; set; }

    [JsonPropertyName("End_Date__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EndDate { get; set; }

    [JsonPropertyName("Currently_Affiliated__c")]
    public bool CurrentlyAffiliated { get; set; }
}

public sealed class SalesforceLicenseCertificationSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Credentialing_Profile_Id__c")]
    public string CredentialingProfileFk { get; set; } = string.Empty;

    [JsonPropertyName("RecordTypeId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RecordTypeId { get; set; }

    [JsonPropertyName("License_Certification_Type__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LicenseCertificationType { get; set; }

    [JsonPropertyName("License_Types_LARA__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LaraLicenseType { get; set; }

    [JsonPropertyName("Other_License_Type__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OtherLicenseType { get; set; }

    [JsonPropertyName("Board_Certifications__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BoardCertification { get; set; }

    [JsonPropertyName("Other_Board_Certification__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OtherBoardCertification { get; set; }

    [JsonPropertyName("Nursing_Certifications__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NursingCertification { get; set; }

    [JsonPropertyName("Issue_Date__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? IssueDate { get; set; }

    [JsonPropertyName("Issuing_State__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? IssuingState { get; set; }

    [JsonPropertyName("LicenseCertification_Status__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LicenseCertificationStatus { get; set; }

    [JsonPropertyName("File_Uploaded__c")]
    public bool FileUploaded { get; set; }

    [JsonPropertyName("Expiration_Date__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ExpirationDate { get; set; }

    [JsonPropertyName("Status__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Status { get; set; }
}

// =========================================================================
// Organization Child Objects (Exact Typo Preservation & No Redundant GET)
// =========================================================================

public sealed class SalesforceCredentialingContactSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Credentialing_Profile_Id__c")]
    public string CredentialingProfileFk { get; set; } = string.Empty;

    [JsonPropertyName("First_Name__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FirstName { get; set; }

    [JsonPropertyName("Last_Name__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LastName { get; set; }

    [JsonPropertyName("Role__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Role { get; set; }

    [JsonPropertyName("Email__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Email { get; set; }

    [JsonPropertyName("Phone__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Phone { get; set; }

    [JsonPropertyName("Is_Primary__c")]
    public bool IsPrimary { get; set; }
}

public sealed class SalesforceServiceLocationSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Credentialing_Profile__c")]
    public string CredentialingProfileFk { get; set; } = string.Empty;

    [JsonPropertyName("Account_Site__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountSiteId { get; set; }

    [JsonPropertyName("Hours_of_Operation__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HoursOfOperation { get; set; }

    [JsonPropertyName("Accomodations_Accessibility__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccomodationsAccessibility { get; set; }

    [JsonPropertyName("Accomodations_Accessibility_Other__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccomodationsAccessibilityOther { get; set; }

    [JsonPropertyName("Licensed_Facility__c")]
    public bool LicensedFacility { get; set; }

    [JsonPropertyName("Facility_License_Number__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FacilityLicenseNumber { get; set; }

    [JsonPropertyName("Facility_License_Expiration_if_applicab__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FacilityLicenseExpirationIfApplicable { get; set; }
}

public sealed class SalesforceDirectServiceSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Service_Location__c")]
    public string ServiceLocationId { get; set; } = string.Empty;

    [JsonPropertyName("Operator__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OperatorId { get; set; }

    [JsonPropertyName("Service_Listing__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ServiceListingId { get; set; }

    [JsonPropertyName("is_Certification__c")]
    public bool IsCertification { get; set; }
}

public sealed class SalesforceServiceLocationLicenseSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Credentialing_Profile__c")]
    public string CredentialingProfileFk { get; set; } = string.Empty;

    [JsonPropertyName("Service_Locations__c")]
    public string ServiceLocationId { get; set; } = string.Empty;

    [JsonPropertyName("Service_Name__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ServiceName { get; set; }

    [JsonPropertyName("License_Number__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LicenseNumber { get; set; }

    [JsonPropertyName("Expiration_Date__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ExpirationDate { get; set; }

    [JsonPropertyName("Status__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Status { get; set; }
}

// =========================================================================
// Primary_Source_Verification__c & ContentVersion (Fixed FirstPublishLocationId)
// =========================================================================

public sealed class SalesforcePrimarySourceVerificationSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Credentialing_Profile__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CredentialingProfileFk { get; set; }

    [JsonPropertyName("PSV_Status__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PsvStatus { get; set; }

    [JsonPropertyName("Primary_Source_Verifier__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PrimarySourceVerifier { get; set; }

    [JsonPropertyName("Verifier_s_Credentialing_Organization__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? VerifiersCredentialingOrganization { get; set; }

    [JsonPropertyName("Other_Accred__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OtherAccreditingOrganization { get; set; }

    [JsonPropertyName("LARA_License__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LaraLicenseType { get; set; }

    [JsonPropertyName("MDHHS_Sanctioned_Provider_Check__c")]
    public bool MdhhsSanctionedProviderCheck { get; set; }

    [JsonPropertyName("OIG_Check__c")]
    public bool OigCheck { get; set; }

    [JsonPropertyName("SAM_gov_Check__c")]
    public bool SamGovCheck { get; set; }

    [JsonPropertyName("IChat_Background_Check__c")]
    public bool IChatBackgroundCheck { get; set; }

    [JsonPropertyName("Workforce_Background_Check__c")]
    public bool WorkforceBackgroundCheck { get; set; }

    [JsonPropertyName("LARA_Uploaded__c")]
    public bool LaraUploaded { get; set; }

    [JsonPropertyName("Medicare_Opt_Out__c")]
    public bool MedicareOptOut { get; set; }

    [JsonPropertyName("Official_Transcript_from_Accredited_Scho__c")]
    public bool OfficialTranscript { get; set; }

    [JsonPropertyName("Degree_Verification__c")]
    public bool DegreeVerification { get; set; }

    [JsonPropertyName("ECFMG__c")]
    public bool Ecfmg { get; set; }

    [JsonPropertyName("AMA_Verification__c")]
    public bool AmaVerification { get; set; }

    [JsonPropertyName("AOA_Verification__c")]
    public bool AoaVerification { get; set; }

    [JsonPropertyName("MCBAP_Verification__c")]
    public bool McbapVerification { get; set; }

    [JsonPropertyName("MI_Public_Sex_Offender_Registry_Check__c")]
    public bool MiPublicSexOffenderRegistryCheck { get; set; }

    [JsonPropertyName("National_Sex_Offender_Registry_Check__c")]
    public bool NationalSexOffenderRegistryCheck { get; set; }

    [JsonPropertyName("Attachments_Finalized__c")]
    public bool AttachmentsFinalized { get; set; }
}

public sealed class SalesforceContentVersionSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("ContentDocumentId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ContentDocumentId { get; set; }

    [JsonPropertyName("FirstPublishLocationId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FirstPublishLocationId { get; set; }

    [JsonPropertyName("LinkedEntityId__c")]
    public string LinkedEntityId { get; set; } = string.Empty;

    [JsonPropertyName("Associated_Provider__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AssociatedProvider { get; set; }

    [JsonPropertyName("UC_Document_Type__c")]
    public string UcDocumentType { get; set; } = string.Empty;

    [JsonPropertyName("Title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("PathOnClient")]
    public string PathOnClient { get; set; } = string.Empty;

    [JsonPropertyName("VersionData")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? VersionData { get; set; }
}
