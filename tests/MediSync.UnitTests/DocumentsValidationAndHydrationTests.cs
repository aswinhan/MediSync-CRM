namespace MediSync.UnitTests;

[TestClass]
public sealed class DocumentsValidationAndHydrationTests
{
    private static readonly byte[] SamplePdfBytes =
        Encoding.ASCII.GetBytes("%PDF-1.7\n%MediSync Credentialing Sample Packet\n%%EOF");

    [TestMethod]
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

    [TestMethod]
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

    [TestMethod]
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
        hydratedResult.Value[0].UcDocumentTypeApiName.Should().Be("License");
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

    [TestMethod]
    public void All_UcDocumentTypes_Should_Map_To_Clean_Mdhhs_ApiNames()
    {
        var allValues = Enum.GetValues<UcDocumentType>();
        allValues.Should().HaveCount(21);

        foreach (var documentType in allValues)
        {
            documentType.ToSalesforceApiName().Should().NotBeNullOrWhiteSpace();
        }

        UcDocumentType.WorkersCompensation.ToSalesforceApiName().Should().Be("Workers' Compensation");
        UcDocumentType.CyberLiabilityIfApplicable.ToSalesforceApiName().Should().Be("Cyber Liability (if applicable)");
        UcDocumentType.McbapVerification.ToSalesforceApiName().Should().Be("MCBAP Verification");
        UcDocumentType.Certification.ToSalesforceApiName().Should().Be("Certification");
        UcDocumentType.NursingCertification.ToSalesforceApiName().Should().Be("Nursing");
        UcDocumentType.IchatBackgroundCheck.ToSalesforceApiName().Should().Be("Criminal Background Check");
        UcDocumentType.LaraLicense.ToSalesforceApiName().Should().Be("License");

        UcDocumentTypeExtensions.TryParseMappingKey("IchatBackgroundCheck", out var parsedByEnum).Should().BeTrue();
        parsedByEnum.Should().Be(UcDocumentType.IchatBackgroundCheck);

        UcDocumentTypeExtensions.TryParseMappingKey("Criminal Background Check", out var parsedByExactApiName).Should().BeTrue();
        parsedByExactApiName.Should().Be(UcDocumentType.IchatBackgroundCheck);

        UcDocumentTypeExtensions.TryParseMappingKey("Ichat Background Check", out var parsedByApiName).Should().BeTrue();
        parsedByApiName.Should().Be(UcDocumentType.IchatBackgroundCheck);

        UcDocumentTypeExtensions.TryParseMappingKey("PsvVerification:ICHAT Background Check", out var parsedByCategoryPrefixed).Should().BeTrue();
        parsedByCategoryPrefixed.Should().Be(UcDocumentType.IchatBackgroundCheck);

        UcDocumentTypeExtensions.TryParseMappingKey("LARA License Verification", out var parsedByLaraPsv).Should().BeTrue();
        parsedByLaraPsv.Should().Be(UcDocumentType.LaraLicense);
    }

    [TestMethod]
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
        replaceResult.Value.FileName.Should().Be("a20BZ000001PRAC_LARA_License.pdf");
        replaceResult.Value.FileSizeBytes.Should().Be(v2Bytes.Length);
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
            .Should().Be("a20BZ000001PRAC_LARA_License.pdf");
        reloadedPractitioner.ProfileDocument.LicensesAndCertifications[0].DocumentRef!.SizeBytes
            .Should().Be(v2Bytes.Length);
        reloadedPractitioner.LastPublishedSnapshot.Should().NotBeNull();

