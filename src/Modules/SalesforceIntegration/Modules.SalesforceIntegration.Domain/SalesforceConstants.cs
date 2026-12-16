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
        public const string IchatBackgroundCheck = "Criminal Background Check";
        public const string WorkforceBackgroundCheck = "Workforce Background Check";
        public const string License = "License";
        public const string LaraLicense = "LARA License";
        public const string LaraLicenseVerification = "LARA License Verification";
        public const string Certification = "Certification";
        public const string NursingCertification = "Nursing";
        public const string OfficialTranscript = "Official Transcript from Accredited School";
        public const string NationalStudentClearinghouseDegreeVerification = "National Student Clearinghouse Degree Verification";
        public const string MedicareBaseEnrollment = "Medicare Base Enrollment";
        public const string MedicareOptOut = "Medicare Opt Out";
        public const string AmaProfileVerification = "AMA Profile Verification";
        public const string AoaProfileVerification = "AOA Profile Verification";
        public const string Ecfmg = "ECFMG";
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
        public const string ProofOfAccreditation = "Proof of Accreditation";
        public const string FacilityLicense = "Facility License";
        public const string McbapVerification = "MCBAP Verification";

        public static readonly IReadOnlyDictionary<string, string> EnumKeyToDefaultMappings =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["CertificateOfLiability"] = CertificateOfLiability,
                ["CurrentMalpracticeInsuranceCoverage"] = CurrentMalpracticeInsuranceCoverage,
                ["FiveYearWorkHistory"] = FiveYearWorkHistory,
                ["IchatBackgroundCheck"] = IchatBackgroundCheck,
                ["WorkforceBackgroundCheck"] = WorkforceBackgroundCheck,
                ["LaraLicense"] = License,
                ["OfficialTranscriptFromAccreditedSchool"] = OfficialTranscript,
                ["NationalStudentClearinghouseDegreeVerification"] = NationalStudentClearinghouseDegreeVerification,
                ["MedicareBaseEnrollment"] = MedicareBaseEnrollment,
                ["MedicareOptOut"] = MedicareOptOut,
                ["AmaProfileVerification"] = AmaProfileVerification,
                ["AoaProfileVerification"] = AoaProfileVerification,
                ["Ecfmg"] = Ecfmg,
                ["MdhhsSanctionedProviderCheck"] = MdhhsSanctionCheck,
                ["OfficeOfInspectorGeneralCheck"] = OigCheck,
                ["SamGovCheck"] = SamGovCheck,
                ["MiPublicSexOffenderRegistryCheck"] = MiSexOffenderRegistryCheck,
                ["NationalSexOffenderRegistryCheck"] = NationalSexOffenderRegistryCheck,
                ["W9"] = W9,
                ["DisclosureForm"] = DisclosureForm,
                ["ProfessionalLiability"] = ProfessionalLiability,
                ["CommercialLiability"] = CommercialLiability,
                ["WorkersCompensation"] = WorkersCompensation,
                ["CyberLiabilityIfApplicable"] = CyberLiability,
                ["ProofOfAccreditation"] = ProofOfAccreditation,
                ["FacilityLicense"] = FacilityLicense,
                ["McbapVerification"] = McbapVerification,
                ["Certification"] = Certification,
                ["NursingCertification"] = NursingCertification,
            };

        public static readonly IReadOnlyDictionary<string, string> ApiNameToEnumKey =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [CertificateOfLiability] = "CertificateOfLiability",
                [CurrentMalpracticeInsuranceCoverage] = "CurrentMalpracticeInsuranceCoverage",
                [FiveYearWorkHistory] = "FiveYearWorkHistory",
                [IchatBackgroundCheck] = "IchatBackgroundCheck",
                ["Ichat Background Check"] = "IchatBackgroundCheck",
                ["ICHAT Background Check"] = "IchatBackgroundCheck",
                [WorkforceBackgroundCheck] = "WorkforceBackgroundCheck",
                [LaraLicense] = "LaraLicense",
                [License] = "LaraLicense",
                [LaraLicenseVerification] = "LaraLicense",
                [OfficialTranscript] = "OfficialTranscriptFromAccreditedSchool",
                [NationalStudentClearinghouseDegreeVerification] = "NationalStudentClearinghouseDegreeVerification",
                [MedicareBaseEnrollment] = "MedicareBaseEnrollment",
                [MedicareOptOut] = "MedicareOptOut",
                [AmaProfileVerification] = "AmaProfileVerification",
                [AoaProfileVerification] = "AoaProfileVerification",
                [Ecfmg] = "Ecfmg",
                [MdhhsSanctionCheck] = "MdhhsSanctionedProviderCheck",
                [OigCheck] = "OfficeOfInspectorGeneralCheck",
                [SamGovCheck] = "SamGovCheck",
                [MiSexOffenderRegistryCheck] = "MiPublicSexOffenderRegistryCheck",
                [NationalSexOffenderRegistryCheck] = "NationalSexOffenderRegistryCheck",
                [W9] = "W9",
                [DisclosureForm] = "DisclosureForm",
                [ProfessionalLiability] = "ProfessionalLiability",
                [CommercialLiability] = "CommercialLiability",
                [WorkersCompensation] = "WorkersCompensation",
                [CyberLiability] = "CyberLiabilityIfApplicable",
                [ProofOfAccreditation] = "ProofOfAccreditation",
                [FacilityLicense] = "FacilityLicense",
                [McbapVerification] = "McbapVerification",
                [Certification] = "Certification",
                [NursingCertification] = "NursingCertification",
                ["Nursing Certification"] = "NursingCertification",
            };

        public static readonly IReadOnlyDictionary<string, string> DefaultMappings = BuildDefaultMappings();

        public static bool TryResolveEnumKey(string? apiNameOrEnumKey, out string enumKey)
        {
            if (string.IsNullOrWhiteSpace(apiNameOrEnumKey))
            {
                enumKey = string.Empty;
                return false;
            }

            var trimmed = apiNameOrEnumKey.Trim();
            if (EnumKeyToDefaultMappings.ContainsKey(trimmed))
            {
                foreach (var knownKey in EnumKeyToDefaultMappings.Keys)
                {
                    if (string.Equals(knownKey, trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        enumKey = knownKey;
                        return true;
                    }
                }
            }

            if (ApiNameToEnumKey.TryGetValue(trimmed, out var matchedEnumKey))
            {
                enumKey = matchedEnumKey;
                return true;
            }

            enumKey = string.Empty;
            return false;
        }

        public static bool TryResolveDefaultValue(string? apiName, string? enumName, out string defaultValue)
        {
            if (!string.IsNullOrWhiteSpace(apiName) &&
                DefaultMappings.TryGetValue(apiName.Trim(), out var byApi))
            {
                defaultValue = byApi;
                return true;
            }

            if (!string.IsNullOrWhiteSpace(enumName) &&
                DefaultMappings.TryGetValue(enumName.Trim(), out var byEnum))
            {
                defaultValue = byEnum;
                return true;
            }

            defaultValue = string.Empty;
            return false;
        }

        private static IReadOnlyDictionary<string, string> BuildDefaultMappings()
        {
            var mappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (enumKey, defaultTarget) in EnumKeyToDefaultMappings)
            {
                mappings[enumKey] = defaultTarget;
            }

            foreach (var (apiName, enumKey) in ApiNameToEnumKey)
            {
                if (EnumKeyToDefaultMappings.TryGetValue(enumKey, out var defaultTarget))
                {
                    mappings[apiName] = defaultTarget;
                }
            }

            // PSV-scoped LARA License Verification maps to "LARA License Verification" (distinct from profile-level "License")
            mappings["PsvVerification:LaraLicense"] = LaraLicenseVerification;
            mappings["PsvVerification:LARA License"] = LaraLicenseVerification;
            mappings["PsvVerification:License"] = LaraLicenseVerification;
            mappings["PsvVerification:LARA License Verification"] = LaraLicenseVerification;
            mappings["LARA License Verification"] = LaraLicenseVerification;
            mappings["psv-laraLicense"] = LaraLicenseVerification;
            mappings["PsvVerification:psv-laraLicense"] = LaraLicenseVerification;
            mappings["psv-laraLicenseVerified"] = LaraLicenseVerification;
            mappings["PsvVerification:psv-laraLicenseVerified"] = LaraLicenseVerification;

            // PSV sub-slot ChildItemKey mappings
            mappings["psv-ichat"] = IchatBackgroundCheck;
            mappings["PsvVerification:psv-ichat"] = IchatBackgroundCheck;
            mappings["psv-ichatBackgroundCheck"] = IchatBackgroundCheck;
            mappings["PsvVerification:psv-ichatBackgroundCheck"] = IchatBackgroundCheck;
            mappings["psv-workforceBackgroundCheck"] = WorkforceBackgroundCheck;
            mappings["PsvVerification:psv-workforceBackgroundCheck"] = WorkforceBackgroundCheck;
            mappings["psv-officialTranscriptVerified"] = OfficialTranscript;
            mappings["PsvVerification:psv-officialTranscriptVerified"] = OfficialTranscript;
            mappings["psv-degreeVerification"] = NationalStudentClearinghouseDegreeVerification;
            mappings["PsvVerification:psv-degreeVerification"] = NationalStudentClearinghouseDegreeVerification;
            mappings["psv-ecfmgVerification"] = Ecfmg;
            mappings["PsvVerification:psv-ecfmgVerification"] = Ecfmg;
            mappings["psv-amaVerification"] = AmaProfileVerification;
            mappings["PsvVerification:psv-amaVerification"] = AmaProfileVerification;
            mappings["psv-aoaVerification"] = AoaProfileVerification;
            mappings["PsvVerification:psv-aoaVerification"] = AoaProfileVerification;
            mappings["psv-mcbapVerification"] = McbapVerification;
            mappings["PsvVerification:psv-mcbapVerification"] = McbapVerification;
            mappings["psv-mdhhsSanctionedCheck"] = MdhhsSanctionCheck;
            mappings["PsvVerification:psv-mdhhsSanctionedCheck"] = MdhhsSanctionCheck;
            mappings["psv-oigCheck"] = OigCheck;
            mappings["PsvVerification:psv-oigCheck"] = OigCheck;
            mappings["psv-samGovCheck"] = SamGovCheck;
            mappings["PsvVerification:psv-samGovCheck"] = SamGovCheck;
            mappings["psv-miPsorCheck"] = MiSexOffenderRegistryCheck;
            mappings["PsvVerification:psv-miPsorCheck"] = MiSexOffenderRegistryCheck;
            mappings["psv-nationalPsorCheck"] = NationalSexOffenderRegistryCheck;
            mappings["PsvVerification:psv-nationalPsorCheck"] = NationalSexOffenderRegistryCheck;

            return mappings;
        }
    }
}
