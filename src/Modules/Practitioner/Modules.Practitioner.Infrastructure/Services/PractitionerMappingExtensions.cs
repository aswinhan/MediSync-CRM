namespace Modules.Practitioner.Infrastructure.Services;

internal static class PractitionerMappingExtensions
{
    public static PractitionerProfileDocument ToDomainDocument(
        this PractitionerDocumentDto dto,
        DateOnly? today = null)
    {
        var effectiveToday = today ?? DateOnly.FromDateTime(DateTime.UtcNow);
        return new()
        {
            SubmissionDetails = new SubmissionDetailsSection
            {
                SubmissionDate = dto.SubmissionDetails.SubmissionDate,
                SubmittedByEmail = dto.SubmissionDetails.SubmittedByEmail,
                SalesforceProfileId = dto.SubmissionDetails.SalesforceProfileId,
            },
            PractitionerIdentity = new PractitionerIdentitySection
            {
                FirstName = dto.PractitionerIdentity.FirstName,
                MiddleName = dto.PractitionerIdentity.MiddleName,
                LastName = dto.PractitionerIdentity.LastName,
                PreferredName = dto.PractitionerIdentity.PreferredName,
                DateOfBirth = dto.PractitionerIdentity.DateOfBirth,
                IndividualNpi = dto.PractitionerIdentity.IndividualNpi,
                IsMedicareProvider = dto.PractitionerIdentity.IsMedicareProvider,
                MedicareNumber = dto.PractitionerIdentity.MedicareNumber,
                CaqhId = dto.PractitionerIdentity.CaqhId,
                PrimaryEmail = dto.PractitionerIdentity.PrimaryEmail,
                PhoneNumber = dto.PractitionerIdentity.PhoneNumber,
            },
            OfficeAddress = dto.OfficeAddress.ToDomainAddress(),
            HomeAddress = dto.HomeAddress.ToDomainAddress(),
            SameAsOfficeAddress = dto.SameAsOfficeAddress,
            EducationRecords = dto.EducationRecords.Select(item => new EducationRecordItem
            {
                Degree = item.Degree,
                CollegeName = item.CollegeName,
                CollegeAddress = item.CollegeAddress,
                GraduationDate = item.GraduationDate,
            }).ToList(),
            PostGraduateMedicalTrainingRecords = dto.PostGraduateMedicalTrainingRecords.Select(item => new PostGraduateTrainingItem
            {
                ProgramName = item.ProgramName,
                InstitutionName = item.InstitutionName,
                TrainingType = item.TrainingType,
                Specialty = item.Specialty,
                StartDate = item.StartDate,
                EndDate = item.EndDate,
            }).ToList(),
            HospitalAffiliations = dto.HospitalAffiliations.Select(item => new HospitalAffiliationItem
            {
                HospitalName = item.HospitalName,
                HospitalAddress = item.HospitalAddress,
                Category = item.Category,
                StartDate = item.StartDate,
                EndDate = item.IsCurrentAffiliation ? null : item.EndDate,
                IsCurrentAffiliation = item.IsCurrentAffiliation,
            }).ToList(),
            LicensesAndCertifications = dto.LicensesAndCertifications.Select(item =>
            {
                var effectiveExpirationDate = item.ExpirationDate ?? item.DocumentRef?.ExpirationDate;
                var computedStatus = ComputeLicenseStatus(effectiveExpirationDate, effectiveToday);
                var docRef = item.DocumentRef.ToDomainDocumentRef();
                if (docRef is not null)
                {
                    docRef.ExpirationDate = effectiveExpirationDate;
                    docRef.Status = computedStatus;
                }

                return new LicenseCertificationItem
                {
                    LicenseCertificationType = (LicenseCertificationType)item.LicenseCertificationType,
                    LaraLicenseType = item.LaraLicenseType,
                    OtherLicenseType = item.OtherLicenseType,
                    BoardCertification = item.BoardCertification,
                    OtherBoardCertification = item.OtherBoardCertification,
                    NursingCertification = item.NursingCertification,
                    LicenseNumber = item.LicenseNumber,
                    IssueDate = item.IssueDate,
                    ExpirationDate = effectiveExpirationDate,
                    IssuingState = item.IssuingState,
                    Status = computedStatus,
                    DocumentRef = docRef,
                };
            }).ToList(),
            ProfessionalBackground = new ProfessionalBackgroundSection
            {
                Specialties = dto.ProfessionalBackground.Specialties.ToList(),
                OtherSpecialty = dto.ProfessionalBackground.OtherSpecialty,
                LanguagesSpoken = dto.ProfessionalBackground.LanguagesSpoken.ToList(),
                CulturalCompetencyTrained = dto.ProfessionalBackground.CulturalCompetencyTrained,
                CulturalCompetencyDetails = dto.ProfessionalBackground.CulturalCompetencyDetails?.Trim(),
                CertificateOfLiability = dto.ProfessionalBackground.CertificateOfLiability,
                CertificateOfLiabilityExpirationDate = dto.ProfessionalBackground.CertificateOfLiabilityExpirationDate,
                CertificateOfLiabilityDocumentRef = dto.ProfessionalBackground.CertificateOfLiabilityDocumentRef.ToDomainDocumentRef(),
                CurrentMalpracticeInsuranceCoverage = dto.ProfessionalBackground.CurrentMalpracticeInsuranceCoverage,
                MalpracticeExpirationDate = dto.ProfessionalBackground.MalpracticeExpirationDate,
                MalpracticeDocumentRef = dto.ProfessionalBackground.MalpracticeDocumentRef.ToDomainDocumentRef(),
                MalpracticeExplanation = dto.ProfessionalBackground.MalpracticeExplanation,
                MalpracticeCarrier = dto.ProfessionalBackground.MalpracticeCarrier,
                MalpracticePolicyNumber = dto.ProfessionalBackground.MalpracticePolicyNumber,
                MalpracticeCoverageAmount = dto.ProfessionalBackground.MalpracticeCoverageAmount,
            },
            WorkHistory = new WorkHistorySection
            {
                FiveYearWorkHistory = dto.WorkHistory.FiveYearWorkHistory,
                FiveYearWorkHistoryDocumentRef = dto.WorkHistory.FiveYearWorkHistoryDocumentRef.ToDomainDocumentRef(),
                SixMonthEmploymentGap = dto.WorkHistory.SixMonthEmploymentGap,
                GapStartDate = dto.WorkHistory.GapStartDate,
                GapEndDate = dto.WorkHistory.GapEndDate,
                GapActivity = dto.WorkHistory.GapActivity,
                GapReason = dto.WorkHistory.GapReason,
            },
            DisclosuresAndAttestations = new DisclosuresAndAttestationsSection
            {
                CanPerformEssentialDuties = dto.DisclosuresAndAttestations.CanPerformEssentialDuties,
                CanPerformEssentialDutiesReason = dto.DisclosuresAndAttestations.CanPerformEssentialDutiesReason,
                LackOfPresentIllegalDrugUse = dto.DisclosuresAndAttestations.LackOfPresentIllegalDrugUse,
                LackOfPresentIllegalDrugUseExplanation = dto.DisclosuresAndAttestations.LackOfPresentIllegalDrugUseExplanation,
                HistoryOfLossOfLicense = dto.DisclosuresAndAttestations.HistoryOfLossOfLicense,
                HistoryOfLossOfLicenseExplanation = dto.DisclosuresAndAttestations.HistoryOfLossOfLicenseExplanation,
                HistoryOfFelonyConvictions = dto.DisclosuresAndAttestations.HistoryOfFelonyConvictions,
                HistoryOfFelonyConvictionsExplanation = dto.DisclosuresAndAttestations.HistoryOfFelonyConvictionsExplanation,
                HistoryOfLossOrLimitationsOfPrivileges = dto.DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivileges,
                HistoryOfLossOrLimitationsOfPrivilegesExplanation = dto.DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivilegesExplanation,
                AppealNoticeAcknowledged = dto.DisclosuresAndAttestations.AppealNoticeAcknowledged,
                CredentialingAcknowledgement = dto.DisclosuresAndAttestations.CredentialingAcknowledgement,
                AttestationSignature = dto.DisclosuresAndAttestations.AttestationSignature,
                AttestationSignedAtUtc = dto.DisclosuresAndAttestations.AttestationSignedAtUtc,
            },
            PsvDetails = dto.PsvDetails.ToDomainPsvDetails(),
        };
    }

