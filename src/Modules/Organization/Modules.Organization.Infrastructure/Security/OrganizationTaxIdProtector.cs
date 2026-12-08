using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;

namespace Modules.Organization.Infrastructure.Security;

public sealed class OrganizationTaxIdProtector(
    IDataProtectionProvider dataProtectionProvider,
    IConfiguration configuration)
{
    private const string ProtectorPurpose = "MediSync.Organization.TaxId.v1";
    private const string FallbackHmacKey = "MediSync-Dev-Org-TaxId-Hmac-Key-2026-DoNotUseInProd";

    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
    private readonly byte[] _hmacKeyBytes = Encoding.UTF8.GetBytes(
        configuration["Security:TaxIdHmacKey"] ?? FallbackHmacKey);

    public (string Encrypted, string Last4, string DeterministicHash) Protect(string? rawTaxId)
    {
        var digitsOnly = ExtractDigits(rawTaxId);
        if (string.IsNullOrEmpty(digitsOnly))
        {
            return (string.Empty, string.Empty, string.Empty);
        }

        var encrypted = _protector.Protect(digitsOnly);
        var last4 = digitsOnly.Length >= 4 ? digitsOnly[^4..] : digitsOnly;
        var hash = ComputeDeterministicHash(digitsOnly);
        return (encrypted, last4, hash);
    }

    public string Unprotect(string? encryptedTaxId)
    {
        if (string.IsNullOrWhiteSpace(encryptedTaxId))
        {
            return string.Empty;
        }

        return _protector.Unprotect(encryptedTaxId);
    }

    public string ComputeDeterministicHash(string? rawTaxId)
    {
        var digitsOnly = ExtractDigits(rawTaxId);
        if (string.IsNullOrEmpty(digitsOnly))
        {
            return string.Empty;
        }

        using var hmac = new HMACSHA256(_hmacKeyBytes);
        var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(digitsOnly));
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    public static string ExtractDigits(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(input.Length);
        foreach (var character in input)
        {
            if (char.IsDigit(character))
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }
}
