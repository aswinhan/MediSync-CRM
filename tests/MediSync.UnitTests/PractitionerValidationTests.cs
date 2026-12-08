using FluentAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.ActivityAudit.PublicApi.Contracts;
using Modules.Common.Domain.Primitives;
using Modules.Common.Infrastructure.Time;
using Modules.Documents.PublicApi.Abstractions;
using Modules.Documents.PublicApi.Contracts;
using Modules.Practitioner.Domain.Enums;
using Modules.Practitioner.Domain.ValueObjects;
using Modules.Practitioner.Features.Abstractions;
using Modules.Practitioner.Features.Validation;
using Modules.Practitioner.Infrastructure.Persistence;
using Modules.Practitioner.Infrastructure.Security;
using Modules.Practitioner.Infrastructure.Services;
using Modules.Practitioner.PublicApi.Contracts;
using NSubstitute;
using Xunit;

namespace MediSync.UnitTests;

public sealed class PractitionerValidationTests
{
    private readonly PatchPractitionerDraftValidator _draftValidator = new();
    private readonly CompletePractitionerValidator _strictValidator = new();

    [Fact]
    public void DraftValidator_Should_Allow_Minimal_Incomplete_Draft()
    {
        var minimalDraft = CreateValidStrictDocument() with
        {
            PractitionerIdentity = new PractitionerIdentityDto(
                FirstName: "Ebony",
                MiddleName: null,
                LastName: "",
                PreferredName: null,
                DateOfBirth: null,
                TaxIdRaw: null,
                IndividualNpi: null,
                IsMedicareProvider: false,
                MedicareNumber: null,
                CaqhId: null,
                PrimaryEmail: null,
                PhoneNumber: null),
            LicensesAndCertifications = [],
            EducationRecords = [],
        };

        var result = _draftValidator.Validate(new PatchPractitionerDraftRequest(minimalDraft));
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void CompleteValidator_Should_Pass_Valid_104Field_Document()
    {
        var validDocument = CreateValidStrictDocument();
        var result = _strictValidator.Validate(validDocument);
        result.IsValid.Should().BeTrue(
            string.Join(" | ", result.Errors.Select(error => $"{error.PropertyName}: {error.ErrorMessage}")));
    }

    [Theory]
    [InlineData("USA")]
    [InlineData("United States")]
    [InlineData("")]
    public void CompleteValidator_Should_Reject_Invalid_Or_Country_County_Names(string invalidCounty)
    {
        var invalidDoc = CreateValidStrictDocument();
        invalidDoc = invalidDoc with
        {
            OfficeAddress = invalidDoc.OfficeAddress with { County = invalidCounty },
        };

        var result = _strictValidator.Validate(invalidDoc);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName.Contains("OfficeAddress.County"));
    }