    public static string ComputeLicenseStatus(DateOnly? expirationDate, DateOnly? today = null)
    {
        var effectiveToday = today ?? DateOnly.FromDateTime(DateTime.UtcNow);
        return expirationDate.HasValue && expirationDate.Value < effectiveToday
            ? "Expired"
            : "Active";
    }

    public static PsvDetailsSection ToDomainPsvDetails(this PsvDetailsDto dto) =>
        new()
        {
            PsvId = dto.PsvId,
            PsvType = dto.PsvType,
            PsvRecordStatus = (PractitionerPsvStatus)dto.PsvRecordStatus,
            PsvCreationDate = dto.PsvCreationDate,
            PsvCompletionDate = dto.PsvCompletionDate,
            PsvExpirationDate = dto.PsvExpirationDate,
            PrimarySourceVerifier = dto.PrimarySourceVerifier,
            PsvOwner = dto.PsvOwner,
            VerifierAccreditingOrganization = dto.VerifierAccreditingOrganization,
            OtherAccreditingOrganization = dto.OtherAccreditingOrganization,
            IchatBackgroundCheck = dto.IchatBackgroundCheck,
            IchatDocumentRef = dto.IchatDocumentRef.ToDomainDocumentRef(),
            WorkforceBackgroundCheck = dto.WorkforceBackgroundCheck,
            WorkforceDocumentRef = dto.WorkforceDocumentRef.ToDomainDocumentRef(),
            MedicareOptOut = dto.MedicareOptOut,
            MedicareOptOutDocumentRef = dto.MedicareOptOutDocumentRef.ToDomainDocumentRef(),
            LaraUploaded = dto.LaraUploaded,
            LaraLicenseType = dto.LaraLicenseType,
            LaraDocumentRef = dto.LaraDocumentRef.ToDomainDocumentRef(),
            OfficialTranscript = dto.OfficialTranscript,
            OfficialTranscriptDocumentRef = dto.OfficialTranscriptDocumentRef.ToDomainDocumentRef(),
            DegreeVerification = dto.DegreeVerification,
            DegreeVerificationDocumentRef = dto.DegreeVerificationDocumentRef.ToDomainDocumentRef(),
            Ecfmg = dto.Ecfmg,
            EcfmgDocumentRef = dto.EcfmgDocumentRef.ToDomainDocumentRef(),
            AmaVerification = dto.AmaVerification,
            AmaDocumentRef = dto.AmaDocumentRef.ToDomainDocumentRef(),
            AoaVerification = dto.AoaVerification,
            AoaDocumentRef = dto.AoaDocumentRef.ToDomainDocumentRef(),
            McbapVerification = dto.McbapVerification,
            McbapDocumentRef = dto.McbapDocumentRef.ToDomainDocumentRef(),
            MdhhsSanctionedProviderCheck = dto.MdhhsSanctionedProviderCheck,
            MdhhsSanctionedDocumentRef = dto.MdhhsSanctionedDocumentRef.ToDomainDocumentRef(),
            OfficeOfInspectorGeneralCheck = dto.OfficeOfInspectorGeneralCheck,
            OigDocumentRef = dto.OigDocumentRef.ToDomainDocumentRef(),
            SamGovCheck = dto.SamGovCheck,
            SamGovDocumentRef = dto.SamGovDocumentRef.ToDomainDocumentRef(),
            MiPublicSexOffenderRegistryCheck = dto.MiPublicSexOffenderRegistryCheck,
            MiPsorDocumentRef = dto.MiPsorDocumentRef.ToDomainDocumentRef(),
            NationalSexOffenderRegistryCheck = dto.NationalSexOffenderRegistryCheck,
            NationalPsorDocumentRef = dto.NationalPsorDocumentRef.ToDomainDocumentRef(),
        };

