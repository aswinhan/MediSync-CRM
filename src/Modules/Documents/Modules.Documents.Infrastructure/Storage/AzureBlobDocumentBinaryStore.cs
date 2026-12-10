using System.Collections.Concurrent;
using Azure;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.DataProtection;
using Modules.Documents.Features.Abstractions;

namespace Modules.Documents.Infrastructure.Storage;

public sealed class AzureBlobDocumentBinaryStore : IDocumentBinaryStore
{
    public const string DefaultContainerName = "credentialing-documents";
    private const string ProtectorPurpose = "MediSync.Documents.BinaryPayload.v1";

    private readonly BlobContainerClient _containerClient;
    private readonly IDataProtector _dataProtector;

    public AzureBlobDocumentBinaryStore(
        BlobServiceClient blobServiceClient,
        IDataProtectionProvider dataProtectionProvider)
    {
        _containerClient = blobServiceClient.GetBlobContainerClient(DefaultContainerName);
        _dataProtector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
    }

    public AzureBlobDocumentBinaryStore(
        BlobContainerClient containerClient,
        IDataProtectionProvider dataProtectionProvider)
    {
        _containerClient = containerClient;
        _dataProtector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
    }

    public async Task UploadEncryptedAsync(
        string blobPath,
        Stream plaintextStream,
        CancellationToken cancellationToken)
    {
        await _containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        using var plaintextBuffer = new MemoryStream();
        await plaintextStream.CopyToAsync(plaintextBuffer, cancellationToken);
        var protectedBytes = _dataProtector.Protect(plaintextBuffer.ToArray());

        var blobClient = _containerClient.GetBlobClient(blobPath);
        using var protectedStream = new MemoryStream(protectedBytes, writable: false);
        await blobClient.UploadAsync(protectedStream, overwrite: true, cancellationToken);
    }

    public async Task<byte[]> ReadDecryptedBytesAsync(
        string blobPath,
        CancellationToken cancellationToken)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        using var downloadBuffer = new MemoryStream();
        try
        {
            await blobClient.DownloadToAsync(downloadBuffer, cancellationToken);
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            throw new FileNotFoundException($"Encrypted document blob '{blobPath}' was not found.", blobPath, ex);
        }

        return _dataProtector.Unprotect(downloadBuffer.ToArray());
    }

    public async Task<Stream> OpenDecryptedReadAsync(
        string blobPath,
        CancellationToken cancellationToken)
    {
        var decryptedBytes = await ReadDecryptedBytesAsync(blobPath, cancellationToken);
        return new MemoryStream(decryptedBytes, writable: false);
    }
}

public sealed class InMemoryEncryptedDocumentBinaryStore(
    IDataProtectionProvider dataProtectionProvider) : IDocumentBinaryStore
{
    private const string ProtectorPurpose = "MediSync.Documents.BinaryPayload.v1";
    private readonly ConcurrentDictionary<string, byte[]> _encryptedStore = new(StringComparer.Ordinal);
    private readonly IDataProtector _dataProtector = dataProtectionProvider.CreateProtector(ProtectorPurpose);

    public async Task UploadEncryptedAsync(
        string blobPath,
        Stream plaintextStream,
        CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await plaintextStream.CopyToAsync(buffer, cancellationToken);
        _encryptedStore[blobPath] = _dataProtector.Protect(buffer.ToArray());
    }

    public Task<byte[]> ReadDecryptedBytesAsync(
        string blobPath,
        CancellationToken cancellationToken)
    {
        if (!_encryptedStore.TryGetValue(blobPath, out var protectedBytes))
        {
            throw new FileNotFoundException($"Encrypted document blob '{blobPath}' was not found.");
        }

        return Task.FromResult(_dataProtector.Unprotect(protectedBytes));
    }

    public async Task<Stream> OpenDecryptedReadAsync(
        string blobPath,
        CancellationToken cancellationToken)
    {
        var decryptedBytes = await ReadDecryptedBytesAsync(blobPath, cancellationToken);
        return new MemoryStream(decryptedBytes, writable: false);
    }
}
