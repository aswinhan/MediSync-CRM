using System.Text;
using FluentAssertions;
using FluentValidation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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
using Modules.Documents.PublicApi.Abstractions;
using Modules.Documents.PublicApi.Contracts;
using Modules.Organization.Domain.Entities;
using Modules.Organization.Domain.Enums;
using Modules.Organization.Domain.ValueObjects;
using Modules.Organization.Features.Validation;
using Modules.Organization.Infrastructure.Persistence;
using Modules.Organization.Infrastructure.Security;
using Modules.Organization.Infrastructure.Services;
using Modules.Organization.PublicApi.Abstractions;
using Modules.Organization.PublicApi.Contracts;
using Modules.Practitioner.Domain.Entities;
using Modules.Practitioner.Domain.Enums;
using Modules.Practitioner.Domain.ValueObjects;
using Modules.Practitioner.Features.Validation;
using Modules.Practitioner.Infrastructure.Persistence;
using Modules.Practitioner.Infrastructure.Security;
using Modules.Practitioner.Infrastructure.Services;
using Modules.Practitioner.PublicApi.Abstractions;
using Modules.Practitioner.PublicApi.Contracts;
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

    [Fact]
    public async Task ReplaceDocumentAsync_Should_Supersede_Prior_Version_And_Transition_Published_Practitioner_To_AmendmentDraft()
    {
        var (service, dbContext, auditApi, practitionerDb, _) = CreateDocumentsServiceWithRealOwners();
        var practitionerId = Guid.NewGuid();
        var actor = new DocumentActorContext(
            Guid.NewGuid(),
            "aswin@medisync.local",
            "SuperAdmin",
            "10.0.0.10",
            "corr-replace-prac");

        await using var v1Stream = new MemoryStream(SamplePdfBytes);
        var uploadResult = await service.UploadPdfAsync(
            CredentialingEntityType.Practitioner,
            practitionerId,
            UcDocumentTypeCode.LaraLicense,
            "card-0",
            new DateOnly(2026, 12, 20),
            "lara-old.pdf",
            SamplePdfBytes.Length,
            v1Stream,
            actor,
            CancellationToken.None);

        uploadResult.IsSuccess.Should().BeTrue();
        var priorDocId = uploadResult.Value.DocumentId;

        var docModel = new PractitionerProfileDocument
        {
            PractitionerIdentity = new PractitionerIdentitySection
            {
                FirstName = "Ebony",
                LastName = "Reynolds",
                IndividualNpi = "1234567890",
            },
            LicensesAndCertifications =
            [
                new LicenseCertificationItem
                {
                    LicenseCertificationType = LicenseCertificationType.License,
                    LaraLicenseType = "Social Worker",
                    ExpirationDate = new DateOnly(2026, 12, 20),
                    Status = "Active",
                    DocumentRef = new PractitionerDocumentReference
                    {
                        DocumentId = priorDocId,
                        FileName = "lara-old.pdf",
                        ExpirationDate = new DateOnly(2026, 12, 20),
                        Status = "Active",
                    },
                },
            ],
        };

        var practitionerEntity = PractitionerProfileEntity.CreateDraft(
            practitionerId,
            docModel,
            "enc-tax",
            "2043",
            "hash-tax");
        practitionerEntity.MarkCompleted();
        practitionerEntity.ApplySyncOutcome(PractitionerSyncStatus.Synced, "a20BZ000001PRAC", docModel);
        practitionerDb.PractitionerProfiles.Add(practitionerEntity);
        await practitionerDb.SaveChangesAsync();

        var v2Bytes = Encoding.ASCII.GetBytes("%PDF-1.7\n%Renewed LARA License 2029\n%%EOF");
        await using var v2Stream = new MemoryStream(v2Bytes);
        var replaceResult = await service.ReplaceDocumentAsync(
            priorDocId,
            new DateOnly(2029, 6, 30),
            DocumentStatusCode.Active,
            "lara-renewed-2029.pdf",
            v2Bytes.Length,
            v2Stream,
            actor,
            CancellationToken.None);

        replaceResult.IsSuccess.Should().BeTrue();
        replaceResult.Value.FileName.Should().Be("lara-renewed-2029.pdf");
        replaceResult.Value.ExpirationDate.Should().Be(new DateOnly(2029, 6, 30));
        replaceResult.Value.SyncStatus.Should().Be(DocumentSyncStatusCode.PendingSync);
        replaceResult.Value.DocumentCategory.Should().Be(DocumentCategoryCode.CvoApplication);
        replaceResult.Value.UploadedByUserId.Should().Be(actor.ActorUserId);
        replaceResult.Value.UploadedByEmail.Should().Be(actor.ActorEmail);

        var oldDoc = await dbContext.CredentialingDocuments
            .IgnoreQueryFilters()
            .SingleAsync(d => d.Id == priorDocId);
        oldDoc.IsSuperseded.Should().BeTrue();
        oldDoc.SupersededById.Should().Be(replaceResult.Value.DocumentId);
        oldDoc.SyncStatus.Should().Be(DocumentSyncStatus.Superseded);

        var reloadedPractitioner = await practitionerDb.PractitionerProfiles
            .SingleAsync(p => p.Id == practitionerId);
        reloadedPractitioner.ProfileStatus.Should().Be(PractitionerProfileStatus.AmendmentDraft);
        reloadedPractitioner.NearestDocumentExpiryUtc.Should().Be(new DateOnly(2029, 6, 30));
        reloadedPractitioner.ProfileDocument.LicensesAndCertifications[0].DocumentRef!.DocumentId
            .Should().Be(replaceResult.Value.DocumentId);
        reloadedPractitioner.ProfileDocument.LicensesAndCertifications[0].DocumentRef!.FileName
            .Should().Be("lara-renewed-2029.pdf");
        reloadedPractitioner.LastPublishedSnapshot.Should().NotBeNull();

        await auditApi.Received().RecordEventAsync(
            Arg.Is<RecordAuditEventRequest>(r =>
                r.Action == AuditActionCode.DocumentReplaced &&
                r.EntityId == practitionerId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReplaceDocumentAsync_Should_Transition_Published_Organization_To_AmendmentDraft()
    {
        var (service, _, _, _, orgDb) = CreateDocumentsServiceWithRealOwners();
        var orgId = Guid.NewGuid();
        var actor = new DocumentActorContext(
            Guid.NewGuid(),
            "aswin@medisync.local",
            "SuperAdmin",
            "10.0.0.10",
            "corr-replace-org");

        await using var v1Stream = new MemoryStream(SamplePdfBytes);
        var uploadResult = await service.UploadPdfAsync(
            CredentialingEntityType.Organization,
            orgId,
            UcDocumentTypeCode.W9,
            null,
            new DateOnly(2027, 1, 15),
            "org-w9-v1.pdf",
            SamplePdfBytes.Length,
            v1Stream,
            actor,
            CancellationToken.None);

        uploadResult.IsSuccess.Should().BeTrue();
        var priorDocId = uploadResult.Value.DocumentId;

        var orgDoc = new OrganizationProfileDocument
        {
            OrganizationDetails = new OrganizationDetailsSection
            {
                LegalOrganizationName = "Great Lakes Behavioral Network",
            },
            OrganizationDocuments = new OrganizationDocumentsSection
            {
                W9 = new OrganizationDocumentSlot
                {
                    ExpirationDate = new DateOnly(2027, 1, 15),
                    Status = "Active",
                    DocumentRef = new OrganizationDocumentReference
                    {
                        DocumentId = priorDocId,
                        FileName = "org-w9-v1.pdf",
                        ExpirationDate = new DateOnly(2027, 1, 15),
                        Status = "Active",
                    },
                },
            },
        };

        var orgEntity = OrganizationProfileEntity.CreateDraft(
            orgId,
            orgDoc,
            "enc-ein",
            "0987",
            "hash-ein");
        orgEntity.MarkCompleted();
        orgEntity.ApplySyncOutcome(OrganizationSyncStatus.Synced, "001BZ000001ORG", orgDoc);
        orgDb.OrganizationProfiles.Add(orgEntity);
        await orgDb.SaveChangesAsync();

        var v2Bytes = Encoding.ASCII.GetBytes("%PDF-1.7\n%Renewed IRS Form W-9\n%%EOF");
        await using var v2Stream = new MemoryStream(v2Bytes);
        var replaceResult = await service.ReplaceDocumentAsync(
            priorDocId,
            new DateOnly(2029, 12, 31),
            DocumentStatusCode.Active,
            "org-w9-2029.pdf",
            v2Bytes.Length,
            v2Stream,
            actor,
            CancellationToken.None);

        replaceResult.IsSuccess.Should().BeTrue();

        var reloadedOrg = await orgDb.OrganizationProfiles.SingleAsync(o => o.Id == orgId);
        reloadedOrg.ProfileStatus.Should().Be(OrganizationProfileStatus.AmendmentDraft);
        reloadedOrg.NearestDocumentExpiryUtc.Should().Be(new DateOnly(2029, 12, 31));
        reloadedOrg.ProfileDocument.OrganizationDocuments.W9.DocumentRef!.DocumentId
            .Should().Be(replaceResult.Value.DocumentId);
        reloadedOrg.ProfileDocument.OrganizationDocuments.W9.DocumentRef!.FileName
            .Should().Be("org-w9-2029.pdf");
    }

    [Fact]
    public async Task Vault_Summary_Query_MarkSynced_And_Archive_Should_Work_EndToEnd()
    {
        var (service, _, auditApi, practitionerDb, _) = CreateDocumentsServiceWithRealOwners();
        var practitionerId = Guid.NewGuid();

        var pracDoc = new PractitionerProfileDocument
        {
            PractitionerIdentity = new PractitionerIdentitySection
            {
                FirstName = "Marcus",
                LastName = "Holloway",
            },
        };
        practitionerDb.PractitionerProfiles.Add(
            PractitionerProfileEntity.CreateDraft(practitionerId, pracDoc, "e", "1234", "h"));
        await practitionerDb.SaveChangesAsync();

        var actor = new DocumentActorContext(
            Guid.NewGuid(),
            "specialist@medisync.local",
            "CvoSpecialist",
            "127.0.0.1",
            "corr-vault");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        await using var stream1 = new MemoryStream(SamplePdfBytes);
        var psvUpload = await service.UploadPdfAsync(
            CredentialingEntityType.Practitioner,
            practitionerId,
            UcDocumentTypeCode.SamGovCheck,
            null,
            today.AddDays(15),
            "sam-gov-check.pdf",
            SamplePdfBytes.Length,
            stream1,
            actor,
            CancellationToken.None);

        await using var stream2 = new MemoryStream(SamplePdfBytes);
        var cvoUpload = await service.UploadPdfAsync(
            CredentialingEntityType.Practitioner,
            practitionerId,
            UcDocumentTypeCode.CertificateOfLiability,
            null,
            today.AddDays(75),
            "coi-2027.pdf",
            SamplePdfBytes.Length,
            stream2,
            actor,
            CancellationToken.None);

        var syncMap = new Dictionary<Guid, string>
        {
            [psvUpload.Value.DocumentId] = "068BZ000001SAMV",
        };
        var markSyncedResult = await service.MarkDocumentsSyncedAsync(syncMap, CancellationToken.None);
        markSyncedResult.IsSuccess.Should().BeTrue();

        var summaryResult = await service.GetVaultSummaryAsync(CancellationToken.None);
        summaryResult.IsSuccess.Should().BeTrue();
        summaryResult.Value.TotalActivePdfs.Should().Be(2);
        summaryResult.Value.ExpiringWithin30Days.Should().Be(1);
        summaryResult.Value.ExpiringIn60To90Days.Should().Be(1);
        summaryResult.Value.ExpiredCount.Should().Be(0);

        var vaultQuery = await service.GetVaultDocumentsAsync(
            new DocumentsVaultQuery(
                Search: "Holloway",
                DocumentCategory: "PsvVerification",
                SyncStatus: "Synced",
                Page: 1,
                PageSize: 10),
            CancellationToken.None);

        vaultQuery.IsSuccess.Should().BeTrue();
        vaultQuery.Value.TotalCount.Should().Be(1);
        vaultQuery.Value.Items.Single().OwnerDisplayName.Should().Be("Marcus Holloway");
        vaultQuery.Value.Items.Single().SalesforceContentVersionId.Should().Be("068BZ000001SAMV");

        var blankReasonArchive = await service.ArchiveDocumentAsync(
            cvoUpload.Value.DocumentId,
            new ArchiveDocumentRequest("   "),
            actor,
            CancellationToken.None);
        blankReasonArchive.IsFailure.Should().BeTrue();
        blankReasonArchive.Error.Code.Should().Be("Documents.ArchiveReasonRequired");

        var validArchive = await service.ArchiveDocumentAsync(
            cvoUpload.Value.DocumentId,
            new ArchiveDocumentRequest("Duplicate upload removed by CVO admin"),
            actor,
            CancellationToken.None);
        validArchive.IsSuccess.Should().BeTrue();

        await auditApi.Received(1).RecordEventAsync(
            Arg.Is<RecordAuditEventRequest>(r => r.Action == AuditActionCode.DocumentArchived),
            Arg.Any<CancellationToken>());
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

        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi
            .GetDisplayNamesByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>()));
        practitionerApi
            .SyncReplacedDocumentAsync(
                Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(),
                Arg.Any<string>(), Arg.Any<DateOnly?>(), Arg.Any<string>(), Arg.Any<DateOnly?>(),
                Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var orgApi = Substitute.For<IOrganizationModuleApi>();
        orgApi
            .GetDisplayNamesByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>()));
        orgApi
            .SyncReplacedDocumentAsync(
                Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(),
                Arg.Any<string>(), Arg.Any<DateOnly?>(), Arg.Any<string>(), Arg.Any<DateOnly?>(),
                Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var hostEnvironment = Substitute.For<IHostEnvironment>();
        hostEnvironment.EnvironmentName.Returns("Development");

        var service = new DocumentsWorkflowAndApiService(
            dbContext,
            binaryStore,
            auditApi,
            practitionerApi,
            orgApi,
            new SystemDateTimeProvider(),
            hostEnvironment);

        return (service, dbContext, auditApi);
    }

    private static (
        DocumentsWorkflowAndApiService Service,
        DocumentsDbContext DbContext,
        IAuditModuleApi AuditApi,
        PractitionerDbContext PractitionerDb,
        OrganizationDbContext OrganizationDb) CreateDocumentsServiceWithRealOwners()
    {
        var docsDb = new DocumentsDbContext(new DbContextOptionsBuilder<DocumentsDbContext>()
            .UseInMemoryDatabase($"documents-unit-real-{Guid.NewGuid():N}")
            .Options);
        var pracDb = new PractitionerDbContext(new DbContextOptionsBuilder<PractitionerDbContext>()
            .UseInMemoryDatabase($"prac-unit-real-{Guid.NewGuid():N}")
            .Options);
        var orgDb = new OrganizationDbContext(new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase($"org-unit-real-{Guid.NewGuid():N}")
            .Options);

        var dataProtectionProvider = new EphemeralDataProtectionProvider();
        var binaryStore = new InMemoryEncryptedDocumentBinaryStore(dataProtectionProvider);

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi
            .RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));

        var dummyDocsApi = Substitute.For<IDocumentsModuleApi>();
        var dateProvider = new SystemDateTimeProvider();
        var emptyConfig = new ConfigurationBuilder().Build();

        var practitionerApi = new PractitionerWorkflowAndApiService(
            pracDb,
            new TaxIdProtector(dataProtectionProvider, emptyConfig),
            auditApi,
            dummyDocsApi,
            dateProvider,
            Substitute.For<IValidator<PatchPractitionerDraftRequest>>(),
            Substitute.For<IValidator<PractitionerDocumentDto>>());

        var organizationApi = new OrganizationWorkflowAndApiService(
            orgDb,
            new OrganizationTaxIdProtector(dataProtectionProvider, emptyConfig),
            auditApi,
            dummyDocsApi,
            dateProvider,
            Substitute.For<IValidator<PatchOrganizationDraftRequest>>(),
            Substitute.For<IValidator<OrganizationDocumentDto>>());

        var hostEnvironment = Substitute.For<IHostEnvironment>();
        hostEnvironment.EnvironmentName.Returns("Development");

        var service = new DocumentsWorkflowAndApiService(
            docsDb,
            binaryStore,
            auditApi,
            practitionerApi,
            organizationApi,
            dateProvider,
            hostEnvironment);

        return (service, docsDb, auditApi, pracDb, orgDb);
    }
}