    public static PractitionerDocumentDto ToContractDto(
        this PractitionerProfileDocument document,
        string? maskedTaxId = null,
        IReadOnlyDictionary<Guid, long>? documentSizesById = null) =>
        new(
            new SubmissionDetailsDto(
                document.SubmissionDetails.SubmissionDate,
                document.SubmissionDetails.SubmittedByEmail,
                document.SubmissionDetails.SalesforceProfileId),
            new PractitionerIdentityDto(
                document.PractitionerIdentity.FirstName,
                document.PractitionerIdentity.MiddleName,
                document.PractitionerIdentity.LastName,
                document.PractitionerIdentity.PreferredName,
                document.PractitionerIdentity.DateOfBirth,
                maskedTaxId ?? (string.IsNullOrWhiteSpace(document.PractitionerIdentity.TaxIdLast4)
                    ? null
                    : $"***-**-{document.PractitionerIdentity.TaxIdLast4}"),
                document.PractitionerIdentity.IndividualNpi,
                document.PractitionerIdentity.IsMedicareProvider,
                document.PractitionerIdentity.MedicareNumber,
                document.PractitionerIdentity.CaqhId,
                document.PractitionerIdentity.PrimaryEmail,
                document.PractitionerIdentity.PhoneNumber),
            document.OfficeAddress.ToContractAddress(),
            document.HomeAddress.ToContractAddress(),
            document.SameAsOfficeAddress,
            document.EducationRecords.Select(item => new EducationRecordDto(
                item.Degree,
                item.CollegeName,
                item.CollegeAddress,
                item.GraduationDate)).ToArray(),
            document.PostGraduateMedicalTrainingRecords.Select(item => new PostGraduateTrainingDto(
                item.ProgramName,
                item.InstitutionName,
                item.TrainingType,
                item.Specialty,
                item.StartDate,
                item.EndDate)).ToArray(),
            document.HospitalAffiliations.Select(item => new HospitalAffiliationDto(
                item.HospitalName,
                item.HospitalAddress,
                item.Category,
                item.StartDate,
                item.EndDate,
                item.IsCurrentAffiliation)).ToArray(),
            document.LicensesAndCertifications.Select(item =>
            {
                var effectiveExpirationDate = item.ExpirationDate ?? item.DocumentRef?.ExpirationDate;
                var computedStatus = ComputeLicenseStatus(effectiveExpirationDate);
                return new LicenseCertificationDto(
                    (LicenseCertificationTypeCode)item.LicenseCertificationType,
                    item.LaraLicenseType,
                    item.OtherLicenseType,
                    item.BoardCertification,
                    item.OtherBoardCertification,
                    item.NursingCertification,
                    item.LicenseNumber,
                    item.IssueDate,
                    effectiveExpirationDate,
                    item.IssuingState,
                    computedStatus,
                    item.DocumentRef.ToContractDocumentRef(documentSizesById));
            }).ToArray(),
            new ProfessionalBackgroundDto(
                document.ProfessionalBackground.Specialties.ToArray(),
                document.ProfessionalBackground.OtherSpecialty,
                document.ProfessionalBackground.LanguagesSpoken.ToArray(),
                document.ProfessionalBackground.CulturalCompetencyTrained,
                document.ProfessionalBackground.CertificateOfLiability,
                document.ProfessionalBackground.CertificateOfLiabilityExpirationDate,
                document.ProfessionalBackground.CertificateOfLiabilityDocumentRef.ToContractDocumentRef(documentSizesById),
                document.ProfessionalBackground.CurrentMalpracticeInsuranceCoverage,
                document.ProfessionalBackground.MalpracticeExpirationDate,
                document.ProfessionalBackground.MalpracticeDocumentRef.ToContractDocumentRef(documentSizesById),
                document.ProfessionalBackground.MalpracticeExplanation,
                document.ProfessionalBackground.MalpracticeCarrier,
                document.ProfessionalBackground.MalpracticePolicyNumber,
                document.ProfessionalBackground.MalpracticeCoverageAmount,
                document.ProfessionalBackground.CulturalCompetencyDetails),
            new WorkHistoryDto(
                document.WorkHistory.FiveYearWorkHistory,
                document.WorkHistory.FiveYearWorkHistoryDocumentRef.ToContractDocumentRef(documentSizesById),
                document.WorkHistory.SixMonthEmploymentGap,
                document.WorkHistory.GapStartDate,
                document.WorkHistory.GapEndDate,
                document.WorkHistory.GapActivity,
                document.WorkHistory.GapReason),
            new DisclosuresAndAttestationsDto(
                document.DisclosuresAndAttestations.CanPerformEssentialDuties,
                document.DisclosuresAndAttestations.CanPerformEssentialDutiesReason,
                document.DisclosuresAndAttestations.LackOfPresentIllegalDrugUse,
                document.DisclosuresAndAttestations.LackOfPresentIllegalDrugUseExplanation,
                document.DisclosuresAndAttestations.HistoryOfLossOfLicense,
                document.DisclosuresAndAttestations.HistoryOfLossOfLicenseExplanation,
                document.DisclosuresAndAttestations.HistoryOfFelonyConvictions,
                document.DisclosuresAndAttestations.HistoryOfFelonyConvictionsExplanation,
                document.DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivileges,
                document.DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivilegesExplanation,
                document.DisclosuresAndAttestations.AppealNoticeAcknowledged,
                document.DisclosuresAndAttestations.CredentialingAcknowledgement,
                document.DisclosuresAndAttestations.AttestationSignature,
                document.DisclosuresAndAttestations.AttestationSignedAtUtc),
            document.PsvDetails.ToContractPsvDetails(documentSizesById));

