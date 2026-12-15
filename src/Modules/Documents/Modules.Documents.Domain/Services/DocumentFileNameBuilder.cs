using System.Globalization;
using System.Text.RegularExpressions;
using Modules.Documents.Domain.Enums;

namespace Modules.Documents.Domain.Services;

public static partial class DocumentFileNameBuilder
{
    public static string BuildStandardizedFileName(
        string? credentialingProfileId,
        Guid ownerEntityId,
        UcDocumentType ucDocumentType,
        string? documentSlotName = null,
        string? childItemKey = null)
    {
        var prefix = ResolvePrefix(credentialingProfileId, ownerEntityId);
        var suffix = ResolveSuffix(ucDocumentType, documentSlotName, childItemKey);
        return $"{prefix}_{suffix}.pdf";
    }

    public static string BuildReplacementFileName(
        string? credentialingProfileId,
        Guid ownerEntityId,
        UcDocumentType ucDocumentType,
        string? priorFileName,
        string? childItemKey = null)
    {
        var prefix = ResolvePrefix(credentialingProfileId, ownerEntityId);
        var preservedSlot = TryExtractSlotFromStandardizedFileName(priorFileName);
        var suffix = !string.IsNullOrWhiteSpace(preservedSlot)
            ? SanitizeSegment(preservedSlot)
            : ResolveSuffix(ucDocumentType, null, childItemKey);

        if (string.IsNullOrWhiteSpace(suffix))
        {
            suffix = GetCanonicalSuffix(ucDocumentType);
        }

        return $"{prefix}_{suffix}.pdf";
    }

    private static string ResolvePrefix(string? credentialingProfileId, Guid ownerEntityId)
    {
        var sanitized = SanitizePrefix(credentialingProfileId);
        return string.IsNullOrWhiteSpace(sanitized)
            ? ownerEntityId.ToString("D", CultureInfo.InvariantCulture)
            : sanitized;
    }

    private static string ResolveSuffix(
        UcDocumentType ucDocumentType,
        string? documentSlotName,
        string? childItemKey)
    {
        if (!string.IsNullOrWhiteSpace(documentSlotName))
        {
            var cleanedSlot = StripNoiseFromSlotLabel(documentSlotName);
            var sanitizedSlot = SanitizeSegment(cleanedSlot);
            if (!string.IsNullOrWhiteSpace(sanitizedSlot))
            {
                return sanitizedSlot;
            }
        }

        if (!string.IsNullOrWhiteSpace(childItemKey) && IsDescriptiveChildKey(childItemKey))
        {
            var cleanedKey = StripNoiseFromSlotLabel(childItemKey);
            var sanitizedKey = SanitizeSegment(cleanedKey);
            if (!string.IsNullOrWhiteSpace(sanitizedKey))
            {
                return sanitizedKey;
            }
        }

        return GetCanonicalSuffix(ucDocumentType);
    }

    private static string? TryExtractSlotFromStandardizedFileName(string? priorFileName)
    {
        if (string.IsNullOrWhiteSpace(priorFileName))
        {
            return null;
        }

        var withoutExt = Path.GetFileNameWithoutExtension(priorFileName.Trim());
        var separatorIndex = withoutExt.IndexOf('_');
        if (separatorIndex <= 0 || separatorIndex >= withoutExt.Length - 1)
        {
            return null;
        }

        var candidatePrefix = withoutExt[..separatorIndex];
        var looksLikeProfilePrefix =
            Guid.TryParse(candidatePrefix, out _) ||
            (candidatePrefix.Length is >= 15 and <= 18 && candidatePrefix.All(char.IsLetterOrDigit));

        return looksLikeProfilePrefix ? withoutExt[(separatorIndex + 1)..] : null;
    }

    private static bool IsDescriptiveChildKey(string childItemKey)
    {
        var trimmed = childItemKey.Trim();
        if (GenericChildKeyRegex().IsMatch(trimmed))
        {
            return false;
        }

        // Only override canonical UcDocumentType name when childItemKey identifies a distinct sub-slot
        // (e.g., Degree_Verification, AMA_Verification, AOA_Verification, ECFMG_Verification, License_Social_Worker).
        return trimmed.Contains("degree", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("ama", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("aoa", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("ecfmg", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("medicare-base", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("medicare_base", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("license_", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("certification_", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("nursing_", StringComparison.OrdinalIgnoreCase);
    }

    private static string StripNoiseFromSlotLabel(string rawLabel)
    {
        var value = rawLabel.Trim();
        if (value.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            value = value[..^4];
        }

        value = TrailingNoiseRegex().Replace(value, string.Empty);
        value = LeadingUploadRegex().Replace(value, string.Empty);
        return value.Trim();
    }

    private static string SanitizePrefix(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return NonPrefixCharRegex().Replace(value.Trim(), string.Empty);
    }

    private static string SanitizeSegment(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var replaced = NonAlphanumericRegex().Replace(value.Trim(), "_");
        return replaced.Trim('_');
    }

    public static string GetCanonicalSuffix(UcDocumentType ucDocumentType) =>
        ucDocumentType switch
        {
            UcDocumentType.CertificateOfLiability => "Certificate_of_Liability",
            UcDocumentType.CurrentMalpracticeInsuranceCoverage => "Malpractice_Insurance",
            UcDocumentType.FiveYearWorkHistory => "Five_Year_Work_History",
            UcDocumentType.IchatBackgroundCheck => "Ichat_Background_Check",
            UcDocumentType.WorkforceBackgroundCheck => "Workforce_Background_Check",
            UcDocumentType.LaraLicense => "LARA_License",
            UcDocumentType.OfficialTranscriptFromAccreditedSchool => "Official_Transcript",
            UcDocumentType.MdhhsSanctionedProviderCheck => "MDHHS_Sanctioned_Provider_Check",
            UcDocumentType.OfficeOfInspectorGeneralCheck => "OIG_Check",
            UcDocumentType.SamGovCheck => "SAM_gov_Check",
            UcDocumentType.MiPublicSexOffenderRegistryCheck => "MI_Public_Sex_Offender_Registry_Check",
            UcDocumentType.NationalSexOffenderRegistryCheck => "National_Sex_Offender_Registry_Check",
            UcDocumentType.W9 => "W9",
            UcDocumentType.DisclosureForm => "Disclosure_Form",
            UcDocumentType.ProfessionalLiability => "Professional_Liability",
            UcDocumentType.CommercialLiability => "Commercial_Liability",
            UcDocumentType.WorkersCompensation => "Workers_Compensation",
            UcDocumentType.CyberLiabilityIfApplicable => "Cyber_Liability",
            UcDocumentType.McbapVerification => "MCBAP_Verification",
            UcDocumentType.Certification => "Board_Certification",
            UcDocumentType.NursingCertification => "Nursing_Certification",
            _ => SanitizeSegment(ucDocumentType.ToSalesforceApiName()),
        };

    [GeneratedRegex(@"^(card|license|cert|slot|item)[-_]?\d+$", RegexOptions.IgnoreCase)]
    private static partial Regex GenericChildKeyRegex();

    [GeneratedRegex(@"(\s*(proof\s*)?pdf\s*\*?)+$", RegexOptions.IgnoreCase)]
    private static partial Regex TrailingNoiseRegex();

    [GeneratedRegex(@"^upload\s+", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingUploadRegex();

    [GeneratedRegex(@"[^A-Za-z0-9\-]+")]
    private static partial Regex NonPrefixCharRegex();

    [GeneratedRegex(@"[^A-Za-z0-9]+")]
    private static partial Regex NonAlphanumericRegex();
}
