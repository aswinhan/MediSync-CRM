namespace Modules.SalesforceIntegration.Domain;

public static class SalesforceConstants
{
    public const string ApiVersion52 = "v52.0";
    public const string ApiVersion59 = "v59.0";
    public const string CredentialingProfile = "Credentialing_Profile__c";
    public const string ContentVersion = "ContentVersion";
    public const string Education = "Education__c";
    public const string PostGraduateMedicalTraining = "Post_Graduate_Medical_Training__c";
    public const string HospitalAffiliations = "Hospital_Affiliations__c";
    public const string PractitionerLicensesCertifications = "Practitioner_Licenses_Certifications__c";
    public const string CredentialingContacts = "Credentialing_Contacts__c";
    public const string ServiceLocations = "Service_Locations__c";
    public const string DirectService = "Direct_Service__c";
    public const string ServiceLocationLicense = "Service_Location_License__c";
    public const string PrimarySourceVerification = "Primary_Source_Verification__c";
    public const string ServiceListing = "Service_Listing__c";
    public const string LicenseCertificationRecordTypeId = "0128z0000004TU4AAM";
    public const string EnvironmentKey = "Production";
    public const string MasterDataCacheKey = "master-data:active-picklists";
    public const string ProductionBaseUrl = "https://mcal.my.salesforce.com";
    public const string ProductionTokenUrl = "https://mcal.my.salesforce.com/services/oauth2/token";

    public static class PicklistCategories
    {
        public const string NursingCertification = "NursingCertification";
        public const string LicenseCertificationType = "LicenseCertificationType";
        public const string LaraLicenseType = "LaraLicenseType";
        public const string BoardCertification = "BoardCertification";
        public const string Specialty = "Specialty";
        public const string LanguageSpoken = "LanguageSpoken";
        public const string MedicalTrainingType = "MedicalTrainingType";
        public const string VerifierAccreditingOrg = "VerifierAccreditingOrg";
        public const string OrgAccreditingBody = "OrgAccreditingBody";
        public const string ContactPersonRole = "ContactPersonRole";
        public const string AccessibilityAccommodation = "AccessibilityAccommodation";
        public const string YesNoNa = "YesNoNa";
        public const string LicenseStatus = "LicenseStatus";
        public const string PsvStatus = "PsvStatus";
        public const string ServiceListing = "ServiceListing";
        public const string UsState = "UsState";
        public const string Degree = "Degree";
    }

    public static class DocumentTypes
    {
        public const string CertificateOfLiability = "Certificate of Liability";
        public const string CurrentMalpracticeInsuranceCoverage = "Current Malpractice Insurance Coverage";
        public const string FiveYearWorkHistory = "Five year work history";
        public const string IchatBackgroundCheck = "Ichat Background Check";
        public const string WorkforceBackgroundCheck = "Workforce Background Check";
        public const string License = "License";
        public const string LaraLicense = "LARA License";
        public const string Certification = "Certification";
        public const string NursingCertification = "Nursing Certification";
        public const string OfficialTranscript = "Official Transcript from Accredited School";
        public const string MdhhsSanctionCheck = "MDHHS Sanctioned Provider Check";
        public const string OigCheck = "Office of Inspector General Check";
        public const string SamGovCheck = "SAM.gov Check";
        public const string MiSexOffenderRegistryCheck = "MI Public Sex Offender Registry Check";
        public const string NationalSexOffenderRegistryCheck = "National Sex Offender Registry Check";
        public const string W9 = "W9";
        public const string DisclosureForm = "Disclosure Form";
        public const string ProfessionalLiability = "Professional Liability";
        public const string CommercialLiability = "Commercial Liability";
        public const string WorkersCompensation = "Workers' Compensation";
        public const string CyberLiability = "Cyber Liability (if applicable)";
        public const string McbapVerification = "MCBAP Verification";

        public static readonly IReadOnlyDictionary<string, string> DefaultMappings =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["LaraLicense"] = License,
                [LaraLicense] = License,
                ["Certification"] = Certification,
                [Certification] = Certification,
                ["NursingCertification"] = NursingCertification,
                [NursingCertification] = NursingCertification,
            };
    }
}