    public static PsvDetailsDto ToContractPsvDetails(
        this PsvDetailsSection section,
        IReadOnlyDictionary<Guid, long>? documentSizesById = null) =>
        new(
            section.PsvId,
            section.PsvType,
            (PractitionerPsvStatusCode)section.PsvRecordStatus,
            section.PsvCreationDate,
            section.PsvCompletionDate,
            section.PsvExpirationDate,
            section.PrimarySourceVerifier,
            section.PsvOwner,
            section.VerifierAccreditingOrganization,
            section.OtherAccreditingOrganization,
            section.IchatBackgroundCheck,
            section.IchatDocumentRef.ToContractDocumentRef(documentSizesById),
            section.WorkforceBackgroundCheck,
            section.WorkforceDocumentRef.ToContractDocumentRef(documentSizesById),
            section.MedicareOptOut,
            section.MedicareOptOutDocumentRef.ToContractDocumentRef(documentSizesById),
            section.LaraUploaded,
            section.LaraLicenseType,
            section.LaraDocumentRef.ToContractDocumentRef(documentSizesById),
            section.OfficialTranscript,
            section.OfficialTranscriptDocumentRef.ToContractDocumentRef(documentSizesById),
            section.DegreeVerification,
            section.DegreeVerificationDocumentRef.ToContractDocumentRef(documentSizesById),
            section.Ecfmg,
            section.EcfmgDocumentRef.ToContractDocumentRef(documentSizesById),
            section.AmaVerification,
            section.AmaDocumentRef.ToContractDocumentRef(documentSizesById),
            section.AoaVerification,
            section.AoaDocumentRef.ToContractDocumentRef(documentSizesById),
            section.MdhhsSanctionedProviderCheck,
            section.MdhhsSanctionedDocumentRef.ToContractDocumentRef(documentSizesById),
            section.OfficeOfInspectorGeneralCheck,
            section.OigDocumentRef.ToContractDocumentRef(documentSizesById),
            section.SamGovCheck,
            section.SamGovDocumentRef.ToContractDocumentRef(documentSizesById),
            section.MiPublicSexOffenderRegistryCheck,
            section.MiPsorDocumentRef.ToContractDocumentRef(documentSizesById),
            section.NationalSexOffenderRegistryCheck,
            section.NationalPsorDocumentRef.ToContractDocumentRef(documentSizesById),
            section.McbapVerification,
            section.McbapDocumentRef.ToContractDocumentRef(documentSizesById));

