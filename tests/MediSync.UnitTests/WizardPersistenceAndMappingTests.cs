namespace MediSync.UnitTests;

[TestClass]
public sealed class WizardPersistenceAndMappingTests
{
    private readonly PatchPractitionerDraftValidator _practitionerDraftValidator = new();
    private readonly CompletePractitionerValidator _practitionerCompleteValidator = new();
    private readonly PatchOrganizationDraftValidator _organizationDraftValidator = new();
    private readonly CompleteOrganizationValidator _organizationCompleteValidator = new();

    [TestMethod]
    public async Task PractitionerWorkflow_Should_AutoCompute_License_Status_From_ExpirationDate_And_Fallback_To_DocumentRef()
    {
        var dbOptions = new DbContextOptionsBuilder<PractitionerDbContext>()
            .UseInMemoryDatabase($"prac-lic-status-{Guid.NewGuid():N}")
            .Options;

        await using var dbContext = new PractitionerDbContext(dbOptions);
        var protector = new TaxIdProtector(
            new EphemeralDataProtectionProvider(),
            new ConfigurationBuilder().Build());
        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));
        var docsApi = Substitute.For<IDocumentsModuleApi>();
        docsApi.GetNearestExpirationDateAsync(Arg.Any<CredentialingEntityType>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<DateOnly?>(null));

        var fixedNow = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        var today = DateOnly.FromDateTime(fixedNow);
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(fixedNow);

        var service = new PractitionerWorkflowAndApiService(
            dbContext,
            protector,
            auditApi,
            docsApi,
            clock,
            _practitionerDraftValidator,
            _practitionerCompleteValidator);

        var actor = new PractitionerActorContext(Guid.NewGuid(), "tester@medisync.local", "CredentialingSpecialist", "127.0.0.1", "corr-lic");
        var doc = PractitionerValidationTests.CreateValidStrictDocument() with
        {
            LicensesAndCertifications =
            [
                new LicenseCertificationDto(
                    LicenseCertificationTypeCode.License,
                    "Social Worker",
                    null, null, null, null,
                    new DateOnly(2025, 12, 31),
                    "Active", // Stale manual value must be overwritten server-side
                    new PractitionerDocumentReferenceDto(Guid.NewGuid(), "expired.pdf", new DateOnly(2025, 12, 31), "Active")),
                new LicenseCertificationDto(
                    LicenseCertificationTypeCode.Certification,
                    null, null,
                    "ABPN",
                    null, null,
                    null, // Falls back to DocumentRef.ExpirationDate
                    "Expired", // Stale manual value must be overwritten server-side
                    new PractitionerDocumentReferenceDto(Guid.NewGuid(), "active.pdf", today, "Expired")),
            ],
        };

        var created = await service.CreateDraftAsync(new CreatePractitionerDraftRequest(doc), actor, CancellationToken.None);
        created.IsSuccess.Should().BeTrue();

        var licenses = created.Value.ProfileDocument.LicensesAndCertifications;
        licenses.Should().HaveCount(2);

        licenses[0].ExpirationDate.Should().Be(new DateOnly(2025, 12, 31));
        licenses[0].Status.Should().Be("Expired");
        licenses[0].DocumentRef!.Status.Should().Be("Expired");

        licenses[1].ExpirationDate.Should().Be(today);
        licenses[1].Status.Should().Be("Active");
        licenses[1].DocumentRef!.Status.Should().Be("Active");
    }

    [TestMethod]
    public async Task PractitionerWorkflow_Should_Persist_And_Rehydrate_CulturalCompetencyDetails_And_McbapVerification()
    {
        var dbOptions = new DbContextOptionsBuilder<PractitionerDbContext>()
            .UseInMemoryDatabase($"prac-cc-mcbap-{Guid.NewGuid():N}")
            .Options;

        await using var dbContext = new PractitionerDbContext(dbOptions);
        var protector = new TaxIdProtector(
            new EphemeralDataProtectionProvider(),
            new ConfigurationBuilder().Build());
        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));
        var docsApi = Substitute.For<IDocumentsModuleApi>();
        docsApi.GetNearestExpirationDateAsync(Arg.Any<CredentialingEntityType>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<DateOnly?>(null));

        var service = new PractitionerWorkflowAndApiService(
            dbContext,
            protector,
            auditApi,
            docsApi,
            new SystemDateTimeProvider(),
            _practitionerDraftValidator,
            _practitionerCompleteValidator);

        var actor = new PractitionerActorContext(Guid.NewGuid(), "tester@medisync.local", "CredentialingSpecialist", "127.0.0.1", "corr-1");
        var mcbapDocId = Guid.NewGuid();
        var baseDoc = PractitionerValidationTests.CreateValidStrictDocument();
        var initialDoc = baseDoc with
        {
            ProfessionalBackground = baseDoc.ProfessionalBackground with
            {
                CulturalCompetencyTrained = "Yes",
                CulturalCompetencyDetails = "MDHHS 2026 Trauma-Informed Cultural Humility (8 CEUs)",
            },
            PsvDetails = baseDoc.PsvDetails with
            {
                McbapVerification = true,
                McbapDocumentRef = new PractitionerDocumentReferenceDto(mcbapDocId, "mcbap_cert.pdf", new DateOnly(2028, 6, 30), "Active"),
            },
        };

        var created = await service.CreateDraftAsync(new CreatePractitionerDraftRequest(initialDoc), actor, CancellationToken.None);
        created.IsSuccess.Should().BeTrue();

        var fetched = await service.GetByIdAsync(created.Value.Id, CancellationToken.None);
        fetched.IsSuccess.Should().BeTrue();
        fetched.Value.ProfileDocument.ProfessionalBackground.CulturalCompetencyDetails
            .Should().Be("MDHHS 2026 Trauma-Informed Cultural Humility (8 CEUs)");
        fetched.Value.ProfileDocument.PsvDetails.McbapVerification.Should().BeTrue();
        fetched.Value.ProfileDocument.PsvDetails.McbapDocumentRef.Should().NotBeNull();
        fetched.Value.ProfileDocument.PsvDetails.McbapDocumentRef!.DocumentId.Should().Be(mcbapDocId);
        fetched.Value.ProfileDocument.PsvDetails.McbapDocumentRef!.FileName.Should().Be("mcbap_cert.pdf");

        // Verify PatchPsvAsync also preserves & updates MCBAP verification
        var newMcbapDocId = Guid.NewGuid();
        var patchedPsv = await service.PatchPsvAsync(
            created.Value.Id,
            new PatchPractitionerPsvRequest(fetched.Value.ProfileDocument.PsvDetails with
            {
                McbapVerification = true,
                McbapDocumentRef = new PractitionerDocumentReferenceDto(newMcbapDocId, "mcbap_renewed.pdf", new DateOnly(2029, 6, 30), "Active"),
            }),
            ifMatchRowVersion: fetched.Value.RowVersionBase64,
            actor,
            CancellationToken.None);

        patchedPsv.IsSuccess.Should().BeTrue();
        patchedPsv.Value.ProfileDocument.PsvDetails.McbapVerification.Should().BeTrue();
        patchedPsv.Value.ProfileDocument.PsvDetails.McbapDocumentRef!.DocumentId.Should().Be(newMcbapDocId);
    }

    [TestMethod]
    public async Task PractitionerWorkflow_Should_Preserve_Encrypted_TaxId_When_Patching_Null_Empty_Or_Masked_And_Complete_Successfully()
    {
        var dbOptions = new DbContextOptionsBuilder<PractitionerDbContext>()
            .UseInMemoryDatabase($"prac-taxid-{Guid.NewGuid():N}")
            .Options;

        await using var dbContext = new PractitionerDbContext(dbOptions);
        var protector = new TaxIdProtector(
            new EphemeralDataProtectionProvider(),
            new ConfigurationBuilder().Build());
        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));
        var docsApi = Substitute.For<IDocumentsModuleApi>();
        docsApi.GetNearestExpirationDateAsync(Arg.Any<CredentialingEntityType>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<DateOnly?>(null));

        var service = new PractitionerWorkflowAndApiService(
            dbContext,
            protector,
            auditApi,
            docsApi,
            new SystemDateTimeProvider(),
            _practitionerDraftValidator,
            _practitionerCompleteValidator);

        var actor = new PractitionerActorContext(Guid.NewGuid(), "tester@medisync.local", "CredentialingSpecialist", "127.0.0.1", "corr-tax-p");
        var initialDoc = PractitionerValidationTests.CreateValidStrictDocument();

        var created = await service.CreateDraftAsync(new CreatePractitionerDraftRequest(initialDoc), actor, CancellationToken.None);
        created.IsSuccess.Should().BeTrue();
        created.Value.TaxIdLast4.Should().Be("2043");
        created.Value.ProfileDocument.PractitionerIdentity.TaxIdRaw.Should().Be("***-**-2043");

        // Patch with null TaxIdRaw, then empty, then masked — all must preserve the encrypted 9-digit Tax ID
        foreach (var incomingTaxId in new string?[] { null, "", "***-**-2043" })
        {
            var current = await service.GetByIdAsync(created.Value.Id, CancellationToken.None);
            var patchDoc = current.Value.ProfileDocument with
            {
                PractitionerIdentity = current.Value.ProfileDocument.PractitionerIdentity with
                {
                    TaxIdRaw = incomingTaxId,
                },
            };

            var patched = await service.PatchDraftAsync(
                created.Value.Id,
                new PatchPractitionerDraftRequest(patchDoc),
                current.Value.RowVersionBase64,
                activeStepNumber: 1,
                isWizardExit: false,
                actor,
                CancellationToken.None);

            patched.IsSuccess.Should().BeTrue();
            patched.Value.TaxIdLast4.Should().Be("2043");
        }

        // CompleteAsync must decrypt stored Tax ID and pass strict 9-digit validation
        var completed = await service.CompleteAsync(
            created.Value.Id,
            actor,
            CancellationToken.None);

        completed.IsSuccess.Should().BeTrue(
            $"{completed.Error.Code}: {completed.Error.Description}");
        completed.Value.ProfileStatus.Should().Be(PractitionerProfileStatusCode.Completed);

        var snapshot = await service.GetCanonicalSnapshotAsync(created.Value.Id, CancellationToken.None);
        snapshot.IsSuccess.Should().BeTrue();
        snapshot.Value.TaxIdDecrypted.Should().Be("384922043");
    }

    [TestMethod]
    public async Task PractitionerWorkflow_Should_Complete_Without_PrimaryEmail_Or_LicenseNumber()
    {
        var dbOptions = new DbContextOptionsBuilder<PractitionerDbContext>()
            .UseInMemoryDatabase($"prac-complete-no-email-{Guid.NewGuid():N}")
            .Options;

        await using var dbContext = new PractitionerDbContext(dbOptions);
        var protector = new TaxIdProtector(
            new EphemeralDataProtectionProvider(),
            new ConfigurationBuilder().Build());
        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));
        var docsApi = Substitute.For<IDocumentsModuleApi>();
        docsApi.GetNearestExpirationDateAsync(Arg.Any<CredentialingEntityType>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<DateOnly?>(null));

        var service = new PractitionerWorkflowAndApiService(
            dbContext,
            protector,
            auditApi,
            docsApi,
            new SystemDateTimeProvider(),
            _practitionerDraftValidator,
            _practitionerCompleteValidator);

        var actor = new PractitionerActorContext(Guid.NewGuid(), "tester@medisync.local", "CredentialingSpecialist", "127.0.0.1", "corr-no-email-p");
        var baseDoc = PractitionerValidationTests.CreateValidStrictDocument();

        var created = await service.CreateDraftAsync(new CreatePractitionerDraftRequest(baseDoc), actor, CancellationToken.None);
        created.IsSuccess.Should().BeTrue();

        var reloaded = await service.GetByIdAsync(created.Value.Id, CancellationToken.None);
        reloaded.IsSuccess.Should().BeTrue();

        var completed = await service.CompleteAsync(created.Value.Id, actor, CancellationToken.None);
        completed.IsSuccess.Should().BeTrue($"{completed.Error.Code}: {completed.Error.Description}");
        completed.Value.ProfileStatus.Should().Be(PractitionerProfileStatusCode.Completed);
    }

    [TestMethod]
    public async Task OrganizationWorkflow_Should_Preserve_Encrypted_TaxId_When_Patching_Null_Empty_Or_Masked_And_Complete_Successfully()
    {
        var dbOptions = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase($"org-taxid-{Guid.NewGuid():N}")
            .Options;

        await using var dbContext = new OrganizationDbContext(dbOptions);
        var protector = new OrganizationTaxIdProtector(
            new EphemeralDataProtectionProvider(),
            new ConfigurationBuilder().Build());
        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));
        var docsApi = Substitute.For<IDocumentsModuleApi>();
        docsApi.GetNearestExpirationDateAsync(Arg.Any<CredentialingEntityType>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<DateOnly?>(null));

        var service = new OrganizationWorkflowAndApiService(
            dbContext,
            protector,
            auditApi,
            docsApi,
            new SystemDateTimeProvider(),
            _organizationDraftValidator,
            _organizationCompleteValidator);

        var actor = new OrganizationActorContext(Guid.NewGuid(), "tester@medisync.local", "CredentialingSpecialist", "127.0.0.1", "corr-tax-o");
        var initialDoc = OrganizationValidationTests.CreateValidStrictDocument();

        var created = await service.CreateDraftAsync(new CreateOrganizationDraftRequest(initialDoc), actor, CancellationToken.None);
        created.IsSuccess.Should().BeTrue();
        created.Value.TaxIdLast4.Should().Be("2043");
        created.Value.ProfileDocument.OrganizationDetails.TaxIdRaw.Should().Be("**-***2043");

        foreach (var incomingTaxId in new string?[] { null, "", "**-***2043" })
        {
            var current = await service.GetByIdAsync(created.Value.Id, CancellationToken.None);
            var patchDoc = current.Value.ProfileDocument with
            {
                OrganizationDetails = current.Value.ProfileDocument.OrganizationDetails with
                {
                    TaxIdRaw = incomingTaxId,
                },
            };

            var patched = await service.PatchDraftAsync(
                created.Value.Id,
                new PatchOrganizationDraftRequest(patchDoc),
                current.Value.RowVersionBase64,
                activeStepNumber: 1,
                isWizardExit: false,
                actor,
                CancellationToken.None);

            patched.IsSuccess.Should().BeTrue();
            patched.Value.TaxIdLast4.Should().Be("2043");
        }

        var completed = await service.CompleteAsync(
            created.Value.Id,
            actor,
            CancellationToken.None);

        completed.IsSuccess.Should().BeTrue(
            $"{completed.Error.Code}: {completed.Error.Description}");
        completed.Value.ProfileStatus.Should().Be(OrganizationProfileStatusCode.Completed);

        var snapshot = await service.GetCanonicalSnapshotAsync(created.Value.Id, CancellationToken.None);
        snapshot.IsSuccess.Should().BeTrue();
        snapshot.Value.DecryptedTaxId.Should().Be("384922043");
    }

    [TestMethod]
    public void DocumentsMapping_Should_Recognize_McbapVerification_DocumentType()
    {
        UcDocumentType.McbapVerification.ToSalesforceApiName().Should().Be("MCBAP Verification");
        UcDocumentType.McbapVerification.ToDisplayLabel().Should().Be("MCBAP Verification");
    }

    [TestMethod]
    public async Task PractitionerAndOrganizationWorkflow_Should_Persist_Normalize_And_Rehydrate_UsState_And_RecordTypeId()
    {
        var pracDbOptions = new DbContextOptionsBuilder<PractitionerDbContext>()
            .UseInMemoryDatabase($"prac-state-rehydrate-{Guid.NewGuid():N}")
            .Options;
        await using var pracDb = new PractitionerDbContext(pracDbOptions);

        var orgDbOptions = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase($"org-state-rehydrate-{Guid.NewGuid():N}")
            .Options;
        await using var orgDb = new OrganizationDbContext(orgDbOptions);

        var protector = new TaxIdProtector(new EphemeralDataProtectionProvider(), new ConfigurationBuilder().Build());
        var orgProtector = new OrganizationTaxIdProtector(new EphemeralDataProtectionProvider(), new ConfigurationBuilder().Build());
        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));
        var docsApi = Substitute.For<IDocumentsModuleApi>();
        docsApi.GetNearestExpirationDateAsync(Arg.Any<CredentialingEntityType>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<DateOnly?>(null));

        var pracService = new PractitionerWorkflowAndApiService(
            pracDb,
            protector,
            auditApi,
            docsApi,
            new SystemDateTimeProvider(),
            _practitionerDraftValidator,
            _practitionerCompleteValidator);

        var orgService = new OrganizationWorkflowAndApiService(
            orgDb,
            orgProtector,
            auditApi,
            docsApi,
            new SystemDateTimeProvider(),
            _organizationDraftValidator,
            _organizationCompleteValidator);

        var pracActor = new PractitionerActorContext(Guid.NewGuid(), "tester@medisync.local", "CredentialingSpecialist", "127.0.0.1", "corr-state-p");
        var pracBase = PractitionerValidationTests.CreateValidStrictDocument();
        var pracDoc = pracBase with
        {
            SubmissionDetails = pracBase.SubmissionDetails with
            {
                SalesforceRecordTypeId = "0128z0000004eJRAAY",
            },
            OfficeAddress = pracBase.OfficeAddress with { State = "Michigan" },
            HomeAddress = pracBase.OfficeAddress with { State = "mi" },
            SameAsOfficeAddress = false,
        };

        var createdPrac = await pracService.CreateDraftAsync(new CreatePractitionerDraftRequest(pracDoc), pracActor, CancellationToken.None);
        createdPrac.IsSuccess.Should().BeTrue();

        var reloadedPrac = await pracService.GetByIdAsync(createdPrac.Value.Id, CancellationToken.None);
        reloadedPrac.IsSuccess.Should().BeTrue();
        reloadedPrac.Value.ProfileDocument.OfficeAddress.State.Should().Be("MI");
        reloadedPrac.Value.ProfileDocument.HomeAddress.State.Should().Be("MI");
        reloadedPrac.Value.ProfileDocument.SubmissionDetails.SalesforceRecordTypeId.Should().Be("0128z0000004eJRAAY");

        var orgActor = new OrganizationActorContext(Guid.NewGuid(), "tester@medisync.local", "CredentialingSpecialist", "127.0.0.1", "corr-state-o");
        var orgBase = OrganizationValidationTests.CreateValidStrictDocument();
        var orgDoc = orgBase with
        {
            SubmissionDetails = orgBase.SubmissionDetails with
            {
                SalesforceRecordTypeId = "0128z0000004eJRAAY",
            },
            OfficeAddress = orgBase.OfficeAddress with { State = "Michigan (MI)" },
        };

        var createdOrg = await orgService.CreateDraftAsync(new CreateOrganizationDraftRequest(orgDoc), orgActor, CancellationToken.None);
        createdOrg.IsSuccess.Should().BeTrue();

        var reloadedOrg = await orgService.GetByIdAsync(createdOrg.Value.Id, CancellationToken.None);
        reloadedOrg.IsSuccess.Should().BeTrue();
        reloadedOrg.Value.ProfileDocument.OfficeAddress.State.Should().Be("MI");
        reloadedOrg.Value.ProfileDocument.SubmissionDetails.SalesforceRecordTypeId.Should().Be("0128z0000004eJRAAY");
    }

    [TestMethod]
    public async Task PractitionerWorkflow_ApplySalesforcePull_Should_Not_Overwrite_Existing_Local_Values_With_Null()
    {
        var dbOptions = new DbContextOptionsBuilder<PractitionerDbContext>()
            .UseInMemoryDatabase($"prac-pull-merge-{Guid.NewGuid():N}")
            .Options;
        await using var dbContext = new PractitionerDbContext(dbOptions);

        var protector = new TaxIdProtector(new EphemeralDataProtectionProvider(), new ConfigurationBuilder().Build());
        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));
        var docsApi = Substitute.For<IDocumentsModuleApi>();
        docsApi.GetNearestExpirationDateAsync(Arg.Any<CredentialingEntityType>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<DateOnly?>(null));

        var service = new PractitionerWorkflowAndApiService(
            dbContext,
            protector,
            auditApi,
            docsApi,
            new SystemDateTimeProvider(),
            _practitionerDraftValidator,
            _practitionerCompleteValidator);

        var actor = new PractitionerActorContext(Guid.NewGuid(), "tester@medisync.local", "CredentialingSpecialist", "127.0.0.1", "corr-pull-merge");
        var baseDoc = PractitionerValidationTests.CreateValidStrictDocument();
        var localDoc = baseDoc with
        {
            HomeAddress = new AddressDetailsDto("1420 Parker St", null, "Detroit", "MI", "48214", "Wayne"),
            SameAsOfficeAddress = false,
        };
        var created = await service.CreateDraftAsync(new CreatePractitionerDraftRequest(localDoc), actor, CancellationToken.None);
        created.IsSuccess.Should().BeTrue();

        var partialPulledDoc = new PractitionerDocumentDto(
            new SubmissionDetailsDto(null, null, "a20cs00000MftThAAJ", "0128z0000004eJRAAY"),
            new PractitionerIdentityDto(string.Empty, null, string.Empty, null, null, null, null, false, null),
            new AddressDetailsDto(null, null, "Lansing", "Michigan", null, null),
            new AddressDetailsDto(null, null, null, null, null, null),
            true,
            [],
            [],
            [],
            [],
            new ProfessionalBackgroundDto([], null, [], null, false, null, null, null, null, null, null),
            new WorkHistoryDto(false, null, null, null, null, null, null),
            new DisclosuresAndAttestationsDto(null, null, null, null, null, null, null, null, null, null, false, null, null),
            new PsvDetailsDto(
                null, null, PractitionerPsvStatusCode.NotStarted,
                null, null, null, null, null, null, null,
                false, null, false, null, false, false, null, null,
                false, null, false, null, false, null, false, null, false, null,
                false, null, false, null, false, null, false, null, false, null));

        var populatedFields = new[]
        {
            "SubmissionDetails.SalesforceRecordTypeId",
            "OfficeAddress.City",
            "OfficeAddress.State",
        };

        var pulled = await service.ApplySalesforcePullAsync(
            new ApplySalesforcePullRequest("a20cs00000MftThAAJ", partialPulledDoc, created.Value.Id, populatedFields),
            CancellationToken.None);

        pulled.IsSuccess.Should().BeTrue();
        pulled.Value.Id.Should().Be(created.Value.Id);
        pulled.Value.SalesforceProfileId.Should().Be("a20cs00000MftThAAJ");
        pulled.Value.ProfileDocument.SubmissionDetails.SalesforceRecordTypeId.Should().Be("0128z0000004eJRAAY");
        pulled.Value.ProfileDocument.PractitionerIdentity.FirstName.Should().Be("Ebony");
        pulled.Value.ProfileDocument.PractitionerIdentity.LastName.Should().Be("Reynolds");
        pulled.Value.TaxIdLast4.Should().Be("2043");
        pulled.Value.ProfileDocument.OfficeAddress.Street1.Should().Be(localDoc.OfficeAddress.Street1);
        pulled.Value.ProfileDocument.OfficeAddress.City.Should().Be("Lansing");
        pulled.Value.ProfileDocument.OfficeAddress.State.Should().Be("MI");
        pulled.Value.ProfileDocument.HomeAddress.State.Should().Be("MI");
        pulled.Value.ProfileDocument.SameAsOfficeAddress.Should().BeFalse();
        pulled.Value.ProfileDocument.EducationRecords.Should().HaveCount(1);
    }
}
