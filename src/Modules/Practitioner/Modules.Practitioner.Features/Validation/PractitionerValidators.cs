namespace Modules.Practitioner.Features.Validation;

public sealed class PatchPractitionerDraftValidator : AbstractValidator<PatchPractitionerDraftRequest>
{
    public PatchPractitionerDraftValidator()
    {
        RuleFor(request => request.ProfileDocument)
            .NotNull();

        When(request => request.ProfileDocument is not null, () =>
        {
            RuleFor(request => request.ProfileDocument.PractitionerIdentity.FirstName)
                .MaximumLength(100);

            RuleFor(request => request.ProfileDocument.PractitionerIdentity.MiddleName)
                .MaximumLength(1);

            RuleFor(request => request.ProfileDocument.PractitionerIdentity.LastName)
                .MaximumLength(100);

            RuleFor(request => request.ProfileDocument.SubmissionDetails.SalesforceProfileId)
                .MaximumLength(18);

            RuleFor(request => request.ProfileDocument.PractitionerIdentity.IndividualNpi)
                .MaximumLength(10)
                .Must(npi => string.IsNullOrWhiteSpace(npi) || npi.All(char.IsDigit))
                .WithMessage("Individual NPI must contain numeric digits only.");

            RuleForEach(request => request.ProfileDocument.LicensesAndCertifications)
                .ChildRules(licenseRules =>
                {
                    licenseRules.RuleFor(item => item.LicenseCertificationType)
                        .IsInEnum();
                });

            RuleFor(request => request.ProfileDocument.PsvDetails.PsvRecordStatus)
                .IsInEnum();
        });
    }
}

