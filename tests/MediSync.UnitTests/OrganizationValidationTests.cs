namespace MediSync.UnitTests;

[TestClass]
public sealed class OrganizationValidationTests
{
    private readonly PatchOrganizationDraftValidator _draftValidator = new();
    private readonly CompleteOrganizationValidator _strictValidator = new();

    [TestMethod]
    public void DraftValidator_Should_Allow_Minimal_Partial_Organization_Draft()
    {
        var emptyDraft = CreateEmptyDraftDocument();
        var result = _draftValidator.Validate(new PatchOrganizationDraftRequest(emptyDraft));

        result.IsValid.Should().BeTrue();
    }

    [TestMethod]
    public void CompleteValidator_Should_Accept_Fully_Valid_Mdhhs_Organization_Document()
    {
        var validDocument = CreateValidStrictDocument();
        var result = _strictValidator.Validate(validDocument);

        result.IsValid.Should().BeTrue();
    }

    [TestMethod]
    public void CompleteValidator_Should_Require_Completed_Psv_Status()
    {
        var document = CreateValidStrictDocument();
        document = document with
        {
            OrganizationPsvDetails = document.OrganizationPsvDetails with
            {
                PsvRecordStatus = OrganizationPsvStatusCode.NotStarted,
            },
        };

        var result = _strictValidator.Validate(document);
        result.Errors.Should().Contain(error => error.PropertyName.Contains("PsvRecordStatus"));
    }

