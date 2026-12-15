namespace Modules.Organization.Features.Validation;

public sealed class PatchOrganizationDraftValidator : AbstractValidator<PatchOrganizationDraftRequest>
{
    public PatchOrganizationDraftValidator()
    {
        RuleFor(request => request.ProfileDocument).NotNull();

        RuleFor(request => request.ProfileDocument.OrganizationDetails.LegalOrganizationName)
            .MaximumLength(200)
            .When(request => request.ProfileDocument?.OrganizationDetails.LegalOrganizationName is not null);

        RuleFor(request => request.ProfileDocument.OrganizationDetails.OrganizationNpi)
            .MaximumLength(20)
            .When(request => request.ProfileDocument?.OrganizationDetails.OrganizationNpi is not null);

        RuleFor(request => request.ProfileDocument.OrganizationDetails.TaxIdRaw)
            .MaximumLength(20)
            .When(request => request.ProfileDocument?.OrganizationDetails.TaxIdRaw is not null);
    }
}

public sealed class CompleteOrganizationValidator : AbstractValidator<OrganizationDocumentDto>
{
    public CompleteOrganizationValidator()
    {
        ConfigureStep1Rules();
        ConfigureStep2ServiceLocationRules();
        ConfigureStep3AccreditationAndDocumentRules();
        ConfigureStep4DisclosuresAndAttestationRules();
        ConfigureStep5PsvRules();
    }

    private void ConfigureStep1Rules()
    {
        RuleFor(document => document.OrganizationDetails.LegalOrganizationName)
            .NotEmpty()
            .MaximumLength(200)
            .WithMessage("Legal Organization Name is required.");

        RuleFor(document => document.OrganizationDetails.TaxIdRaw)
            .Must(taxId => CountDigits(taxId) == 9)
            .WithMessage("Tax ID # must contain exactly 9 numeric digits.");

        RuleFor(document => document.OrganizationDetails.OrganizationNpi)
            .Must(npi => CountDigits(npi) == 10)
            .When(document => !string.IsNullOrWhiteSpace(document.OrganizationDetails.OrganizationNpi))
            .WithMessage("Organization NPI must contain exactly 10 numeric digits when provided.");

        RuleFor(document => document.OrganizationDetails.PrimaryEmail)
            .NotEmpty()
            .EmailAddress()
            .WithMessage("Primary Organization Email must be a valid email address.");

        RuleFor(document => document.OrganizationDetails.LanguagesSpoken)
            .Must(languages => languages is not null && languages.Count > 0)
            .WithMessage("Select at least one spoken language.");

        When(
            document => document.OrganizationDetails.HasSpecialtyKnownFor,
            () =>
            {
                RuleFor(document => document.OrganizationDetails.Specialties)
                    .Must(specialties => specialties is not null && specialties.Count > 0)
                    .WithMessage("At least one Specialty is required when Specialty known for is checked.");

                RuleFor(document => document.OrganizationDetails.SpecialtyOther)
                    .NotEmpty()
                    .When(document => document.OrganizationDetails.Specialties.Any(specialty =>
                        string.Equals(specialty, OrganizationCatalogs.SpecialtyOtherValue, StringComparison.OrdinalIgnoreCase)))
                    .WithMessage("Specify Other Specialty details when 'Other (Specify)' is selected.");
            });

        RuleFor(document => document.OfficeAddress.Street1)
            .NotEmpty()
            .WithMessage("Primary Office Street is required.");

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
            .Must(county => !string.IsNullOrWhiteSpace(county) &&
                !OrganizationCatalogs.InvalidCountyEntries.Contains(county.Trim()))
            .WithMessage("Primary Office County must be a valid county name (never 'USA').");

        RuleFor(document => document.OrganizationDetails.OfficePhone)
            .NotEmpty()
            .WithMessage("Primary Office Phone Number is required.");

        RuleFor(document => document.CredentialingContacts)
            .Must(contacts => contacts is not null && contacts.Count > 0)
            .WithMessage("At least one Credentialing Contact is required.");

        RuleFor(document => document.CredentialingContacts)
            .Must(contacts => contacts is not null && contacts.Any(contact => contact.IsPrimary))
            .WithMessage("At least one Credentialing Contact must be marked Primary Contact.");

        RuleForEach(document => document.CredentialingContacts)
            .ChildRules(contact =>
            {
                contact.RuleFor(item => item.FirstName)
                    .NotEmpty()
                    .WithMessage("Credentialing Contact First Name is required.");

                contact.RuleFor(item => item.LastName)
                    .NotEmpty()
                    .WithMessage("Credentialing Contact Last Name is required.");

                contact.RuleFor(item => item.Role)
                    .NotEmpty()
                    .WithMessage("Credentialing Contact Role is required.");

                contact.RuleFor(item => item.Email)
                    .NotEmpty()
                    .EmailAddress()
                    .WithMessage("Credentialing Contact Email is required and must be valid.");

                contact.RuleFor(item => item.Phone)
                    .NotEmpty()
                    .WithMessage("Credentialing Contact Phone is required.");
            });
    }