    [Fact]
    public void CompleteValidator_Should_Require_MedicareNumber_When_MedicareProvider_Is_True()
    {
        var doc = CreateValidStrictDocument();
        doc = doc with
        {
            PractitionerIdentity = doc.PractitionerIdentity with
            {
                IsMedicareProvider = true,
                MedicareNumber = null,
            },
        };

        var result = _strictValidator.Validate(doc);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName.Contains("MedicareNumber"));
    }

    [Fact]
    public void CompleteValidator_Should_Enforce_Education_4Fields_And_Training_6Fields_When_Present()
    {
        var doc = CreateValidStrictDocument() with
        {
            EducationRecords = [new EducationRecordDto("MSW", "", "Detroit, MI", null)],
            PostGraduateMedicalTrainingRecords =
            [
                new PostGraduateTrainingDto("Residency", "Henry Ford", "", "Psychiatry", null, null),
            ],
        };

        var result = _strictValidator.Validate(doc);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName.Contains("EducationRecords[0].CollegeName"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("EducationRecords[0].GraduationDate"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("PostGraduateMedicalTrainingRecords[0].TrainingType"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("PostGraduateMedicalTrainingRecords[0].StartDate"));
    }

    [Fact]
    public void CompleteValidator_Should_Enforce_HospitalAffiliation_Current_Vs_EndDate_Polarity()
    {
        var pastWithoutEndDate = CreateValidStrictDocument() with
        {
            HospitalAffiliations =
            [
                new HospitalAffiliationDto("DMC", "Detroit, MI", "Active", new DateOnly(2020, 1, 1), null, IsCurrentAffiliation: false),
            ],
        };

        var pastResult = _strictValidator.Validate(pastWithoutEndDate);
        pastResult.IsValid.Should().BeFalse();
        pastResult.Errors.Should().Contain(error => error.PropertyName.Contains("EndDate"));

        var currentWithEndDate = CreateValidStrictDocument() with
        {
            HospitalAffiliations =
            [
                new HospitalAffiliationDto("DMC", "Detroit, MI", "Active", new DateOnly(2020, 1, 1), new DateOnly(2026, 1, 1), IsCurrentAffiliation: true),
            ],
        };

        var currentResult = _strictValidator.Validate(currentWithEndDate);
        currentResult.IsValid.Should().BeFalse();
        currentResult.Errors.Should().Contain(error => error.PropertyName.Contains("EndDate"));
    }

    [Fact]
    public void CompleteValidator_Should_Enforce_3Way_License_Branching_Including_Other_And_Nursing_Catalog()
    {
        var invalidLicenseOther = CreateValidStrictDocument() with
        {
            LicensesAndCertifications =
            [
                new LicenseCertificationDto(
                    LicenseCertificationTypeCode.License,
                    "Other",
                    null,
                    null,
                    null,
                    null,
                    "6801099111",
                    new DateOnly(2022, 1, 1),
                    new DateOnly(2028, 12, 31),
                    "MI",
                    "Active",
                    SampleDocRef()),
            ],
        };

        _strictValidator.Validate(invalidLicenseOther).Errors
            .Should().Contain(error => error.PropertyName.Contains("OtherLicenseType"));

        var invalidCertOther = CreateValidStrictDocument() with
        {
            LicensesAndCertifications =
            [
                new LicenseCertificationDto(
                    LicenseCertificationTypeCode.Certification,
                    null,
                    null,
                    "Other",
                    "",
                    null,
                    "CERT-4421",
                    null,
                    new DateOnly(2028, 12, 31),
                    "MI",
                    "Active",
                    SampleDocRef()),
            ],
        };

        _strictValidator.Validate(invalidCertOther).Errors
            .Should().Contain(error => error.PropertyName.Contains("OtherBoardCertification"));

        var invalidNursing = CreateValidStrictDocument() with
        {
            LicensesAndCertifications =
            [
                new LicenseCertificationDto(
                    LicenseCertificationTypeCode.NursingCertification,
                    null,
                    null,
                    null,
                    null,
                    "NOT-IN-MDHHS-CATALOG",
                    "RN-88412",
                    null,
                    new DateOnly(2028, 12, 31),
                    "MI",
                    "Active",
                    SampleDocRef()),
            ],
        };

        _strictValidator.Validate(invalidNursing).Errors
            .Should().Contain(error => error.PropertyName.Contains("NursingCertification"));

        var validNursing = CreateValidStrictDocument() with
        {
            LicensesAndCertifications =
            [
                new LicenseCertificationDto(
                    LicenseCertificationTypeCode.NursingCertification,
                    null,
                    null,
                    null,
                    null,
                    "PMHNP-BC",
                    "RN-88412",
                    null,
                    new DateOnly(2028, 12, 31),
                    "MI",
                    "Active",
                    SampleDocRef()),
            ],
        };

        _strictValidator.Validate(validNursing).IsValid.Should().BeTrue();
    }

    [Fact]
    public void CompleteValidator_Should_Enforce_Disclosure_Trigger_Polarities_And_Malpractice_WorkHistory_Branches()
    {
        var doc = CreateValidStrictDocument();
        doc = doc with
        {
            ProfessionalBackground = doc.ProfessionalBackground with
            {
                Specialties = ["EMDR", "Other"],
                OtherSpecialty = "",
                CertificateOfLiability = true,
                CertificateOfLiabilityExpirationDate = null,
                CertificateOfLiabilityDocumentRef = null,
                CurrentMalpracticeInsuranceCoverage = "No",
                MalpracticeExplanation = "",
            },
            WorkHistory = doc.WorkHistory with
            {
                SixMonthEmploymentGap = "Yes",
                GapStartDate = null,
                GapActivity = "",
            },
            DisclosuresAndAttestations = doc.DisclosuresAndAttestations with
            {
                CanPerformEssentialDuties = "No",
                CanPerformEssentialDutiesReason = "",
                LackOfPresentIllegalDrugUse = "No",
                LackOfPresentIllegalDrugUseExplanation = "",
                HistoryOfLossOfLicense = "Yes",
                HistoryOfLossOfLicenseExplanation = "",
                HistoryOfFelonyConvictions = "Yes",
                HistoryOfFelonyConvictionsExplanation = "",
                HistoryOfLossOrLimitationsOfPrivileges = "Yes",
                HistoryOfLossOrLimitationsOfPrivilegesExplanation = "",
            },
        };

        var errors = _strictValidator.Validate(doc).Errors.Select(error => error.PropertyName).ToArray();
        errors.Should().Contain(name => name.Contains("OtherSpecialty"));
        errors.Should().Contain(name => name.Contains("CertificateOfLiabilityExpirationDate"));
        errors.Should().Contain(name => name.Contains("MalpracticeExplanation"));
        errors.Should().Contain(name => name.Contains("GapStartDate"));
        errors.Should().Contain(name => name.Contains("CanPerformEssentialDutiesReason"));
        errors.Should().Contain(name => name.Contains("LackOfPresentIllegalDrugUseExplanation"));
        errors.Should().Contain(name => name.Contains("HistoryOfLossOfLicenseExplanation"));
        errors.Should().Contain(name => name.Contains("HistoryOfFelonyConvictionsExplanation"));
        errors.Should().Contain(name => name.Contains("HistoryOfLossOrLimitationsOfPrivilegesExplanation"));
    }

    [Fact]
    public void CompleteValidator_Should_Enforce_Psv_OrRules_And_5Of5_Mandatory_Registries()
    {
        var baseDoc = CreateValidStrictDocument();
        var failingPsvDoc = baseDoc with
        {
            PsvDetails = baseDoc.PsvDetails with
            {
                VerifierAccreditingOrganization = "Other",
                OtherAccreditingOrganization = "",
                IchatBackgroundCheck = false,
                WorkforceBackgroundCheck = false,
                LaraUploaded = true,
                LaraLicenseType = "",
                OfficialTranscript = false,
                DegreeVerification = false,
                Ecfmg = false,
                AmaVerification = false,
                AoaVerification = false,
                SamGovCheck = false,
                NationalPsorDocumentRef = null,
            },
        };

        var result = _strictValidator.Validate(failingPsvDoc);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName.Contains("OtherAccreditingOrganization"));
        result.Errors.Should().Contain(error => error.ErrorMessage.Contains("1 of 2 Background Checks"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("LaraLicenseType"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("SamGovCheck"));
        result.Errors.Should().Contain(error => error.PropertyName.Contains("NationalPsorDocumentRef"));
    }

    [Fact]
    public async Task PatchPsvAsync_Should_Return_423_Locked_When_EditLockedInCrm()
    {
        var dbOptions = new DbContextOptionsBuilder<PractitionerDbContext>()
            .UseInMemoryDatabase($"prac-locked-{Guid.NewGuid():N}")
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
            _draftValidator,
            _strictValidator);

        var actor = new PractitionerActorContext(Guid.NewGuid(), "psv@medisync.local", "PsvVerifier", "127.0.0.1", "corr-1");
        var created = await service.CreateDraftAsync(
            new CreatePractitionerDraftRequest(CreateValidStrictDocument()),
            actor,
            CancellationToken.None);

        await service.UpdateSyncOutcomeAsync(
            created.Value.Id,
            new ApplySalesforceSyncResultRequest(
                PractitionerSyncStatusCode.EditLockedInCrm,
                "a20BZ000001sABCYAU",
                false),
            CancellationToken.None);

        var psvResult = await service.PatchPsvAsync(
            created.Value.Id,
            new PatchPractitionerPsvRequest(CreateValidStrictDocument().PsvDetails),
            ifMatchRowVersion: null,
            actor,
            CancellationToken.None);

        psvResult.IsFailure.Should().BeTrue();
        psvResult.Error.Type.Should().Be(ErrorType.Locked);
    }

    private static PractitionerDocumentReferenceDto SampleDocRef() =>
        new(Guid.NewGuid(), "evidence.pdf", new DateOnly(2028, 12, 31), "Active");

    private static PractitionerDocumentDto CreateValidStrictDocument() =>
        new(
            new SubmissionDetailsDto(new DateOnly(2026, 12, 8), "aswin@medisync.local", "a20BZ000001sABCYAU"),
            new PractitionerIdentityDto(
                "Ebony",
                "R",
                "Reynolds",
                null,
                new DateOnly(1986, 5, 14),
                "38-4922043",
                "1124391891",
                IsMedicareProvider: false,
                MedicareNumber: null,
                CaqhId: "14892011",
                PrimaryEmail: "ebony.reynolds@detroitwayne.org",
                PhoneNumber: "313-555-0192"),
            new AddressDetailsDto("707 W. Milwaukee Ave", "Ste 200", "Detroit", "MI", "48202", "Wayne"),
            new AddressDetailsDto(null, null, null, null, null, null),
            SameAsOfficeAddress: true,
            [
                new EducationRecordDto("MSW", "Wayne State University", "Detroit, MI", new DateOnly(2012, 5, 10)),
            ],
            [],
            [
                new HospitalAffiliationDto("Henry Ford Behavioral", "Detroit, MI", "Active", new DateOnly(2021, 3, 1), null, true),
            ],
            [
                new LicenseCertificationDto(
                    LicenseCertificationTypeCode.License,
                    "Social Worker",
                    null,
                    null,
                    null,
                    null,
                    "6801099111",
                    new DateOnly(2024, 1, 1),
                    new DateOnly(2028, 12, 31),
                    "MI",
                    "Active",
                    SampleDocRef()),
            ],
            new ProfessionalBackgroundDto(
                ["Co-occurring (MH & SUD)"],
                null,
                ["English", "Spanish"],
                "Yes",
                CertificateOfLiability: true,
                CertificateOfLiabilityExpirationDate: new DateOnly(2027, 10, 1),
                CertificateOfLiabilityDocumentRef: SampleDocRef(),
                CurrentMalpracticeInsuranceCoverage: "Yes",
                MalpracticeExpirationDate: new DateOnly(2027, 10, 1),
                MalpracticeDocumentRef: SampleDocRef(),
                MalpracticeExplanation: null,
                MalpracticeCarrier: "ProAssurance",
                MalpracticePolicyNumber: "POL-99210",
                MalpracticeCoverageAmount: "$1M/$3M"),
            new WorkHistoryDto(
                FiveYearWorkHistory: true,
                FiveYearWorkHistoryDocumentRef: SampleDocRef(),
                SixMonthEmploymentGap: "No",
                GapStartDate: null,
                GapEndDate: null,
                GapActivity: null,
                GapReason: null),
            new DisclosuresAndAttestationsDto(
                CanPerformEssentialDuties: "Yes",
                CanPerformEssentialDutiesReason: null,
                LackOfPresentIllegalDrugUse: "Yes",
                LackOfPresentIllegalDrugUseExplanation: null,
                HistoryOfLossOfLicense: "No",
                HistoryOfLossOfLicenseExplanation: null,
                HistoryOfFelonyConvictions: "No",
                HistoryOfFelonyConvictionsExplanation: null,
                HistoryOfLossOrLimitationsOfPrivileges: "No",
                HistoryOfLossOrLimitationsOfPrivilegesExplanation: null,
                AppealNoticeAcknowledged: true,
                CredentialingAcknowledgement: true,
                AttestationSignature: "Ebony Reynolds, LMSW",
                AttestationSignedAtUtc: DateTime.UtcNow),
            new PsvDetailsDto(
                PsvId: "PSV-1024",
                PsvType: "Cred",
                PsvRecordStatus: PractitionerPsvStatusCode.Complete,
                PsvCreationDate: new DateOnly(2026, 12, 1),
                PsvCompletionDate: new DateOnly(2026, 12, 8),
                PsvExpirationDate: new DateOnly(2028, 12, 8),
                PrimarySourceVerifier: "Priya Patel",
                PsvOwner: "Aswin Admin",
                VerifierAccreditingOrganization: "NCQA",
                OtherAccreditingOrganization: null,
                IchatBackgroundCheck: true,
                IchatDocumentRef: SampleDocRef(),
                WorkforceBackgroundCheck: false,
                WorkforceDocumentRef: null,
                MedicareOptOut: false,
                MedicareOptOutDocumentRef: null,
                LaraUploaded: true,
                LaraLicenseType: "Social Worker",
                LaraDocumentRef: SampleDocRef(),
                OfficialTranscript: false,
                OfficialTranscriptDocumentRef: null,
                DegreeVerification: false,
                DegreeVerificationDocumentRef: null,
                Ecfmg: false,
                EcfmgDocumentRef: null,
                AmaVerification: false,
                AmaDocumentRef: null,
                AoaVerification: false,
                AoaDocumentRef: null,
                MdhhsSanctionedProviderCheck: true,
                MdhhsSanctionedDocumentRef: SampleDocRef(),
                OfficeOfInspectorGeneralCheck: true,
                OigDocumentRef: SampleDocRef(),
                SamGovCheck: true,
                SamGovDocumentRef: SampleDocRef(),
                MiPublicSexOffenderRegistryCheck: true,
                MiPsorDocumentRef: SampleDocRef(),
                NationalSexOffenderRegistryCheck: true,
                NationalPsorDocumentRef: SampleDocRef()));
}