        await auditApi.Received().RecordEventAsync(
            Arg.Is<RecordAuditEventRequest>(r =>
                r.Action == AuditActionCode.DocumentReplaced &&
                r.EntityId == practitionerId),
            Arg.Any<CancellationToken>());
    }

    [TestMethod]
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
            .Should().Be("001BZ000001ORG_W9.pdf");
        reloadedOrg.ProfileDocument.OrganizationDocuments.W9.DocumentRef!.SizeBytes
            .Should().Be(v2Bytes.Length);
    }

    [TestMethod]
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

    [TestMethod]
    public async Task UploadPdfAsync_Should_Apply_Standardized_Naming_With_SalesforceProfileId_And_Fallback_To_InternalId()
    {
        var (service, _, _, practitionerDb, _) = CreateDocumentsServiceWithRealOwners();
        var linkedPractitionerId = Guid.NewGuid();
        var unlinkedPractitionerId = Guid.NewGuid();
        var actor = new DocumentActorContext(
            Guid.NewGuid(),
            "aswin@medisync.local",
            "CredentialingSpecialist",
            "10.0.0.10",
            "corr-naming");

        var linkedDocModel = new PractitionerProfileDocument
        {
            SubmissionDetails = new SubmissionDetailsSection
            {
                SalesforceProfileId = "a20cs00000MftThAAJ",
            },
            PractitionerIdentity = new PractitionerIdentitySection
            {
                FirstName = "Ebony",
                LastName = "Reynolds",
            },
        };
        var linkedEntity = PractitionerProfileEntity.CreateDraft(
            linkedPractitionerId,
            linkedDocModel,
            "enc-tax",
            "2043",
            "hash-tax");
        practitionerDb.PractitionerProfiles.Add(linkedEntity);
        await practitionerDb.SaveChangesAsync();

        // 1. Linked Salesforce Profile ID + custom license slot name
        await using (var stream = new MemoryStream(SamplePdfBytes))
        {
            var licenseUpload = await service.UploadPdfAsync(
                CredentialingEntityType.Practitioner,
                linkedPractitionerId,
                UcDocumentTypeCode.LaraLicense,
                "license-1",
                new DateOnly(2028, 12, 31),
                "My Scanned License (2026).pdf",
                SamplePdfBytes.Length,
                stream,
                actor,
                CancellationToken.None,
                DocumentCategoryCode.CvoApplication,
                documentSlotName: "License Social Worker");

            licenseUpload.IsSuccess.Should().BeTrue();
            licenseUpload.Value.FileName.Should().Be("a20cs00000MftThAAJ_License_Social_Worker.pdf");
            licenseUpload.Value.FileSizeBytes.Should().Be(SamplePdfBytes.Length);
        }

        // 2. Linked Salesforce Profile ID + canonical UC document type
        await using (var stream = new MemoryStream(SamplePdfBytes))
        {
            var workHistoryUpload = await service.UploadPdfAsync(
                CredentialingEntityType.Practitioner,
                linkedPractitionerId,
                UcDocumentTypeCode.FiveYearWorkHistory,
                "five-year-work-history",
                null,
                "resume_final_v3.pdf",
                SamplePdfBytes.Length,
                stream,
                actor,
                CancellationToken.None,
                DocumentCategoryCode.CvoApplication);

            workHistoryUpload.IsSuccess.Should().BeTrue();
            workHistoryUpload.Value.FileName.Should().Be("a20cs00000MftThAAJ_Five_Year_Work_History.pdf");
        }

        // 3. Hydrated Base64 documents use standardized filename for both Title and PathOnClient
        var hydrated = await service.GetHydratedBase64DocumentsAsync(
            CredentialingEntityType.Practitioner,
            linkedPractitionerId,
            CancellationToken.None);
        hydrated.IsSuccess.Should().BeTrue();
        hydrated.Value.Should().HaveCount(2);
        hydrated.Value.Should().Contain(item =>
            item.Title == "a20cs00000MftThAAJ_License_Social_Worker.pdf" &&
            item.PathOnClient == "a20cs00000MftThAAJ_License_Social_Worker.pdf");
        hydrated.Value.Should().Contain(item =>
            item.Title == "a20cs00000MftThAAJ_Five_Year_Work_History.pdf" &&
            item.PathOnClient == "a20cs00000MftThAAJ_Five_Year_Work_History.pdf");

        // 4. Unlinked profile falls back to internal profile GUID
        await using (var stream = new MemoryStream(SamplePdfBytes))
        {
            var fallbackUpload = await service.UploadPdfAsync(
                CredentialingEntityType.Practitioner,
                unlinkedPractitionerId,
                UcDocumentTypeCode.McbapVerification,
                "psv-mcbap",
                null,
                "mcbap_lookup.pdf",
                SamplePdfBytes.Length,
                stream,
                actor,
                CancellationToken.None,
                DocumentCategoryCode.PsvVerification);

            fallbackUpload.IsSuccess.Should().BeTrue();
            fallbackUpload.Value.FileName.Should().Be($"{unlinkedPractitionerId:D}_MCBAP_Verification.pdf");
        }
    }

    [TestMethod]
    public async Task UploadPdfAsync_Should_Allow_Reusing_Same_Source_Pdf_Across_Multiple_Psv_Slots()
    {
        var (service, _, _, practitionerDb, _) = CreateDocumentsServiceWithRealOwners();
        var practitionerId = Guid.NewGuid();
        var actor = new DocumentActorContext(
            Guid.NewGuid(),
            "aswin@medisync.local",
            "CredentialingSpecialist",
            "10.0.0.10",
            "corr-multislot");

        var docModel = new PractitionerProfileDocument
        {
            SubmissionDetails = new SubmissionDetailsSection
            {
                SalesforceProfileId = "a20cs00000MftThAAJ",
            },
            PractitionerIdentity = new PractitionerIdentitySection
            {
                FirstName = "Ebony",
                LastName = "Reynolds",
            },
        };
        practitionerDb.PractitionerProfiles.Add(PractitionerProfileEntity.CreateDraft(
            practitionerId, docModel, "enc-tax", "2043", "hash-tax"));
        await practitionerDb.SaveChangesAsync();

        var sharedArgusBytes = Encoding.ASCII.GetBytes("%PDF-1.7\n%Argus-Search 50-State Criminal Report\n%%EOF");

        await using var s1 = new MemoryStream(sharedArgusBytes);
        var ichat = await service.UploadPdfAsync(
            CredentialingEntityType.Practitioner,
            practitionerId,
            UcDocumentTypeCode.IchatBackgroundCheck,
            "psv-ichat",
            null,
            "Argus-Search-50-State-Criminal.pdf",
            sharedArgusBytes.Length,
            s1,
            actor,
            CancellationToken.None,
            DocumentCategoryCode.PsvVerification);

        await using var s2 = new MemoryStream(sharedArgusBytes);
        var miPsor = await service.UploadPdfAsync(
            CredentialingEntityType.Practitioner,
            practitionerId,
            UcDocumentTypeCode.MiPublicSexOffenderRegistryCheck,
            "psv-miPsorCheck",
            null,
            "Argus-Search-50-State-Criminal.pdf",
            sharedArgusBytes.Length,
            s2,
            actor,
            CancellationToken.None,
            DocumentCategoryCode.PsvVerification);

        await using var s3 = new MemoryStream(sharedArgusBytes);
        var natPsor = await service.UploadPdfAsync(
            CredentialingEntityType.Practitioner,
            practitionerId,
            UcDocumentTypeCode.NationalSexOffenderRegistryCheck,
            "psv-nationalPsorCheck",
            null,
            "Argus-Search-50-State-Criminal.pdf",
            sharedArgusBytes.Length,
            s3,
            actor,
            CancellationToken.None,
            DocumentCategoryCode.PsvVerification);

        ichat.IsSuccess.Should().BeTrue();
        miPsor.IsSuccess.Should().BeTrue();
        natPsor.IsSuccess.Should().BeTrue();

        ichat.Value.FileName.Should().Be("a20cs00000MftThAAJ_Ichat_Background_Check.pdf");
        miPsor.Value.FileName.Should().Be("a20cs00000MftThAAJ_MI_Public_Sex_Offender_Registry_Check.pdf");
        natPsor.Value.FileName.Should().Be("a20cs00000MftThAAJ_National_Sex_Offender_Registry_Check.pdf");

        // All 3 share the same SHA-256 hash but remain distinct, active, non-superseded documents
        ichat.Value.Sha256Hash.Should().Be(miPsor.Value.Sha256Hash).And.Be(natPsor.Value.Sha256Hash);
        ichat.Value.DocumentId.Should().NotBe(miPsor.Value.DocumentId).And.NotBe(natPsor.Value.DocumentId);

        var activeDocs = await service.GetDocumentsByEntityAsync(
            CredentialingEntityType.Practitioner,
            practitionerId,
            CancellationToken.None);
        activeDocs.IsSuccess.Should().BeTrue();
        activeDocs.Value.Should().HaveCount(3);
        activeDocs.Value.Should().OnlyContain(doc => !doc.IsSuperseded && doc.FileSizeBytes == sharedArgusBytes.Length);
    }

    [TestMethod]
    public async Task PractitionerGetById_Should_Hydrate_FileSizeBytes_For_Reloaded_Documents()
    {
        var pracDb = new PractitionerDbContext(new DbContextOptionsBuilder<PractitionerDbContext>()
            .UseInMemoryDatabase($"prac-filesize-{Guid.NewGuid():N}")
            .Options);
        var dataProtectionProvider = new EphemeralDataProtectionProvider();
        var auditApi = Substitute.For<IAuditModuleApi>();
        var docsApi = Substitute.For<IDocumentsModuleApi>();

        var practitionerId = Guid.NewGuid();
        var licenseDocId = Guid.NewGuid();
        var psvDocId = Guid.NewGuid();

        docsApi.GetDocumentsByEntityAsync(CredentialingEntityType.Practitioner, practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<DocumentReferenceDto>>(
            [
                new DocumentReferenceDto(
                    licenseDocId,
                    CredentialingEntityType.Practitioner,
                    practitionerId,
                    "license-1",
                    UcDocumentTypeCode.LaraLicense,
                    "LARA License",
                    "a20cs00000MftThAAJ_License_Social_Worker.pdf",
                    148200,
                    new string('a', 64),
                    new DateOnly(2028, 12, 31),
                    DocumentStatusCode.Active,
                    false,
                    null,
                    DateTime.UtcNow),
                new DocumentReferenceDto(
                    psvDocId,
                    CredentialingEntityType.Practitioner,
                    practitionerId,
                    "psv-ichat",
                    UcDocumentTypeCode.IchatBackgroundCheck,
                    "Ichat Background Check",
                    "a20cs00000MftThAAJ_Ichat_Background_Check.pdf",
                    291540,
                    new string('b', 64),
                    null,
                    DocumentStatusCode.Active,
                    false,
                    null,
                    DateTime.UtcNow,
                    DocumentCategoryCode.PsvVerification),
            ]));

        // Simulate legacy/existing persisted profile whose DocumentRef had SizeBytes = null
        var docModel = new PractitionerProfileDocument
        {
            PractitionerIdentity = new PractitionerIdentitySection { FirstName = "Ebony", LastName = "Reynolds" },
            LicensesAndCertifications =
            [
                new LicenseCertificationItem
                {
                    LicenseCertificationType = LicenseCertificationType.License,
                    LaraLicenseType = "Social Worker",
                    DocumentRef = new PractitionerDocumentReference
                    {
                        DocumentId = licenseDocId,
                        FileName = "a20cs00000MftThAAJ_License_Social_Worker.pdf",
                        SizeBytes = null,
                    },
                },
            ],
            PsvDetails = new PsvDetailsSection
            {
                IchatBackgroundCheck = true,
                IchatDocumentRef = new PractitionerDocumentReference
                {
                    DocumentId = psvDocId,
                    FileName = "a20cs00000MftThAAJ_Ichat_Background_Check.pdf",
                    SizeBytes = null,
                },
            },
        };
        pracDb.PractitionerProfiles.Add(PractitionerProfileEntity.CreateDraft(
            practitionerId, docModel, "enc-tax", "2043", "hash-tax"));
        await pracDb.SaveChangesAsync();

        var service = new PractitionerWorkflowAndApiService(
            pracDb,
            new TaxIdProtector(dataProtectionProvider, new ConfigurationBuilder().Build()),
            auditApi,
            docsApi,
            new SystemDateTimeProvider(),
            new PatchPractitionerDraftValidator(),
            new CompletePractitionerValidator());

        var detail = await service.GetByIdAsync(practitionerId, CancellationToken.None);
        detail.IsSuccess.Should().BeTrue();
        detail.Value.ProfileDocument.LicensesAndCertifications[0].DocumentRef!.SizeBytes.Should().Be(148200);
        detail.Value.ProfileDocument.LicensesAndCertifications[0].DocumentRef!.FileSizeBytes.Should().Be(148200);
        detail.Value.ProfileDocument.PsvDetails.IchatDocumentRef!.SizeBytes.Should().Be(291540);
        detail.Value.ProfileDocument.PsvDetails.IchatDocumentRef!.FileSizeBytes.Should().Be(291540);
    }

    [TestMethod]
    public async Task GetHydratedBase64DocumentsAsync_Should_Flag_Missing_Blobs_Gracefully_With_Type_And_FileName()
    {
        var dbOptions = new DbContextOptionsBuilder<DocumentsDbContext>()
            .UseInMemoryDatabase($"docs-missing-blob-{Guid.NewGuid():N}")
            .Options;
        var dbContext = new DocumentsDbContext(dbOptions);
        var binaryStore = Substitute.For<IDocumentBinaryStore>();
        var auditApi = Substitute.For<IAuditModuleApi>();
        var pracApi = Substitute.For<IPractitionerModuleApi>();
        var orgApi = Substitute.For<IOrganizationModuleApi>();
        var hostEnv = Substitute.For<IHostEnvironment>();
        hostEnv.EnvironmentName.Returns("Development");

        var practitionerId = Guid.NewGuid();
        var validDocId = Guid.NewGuid();
        var missingDocId = Guid.NewGuid();

        dbContext.CredentialingDocuments.AddRange(
            Modules.Documents.Domain.Entities.CredentialingDocumentEntity.Create(
                validDocId,
                OwnerEntityType.Practitioner,
                practitionerId,
                "cvo-coi",
                UcDocumentType.CertificateOfLiability,
                "prac_Certificate_of_Liability.pdf",
                SamplePdfBytes.Length,
                new string('a', 64),
                "practitioner/valid/coi.pdf.enc",
                null,
                new DateOnly(2026, 12, 15),
                Guid.NewGuid(),
                "aswin@medisync.local"),
            Modules.Documents.Domain.Entities.CredentialingDocumentEntity.Create(
                missingDocId,
                OwnerEntityType.Practitioner,
                practitionerId,
                "psv-oig",
                UcDocumentType.OfficeOfInspectorGeneralCheck,
                "prac_OIG_Check.pdf",
                1234,
                new string('b', 64),
                "practitioner/missing/oig.pdf.enc",
                null,
                new DateOnly(2026, 12, 15),
                Guid.NewGuid(),
                "aswin@medisync.local"));
        await dbContext.SaveChangesAsync();

        binaryStore.ReadDecryptedBytesAsync("practitioner/valid/coi.pdf.enc", Arg.Any<CancellationToken>())
            .Returns(SamplePdfBytes);
        binaryStore.ReadDecryptedBytesAsync("practitioner/missing/oig.pdf.enc", Arg.Any<CancellationToken>())
            .Returns<byte[]>(_ => throw new FileNotFoundException("Blob missing"));
        binaryStore.OpenDecryptedReadAsync("practitioner/missing/oig.pdf.enc", Arg.Any<CancellationToken>())
            .Returns<Stream>(_ => throw new FileNotFoundException("Blob missing"));

        var service = new DocumentsWorkflowAndApiService(
            dbContext,
            binaryStore,
            auditApi,
            pracApi,
            orgApi,
            new SystemDateTimeProvider(),
            hostEnv);

        var hydratedResult = await service.GetHydratedBase64DocumentsAsync(
            CredentialingEntityType.Practitioner,
            practitionerId,
            CancellationToken.None);

        hydratedResult.IsSuccess.Should().BeTrue();
        hydratedResult.Value.Should().HaveCount(2);

        var validDoc = hydratedResult.Value.Single(d => d.DocumentId == validDocId);
        validDoc.IsBlobMissing.Should().BeFalse();
        validDoc.MissingBlobError.Should().BeNull();
        validDoc.RawBytesLength.Should().Be(SamplePdfBytes.Length);

        var missingDoc = hydratedResult.Value.Single(d => d.DocumentId == missingDocId);
        missingDoc.IsBlobMissing.Should().BeTrue();
        missingDoc.MissingBlobError.Should().Be(
            "Stored PDF file is missing on server for 'Office of Inspector General Check' (prac_OIG_Check.pdf). Please re-upload or replace the file.");

        var previewResult = await service.OpenPreviewStreamAsync(
            missingDocId,
            new DocumentActorContext(Guid.NewGuid(), "aswin@medisync.local", "SuperAdmin", "127.0.0.1", "corr"),
            CancellationToken.None);
        previewResult.IsFailure.Should().BeTrue();
        previewResult.Error.Code.Should().Be("Documents.BlobNotFound");
        previewResult.Error.Description.Should().Be(
            "Stored PDF file is missing on server for 'Office of Inspector General Check' (prac_OIG_Check.pdf). Please re-upload or replace the file.");
    }
}