    [TestMethod]
    public void CompleteValidator_Should_Enforce_Specialties_And_OtherSpecialty_And_Contacts()
    {
        var baseDoc = CreateValidStrictDocument();
        var invalidDoc = baseDoc with
        {
            OrganizationDetails = baseDoc.OrganizationDetails with
            {
                HasSpecialtyKnownFor = true,
                Specialties = ["EMDR", "Other (Specify)"],
                SpecialtyOther = null,
            },
            CredentialingContacts =
            [
                new CredentialingContactDto(string.Empty, "Smith", string.Empty, "not-an-email", string.Empty, true),
            ],
        };

        var result = _strictValidator.Validate(invalidDoc);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName.Contains("SpecialtyOther"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("FirstName"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("Role"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("Email"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("Phone"));
    }

    [TestMethod]
    public void CompleteValidator_Should_Enforce_ServiceLocation_AccessibilityOther_FacilityLicense_And_DirectService()
    {
        var baseDoc = CreateValidStrictDocument();
        var stage1Invalid = baseDoc with
        {
            ServiceLocations =
            [
                new ServiceLocationDto(
                    AccountSiteId: "001t000000e2Q8tAAE",
                    AccountSiteLabel: "Detroit Main Clinic",
                    HoursOfOperation: "Mon-Fri 8am-5pm",
                    AccessibilityAccommodations: ["Wheelchair", "Other"],
                    AccessibilityOther: null,
                    LicensedFacility: true,
                    FacilityLicenseConfirmed: false,
                    FacilityLicenseNumber: null,
                    FacilityLicenseExpiration: null,
                    FacilityLicenseStatus: null,
                    FacilityLicenseDocumentRef: null,
                    DirectServices:
                    [
                        new DirectServiceDto(
                            ServiceListingId: null,
                            ServiceName: "Outpatient Mental Health Therapy",
                            IsCertification: false,
                            ServiceLocationLicenseNumber: null,
                            ServiceLocationLicenseExpiration: null,
                            ServiceLocationLicenseStatus: null),
                    ]),
            ],
        };

        var resultStage1 = _strictValidator.Validate(stage1Invalid);
        resultStage1.IsValid.Should().BeFalse();
        resultStage1.Errors.Should().Contain(error => error.PropertyName.Contains("AccessibilityOther"));
        resultStage1.Errors.Should().Contain(error => error.PropertyName.Contains("FacilityLicenseConfirmed"));
        resultStage1.Errors.Should().Contain(error => error.PropertyName.Contains("ServiceListingId"));

        var stage2Invalid = stage1Invalid with
        {
            ServiceLocations =
            [
                stage1Invalid.ServiceLocations[0] with
                {
                    AccessibilityOther = "Sensory calming suite",
                    FacilityLicenseConfirmed = true,
                    DirectServices =
                    [
                        new DirectServiceDto(
                            "srv-act-001",
                            "Assertive Community Treatment (ACT)",
                            true,
                            null,
                            null,
                            null),
                    ],
                },
            ],
        };

        var resultStage2 = _strictValidator.Validate(stage2Invalid);
        resultStage2.IsValid.Should().BeFalse();
        resultStage2.Errors.Should().Contain(error => error.PropertyName.Contains("FacilityLicenseNumber"));
        resultStage2.Errors.Should().Contain(error => error.PropertyName.Contains("FacilityLicenseExpiration"));
        resultStage2.Errors.Should().Contain(error => error.PropertyName.Contains("FacilityLicenseStatus"));
    }

    [TestMethod]
    public void CompleteValidator_Should_Enforce_Accreditation_And_Mandatory_Plus_Cyber_Documents()
    {
        var baseDoc = CreateValidStrictDocument();
        var invalidDoc = baseDoc with
        {
            AccreditationInfo = baseDoc.AccreditationInfo with
            {
                IsOrganizationAccredited = true,
                AccreditingBody = "Other",
                AccreditingBodyOther = null,
                LastAccreditationSurveyDate = null,
                ProofOfAccreditation = true,
                ProofOfAccreditationExpiration = null,
                ProofOfAccreditationStatus = null,
            },
            OrganizationDocuments = baseDoc.OrganizationDocuments with
            {
                WorkersCompensation = new OrganizationDocumentSlotDto(null, null, null),
                CyberLiabilityApplicable = true,
                CyberLiability = new OrganizationDocumentSlotDto(null, null, null),
            },
        };

        var result = _strictValidator.Validate(invalidDoc);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName.Contains("AccreditingBodyOther"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("LastAccreditationSurveyDate"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("ProofOfAccreditationExpiration"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("ProofOfAccreditationStatus"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("WorkersCompensation"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("CyberLiability"));
    }

    [TestMethod]
    public void CompleteValidator_ThreeOption_Disclosures_Should_Require_Explanation_On_Yes_And_NotApplicable_Only()
    {
        var baseDoc = CreateValidStrictDocument();

        // No -> empty explanations must PASS
        var noSelectedDoc = baseDoc with
        {
            OrganizationDisclosuresAndAttestation = baseDoc.OrganizationDisclosuresAndAttestation with
            {
                FiveYearOrgLiabilityClaims = ThreeOptionDisclosureChoice.No,
                FiveYearOrgLiabilityClaimsExplanation = null,
                OrgAccreditationRevokedOrLimited = ThreeOptionDisclosureChoice.No,
                OrgAccreditationRevokedOrLimitedExplanation = null,
                ActionPendingCurrentAccreditation = ThreeOptionDisclosureChoice.No,
                ActionPendingCurrentAccreditationExplanation = null,
            },
        };
        _strictValidator.Validate(noSelectedDoc).IsValid.Should().BeTrue();

        // NotApplicable (N/A) with empty explanations -> ALL 3 must FAIL
        var naWithoutExplanations = noSelectedDoc with
        {
            OrganizationDisclosuresAndAttestation = noSelectedDoc.OrganizationDisclosuresAndAttestation with
            {
                FiveYearOrgLiabilityClaims = ThreeOptionDisclosureChoice.NotApplicable,
                OrgAccreditationRevokedOrLimited = ThreeOptionDisclosureChoice.NotApplicable,
                ActionPendingCurrentAccreditation = ThreeOptionDisclosureChoice.NotApplicable,
            },
        };
        var naFailResult = _strictValidator.Validate(naWithoutExplanations);
        naFailResult.IsValid.Should().BeFalse();
        naFailResult.Errors.Should().Contain(error => error.PropertyName.Contains("FiveYearOrgLiabilityClaimsExplanation"));
        naFailResult.Errors.Should().Contain(error => error.PropertyName.Contains("OrgAccreditationRevokedOrLimitedExplanation"));
        naFailResult.Errors.Should().Contain(error => error.PropertyName.Contains("ActionPendingCurrentAccreditationExplanation"));

        // Yes with empty explanations -> ALL 3 must FAIL
        var yesWithoutExplanations = noSelectedDoc with
        {
            OrganizationDisclosuresAndAttestation = noSelectedDoc.OrganizationDisclosuresAndAttestation with
            {
                FiveYearOrgLiabilityClaims = ThreeOptionDisclosureChoice.Yes,
                OrgAccreditationRevokedOrLimited = ThreeOptionDisclosureChoice.Yes,
                ActionPendingCurrentAccreditation = ThreeOptionDisclosureChoice.Yes,
            },
        };
        var yesFailResult = _strictValidator.Validate(yesWithoutExplanations);
        yesFailResult.IsValid.Should().BeFalse();
        yesFailResult.Errors.Should().Contain(error => error.PropertyName.Contains("FiveYearOrgLiabilityClaimsExplanation"));
        yesFailResult.Errors.Should().Contain(error => error.PropertyName.Contains("OrgAccreditationRevokedOrLimitedExplanation"));
        yesFailResult.Errors.Should().Contain(error => error.PropertyName.Contains("ActionPendingCurrentAccreditationExplanation"));

        // NotApplicable (N/A) + Yes with explanations provided -> MUST PASS
        var explainedResult = _strictValidator.Validate(naWithoutExplanations with
        {
            OrganizationDisclosuresAndAttestation = naWithoutExplanations.OrganizationDisclosuresAndAttestation with
            {
                FiveYearOrgLiabilityClaims = ThreeOptionDisclosureChoice.Yes,
                FiveYearOrgLiabilityClaimsExplanation = "Single settled claim in 2023.",
                OrgAccreditationRevokedOrLimitedExplanation = "Organization operates under LARA state license rather than third-party accreditation.",
                ActionPendingCurrentAccreditationExplanation = "Not applicable — non-accredited provider.",
            },
        });
        explainedResult.IsValid.Should().BeTrue();
    }

    [TestMethod]
    public void CompleteValidator_TwoOption_Disclosures_Should_Require_Explanation_Only_When_Yes_Selected()
    {
        var baseDoc = CreateValidStrictDocument();

        // All 6 on No without explanations -> MUST PASS
        _strictValidator.Validate(baseDoc).IsValid.Should().BeTrue();

        // All 6 on Yes without explanations -> ALL 6 must FAIL
        var allYesNoExplain = baseDoc with
        {
            OrganizationDisclosuresAndAttestation = baseDoc.OrganizationDisclosuresAndAttestation with
            {
                ActionPendingOrgLicense = YesNoDisclosureChoice.Yes,
                ActionPendingOrgLicenseExplanation = null,
                OrgMedicaidSanctions = YesNoDisclosureChoice.Yes,
                OrgMedicaidSanctionsExplanation = null,
                OrgMedicareSanctions = YesNoDisclosureChoice.Yes,
                OrgMedicareSanctionsExplanation = null,
                OrgInsuranceInitiallyRefused = YesNoDisclosureChoice.Yes,
                OrgInsuranceInitiallyRefusedExplanation = null,
                OrgDefendantSudPayment50k = YesNoDisclosureChoice.Yes,
                OrgDefendantSudPayment50kExplanation = null,
                OrgMalpracticeClaimsSud = YesNoDisclosureChoice.Yes,
                OrgMalpracticeClaimsSudExplanation = null,
            },
        };

        var failResult = _strictValidator.Validate(allYesNoExplain);
        failResult.IsValid.Should().BeFalse();
        failResult.Errors.Should().Contain(error => error.PropertyName.Contains("ActionPendingOrgLicenseExplanation"));
        failResult.Errors.Should().Contain(error => error.PropertyName.Contains("OrgMedicaidSanctionsExplanation"));
        failResult.Errors.Should().Contain(error => error.PropertyName.Contains("OrgMedicareSanctionsExplanation"));
        failResult.Errors.Should().Contain(error => error.PropertyName.Contains("OrgInsuranceInitiallyRefusedExplanation"));
        failResult.Errors.Should().Contain(error => error.PropertyName.Contains("OrgDefendantSudPayment50kExplanation"));
        failResult.Errors.Should().Contain(error => error.PropertyName.Contains("OrgMalpracticeClaimsSudExplanation"));

        // All 6 on Yes WITH explanations -> MUST PASS
        var allYesExplained = allYesNoExplain with
        {
            OrganizationDisclosuresAndAttestation = allYesNoExplain.OrganizationDisclosuresAndAttestation with
            {
                ActionPendingOrgLicenseExplanation = "Administrative review pending renewal.",
                OrgMedicaidSanctionsExplanation = "Resolved audit adjustment in 2022.",
                OrgMedicareSanctionsExplanation = "Resolved billing notice in 2021.",
                OrgInsuranceInitiallyRefusedExplanation = "Carrier exited Michigan market in 2020.",
                OrgDefendantSudPayment50kExplanation = "Settlement details disclosed to MDHHS.",
                OrgMalpracticeClaimsSudExplanation = "Closed malpractice claim details attached.",
            },
        };

        _strictValidator.Validate(allYesExplained).IsValid.Should().BeTrue();
    }

    [TestMethod]
    public void CompleteValidator_Should_Enforce_Org_Psv_Sanctions_And_Conditional_Lara_And_OtherOrg()
    {
        var baseDoc = CreateValidStrictDocument();
        var invalidPsvDoc = baseDoc with
        {
            OrganizationPsvDetails = baseDoc.OrganizationPsvDetails with
            {
                VerifierAccreditingOrganization = "Other",
                OtherAccreditingOrganization = null,
                MdhhsSanctionedProviderCheck = false,
                OfficeOfInspectorGeneralCheck = true,
                OigDocumentRef = null,
                SamGovCheck = false,
                LaraUploaded = true,
                LaraLicenseType = null,
                LaraDocumentRef = null,
            },
        };

        var result = _strictValidator.Validate(invalidPsvDoc);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName.Contains("OtherAccreditingOrganization"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("MdhhsSanctionedProviderCheck"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("OigDocumentRef"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("SamGovCheck"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("LaraLicenseType"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("LaraDocumentRef"));
    }

    [TestMethod]
    public void CompleteValidator_Should_Require_Valid_Organization_Email_And_ServiceLocationLicense_Metadata()
    {
        var baseDoc = CreateValidStrictDocument();
        var invalidDoc = baseDoc with
        {
            OrganizationDetails = baseDoc.OrganizationDetails with { PrimaryEmail = "" },
            ServiceLocations =
            [
                baseDoc.ServiceLocations[0] with
                {
                    DirectServices =
                    [
                        new DirectServiceDto(
                            ServiceListingId: "srv-omh-01",
                            ServiceName: "Outpatient Mental Health Therapy",
                            IsCertification: false,
                            ServiceLocationLicenseNumber: "SL-77120",
                            ServiceLocationLicenseExpiration: null,
                            ServiceLocationLicenseStatus: ""),
                    ],
                },
            ],
        };

        var result = _strictValidator.Validate(invalidDoc);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName.Contains("PrimaryEmail"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("ServiceLocationLicenseExpiration"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("ServiceLocationLicenseStatus"));
    }

    [TestMethod]
    public async Task PatchPsvAsync_Should_Return_423_Locked_When_EditLockedInCrm()
    {
        var dbOptions = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase($"org-locked-{Guid.NewGuid():N}")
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
            _draftValidator,
            _strictValidator);

        var actor = new OrganizationActorContext(Guid.NewGuid(), "psv@medisync.local", "PsvVerifier", "127.0.0.1", "corr-org-1");
        var created = await service.CreateDraftAsync(
            new CreateOrganizationDraftRequest(CreateValidStrictDocument()),
            actor,
            CancellationToken.None);

        await service.UpdateSyncOutcomeAsync(
            created.Value.Id,
            new ApplyOrganizationSyncResultRequest(
                OrganizationSyncStatusCode.EditLockedInCrm,
                "a21BZ000001orgABCYAU",
                false),
            CancellationToken.None);

        var psvResult = await service.PatchPsvAsync(
            created.Value.Id,
            new PatchOrganizationPsvRequest(CreateValidStrictDocument().OrganizationPsvDetails),
            ifMatchRowVersion: null,
            actor,
            CancellationToken.None);

        psvResult.IsFailure.Should().BeTrue();
        psvResult.Error.Type.Should().Be(ErrorType.Locked);
    }

    private static OrganizationDocumentReferenceDto SampleDocRef() =>
        new(Guid.NewGuid(), "org-evidence.pdf", new DateOnly(2028, 12, 31), "Active");

    private static OrganizationDocumentSlotDto ValidDocSlot() =>
        new(SampleDocRef(), new DateOnly(2028, 12, 31), "Active");

    private static OrganizationDocumentDto CreateEmptyDraftDocument() =>
        new(
            new OrganizationSubmissionDetailsDto(null, null, null),
            new OrganizationDetailsSectionDto(
                null, null, null, null, null, null, null,
                false, [], false, false, false, false, false, [], null, null, null, null),
            new OrganizationAddressDetailsDto(null, null, null, null, null, null),
            [],
            [],
            new OrganizationAccreditationSectionDto(false, null, null, null, null, null, false, null, null, null),
            new OrganizationDocumentsSectionDto(
                new OrganizationDocumentSlotDto(null, null, null),
                new OrganizationDocumentSlotDto(null, null, null),
                new OrganizationDocumentSlotDto(null, null, null),
                new OrganizationDocumentSlotDto(null, null, null),
                new OrganizationDocumentSlotDto(null, null, null),
                false,
                new OrganizationDocumentSlotDto(null, null, null)),
            new OrganizationDisclosuresSectionDto(
                false,
                ThreeOptionDisclosureChoice.No, null,
                ThreeOptionDisclosureChoice.No, null,
                ThreeOptionDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                false, null, null),
            new OrganizationPsvSectionDto(
                null, null, null, false, null, null,
                OrganizationPsvStatusCode.NotStarted,
                null, null, null, null, null, null,
                false, null, false, null, false, null, false, null, null,
                false, false, false, false));

    internal static OrganizationDocumentDto CreateValidStrictDocument() =>
        new(
            new OrganizationSubmissionDetailsDto(new DateOnly(2026, 12, 8), "aswin@medisync.local", "a21BZ000001orgABCYAU"),
            new OrganizationDetailsSectionDto(
                LegalOrganizationName: "Detroit Wayne Integrated Health Clinic",
                SalesforceProfileId: "a21BZ000001orgABCYAU",
                TaxIdRaw: "38-4922043",
                OrganizationNpi: "1234567890",
                GroupAffiliation: "DWIHN Network",
                Website: "https://detroitwayneclinic.org",
                PrimaryEmail: "credentialing@detroitwayneclinic.org",
                CulturalCompetencyTrained: true,
                LanguagesSpoken: ["English", "Spanish"],
                MedicaidEnrolled: true,
                MedicareEnrolled: true,
                InterpretationServicesOffered: true,
                IsOrganizationAccredited: true,
                HasSpecialtyKnownFor: true,
                Specialties: ["Adult Psych", "Co-occurring (MH & SUD)"],
                SpecialtyOther: null,
                OfficeSecondaryPhone: "313-555-0180",
                OfficePhone: "313-555-0100",
                OfficeFax: "313-555-0199"),
            new OrganizationAddressDetailsDto("707 W. Milwaukee Ave", "Suite 400", "Detroit", "MI", "48202", "Wayne"),
            [
                new CredentialingContactDto("Marcus", "Vance", "Credentialing Contact", "mvance@detroitwayneclinic.org", "313-555-0144", true),
            ],
            [
                new ServiceLocationDto(
                    AccountSiteId: "001t000000e2Q8tAAE",
                    AccountSiteLabel: "Detroit Main Clinic",
                    HoursOfOperation: "Mon-Fri 8:00 AM - 6:00 PM",
                    AccessibilityAccommodations: ["Accessible Entrance", "Wheelchair"],
                    AccessibilityOther: null,
                    LicensedFacility: true,
                    FacilityLicenseConfirmed: true,
                    FacilityLicenseNumber: "MI-FAC-882910",
                    FacilityLicenseExpiration: new DateOnly(2028, 9, 30),
                    FacilityLicenseStatus: "Active",
                    FacilityLicenseDocumentRef: SampleDocRef(),
                    DirectServices:
                    [
                        new DirectServiceDto(
                            ServiceListingId: "srv-omh-01",
                            ServiceName: "Outpatient Mental Health Therapy",
                            IsCertification: true,
                            ServiceLocationLicenseNumber: "SL-99210",
                            ServiceLocationLicenseExpiration: new DateOnly(2028, 6, 30),
                            ServiceLocationLicenseStatus: "Active"),
                    ]),
            ],
            new OrganizationAccreditationSectionDto(
                IsOrganizationAccredited: true,
                AccreditingBody: "CARF",
                AccreditingBodyOther: null,
                LastAccreditationSurveyDate: new DateOnly(2025, 10, 15),
                AccreditationStartDate: new DateOnly(2025, 11, 1),
                AccreditationEndDate: new DateOnly(2028, 10, 31),
                ProofOfAccreditation: true,
                ProofOfAccreditationExpiration: new DateOnly(2028, 10, 31),
                ProofOfAccreditationStatus: "Active",
                ProofOfAccreditationDocumentRef: SampleDocRef()),
            new OrganizationDocumentsSectionDto(
                W9: ValidDocSlot(),
                DisclosureForm: ValidDocSlot(),
                ProfessionalLiability: ValidDocSlot(),
                CommercialLiability: ValidDocSlot(),
                WorkersCompensation: ValidDocSlot(),
                CyberLiabilityApplicable: false,
                CyberLiability: new OrganizationDocumentSlotDto(null, null, null)),
            new OrganizationDisclosuresSectionDto(
                AppealNoticeAcknowledged: true,
                FiveYearOrgLiabilityClaims: ThreeOptionDisclosureChoice.No,
                FiveYearOrgLiabilityClaimsExplanation: null,
                OrgAccreditationRevokedOrLimited: ThreeOptionDisclosureChoice.No,
                OrgAccreditationRevokedOrLimitedExplanation: null,
                ActionPendingCurrentAccreditation: ThreeOptionDisclosureChoice.No,
                ActionPendingCurrentAccreditationExplanation: null,
                ActionPendingOrgLicense: YesNoDisclosureChoice.No,
                ActionPendingOrgLicenseExplanation: null,
                OrgMedicaidSanctions: YesNoDisclosureChoice.No,
                OrgMedicaidSanctionsExplanation: null,
                OrgMedicareSanctions: YesNoDisclosureChoice.No,
                OrgMedicareSanctionsExplanation: null,
                OrgInsuranceInitiallyRefused: YesNoDisclosureChoice.No,
                OrgInsuranceInitiallyRefusedExplanation: null,
                OrgDefendantSudPayment50k: YesNoDisclosureChoice.No,
                OrgDefendantSudPayment50kExplanation: null,
                OrgMalpracticeClaimsSud: YesNoDisclosureChoice.No,
                OrgMalpracticeClaimsSudExplanation: null,
                CredentialingAcknowledgement: true,
                AttestationSignature: "Marcus Vance",
                AttestationDate: new DateOnly(2026, 12, 8)),
            new OrganizationPsvSectionDto(
                PsvId: "PSV-ORG-2026-001",
                PsvType: "Initial",
                PsvExpirationDate: new DateOnly(2028, 12, 8),
                OneHundredEightyDaysPassed: false,
                PsvSubscriptionDeadline: new DateOnly(2027, 6, 8),
                DaysUntilSubscriptionDeadline: 182,
                PsvRecordStatus: OrganizationPsvStatusCode.Complete,
                PsvCreationDate: new DateOnly(2026, 12, 1),
                PsvCompletionDate: new DateOnly(2026, 12, 8),
                PrimarySourceVerifier: "Jane Doe, CVO Specialist",
                PsvOwner: "Region 4 CVO",
                VerifierAccreditingOrganization: "CARF",
                OtherAccreditingOrganization: null,
                MdhhsSanctionedProviderCheck: true,
                MdhhsSanctionedDocumentRef: SampleDocRef(),
                OfficeOfInspectorGeneralCheck: true,
                OigDocumentRef: SampleDocRef(),
                SamGovCheck: true,
                SamGovDocumentRef: SampleDocRef(),
                LaraUploaded: false,
                LaraLicenseType: null,
                LaraDocumentRef: null,
                ProofOfAccreditationVerified: true,
                DisciplinaryStatusChecked: true,
                OrgLiabilityClaimsVerified: true,
                OnSiteQualityAssessmentCompleted: true));
}