    private void ConfigureStep2ServiceLocationRules()
    {
        RuleFor(document => document.ServiceLocations)
            .Must(locations => locations is not null && locations.Count > 0)
            .WithMessage("At least one Service Location is required.");

        RuleForEach(document => document.ServiceLocations)
            .ChildRules(location =>
            {
                location.RuleFor(item => item.AccountSiteId)
                    .NotEmpty()
                    .WithMessage("Account Site selection is required for every Service Location.");

                location.RuleFor(item => item.AccessibilityOther)
                    .NotEmpty()
                    .When(item => item.AccessibilityAccommodations.Any(option =>
                        string.Equals(option, OrganizationCatalogs.GenericOtherValue, StringComparison.OrdinalIgnoreCase)))
                    .WithMessage("Specify Other Accessibility accommodation when 'Other' is selected.");

                location.When(
                    item => item.LicensedFacility,
                    () =>
                    {
                        location.RuleFor(item => item.FacilityLicenseConfirmed)
                            .Equal(true)
                            .WithMessage("Confirm Facility License when Licensed Facility is checked.");

                        location.When(
                            item => item.FacilityLicenseConfirmed,
                            () =>
                            {
                                location.RuleFor(item => item.FacilityLicenseNumber)
                                    .NotEmpty()
                                    .WithMessage("Facility License Number is required.");

                                location.RuleFor(item => item.FacilityLicenseExpiration)
                                    .NotNull()
                                    .WithMessage("Facility License Expiration Date is required.");

                                location.RuleFor(item => item.FacilityLicenseStatus)
                                    .NotEmpty()
                                    .WithMessage("Facility License Status is required.");
                            });
                    });

                location.RuleFor(item => item.FacilityLicenseDocumentRef)
                    .Must(HasValidDocumentRef)
                    .When(item => item.LicensedFacility && item.FacilityLicenseConfirmed)
                    .WithMessage("Facility License PDF evidence is required.");

                location.RuleForEach(item => item.DirectServices)
                    .ChildRules(service =>
                    {
                        service.RuleFor(directService => directService.ServiceListingId)
                            .NotEmpty()
                            .WithMessage("Direct Service requires a Service Listing selection.");

                        service.When(directService => directService.IsCertification, () =>
                        {
                            service.RuleFor(directService => directService.ServiceLocationLicenseNumber)
                                .NotEmpty()
                                .WithMessage("Service Location License Number is required for certification services.");
                            service.RuleFor(directService => directService.ServiceLocationLicenseExpiration)
                                .NotNull()
                                .WithMessage("Service Location License Expiration is required for certification services.");
                            service.RuleFor(directService => directService.ServiceLocationLicenseStatus)
                                .NotEmpty()
                                .WithMessage("Service Location License Status is required for certification services.");
                        });

                        service.When(
                            directService => !string.IsNullOrWhiteSpace(directService.ServiceLocationLicenseNumber),
                            () =>
                            {
                                service.RuleFor(directService => directService.ServiceLocationLicenseExpiration)
                                    .NotNull()
                                    .WithMessage("Service Location License Expiration is required when a Service Location License Number is provided.");
                                service.RuleFor(directService => directService.ServiceLocationLicenseStatus)
                                    .NotEmpty()
                                    .WithMessage("Service Location License Status is required when a Service Location License Number is provided.");
                            });
                    });
            });
    }

