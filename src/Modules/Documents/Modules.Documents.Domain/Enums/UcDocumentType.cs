namespace Modules.Documents.Domain.Enums;

[AttributeUsage(AttributeTargets.Field)]
public sealed class UcDocumentTypeMappingAttribute(
    string salesforceApiName,
    string displayLabel) : Attribute
{
    public string SalesforceApiName { get; } = salesforceApiName;

    public string DisplayLabel { get; } = displayLabel;
}

public enum UcDocumentType
{
    [UcDocumentTypeMapping("Certificate of Liability", "Certificate of Liability")]
    CertificateOfLiability = 0,

    [UcDocumentTypeMapping("Current Malpractice Insurance Coverage", "Current Malpractice Insurance Coverage")]
    CurrentMalpracticeInsuranceCoverage = 1,

    [UcDocumentTypeMapping("Five year work history", "5-Year Work History")]
    FiveYearWorkHistory = 2,

    [UcDocumentTypeMapping("Criminal Background Check", "ICHAT Background Check")]
    IchatBackgroundCheck = 3,

    [UcDocumentTypeMapping("Workforce Background Check", "Workforce Background Check")]
    WorkforceBackgroundCheck = 4,

    [UcDocumentTypeMapping("License", "LARA License / Certification")]
    LaraLicense = 6,

    [UcDocumentTypeMapping("Official Transcript from Accredited School", "Official Transcript from Accredited School")]
    OfficialTranscriptFromAccreditedSchool = 7,

    [UcDocumentTypeMapping("MDHHS Sanctioned Provider Check", "MDHHS Sanctioned Provider Check")]
    MdhhsSanctionedProviderCheck = 8,

    [UcDocumentTypeMapping("Office of Inspector General Check", "Office of Inspector General (OIG) Check")]
    OfficeOfInspectorGeneralCheck = 9,

    [UcDocumentTypeMapping("SAM.gov Check", "SAM.gov Debarment Check")]
    SamGovCheck = 10,

    [UcDocumentTypeMapping("MI Public Sex Offender Registry Check", "Michigan Public Sex Offender Registry Check")]
    MiPublicSexOffenderRegistryCheck = 11,

    [UcDocumentTypeMapping("National Sex Offender Registry Check", "National Sex Offender Registry Check")]
    NationalSexOffenderRegistryCheck = 12,

    [UcDocumentTypeMapping("W9", "IRS Form W-9")]
    W9 = 13,

    [UcDocumentTypeMapping("Disclosure Form", "Ownership & Control Disclosure Form")]
    DisclosureForm = 14,

    [UcDocumentTypeMapping("Professional Liability", "Professional Liability Insurance COI")]
    ProfessionalLiability = 15,

    [UcDocumentTypeMapping("Commercial Liability", "Commercial General Liability COI")]
    CommercialLiability = 16,

    [UcDocumentTypeMapping("Workers' Compensation", "Workers' Compensation Insurance COI")]
    WorkersCompensation = 17,

    [UcDocumentTypeMapping("Cyber Liability (if applicable)", "Cyber Liability Insurance (If Applicable)")]
    CyberLiabilityIfApplicable = 18,

    [UcDocumentTypeMapping("MCBAP Verification", "MCBAP Verification")]
    McbapVerification = 19,

    [UcDocumentTypeMapping("Certification", "Board / Professional Certification")]
    Certification = 20,

    [UcDocumentTypeMapping("Nursing", "Nursing Certification")]
    NursingCertification = 21,
}

public static class UcDocumentTypeExtensions
{
    public static string ToSalesforceApiName(this UcDocumentType documentType)
    {
        var fieldInfo = typeof(UcDocumentType).GetField(documentType.ToString());
        var mappingAttribute = fieldInfo?.GetCustomAttribute<UcDocumentTypeMappingAttribute>();
        return mappingAttribute?.SalesforceApiName ?? documentType.ToString();
    }

    public static string ToDisplayLabel(this UcDocumentType documentType)
    {
        var fieldInfo = typeof(UcDocumentType).GetField(documentType.ToString());
        var mappingAttribute = fieldInfo?.GetCustomAttribute<UcDocumentTypeMappingAttribute>();
        return mappingAttribute?.DisplayLabel ?? documentType.ToString();
    }

    public static bool TryParseMappingKey(string? rawKey, out UcDocumentType documentType)
    {
        if (string.IsNullOrWhiteSpace(rawKey))
        {
            documentType = default;
            return false;
        }

        var trimmed = rawKey.Trim();
        var separatorIndex = trimmed.IndexOf(':');
        if (separatorIndex >= 0 && separatorIndex < trimmed.Length - 1)
        {
            trimmed = trimmed[(separatorIndex + 1)..].Trim();
        }

        if (Enum.TryParse(trimmed, ignoreCase: true, out documentType))
        {
            return true;
        }

        foreach (var candidate in Enum.GetValues<UcDocumentType>())
        {
            if (string.Equals(candidate.ToSalesforceApiName(), trimmed, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(candidate.ToDisplayLabel(), trimmed, StringComparison.OrdinalIgnoreCase))
            {
                documentType = candidate;
                return true;
            }
        }

        if (string.Equals(trimmed, "Ichat Background Check", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "ICHAT Background Check", StringComparison.OrdinalIgnoreCase))
        {
            documentType = UcDocumentType.IchatBackgroundCheck;
            return true;
        }

        if (string.Equals(trimmed, "LARA License", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "LARA License Verification", StringComparison.OrdinalIgnoreCase))
        {
            documentType = UcDocumentType.LaraLicense;
            return true;
        }

        if (string.Equals(trimmed, "Nursing Certification", StringComparison.OrdinalIgnoreCase))
        {
            documentType = UcDocumentType.NursingCertification;
            return true;
        }

        documentType = default;
        return false;
    }
}
