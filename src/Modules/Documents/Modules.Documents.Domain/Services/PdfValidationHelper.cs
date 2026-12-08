using Modules.Common.Domain.Primitives;

namespace Modules.Documents.Domain.Services;

public static class PdfValidationHelper
{
    public const long MaxPdfFileSizeBytes = 15L * 1024L * 1024L;

    public static readonly byte[] PdfMagicHeader = [0x25, 0x50, 0x44, 0x46, 0x2D];

    public static Error? ValidateFileMetadata(string? fileName, long fileSizeBytes)
    {
        if (string.IsNullOrWhiteSpace(fileName) ||
            !fileName.Trim().EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Validation(
                "Documents.InvalidExtension",
                "Only .pdf files are accepted for credentialing document uploads.");
        }

        if (fileSizeBytes <= 0)
        {
            return Error.Validation(
                "Documents.EmptyFile",
                "Uploaded PDF file cannot be empty.");
        }

        if (fileSizeBytes > MaxPdfFileSizeBytes)
        {
            return Error.Validation(
                "Documents.FileTooLarge",
                "Uploaded PDF exceeds the 15 MB maximum single-file size limit.");
        }

        return null;
    }

    public static Error? ValidateMagicBytes(ReadOnlySpan<byte> headerBytes)
    {
        if (headerBytes.Length < PdfMagicHeader.Length ||
            !headerBytes[..PdfMagicHeader.Length].SequenceEqual(PdfMagicHeader))
        {
            return Error.Validation(
                "Documents.InvalidPdfSignature",
                "File stream failed %PDF- magic-byte header inspection.");
        }

        return null;
    }
}