    private void ConfigureStep3AccreditationAndDocumentRules()
    {
        When(
            document => document.AccreditationInfo.IsOrganizationAccredited ||
                document.OrganizationDetails.IsOrganizationAccredited,
            () =>
            {
                RuleFor(document => document.AccreditationInfo.AccreditingBody)
                    .NotEmpty()
                    .WithMessage("Accrediting Body is required when the organization is accredited.");

                RuleFor(document => document.AccreditationInfo.AccreditingBodyOther)
                    .NotEmpty()
                    .When(document => string.Equals(
                        document.AccreditationInfo.AccreditingBody,
                        OrganizationCatalogs.GenericOtherValue,
                        StringComparison.OrdinalIgnoreCase))
                    .WithMessage("Specify Other Accrediting Body when 'Other' is selected.");

                RuleFor(document => document.AccreditationInfo.LastAccreditationSurveyDate)
                    .NotNull()
                    .WithMessage("Last Accreditation Survey Date is required.");

                RuleFor(document => document.AccreditationInfo.AccreditationStartDate)
                    .NotNull()
                    .WithMessage("Accreditation Start Date is required.");

                RuleFor(document => document.AccreditationInfo.AccreditationEndDate)
                    .NotNull()
                    .WithMessage("Accreditation End Date is required.");

                When(
                    document => document.AccreditationInfo.ProofOfAccreditation,
                    () =>
                    {
                        RuleFor(document => document.AccreditationInfo.ProofOfAccreditationExpiration)
                            .NotNull()
                            .WithMessage("Proof of Accreditation Expiration Date is required.");

                        RuleFor(document => document.AccreditationInfo.ProofOfAccreditationStatus)
                            .NotEmpty()
                            .WithMessage("Proof of Accreditation Status is required.");
                    });
            });

        ValidateMandatoryDocumentSlot(
            document => document.OrganizationDocuments.W9,
            "W-9",
            nameof(OrganizationDocumentsSectionDto.W9));

        ValidateMandatoryDocumentSlot(
            document => document.OrganizationDocuments.DisclosureForm,
            "Disclosure Form",
            nameof(OrganizationDocumentsSectionDto.DisclosureForm));

        ValidateMandatoryDocumentSlot(
            document => document.OrganizationDocuments.ProfessionalLiability,
            "Professional Liability",
            nameof(OrganizationDocumentsSectionDto.ProfessionalLiability));

        ValidateMandatoryDocumentSlot(
            document => document.OrganizationDocuments.CommercialLiability,
            "Commercial Liability",
            nameof(OrganizationDocumentsSectionDto.CommercialLiability));

        ValidateMandatoryDocumentSlot(
            document => document.OrganizationDocuments.WorkersCompensation,
            "Workers' Compensation",
            nameof(OrganizationDocumentsSectionDto.WorkersCompensation));

        When(
            document => document.OrganizationDocuments.CyberLiabilityApplicable,
            () => ValidateMandatoryDocumentSlot(
                document => document.OrganizationDocuments.CyberLiability,
                "Cyber Liability",
                nameof(OrganizationDocumentsSectionDto.CyberLiability)));
    }