    public static PractitionerSummaryDto ToSummaryDto(this PractitionerProfileEntity entity) =>
        new(
            entity.Id,
            entity.SalesforceProfileId,
            entity.DisplayName,
            entity.ProfileDocument.PractitionerIdentity.PrimaryEmail
                ?? entity.ProfileDocument.SubmissionDetails.SubmittedByEmail
                ?? string.Empty,
            entity.NpiNumber,
            entity.TaxIdLast4,
            entity.CompletionPercentage,
            entity.ProfileStatus.ToString(),
            entity.PsvStatus.ToString(),
            entity.SyncStatus.ToString(),
            entity.LastSyncedAtUtc,
            entity.NearestDocumentExpiryUtc,
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc,
            Convert.ToBase64String(entity.RowVersion));

    public static PractitionerDetailDto ToDetailDto(
        this PractitionerProfileEntity entity,
        IReadOnlyDictionary<Guid, long>? documentSizesById = null) =>
        new(
            entity.Id,
            entity.SalesforceProfileId,
            entity.DisplayName,
            entity.TaxIdLast4,
            entity.NpiNumber,
            (PractitionerProfileStatusCode)entity.ProfileStatus,
            (PractitionerPsvStatusCode)entity.PsvStatus,
            (PractitionerSyncStatusCode)entity.SyncStatus,
            entity.CompletionPercentage,
            entity.NearestDocumentExpiryUtc,
            Convert.ToBase64String(entity.RowVersion),
            entity.ProfileDocument.ToContractDto(documentSizesById: documentSizesById),
            entity.LastPublishedSnapshot?.ToContractDto(documentSizesById: documentSizesById),
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc);

