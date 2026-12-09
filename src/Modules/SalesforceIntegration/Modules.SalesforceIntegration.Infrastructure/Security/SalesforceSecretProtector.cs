using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace Modules.SalesforceIntegration.Infrastructure.Security;

public sealed class SalesforceSecretProtector(IDataProtectionProvider dataProtectionProvider)
{
    private const string ProtectorPurpose = "MediSync.Salesforce.ClientSecret.v1";
    private const string MaskPrefix = "••••••••";
    private const string NotConfiguredLabel = "Not Configured";

    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector(ProtectorPurpose);

    public string Protect(string plaintextSecret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaintextSecret);
        return _protector.Protect(plaintextSecret.Trim());
    }

    public string Unprotect(string? encryptedSecret)
    {
        if (string.IsNullOrWhiteSpace(encryptedSecret))
        {
            return string.Empty;
        }

        try
        {
            return _protector.Unprotect(encryptedSecret);
        }
        catch (CryptographicException)
        {
            return string.Empty;
        }
    }

    public static string Mask(string? plaintextSecret)
    {
        if (string.IsNullOrWhiteSpace(plaintextSecret))
        {
            return NotConfiguredLabel;
        }

        var trimmed = plaintextSecret.Trim();
        return trimmed.Length <= 4
            ? MaskPrefix
            : $"{MaskPrefix}{trimmed[^4..]}";
    }

    public static bool IsMaskedOrEmpty(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return true;
        }

        var trimmed = input.Trim();
        return trimmed.Contains('•') ||
            string.Equals(trimmed, NotConfiguredLabel, StringComparison.OrdinalIgnoreCase);
    }
}