    private void ConfigureStep4DisclosuresAndAttestationRules()
    {
        RuleFor(document => document.OrganizationDisclosuresAndAttestation.AppealNoticeAcknowledged)
            .Equal(true)
            .WithMessage("30-day appeal notice acknowledgement is required.");

        // 3-Option (Yes | No | N/A) Disclosures -> Require explanation when Yes OR NotApplicable (allowed empty only on No)
        RuleFor(document => document.OrganizationDisclosuresAndAttestation.FiveYearOrgLiabilityClaimsExplanation)
            .NotEmpty()
            .When(document => document.OrganizationDisclosuresAndAttestation.FiveYearOrgLiabilityClaims
                is ThreeOptionDisclosureChoice.Yes or ThreeOptionDisclosureChoice.NotApplicable)
            .WithMessage("Explanation for Five-Year Organization Liability Claims is required when Yes or N/A is selected.");

        RuleFor(document => document.OrganizationDisclosuresAndAttestation.OrgAccreditationRevokedOrLimitedExplanation)
            .NotEmpty()
            .When(document => document.OrganizationDisclosuresAndAttestation.OrgAccreditationRevokedOrLimited
                is ThreeOptionDisclosureChoice.Yes or ThreeOptionDisclosureChoice.NotApplicable)
            .WithMessage("Explanation for Accreditation Revoked or Limited is required when Yes or N/A is selected.");

        RuleFor(document => document.OrganizationDisclosuresAndAttestation.ActionPendingCurrentAccreditationExplanation)
            .NotEmpty()
            .When(document => document.OrganizationDisclosuresAndAttestation.ActionPendingCurrentAccreditation
                is ThreeOptionDisclosureChoice.Yes or ThreeOptionDisclosureChoice.NotApplicable)
            .WithMessage("Explanation for Action Pending Against Current Accreditation is required when Yes or N/A is selected.");

        // 2-Option (Yes | No) Disclosures -> Require explanation ONLY when Yes is selected
        RuleFor(document => document.OrganizationDisclosuresAndAttestation.ActionPendingOrgLicenseExplanation)
            .NotEmpty()
            .When(document => document.OrganizationDisclosuresAndAttestation.ActionPendingOrgLicense
                == YesNoDisclosureChoice.Yes)
            .WithMessage("Explanation for Action Pending Against Organization License is required when Yes is selected.");

        RuleFor(document => document.OrganizationDisclosuresAndAttestation.OrgMedicaidSanctionsExplanation)
            .NotEmpty()
            .When(document => document.OrganizationDisclosuresAndAttestation.OrgMedicaidSanctions
                == YesNoDisclosureChoice.Yes)
            .WithMessage("Explanation for Organization Medicaid Sanctions is required when Yes is selected.");

        RuleFor(document => document.OrganizationDisclosuresAndAttestation.OrgMedicareSanctionsExplanation)
            .NotEmpty()
            .When(document => document.OrganizationDisclosuresAndAttestation.OrgMedicareSanctions
                == YesNoDisclosureChoice.Yes)
            .WithMessage("Explanation for Organization Medicare Sanctions is required when Yes is selected.");

        RuleFor(document => document.OrganizationDisclosuresAndAttestation.OrgInsuranceInitiallyRefusedExplanation)
            .NotEmpty()
            .When(document => document.OrganizationDisclosuresAndAttestation.OrgInsuranceInitiallyRefused
                == YesNoDisclosureChoice.Yes)
            .WithMessage("Explanation for Liability Insurance Refused/Cancelled is required when Yes is selected.");

        RuleFor(document => document.OrganizationDisclosuresAndAttestation.OrgDefendantSudPayment50kExplanation)
            .NotEmpty()
            .When(document => document.OrganizationDisclosuresAndAttestation.OrgDefendantSudPayment50k
                == YesNoDisclosureChoice.Yes)
            .WithMessage("Explanation for Defendant SUD Payment >= $50k is required when Yes is selected.");

        RuleFor(document => document.OrganizationDisclosuresAndAttestation.OrgMalpracticeClaimsSudExplanation)
            .NotEmpty()
            .When(document => document.OrganizationDisclosuresAndAttestation.OrgMalpracticeClaimsSud
                == YesNoDisclosureChoice.Yes)
            .WithMessage("Explanation for SUD Malpractice Claims History is required when Yes is selected.");

        RuleFor(document => document.OrganizationDisclosuresAndAttestation.CredentialingAcknowledgement)
            .Equal(true)
            .WithMessage("Credentialing Attestation Acknowledgement checkbox must be checked.");

        RuleFor(document => document.OrganizationDisclosuresAndAttestation.AttestationSignature)
            .NotEmpty()
            .WithMessage("Authorized e-Signature is required.");
    }

