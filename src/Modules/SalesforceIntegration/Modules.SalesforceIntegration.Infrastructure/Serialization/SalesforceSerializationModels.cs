namespace Modules.SalesforceIntegration.Infrastructure.Serialization;

// =========================================================================
// Composite / Collections / Composite Graph Envelopes (v59.0)
// =========================================================================

public sealed class SalesforceCompositeRequestEnvelope
{
    [JsonPropertyName("allOrNone")]
    public bool AllOrNone { get; set; } = true;

    [JsonPropertyName("collateSubrequests")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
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

    [JsonPropertyName("Tax_ID__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? TaxId { get; set; }

    [JsonPropertyName("Practitioner_NPI__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PractitionerNpi { get; set; }

    [JsonPropertyName("NPI__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? OrganizationNpi { get; set; }

    [JsonPropertyName("Email__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Email { get; set; }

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

    [JsonPropertyName("Cyber_Liability_Expiration_if_applicabl__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CyberLiabilityExpirationIfApplicable { get; set; }

    [JsonIgnore]
    public string? CompleteChangeLog { get; set; }

    [JsonPropertyName("Office_Address_Street_1__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OfficeStreet1 { get; set; }

    [JsonPropertyName("Office_Address_City__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OfficeCity { get; set; }

    [JsonPropertyName("Office_Address_State__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OfficeState { get; set; }

    [JsonPropertyName("Office_Address_Zipcode__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OfficeZip { get; set; }

    [JsonPropertyName("Office_Address_County__c")]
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

    [JsonPropertyName("College_University_Program_Name__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CollegeName { get; set; }

    [JsonPropertyName("College_University_Program_Address__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CollegeAddress { get; set; }

    [JsonPropertyName("Graduation_Date__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? GraduationDate { get; set; }
}

public sealed class SalesforceTrainingSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Credentialing_Profile_Id__c")]
    public string CredentialingProfileFk { get; set; } = string.Empty;

    [JsonPropertyName("Medical_Training_Type__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TrainingType { get; set; }

    [JsonPropertyName("Medical_Training_Hospital_Name__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HospitalName { get; set; }

    [JsonPropertyName("Medical_Training_Hospital_Address__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HospitalAddress { get; set; }

    [JsonPropertyName("Specialty__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Specialty { get; set; }

    [JsonPropertyName("Training_Start_Date__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StartDate { get; set; }

    [JsonPropertyName("Training_End_Date__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EndDate { get; set; }
}

public sealed class SalesforceHospitalAffiliationSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Credentialing_Profile_Id__c")]
    public string CredentialingProfileFk { get; set; } = string.Empty;

    [JsonPropertyName("Hospital_Affiliation_Name__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HospitalName { get; set; }

    [JsonPropertyName("Hospital_Affiliation_Address__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HospitalAddress { get; set; }

    [JsonPropertyName("Category_of_Membership__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CategoryOfMembership { get; set; }

    [JsonPropertyName("Start_Date_of_Affiliation__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StartDate { get; set; }

    [JsonPropertyName("End_Date_of_Affiliation__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EndDate { get; set; }
}

public sealed class SalesforceLicenseCertificationSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Credentialing_Profile_Id__c")]
    public string CredentialingProfileFk { get; set; } = string.Empty;

    [JsonPropertyName("RecordTypeId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RecordTypeId { get; set; }

    [JsonPropertyName("LicenseCertification_Type__c")]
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

    [JsonPropertyName("LicenseCertification_Status__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LicenseCertificationStatus { get; set; }

    [JsonPropertyName("File_Uploaded__c")]
    public bool FileUploaded { get; set; }

    [JsonPropertyName("Expiration_Date__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ExpirationDate { get; set; }
}

// =========================================================================
// Organization Child Objects (Exact Typo Preservation & No Redundant GET)
// =========================================================================

public sealed class SalesforceCredentialingContactSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Credentialing_Profile_Id__c")]
    public string CredentialingProfileFk { get; set; } = string.Empty;

    [JsonPropertyName("Contact_First_Name__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FirstName { get; set; }

    [JsonPropertyName("Contact_Last_Name__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LastName { get; set; }

    [JsonPropertyName("Contact_Person_Role__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Role { get; set; }

    [JsonPropertyName("Contact_Email__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Email { get; set; }

    [JsonPropertyName("Contact_Phone__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Phone { get; set; }

    [JsonPropertyName("Primary_Contact__c")]
    public bool IsPrimary { get; set; }
}

public sealed class SalesforceServiceLocationSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Credentialing_Profile__c")]
    public string CredentialingProfileFk { get; set; } = string.Empty;

    [JsonPropertyName("Account__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountId { get; set; }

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

    [JsonPropertyName("Facility_License_if_applicable__c")]
    public bool FacilityLicenseIfApplicable { get; set; }

    [JsonPropertyName("Facility_License_Number_if_applicable__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FacilityLicenseNumber { get; set; }

    [JsonPropertyName("Facility_License_Expiration_if_applicab__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FacilityLicenseExpirationIfApplicable { get; set; }

    [JsonPropertyName("Facility_License_Status_if_applicable__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FacilityLicenseStatusIfApplicable { get; set; }
}

public sealed class SalesforceDirectServiceSObject : SalesforceSObjectPayload
{
    [JsonPropertyName("Operator__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OperatorId { get; set; }

    [JsonPropertyName("Service__c")]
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

    [JsonPropertyName("Service_License_Number_if_applicable__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LicenseNumber { get; set; }

    [JsonPropertyName("Service_License_Expiration_if_applicabl__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ExpirationDate { get; set; }

    [JsonPropertyName("Service_License_Status_if_applicable__c")]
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

    [JsonPropertyName("CVO__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Cvo { get; set; }

    [JsonPropertyName("PSV_Status__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PsvStatus { get; set; }

    [JsonPropertyName("Creation_Date__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CreationDate { get; set; }

    [JsonPropertyName("Completion_Date__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CompletionDate { get; set; }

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
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? MdhhsSanctionedProviderCheck { get; set; }

    [JsonPropertyName("Office_of_Inspector_General_Check__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? OigCheck { get; set; }

    [JsonPropertyName("SAM_gov_Check__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? SamGovCheck { get; set; }

    [JsonPropertyName("Ichat_Background_Check__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IChatBackgroundCheck { get; set; }

    [JsonPropertyName("Workforce_Background_Check__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? WorkforceBackgroundCheck { get; set; }

    [JsonPropertyName("LARA_Uploaded__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? LaraUploaded { get; set; }

    [JsonPropertyName("Medicare_Base_Enrollment__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? MedicareBaseEnrollment { get; set; }

    [JsonPropertyName("Medicare_Opt_Out__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? MedicareOptOut { get; set; }

    [JsonPropertyName("Official_Transcript_from_Accredited_Scho__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? OfficialTranscript { get; set; }

    [JsonPropertyName("Degree_Verification__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? DegreeVerification { get; set; }

    [JsonPropertyName("ECFMG__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Ecfmg { get; set; }

    [JsonPropertyName("AMA_Verification__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AmaVerification { get; set; }

    [JsonPropertyName("AOA_Verification__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AoaVerification { get; set; }

    [JsonPropertyName("MCBAP_Verification__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? McbapVerification { get; set; }

    [JsonPropertyName("MI_Public_Sex_Offender_Registry_Check__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? MiPublicSexOffenderRegistryCheck { get; set; }

    [JsonPropertyName("National_Sex_Offender_Registry_Check__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? NationalSexOffenderRegistryCheck { get; set; }

    [JsonPropertyName("Proof_of_Accreditation__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? ProofOfAccreditation { get; set; }

    [JsonPropertyName("Disciplinary_status_with_regulatory_boar__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? DisciplinaryStatusWithRegulatoryBoard { get; set; }

    [JsonPropertyName("At_least_five_year_history_of_organizati__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AtLeastFiveYearHistoryOfOrganizationalLiability { get; set; }

    [JsonPropertyName("On_Site_Quality_Assessment_Recredential__c")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? OnSiteQualityAssessmentRecredentialing { get; set; }
}

public sealed class SalesforceContentVersionSObject : SalesforceSObjectPayload
{
    // Intentionally omitted on ContentVersion insert so FirstPublishLocationId is always
    // populated for ContentVersionTriggerHandler.replaceCV (onBeforeInsert).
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
