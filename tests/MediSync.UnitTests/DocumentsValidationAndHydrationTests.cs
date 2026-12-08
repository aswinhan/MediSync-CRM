using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.ActivityAudit.PublicApi.Contracts;
using Modules.Common.Domain.Primitives;
using Modules.Common.Infrastructure.Time;
using Modules.Documents.Domain.Enums;
using Modules.Documents.Domain.Services;
using Modules.Documents.Features.Abstractions;
using Modules.Documents.Infrastructure.Persistence;
using Modules.Documents.Infrastructure.Services;
using Modules.Documents.Infrastructure.Storage;
using Modules.Documents.PublicApi.Contracts;
using NSubstitute;
using Xunit;

namespace MediSync.UnitTests;

public sealed class DocumentsValidationAndHydrationTests
{
    private static readonly byte[] SamplePdfBytes =
        Encoding.ASCII.GetBytes("%PDF-1.7\n%MediSync Credentialing Sample Packet\n%%EOF");

    [Fact]
    public async Task UploadPdfAsync_Should_Reject_Spoofed_NonPdf_Magic_Bytes()
    {
        var (service, _, _) = CreateDocumentsService();

        var fakeExeBytes = Encoding.ASCII.GetBytes("MZ\x90\x00ThisIsNotAPdfDocument");
        await using var spoofedStream = new MemoryStream(fakeExeBytes);

        var actor = new DocumentActorContext(
            Guid.NewGuid(),
            "specialist@medisync.local",
            "CvoSpecialist",
            "127.0.0.1",
            "corr-spoof");

        var result = await service.UploadPdfAsync(
            CredentialingEntityType.Practitioner,
            Guid.NewGuid(),
            UcDocumentTypeCode.LaraLicense,
            "license-01",
            new DateOnly(2028, 6, 30),
            "spoofed-payload.pdf",
            fakeExeBytes.Length,
            spoofedStream,
            actor,
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Documents.InvalidPdfSignature");
    }

    [Fact]
    public void ValidateFileMetadata_Should_Reject_NonPdf_Extensions_And_Files_Over_15Mb()
    {
        var extensionError = PdfValidationHelper.ValidateFileMetadata("malicious.exe", 1024);
        extensionError.Should().NotBeNull();
        extensionError!.Code.Should().Be("Documents.InvalidExtension");

        var tooLargeError = PdfValidationHelper.ValidateFileMetadata(
            "oversized.pdf",
            PdfValidationHelper.MaxPdfFileSizeBytes + 1);
        tooLargeError.Should().NotBeNull();
        tooLargeError!.Code.Should().Be("Documents.FileTooLarge");
    }

    [Fact]
    public async Task Upload_And_Hydrate_Should_Supersede_Prior_Versions_Encrypt_At_Rest_And_Base64_Encode_On_Demand()
    {
        var (service, dbContext, auditApi) = CreateDocumentsService();
        var practitionerId = Guid.NewGuid();
        var actor = new DocumentActorContext(
            Guid.NewGuid(),
            "aswin@medisync.local",
            "SuperAdmin",
            "10.0.0.10",
            "corr-doc-1");

        await using var firstStream = new MemoryStream(SamplePdfBytes);
        var firstUpload = await service.UploadPdfAsync(
            CredentialingEntityType.Practitioner,
            practitionerId,
            UcDocumentTypeCode.LaraLicense,
            "card-0",
            new DateOnly(2028, 12, 31),
            "lara-v1.pdf",
            SamplePdfBytes.Length,
            firstStream,
            actor,
            CancellationToken.None);

        firstUpload.IsSuccess.Should().BeTrue();

        var secondPdfBytes = Encoding.ASCII.GetBytes("%PDF-1.7\n%Updated License v2\n%%EOF");
        await using var secondStream = new MemoryStream(secondPdfBytes);
        var secondUpload = await service.UploadPdfAsync(
            CredentialingEntityType.Practitioner,
            practitionerId,
            UcDocumentTypeCode.LaraLicense,
            "card-0",
            new DateOnly(2027, 6, 15),
            "lara-v2.pdf",
            secondPdfBytes.Length,
            secondStream,
            actor,
            CancellationToken.None);

        secondUpload.IsSuccess.Should().BeTrue();

        var firstEntity = await dbContext.CredentialingDocuments
            .IgnoreQueryFilters()
            .SingleAsync(item => item.Id == firstUpload.Value.DocumentId);

        firstEntity.IsSuperseded.Should().BeTrue();
        firstEntity.SupersededById.Should().Be(secondUpload.Value.DocumentId);

        // Lightweight entity query excludes superseded rows and carries no Base64 bytes
        var entityRefs = await service.GetDocumentsByEntityAsync(
            CredentialingEntityType.Practitioner,
            practitionerId,
            CancellationToken.None);
        entityRefs.Value.Should().ContainSingle();
        entityRefs.Value[0].DocumentId.Should().Be(secondUpload.Value.DocumentId);

        // On-demand Base64 hydration decrypts the active blob cleanly
        var hydratedResult = await service.GetHydratedBase64DocumentsAsync(
            CredentialingEntityType.Practitioner,
            practitionerId,
            CancellationToken.None);

        hydratedResult.IsSuccess.Should().BeTrue();
        hydratedResult.Value.Should().ContainSingle();
        hydratedResult.Value[0].UcDocumentTypeApiName.Should().Be("LARA License");
        hydratedResult.Value[0].RawBytesLength.Should().Be(secondPdfBytes.LongLength);
        Convert.FromBase64String(hydratedResult.Value[0].Base64VersionData)
            .Should()
            .Equal(secondPdfBytes);

        // Nearest expiration date returns earliest active non-superseded date
        var nearestResult = await service.GetNearestExpirationDateAsync(
            CredentialingEntityType.Practitioner,
            practitionerId,
            CancellationToken.None);
        nearestResult.Value.Should().Be(new DateOnly(2027, 6, 15));

        await auditApi.Received().RecordEventAsync(
            Arg.Is<RecordAuditEventRequest>(request =>
                request.Action == AuditActionCode.DocumentReplaced),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void All_19_UcDocumentTypes_Should_Map_To_Clean_Mdhhs_ApiNames()
    {
        var allValues = Enum.GetValues<UcDocumentType>();
        allValues.Should().HaveCount(19);

        foreach (var documentType in allValues)
        {
            documentType.ToSalesforceApiName().Should().NotBeNullOrWhiteSpace();
        }

        UcDocumentType.WorkersCompensation.ToSalesforceApiName().Should().Be("Workers' Compensation");
        UcDocumentType.CyberLiabilityIfApplicable.ToSalesforceApiName().Should().Be("Cyber Liability (If Applicable)");
    }

    private static (
        DocumentsWorkflowAndApiService Service,
        DocumentsDbContext DbContext,
        IAuditModuleApi AuditApi) CreateDocumentsService()
    {
        var dbOptions = new DbContextOptionsBuilder<DocumentsDbContext>()
            .UseInMemoryDatabase($"documents-unit-{Guid.NewGuid():N}")
            .Options;

        var dbContext = new DocumentsDbContext(dbOptions);
        var dataProtectionProvider = new EphemeralDataProtectionProvider();
        var binaryStore = new InMemoryEncryptedDocumentBinaryStore(dataProtectionProvider);

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi
            .RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));

        var hostEnvironment = Substitute.For<IHostEnvironment>();
        hostEnvironment.EnvironmentName.Returns("Development");

        var service = new DocumentsWorkflowAndApiService(
            dbContext,
            binaryStore,
            auditApi,
            new SystemDateTimeProvider(),
            hostEnvironment);

        return (service, dbContext, auditApi);
    }
}