    private void ConfigureStep5PsvRules()
    {
        RuleFor(document => document.OrganizationPsvDetails.PsvRecordStatus)
            .Equal(OrganizationPsvStatusCode.Complete)
            .WithMessage("Organization PSV status must be Complete.");

        RuleFor(document => document.OrganizationPsvDetails.PrimarySourceVerifier)
            .NotEmpty()
            .WithMessage("Primary Source Verifier is required.");

        RuleFor(document => document.OrganizationPsvDetails.VerifierAccreditingOrganization)
            .NotEmpty()
            .WithMessage("Verifier Accrediting Organization is required.");

        RuleFor(document => document.OrganizationPsvDetails.OtherAccreditingOrganization)
            .NotEmpty()
            .When(document => string.Equals(
                document.OrganizationPsvDetails.VerifierAccreditingOrganization,
                OrganizationCatalogs.GenericOtherValue,
                StringComparison.OrdinalIgnoreCase))
            .WithMessage("Other Accrediting Organization is required when Verifier Accrediting Organization is 'Other'.");

        // 3-of-3 Mandatory Sanctions Checks + PDFs
        RuleFor(document => document.OrganizationPsvDetails.MdhhsSanctionedProviderCheck)
            .Equal(true)
            .WithMessage("MDHHS Sanctioned Provider Check is mandatory.");

        RuleFor(document => document.OrganizationPsvDetails.MdhhsSanctionedDocumentRef)
            .Must(HasValidDocumentRef)
            .WithMessage("MDHHS Sanctioned Provider Check PDF evidence is required.");

        RuleFor(document => document.OrganizationPsvDetails.OfficeOfInspectorGeneralCheck)
            .Equal(true)
            .WithMessage("Office of Inspector General (OIG) Check is mandatory.");

        RuleFor(document => document.OrganizationPsvDetails.OigDocumentRef)
            .Must(HasValidDocumentRef)
            .WithMessage("OIG Check PDF evidence is required.");

        RuleFor(document => document.OrganizationPsvDetails.SamGovCheck)
            .Equal(true)
            .WithMessage("SAM.gov Check is mandatory.");

        RuleFor(document => document.OrganizationPsvDetails.SamGovDocumentRef)
            .Must(HasValidDocumentRef)
            .WithMessage("SAM.gov Check PDF evidence is required.");

        When(
            document => document.OrganizationPsvDetails.LaraUploaded,
            () =>
            {
                RuleFor(document => document.OrganizationPsvDetails.LaraLicenseType)
                    .NotEmpty()
                    .WithMessage("LARA License Type is required when LARA Uploaded is enabled.");

                RuleFor(document => document.OrganizationPsvDetails.LaraDocumentRef)
                    .Must(HasValidDocumentRef)
                    .WithMessage("LARA PDF evidence is required when LARA Uploaded is enabled.");
            });
    }

    private void ValidateMandatoryDocumentSlot(
        Func<OrganizationDocumentDto, OrganizationDocumentSlotDto> slotSelector,
        string displayLabel,
        string slotPropertyName)
    {
        RuleFor(document => slotSelector(document).DocumentRef)
            .Must(HasValidDocumentRef)
            .OverridePropertyName($"{nameof(OrganizationDocumentDto.OrganizationDocuments)}.{slotPropertyName}.{nameof(OrganizationDocumentSlotDto.DocumentRef)}")
            .WithMessage($"{displayLabel} PDF attachment is required.");

        RuleFor(document => slotSelector(document).ExpirationDate)
            .NotNull()
            .OverridePropertyName($"{nameof(OrganizationDocumentDto.OrganizationDocuments)}.{slotPropertyName}.{nameof(OrganizationDocumentSlotDto.ExpirationDate)}")
            .WithMessage($"{displayLabel} Expiration Date is required.");

        RuleFor(document => slotSelector(document).Status)
            .NotEmpty()
            .OverridePropertyName($"{nameof(OrganizationDocumentDto.OrganizationDocuments)}.{slotPropertyName}.{nameof(OrganizationDocumentSlotDto.Status)}")
            .WithMessage($"{displayLabel} Status is required.");
    }

    private static bool HasValidDocumentRef(OrganizationDocumentReferenceDto? documentRef) =>
        documentRef is not null && documentRef.DocumentId != Guid.Empty;

    private static int CountDigits(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return 0;
        }

        var count = 0;
        foreach (var character in value)
        {
            if (char.IsDigit(character))
            {
                count++;
            }
        }

        return count;
    }
}