public sealed class CompletePractitionerValidator : AbstractValidator<PractitionerDocumentDto>
{
    public CompletePractitionerValidator()
    {
        RuleFor(document => document.SubmissionDetails.SubmissionDate)
            .NotNull()
            .WithMessage("Submission Date is required.");

        RuleFor(document => document.PractitionerIdentity.FirstName)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(document => document.PractitionerIdentity.MiddleName)
            .MaximumLength(1)
            .When(document => !string.IsNullOrEmpty(document.PractitionerIdentity.MiddleName));

        RuleFor(document => document.PractitionerIdentity.LastName)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(document => document.PractitionerIdentity.DateOfBirth)
            .NotNull()
            .WithMessage("Date of Birth is required.");

        RuleFor(document => document.PractitionerIdentity.TaxIdRaw)
            .Must(taxId => CountDigits(taxId) == 9)
            .WithMessage("Tax ID # must be exactly 9 numeric digits.");

        RuleFor(document => document.PractitionerIdentity.IndividualNpi)
            .Must(npi => CountDigits(npi) == 10)
            .WithMessage("Individual Practitioner NPI must be exactly 10 numeric digits.");

        When(document => document.PractitionerIdentity.IsMedicareProvider, () =>
        {
            RuleFor(document => document.PractitionerIdentity.MedicareNumber)
                .NotEmpty()
                .WithMessage("Medicare Number is required when Medicare Provider is selected.");
        });

        // Addresses & County validation
        RuleFor(document => document.OfficeAddress.Street1)
            .NotEmpty()
            .WithMessage("Primary Office Street 1 is required.");

        RuleFor(document => document.OfficeAddress.City)
            .NotEmpty()
            .WithMessage("Primary Office City is required.");

        RuleFor(document => document.OfficeAddress.State)
            .NotEmpty()
            .WithMessage("Primary Office State is required.");

        RuleFor(document => document.OfficeAddress.ZipCode)
            .NotEmpty()
            .WithMessage("Primary Office Zip Code is required.");

        RuleFor(document => document.OfficeAddress.County)
            .NotEmpty()
            .Must(IsValidCountyName)
            .WithMessage("Office County must be a valid county name (entries like 'USA' are rejected).");

        When(document => !document.SameAsOfficeAddress, () =>
        {
            RuleFor(document => document.HomeAddress.Street1)
                .NotEmpty()
                .WithMessage("Home Street 1 is required when not same as Office Address.");

            RuleFor(document => document.HomeAddress.City)
                .NotEmpty()
                .WithMessage("Home City is required when not same as Office Address.");

            RuleFor(document => document.HomeAddress.State)
                .NotEmpty()
                .WithMessage("Home State is required when not same as Office Address.");

            RuleFor(document => document.HomeAddress.ZipCode)
                .NotEmpty()
                .WithMessage("Home Zip Code is required when not same as Office Address.");

            RuleFor(document => document.HomeAddress.County)
                .NotEmpty()
                .Must(IsValidCountyName)
                .WithMessage("Home County must be a valid county name.");
        });

        // Repeating Education Records: when present, all 4 fields required
        RuleForEach(document => document.EducationRecords)
            .ChildRules(education =>
            {
                education.RuleFor(item => item.Degree)
                    .NotEmpty()
                    .WithMessage("Education Degree is required.");
                education.RuleFor(item => item.CollegeName)
                    .NotEmpty()
                    .WithMessage("College / University Name is required.");
                education.RuleFor(item => item.CollegeAddress)
                    .NotEmpty()
                    .WithMessage("College / University Address is required.");
                education.RuleFor(item => item.GraduationDate)
                    .NotNull()
                    .WithMessage("Graduation Date is required.");
            });

        // Repeating Post-Graduate Medical Training: when present, all 6 fields required
        RuleForEach(document => document.PostGraduateMedicalTrainingRecords)
            .ChildRules(training =>
            {
                training.RuleFor(item => item.HospitalAddress).NotEmpty();
                training.RuleFor(item => item.InstitutionName).NotEmpty();
                training.RuleFor(item => item.TrainingType).NotEmpty();
                training.RuleFor(item => item.Specialty).NotEmpty();
                training.RuleFor(item => item.StartDate).NotNull();
                training.RuleFor(item => item.EndDate).NotNull();
            });

        // Repeating Facility Affiliations: when present, 4 fields + conditional EndDate polarity
        RuleForEach(document => document.HospitalAffiliations)
            .ChildRules(affiliation =>
            {
                affiliation.RuleFor(item => item.HospitalName).NotEmpty();
                affiliation.RuleFor(item => item.HospitalAddress).NotEmpty();
                affiliation.RuleFor(item => item.Category).NotEmpty();
                affiliation.RuleFor(item => item.StartDate).NotNull();

                affiliation.When(item => !item.IsCurrentAffiliation, () =>
                {
                    affiliation.RuleFor(item => item.EndDate)
                        .NotNull()
                        .WithMessage("End Date is required when Facility Affiliation is not current.");
                });

                affiliation.When(item => item.IsCurrentAffiliation, () =>
                {
                    affiliation.RuleFor(item => item.EndDate)
                        .Null()
                        .WithMessage("End Date must be cleared when Facility Affiliation is marked current.");
                });
            });

        // Repeating Licenses & Certifications (min 1 required + 3-way branching)
        RuleFor(document => document.LicensesAndCertifications)
            .NotEmpty()
            .WithMessage("At least one License or Certification record is required.");

        RuleForEach(document => document.LicensesAndCertifications)
            .ChildRules(license =>
            {
                license.RuleFor(item => item.LicenseCertificationType).IsInEnum();
                license.RuleFor(item => item.ExpirationDate).NotNull();
                license.RuleFor(item => item.Status)
                    .NotEmpty()
                    .WithMessage("License / Certification status is required.");
                license.RuleFor(item => item.DocumentRef)
                    .Must(HasAttachedPdf)
                    .WithMessage("License / Certification PDF must be attached.");

                license.When(
                    item => item.LicenseCertificationType == LicenseCertificationTypeCode.License,
                    () =>
                    {
                        license.RuleFor(item => item.LaraLicenseType)
                            .NotEmpty()
                            .WithMessage("A LARA License Type is required.");

                        license.When(
                            item => string.Equals(item.LaraLicenseType, "Other", StringComparison.Ordinal),
                            () =>
                            {
                                license.RuleFor(item => item.OtherLicenseType)
                                    .NotEmpty()
                                    .WithMessage("Other License Type must be specified when 'Other' is selected.");
                            });
                    });

                license.When(
                    item => item.LicenseCertificationType == LicenseCertificationTypeCode.Certification,
                    () =>
                    {
                        license.RuleFor(item => item.BoardCertification)
                            .NotEmpty()
                            .WithMessage("A Board Certification is required.");

                        license.When(
                            item => string.Equals(item.BoardCertification, "Other", StringComparison.Ordinal),
                            () =>
                            {
                                license.RuleFor(item => item.OtherBoardCertification)
                                    .NotEmpty()
                                    .WithMessage("Other Board Certification must be specified when 'Other' is selected.");
                            });
                    });

                license.When(
                    item => item.LicenseCertificationType == LicenseCertificationTypeCode.NursingCertification,
                    () =>
                    {
                        license.RuleFor(item => item.NursingCertification)
                            .NotEmpty()
                            .WithMessage("A Nursing Certification from the MDHHS catalog is required.");
                    });
            });

        // Specialties & Background Documents
        RuleFor(document => document.ProfessionalBackground.Specialties)
            .NotEmpty()
            .WithMessage("Select at least one Specialty.");
        RuleFor(document => document.ProfessionalBackground.LanguagesSpoken)
            .NotEmpty()
            .WithMessage("Select at least one spoken language.");
        RuleFor(document => document.ProfessionalBackground.CulturalCompetencyTrained)
            .NotEmpty()
            .WithMessage("Cultural competency response is required.");
        When(
            document => string.Equals(
                document.ProfessionalBackground.CulturalCompetencyTrained,
                "Yes",
                StringComparison.OrdinalIgnoreCase),
            () =>
            {
                RuleFor(document => document.ProfessionalBackground.CulturalCompetencyDetails)
                    .NotEmpty()
                    .WithMessage("Cultural competency training details are required when trained.");
            });
        RuleFor(document => document.ProfessionalBackground.CurrentMalpracticeInsuranceCoverage)
            .NotEmpty()
            .WithMessage("Current Malpractice Insurance Coverage response is required.");

        RuleFor(document => document.ProfessionalBackground.CertificateOfLiability)
            .Equal(true)
            .WithMessage("Certificate of Liability coverage is required.");

        When(
            document => document.ProfessionalBackground.Specialties.Contains("Other", StringComparer.Ordinal),
            () =>
            {
                RuleFor(document => document.ProfessionalBackground.OtherSpecialty)
                    .NotEmpty()
                    .WithMessage("Other Specialty must be specified when 'Other' is selected.");
            });

        When(document => document.ProfessionalBackground.CertificateOfLiability, () =>
        {
            RuleFor(document => document.ProfessionalBackground.CertificateOfLiabilityExpirationDate)
                .NotNull()
                .WithMessage("Certificate of Liability expiration date is required.");

            RuleFor(document => document.ProfessionalBackground.CertificateOfLiabilityDocumentRef)
                .Must(HasAttachedPdf)
                .WithMessage("Certificate of Liability PDF must be attached.");
        });

        When(
            document => string.Equals(
                document.ProfessionalBackground.CurrentMalpracticeInsuranceCoverage,
                "Yes",
                StringComparison.OrdinalIgnoreCase),
            () =>
            {
                RuleFor(document => document.ProfessionalBackground.MalpracticeExpirationDate)
                    .NotNull()
                    .WithMessage("Malpractice Insurance expiration date is required.");

                RuleFor(document => document.ProfessionalBackground.MalpracticeDocumentRef)
                    .Must(HasAttachedPdf)
                    .WithMessage("Malpractice Insurance PDF must be attached.");
            });

        When(
            document => string.Equals(
                document.ProfessionalBackground.CurrentMalpracticeInsuranceCoverage,
                "No",
                StringComparison.OrdinalIgnoreCase),
            () =>
            {
                RuleFor(document => document.ProfessionalBackground.MalpracticeExplanation)
                    .NotEmpty()
                    .WithMessage("Explanation is required when Current Malpractice Insurance Coverage is 'No'.");
            });

        // Step 4: Work History
        RuleFor(document => document.WorkHistory.FiveYearWorkHistory)
            .Equal(true)
            .WithMessage("5-Year Work History attestation is required.");

        RuleFor(document => document.WorkHistory.FiveYearWorkHistoryDocumentRef)
            .Must(HasAttachedPdf)
            .WithMessage("5-Year Work History / Resume PDF must be attached.");

        When(
            document => string.Equals(
                document.WorkHistory.SixMonthEmploymentGap,
                "Yes",
                StringComparison.OrdinalIgnoreCase),
            () =>
            {
                RuleFor(document => document.WorkHistory.GapStartDate)
                    .NotNull()
                    .WithMessage("Employment Gap Start Date is required.");
                RuleFor(document => document.WorkHistory.GapEndDate)
                    .NotNull()
                    .WithMessage("Employment Gap End Date is required.");
                RuleFor(document => document.WorkHistory.GapActivity)
                    .NotEmpty()
                    .WithMessage("Employment Gap Activity is required.");
                RuleFor(document => document.WorkHistory.GapReason)
                    .NotEmpty()
                    .WithMessage("Employment Gap Reason is required.");
            });

        // Step 4: Exact Disclosure Polarities
        RuleFor(document => document.DisclosuresAndAttestations.CanPerformEssentialDuties)
            .NotEmpty()
            .WithMessage("Can Perform Essential Duties response is required.");
        RuleFor(document => document.DisclosuresAndAttestations.LackOfPresentIllegalDrugUse)
            .NotEmpty()
            .WithMessage("Present Illegal Drug Use response is required.");
        RuleFor(document => document.DisclosuresAndAttestations.HistoryOfLossOfLicense)
            .NotEmpty()
            .WithMessage("History of Loss of License response is required.");
        RuleFor(document => document.DisclosuresAndAttestations.HistoryOfFelonyConvictions)
            .NotEmpty()
            .WithMessage("History of Felony Convictions response is required.");
        RuleFor(document => document.DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivileges)
            .NotEmpty()
            .WithMessage("History of Loss or Limitations of Privileges response is required.");
        RuleFor(document => document.DisclosuresAndAttestations.AppealNoticeAcknowledged)
            .Equal(true)
            .WithMessage("Appeal notice acknowledgement is required.");

        When(
            document => string.Equals(
                document.DisclosuresAndAttestations.CanPerformEssentialDuties,
                "No",
                StringComparison.OrdinalIgnoreCase),
            () =>
            {
                RuleFor(document => document.DisclosuresAndAttestations.CanPerformEssentialDutiesReason)
                    .NotEmpty()
                    .WithMessage("Reason is required when 'Can Perform Essential Duties' is 'No'.");
            });

        When(
            document => string.Equals(
                document.DisclosuresAndAttestations.LackOfPresentIllegalDrugUse,
                "No",
                StringComparison.OrdinalIgnoreCase),
            () =>
            {
                RuleFor(document => document.DisclosuresAndAttestations.LackOfPresentIllegalDrugUseExplanation)
                    .NotEmpty()
                    .WithMessage("Explanation is required when 'Lack of Present Illegal Drug Use' is 'No'.");
            });

        When(
            document => string.Equals(
                document.DisclosuresAndAttestations.HistoryOfLossOfLicense,
                "Yes",
                StringComparison.OrdinalIgnoreCase),
            () =>
            {
                RuleFor(document => document.DisclosuresAndAttestations.HistoryOfLossOfLicenseExplanation)
                    .NotEmpty()
                    .WithMessage("Explanation is required when 'History of Loss of License' is 'Yes'.");
            });

        When(
            document => string.Equals(
                document.DisclosuresAndAttestations.HistoryOfFelonyConvictions,
                "Yes",
                StringComparison.OrdinalIgnoreCase),
            () =>
            {
                RuleFor(document => document.DisclosuresAndAttestations.HistoryOfFelonyConvictionsExplanation)
                    .NotEmpty()
                    .WithMessage("Explanation is required when 'History of Felony Convictions' is 'Yes'.");
            });

        When(
            document => string.Equals(
                document.DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivileges,
                "Yes",
                StringComparison.OrdinalIgnoreCase),
            () =>
            {
                RuleFor(document => document.DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivilegesExplanation)
                    .NotEmpty()
                    .WithMessage("Explanation is required when 'History of Loss or Limitations of Privileges' is 'Yes'.");
            });

        RuleFor(document => document.DisclosuresAndAttestations.AttestationSignature)
            .NotEmpty()
            .WithMessage("Applicant typed Attestation e-Signature is required.");

        // Step 5: PSV Rules
        RuleFor(document => document.PsvDetails.PsvRecordStatus)
            .Equal(PractitionerPsvStatusCode.Complete)
            .WithMessage("Practitioner PSV status must be Complete.");
        RuleFor(document => document.PsvDetails.VerifierAccreditingOrganization)
            .NotEmpty()
            .WithMessage("Verifier Accrediting Organization is required.");

        When(
            document => string.Equals(
                document.PsvDetails.VerifierAccreditingOrganization,
                "Other",
                StringComparison.OrdinalIgnoreCase),
            () =>
            {
                RuleFor(document => document.PsvDetails.OtherAccreditingOrganization)
                    .NotEmpty()
                    .WithMessage("Other Verifier Accrediting Organization details are required.");
            });

        // 1-of-2 Background Check OR-rule
        RuleFor(document => document.PsvDetails)
            .Must(psv =>
                (psv.IchatBackgroundCheck && HasAttachedPdf(psv.IchatDocumentRef)) ||
                (psv.WorkforceBackgroundCheck && HasAttachedPdf(psv.WorkforceDocumentRef)))
            .WithMessage("At least 1 of 2 Background Checks (ICHAT or Workforce) must be checked with an attached PDF.");

        // 1-of-6 Education/LARA OR-rule
        RuleFor(document => document.PsvDetails)
            .Must(psv =>
                (psv.LaraUploaded && HasAttachedPdf(psv.LaraDocumentRef)) ||
                (psv.OfficialTranscript && HasAttachedPdf(psv.OfficialTranscriptDocumentRef)) ||
                (psv.DegreeVerification && HasAttachedPdf(psv.DegreeVerificationDocumentRef)) ||
                (psv.Ecfmg && HasAttachedPdf(psv.EcfmgDocumentRef)) ||
                (psv.AmaVerification && HasAttachedPdf(psv.AmaDocumentRef)) ||
                (psv.AoaVerification && HasAttachedPdf(psv.AoaDocumentRef)))
            .WithMessage("At least 1 of 6 Education/LARA verification items must be checked with an attached PDF.");

        When(document => document.PsvDetails.LaraUploaded, () =>
        {
            RuleFor(document => document.PsvDetails.LaraLicenseType)
                .NotEmpty()
                .WithMessage("PSV LARA License Type is required when LARA Uploaded is selected.");
        });

        // 5-of-5 Mandatory Registry Checks
        RuleFor(document => document.PsvDetails.MdhhsSanctionedProviderCheck)
            .Equal(true)
            .WithMessage("MDHHS Sanctioned Provider Check is mandatory.");
        RuleFor(document => document.PsvDetails.MdhhsSanctionedDocumentRef)
            .Must(HasAttachedPdf)
            .WithMessage("MDHHS Sanctioned Provider Check PDF is required.");

        RuleFor(document => document.PsvDetails.OfficeOfInspectorGeneralCheck)
            .Equal(true)
            .WithMessage("Office of Inspector General (OIG) Check is mandatory.");
        RuleFor(document => document.PsvDetails.OigDocumentRef)
            .Must(HasAttachedPdf)
            .WithMessage("OIG Check PDF is required.");

        RuleFor(document => document.PsvDetails.SamGovCheck)
            .Equal(true)
            .WithMessage("SAM.gov Check is mandatory.");
        RuleFor(document => document.PsvDetails.SamGovDocumentRef)
            .Must(HasAttachedPdf)
            .WithMessage("SAM.gov Check PDF is required.");

        RuleFor(document => document.PsvDetails.MiPublicSexOffenderRegistryCheck)
            .Equal(true)
            .WithMessage("Michigan Public Sex Offender Registry Check is mandatory.");
        RuleFor(document => document.PsvDetails.MiPsorDocumentRef)
            .Must(HasAttachedPdf)
            .WithMessage("MI Public Sex Offender Registry PDF is required.");

        RuleFor(document => document.PsvDetails.NationalSexOffenderRegistryCheck)
            .Equal(true)
            .WithMessage("National Sex Offender Registry Check is mandatory.");
        RuleFor(document => document.PsvDetails.NationalPsorDocumentRef)
            .Must(HasAttachedPdf)
            .WithMessage("National Sex Offender Registry PDF is required.");
    }

    private static int CountDigits(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return 0;
        }

        return rawValue.Count(char.IsDigit);
    }

    private static bool IsValidCountyName(string? countyName)
    {
        if (string.IsNullOrWhiteSpace(countyName))
        {
            return false;
        }

        return !PractitionerCatalogs.InvalidCountyEntries.Contains(countyName.Trim());
    }

    private static bool HasAttachedPdf(PractitionerDocumentReferenceDto? documentReference) =>
        documentReference?.DocumentId is { } documentId && documentId != Guid.Empty;
}