    private static AddressDetailsSection ToDomainAddress(this AddressDetailsDto dto) =>
        new()
        {
            Street1 = dto.Street1,
            Street2 = dto.Street2,
            City = dto.City,
            State = dto.State,
            ZipCode = dto.ZipCode,
            County = dto.County,
        };

    private static AddressDetailsDto ToContractAddress(this AddressDetailsSection section) =>
        new(
            section.Street1,
            section.Street2,
            section.City,
            section.State,
            section.ZipCode,
            section.County);

    private static PractitionerDocumentReference? ToDomainDocumentRef(this PractitionerDocumentReferenceDto? dto) =>
        dto is null
            ? null
            : new PractitionerDocumentReference
            {
                DocumentId = dto.DocumentId,
                FileName = dto.FileName,
                ExpirationDate = dto.ExpirationDate,
                Status = dto.Status,
                SizeBytes = dto.SizeBytes is > 0 ? dto.SizeBytes : null,
            };

    private static PractitionerDocumentReferenceDto? ToContractDocumentRef(
        this PractitionerDocumentReference? entity,
        IReadOnlyDictionary<Guid, long>? documentSizesById = null)
    {
        if (entity is null)
        {
            return null;
        }

        var resolvedSizeBytes = entity.SizeBytes is > 0
            ? entity.SizeBytes
            : entity.DocumentId.HasValue &&
              documentSizesById is not null &&
              documentSizesById.TryGetValue(entity.DocumentId.Value, out var hydratedSize) &&
              hydratedSize > 0
                ? hydratedSize
                : entity.SizeBytes;

        return new PractitionerDocumentReferenceDto(
            entity.DocumentId,
            entity.FileName,
            entity.ExpirationDate,
            entity.Status,
            resolvedSizeBytes);
    }
}
