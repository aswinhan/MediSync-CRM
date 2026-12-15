namespace Modules.Organization.Infrastructure.Services;

public static class OrganizationMappingExtensions
{
    public static OrganizationSummaryDto ToSummaryDto(this OrganizationProfileEntity entity) =>
        new(
            entity.Id,
            entity.SalesforceProfileId,
            entity.LegalOrganizationName,
            entity.PrimaryContactName,
            entity.TaxIdLast4,
            entity.OrganizationNpi,
            entity.CompletionPercentage,
            entity.ProfileStatus.ToString(),
            entity.PsvStatus.ToString(),
            entity.SyncStatus.ToString(),
            entity.LastSyncedAtUtc,
            entity.NearestDocumentExpiryUtc,
            Convert.ToBase64String(entity.RowVersion),
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc);

    public static OrganizationDetailDto ToDetailDto(
        this OrganizationProfileEntity entity,
        IReadOnlyDictionary<Guid, long>? documentSizesById = null)
    {
        var maskedTaxDisplay = string.IsNullOrWhiteSpace(entity.TaxIdLast4)
            ? string.Empty
            : $"**-***{entity.TaxIdLast4}";

        return new OrganizationDetailDto(
            entity.Id,
            entity.SalesforceProfileId,
            entity.LegalOrganizationName,
            entity.TaxIdLast4,
            entity.OrganizationNpi,
            entity.PrimaryContactName,
            entity.ServiceLocationCount,
            entity.DirectServiceCount,
            entity.AccreditingBodySummary,
            (OrganizationProfileStatusCode)entity.ProfileStatus,
            (OrganizationPsvStatusCode)entity.PsvStatus,
            (OrganizationSyncStatusCode)entity.SyncStatus,
            entity.CompletionPercentage,
            entity.NearestDocumentExpiryUtc,
            Convert.ToBase64String(entity.RowVersion),
            entity.ProfileDocument.ToContractDto(maskedTaxDisplay, documentSizesById),
            entity.LastPublishedSnapshot?.ToContractDto(maskedTaxDisplay, documentSizesById),
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc);
    }

    public static OrganizationProfileDocument ToDomainDocument(this OrganizationDocumentDto dto) =>
        new()
        {
            SubmissionDetails = new OrganizationSubmissionDetails
            {
                SubmissionDate = dto.SubmissionDetails.SubmissionDate,
                SubmittedByEmail = dto.SubmissionDetails.SubmittedByEmail?.Trim(),
                SalesforceProfileId = dto.SubmissionDetails.SalesforceProfileId?.Trim(),
            },
            OrganizationDetails = new OrganizationDetailsSection
            {
                LegalOrganizationName = dto.OrganizationDetails.LegalOrganizationName?.Trim(),
                SalesforceProfileId = dto.OrganizationDetails.SalesforceProfileId?.Trim(),
                OrganizationNpi = dto.OrganizationDetails.OrganizationNpi?.Trim(),
                GroupAffiliation = dto.OrganizationDetails.GroupAffiliation?.Trim(),
                Website = dto.OrganizationDetails.Website?.Trim(),
                PrimaryEmail = dto.OrganizationDetails.PrimaryEmail?.Trim(),
                CulturalCompetencyTrained = dto.OrganizationDetails.CulturalCompetencyTrained,
                LanguagesSpoken = dto.OrganizationDetails.LanguagesSpoken
                    .Where(language => !string.IsNullOrWhiteSpace(language))
                    .Select(language => language.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                MedicaidEnrolled = dto.OrganizationDetails.MedicaidEnrolled,
                MedicareEnrolled = dto.OrganizationDetails.MedicareEnrolled,
                InterpretationServicesOffered = dto.OrganizationDetails.InterpretationServicesOffered,
                IsOrganizationAccredited = dto.OrganizationDetails.IsOrganizationAccredited,
                HasSpecialtyKnownFor = dto.OrganizationDetails.HasSpecialtyKnownFor,
                Specialties = dto.OrganizationDetails.Specialties
                    .Where(specialty => !string.IsNullOrWhiteSpace(specialty))
                    .Select(specialty => specialty.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                SpecialtyOther = dto.OrganizationDetails.SpecialtyOther?.Trim(),
                OfficeSecondaryPhone = dto.OrganizationDetails.OfficeSecondaryPhone?.Trim(),
                OfficePhone = dto.OrganizationDetails.OfficePhone?.Trim(),
                OfficeFax = dto.OrganizationDetails.OfficeFax?.Trim(),
            },
            OfficeAddress = new OrganizationAddressDetails
            {
                Street1 = dto.OfficeAddress.Street1?.Trim(),
                Street2 = dto.OfficeAddress.Street2?.Trim(),
                City = dto.OfficeAddress.City?.Trim(),
                State = dto.OfficeAddress.State?.Trim(),
                ZipCode = dto.OfficeAddress.ZipCode?.Trim(),
                County = dto.OfficeAddress.County?.Trim(),
            },
            CredentialingContacts = dto.CredentialingContacts.Select(contact => new CredentialingContactRecord
            {
                FirstName = contact.FirstName?.Trim(),
                LastName = contact.LastName?.Trim(),
                Role = contact.Role?.Trim(),
                Email = contact.Email?.Trim(),
                Phone = contact.Phone?.Trim(),
                IsPrimary = contact.IsPrimary,
            }).ToList(),
            ServiceLocations = dto.ServiceLocations.Select(location => new ServiceLocationRecord
            {
                AccountSiteId = location.AccountSiteId?.Trim(),
                AccountSiteLabel = location.AccountSiteLabel?.Trim(),
                HoursOfOperation = location.HoursOfOperation?.Trim(),
                AccessibilityAccommodations = location.AccessibilityAccommodations
                    .Where(option => !string.IsNullOrWhiteSpace(option))
                    .Select(option => option.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                AccessibilityOther = location.AccessibilityOther?.Trim(),
                LicensedFacility = location.LicensedFacility,
                FacilityLicenseConfirmed = location.FacilityLicenseConfirmed,
                FacilityLicenseNumber = location.FacilityLicenseNumber?.Trim(),
                FacilityLicenseExpiration = location.FacilityLicenseExpiration,
                FacilityLicenseStatus = location.FacilityLicenseStatus?.Trim(),
                FacilityLicenseDocumentRef = location.FacilityLicenseDocumentRef.ToDomainDocumentRef(),
                DirectServices = location.DirectServices.Select(service => new DirectServiceRecord
                {
                    ServiceListingId = service.ServiceListingId?.Trim(),
                    ServiceName = service.ServiceName?.Trim(),
                    IsCertification = service.IsCertification,
                    ServiceLocationLicenseNumber = service.ServiceLocationLicenseNumber?.Trim(),
                    ServiceLocationLicenseExpiration = service.ServiceLocationLicenseExpiration,
                    ServiceLocationLicenseStatus = service.ServiceLocationLicenseStatus?.Trim(),
                }).ToList(),
            }).ToList(),
            AccreditationInfo = new OrganizationAccreditationSection
            {
                IsOrganizationAccredited = dto.AccreditationInfo.IsOrganizationAccredited,
                AccreditingBody = dto.AccreditationInfo.AccreditingBody?.Trim(),
                AccreditingBodyOther = dto.AccreditationInfo.AccreditingBodyOther?.Trim(),
                LastAccreditationSurveyDate = dto.AccreditationInfo.LastAccreditationSurveyDate,
                AccreditationStartDate = dto.AccreditationInfo.AccreditationStartDate,
                AccreditationEndDate = dto.AccreditationInfo.AccreditationEndDate,
                ProofOfAccreditation = dto.AccreditationInfo.ProofOfAccreditation,
                ProofOfAccreditationExpiration = dto.AccreditationInfo.ProofOfAccreditationExpiration,
                ProofOfAccreditationStatus = dto.AccreditationInfo.ProofOfAccreditationStatus?.Trim(),
                ProofOfAccreditationDocumentRef = dto.AccreditationInfo.ProofOfAccreditationDocumentRef.ToDomainDocumentRef(),
            },
            OrganizationDocuments = new OrganizationDocumentsSection
            {
                W9 = dto.OrganizationDocuments.W9.ToDomainSlot(),
                DisclosureForm = dto.OrganizationDocuments.DisclosureForm.ToDomainSlot(),
                ProfessionalLiability = dto.OrganizationDocuments.ProfessionalLiability.ToDomainSlot(),
                CommercialLiability = dto.OrganizationDocuments.CommercialLiability.ToDomainSlot(),
                WorkersCompensation = dto.OrganizationDocuments.WorkersCompensation.ToDomainSlot(),
                CyberLiabilityApplicable = dto.OrganizationDocuments.CyberLiabilityApplicable,
                CyberLiability = dto.OrganizationDocuments.CyberLiability.ToDomainSlot(),
            },
            OrganizationDisclosuresAndAttestation = new OrganizationDisclosuresSection
            {
                AppealNoticeAcknowledged = dto.OrganizationDisclosuresAndAttestation.AppealNoticeAcknowledged,
                FiveYearOrgLiabilityClaims = (ThreeOptionDisclosureAnswer)dto.OrganizationDisclosuresAndAttestation.FiveYearOrgLiabilityClaims,
                FiveYearOrgLiabilityClaimsExplanation = dto.OrganizationDisclosuresAndAttestation.FiveYearOrgLiabilityClaimsExplanation?.Trim(),
                OrgAccreditationRevokedOrLimited = (ThreeOptionDisclosureAnswer)dto.OrganizationDisclosuresAndAttestation.OrgAccreditationRevokedOrLimited,
                OrgAccreditationRevokedOrLimitedExplanation = dto.OrganizationDisclosuresAndAttestation.OrgAccreditationRevokedOrLimitedExplanation?.Trim(),
                ActionPendingCurrentAccreditation = (ThreeOptionDisclosureAnswer)dto.OrganizationDisclosuresAndAttestation.ActionPendingCurrentAccreditation,
                ActionPendingCurrentAccreditationExplanation = dto.OrganizationDisclosuresAndAttestation.ActionPendingCurrentAccreditationExplanation?.Trim(),
                ActionPendingOrgLicense = (YesNoDisclosureAnswer)dto.OrganizationDisclosuresAndAttestation.ActionPendingOrgLicense,
                ActionPendingOrgLicenseExplanation = dto.OrganizationDisclosuresAndAttestation.ActionPendingOrgLicenseExplanation?.Trim(),
                OrgMedicaidSanctions = (YesNoDisclosureAnswer)dto.OrganizationDisclosuresAndAttestation.OrgMedicaidSanctions,
                OrgMedicaidSanctionsExplanation = dto.OrganizationDisclosuresAndAttestation.OrgMedicaidSanctionsExplanation?.Trim(),
                OrgMedicareSanctions = (YesNoDisclosureAnswer)dto.OrganizationDisclosuresAndAttestation.OrgMedicareSanctions,
                OrgMedicareSanctionsExplanation = dto.OrganizationDisclosuresAndAttestation.OrgMedicareSanctionsExplanation?.Trim(),
                OrgInsuranceInitiallyRefused = (YesNoDisclosureAnswer)dto.OrganizationDisclosuresAndAttestation.OrgInsuranceInitiallyRefused,
                OrgInsuranceInitiallyRefusedExplanation = dto.OrganizationDisclosuresAndAttestation.OrgInsuranceInitiallyRefusedExplanation?.Trim(),
                OrgDefendantSudPayment50k = (YesNoDisclosureAnswer)dto.OrganizationDisclosuresAndAttestation.OrgDefendantSudPayment50k,
                OrgDefendantSudPayment50kExplanation = dto.OrganizationDisclosuresAndAttestation.OrgDefendantSudPayment50kExplanation?.Trim(),
                OrgMalpracticeClaimsSud = (YesNoDisclosureAnswer)dto.OrganizationDisclosuresAndAttestation.OrgMalpracticeClaimsSud,
                OrgMalpracticeClaimsSudExplanation = dto.OrganizationDisclosuresAndAttestation.OrgMalpracticeClaimsSudExplanation?.Trim(),
                CredentialingAcknowledgement = dto.OrganizationDisclosuresAndAttestation.CredentialingAcknowledgement,
                AttestationSignature = dto.OrganizationDisclosuresAndAttestation.AttestationSignature?.Trim(),
                AttestationDate = dto.OrganizationDisclosuresAndAttestation.AttestationDate,
            },
            OrganizationPsvDetails = dto.OrganizationPsvDetails.ToDomainPsvDetails(),
        };

    public static OrganizationPsvSection ToDomainPsvDetails(this OrganizationPsvSectionDto dto) =>
        new()
        {
            PsvId = dto.PsvId?.Trim(),
            PsvType = dto.PsvType?.Trim(),
            PsvExpirationDate = dto.PsvExpirationDate,
            OneHundredEightyDaysPassed = dto.OneHundredEightyDaysPassed,
            PsvSubscriptionDeadline = dto.PsvSubscriptionDeadline,
            DaysUntilSubscriptionDeadline = dto.DaysUntilSubscriptionDeadline,
            PsvRecordStatus = (OrganizationPsvStatus)dto.PsvRecordStatus,
            PsvCreationDate = dto.PsvCreationDate,
            PsvCompletionDate = dto.PsvCompletionDate,
            PrimarySourceVerifier = dto.PrimarySourceVerifier?.Trim(),
            PsvOwner = dto.PsvOwner?.Trim(),
            VerifierAccreditingOrganization = dto.VerifierAccreditingOrganization?.Trim(),
            OtherAccreditingOrganization = dto.OtherAccreditingOrganization?.Trim(),
            MdhhsSanctionedProviderCheck = dto.MdhhsSanctionedProviderCheck,
            MdhhsSanctionedDocumentRef = dto.MdhhsSanctionedDocumentRef.ToDomainDocumentRef(),
            OfficeOfInspectorGeneralCheck = dto.OfficeOfInspectorGeneralCheck,
            OigDocumentRef = dto.OigDocumentRef.ToDomainDocumentRef(),
            SamGovCheck = dto.SamGovCheck,
            SamGovDocumentRef = dto.SamGovDocumentRef.ToDomainDocumentRef(),
            LaraUploaded = dto.LaraUploaded,
            LaraLicenseType = dto.LaraLicenseType?.Trim(),
            LaraDocumentRef = dto.LaraDocumentRef.ToDomainDocumentRef(),
            ProofOfAccreditationVerified = dto.ProofOfAccreditationVerified,
            DisciplinaryStatusChecked = dto.DisciplinaryStatusChecked,
            OrgLiabilityClaimsVerified = dto.OrgLiabilityClaimsVerified,
            OnSiteQualityAssessmentCompleted = dto.OnSiteQualityAssessmentCompleted,
        };

    public static OrganizationDocumentDto ToContractDto(
        this OrganizationProfileDocument doc,
        string taxIdDisplayValue,
        IReadOnlyDictionary<Guid, long>? documentSizesById = null) =>
        new(
            new OrganizationSubmissionDetailsDto(
                doc.SubmissionDetails.SubmissionDate,
                doc.SubmissionDetails.SubmittedByEmail,
                doc.SubmissionDetails.SalesforceProfileId),
            new OrganizationDetailsSectionDto(
                doc.OrganizationDetails.LegalOrganizationName,
                doc.OrganizationDetails.SalesforceProfileId,
                taxIdDisplayValue,
                doc.OrganizationDetails.OrganizationNpi,
                doc.OrganizationDetails.GroupAffiliation,
                doc.OrganizationDetails.Website,
                doc.OrganizationDetails.PrimaryEmail,
                doc.OrganizationDetails.CulturalCompetencyTrained,
                doc.OrganizationDetails.LanguagesSpoken.ToArray(),
                doc.OrganizationDetails.MedicaidEnrolled,
                doc.OrganizationDetails.MedicareEnrolled,
                doc.OrganizationDetails.InterpretationServicesOffered,
                doc.OrganizationDetails.IsOrganizationAccredited,
                doc.OrganizationDetails.HasSpecialtyKnownFor,
                doc.OrganizationDetails.Specialties.ToArray(),
                doc.OrganizationDetails.SpecialtyOther,
                doc.OrganizationDetails.OfficeSecondaryPhone,
                doc.OrganizationDetails.OfficePhone,
                doc.OrganizationDetails.OfficeFax),
            new OrganizationAddressDetailsDto(
                doc.OfficeAddress.Street1,
                doc.OfficeAddress.Street2,
                doc.OfficeAddress.City,
                doc.OfficeAddress.State,
                doc.OfficeAddress.ZipCode,
                doc.OfficeAddress.County),
            doc.CredentialingContacts.Select(contact => new CredentialingContactDto(
                contact.FirstName,
                contact.LastName,
                contact.Role,
                contact.Email,
                contact.Phone,
                contact.IsPrimary)).ToArray(),
            doc.ServiceLocations.Select(location => new ServiceLocationDto(
                location.AccountSiteId,
                location.AccountSiteLabel,
                location.HoursOfOperation,
                location.AccessibilityAccommodations.ToArray(),
                location.AccessibilityOther,
                location.LicensedFacility,
                location.FacilityLicenseConfirmed,
                location.FacilityLicenseNumber,
                location.FacilityLicenseExpiration,
                location.FacilityLicenseStatus,
                location.FacilityLicenseDocumentRef.ToContractDocumentRef(documentSizesById),
                location.DirectServices.Select(service => new DirectServiceDto(
                    service.ServiceListingId,
                    service.ServiceName,
                    service.IsCertification,
                    service.ServiceLocationLicenseNumber,
                    service.ServiceLocationLicenseExpiration,
                    service.ServiceLocationLicenseStatus)).ToArray())).ToArray(),
            new OrganizationAccreditationSectionDto(
                doc.AccreditationInfo.IsOrganizationAccredited,
                doc.AccreditationInfo.AccreditingBody,
                doc.AccreditationInfo.AccreditingBodyOther,
                doc.AccreditationInfo.LastAccreditationSurveyDate,
                doc.AccreditationInfo.AccreditationStartDate,
                doc.AccreditationInfo.AccreditationEndDate,
                doc.AccreditationInfo.ProofOfAccreditation,
                doc.AccreditationInfo.ProofOfAccreditationExpiration,
                doc.AccreditationInfo.ProofOfAccreditationStatus,
                doc.AccreditationInfo.ProofOfAccreditationDocumentRef.ToContractDocumentRef(documentSizesById)),
            new OrganizationDocumentsSectionDto(
                doc.OrganizationDocuments.W9.ToContractSlot(documentSizesById),
                doc.OrganizationDocuments.DisclosureForm.ToContractSlot(documentSizesById),
                doc.OrganizationDocuments.ProfessionalLiability.ToContractSlot(documentSizesById),
                doc.OrganizationDocuments.CommercialLiability.ToContractSlot(documentSizesById),
                doc.OrganizationDocuments.WorkersCompensation.ToContractSlot(documentSizesById),
                doc.OrganizationDocuments.CyberLiabilityApplicable,
                doc.OrganizationDocuments.CyberLiability.ToContractSlot(documentSizesById)),
            new OrganizationDisclosuresSectionDto(
                doc.OrganizationDisclosuresAndAttestation.AppealNoticeAcknowledged,
                (ThreeOptionDisclosureChoice)doc.OrganizationDisclosuresAndAttestation.FiveYearOrgLiabilityClaims,
                doc.OrganizationDisclosuresAndAttestation.FiveYearOrgLiabilityClaimsExplanation,
                (ThreeOptionDisclosureChoice)doc.OrganizationDisclosuresAndAttestation.OrgAccreditationRevokedOrLimited,
                doc.OrganizationDisclosuresAndAttestation.OrgAccreditationRevokedOrLimitedExplanation,
                (ThreeOptionDisclosureChoice)doc.OrganizationDisclosuresAndAttestation.ActionPendingCurrentAccreditation,
                doc.OrganizationDisclosuresAndAttestation.ActionPendingCurrentAccreditationExplanation,
                (YesNoDisclosureChoice)doc.OrganizationDisclosuresAndAttestation.ActionPendingOrgLicense,
                doc.OrganizationDisclosuresAndAttestation.ActionPendingOrgLicenseExplanation,
                (YesNoDisclosureChoice)doc.OrganizationDisclosuresAndAttestation.OrgMedicaidSanctions,
                doc.OrganizationDisclosuresAndAttestation.OrgMedicaidSanctionsExplanation,
                (YesNoDisclosureChoice)doc.OrganizationDisclosuresAndAttestation.OrgMedicareSanctions,
                doc.OrganizationDisclosuresAndAttestation.OrgMedicareSanctionsExplanation,
                (YesNoDisclosureChoice)doc.OrganizationDisclosuresAndAttestation.OrgInsuranceInitiallyRefused,
                doc.OrganizationDisclosuresAndAttestation.OrgInsuranceInitiallyRefusedExplanation,
                (YesNoDisclosureChoice)doc.OrganizationDisclosuresAndAttestation.OrgDefendantSudPayment50k,
                doc.OrganizationDisclosuresAndAttestation.OrgDefendantSudPayment50kExplanation,
                (YesNoDisclosureChoice)doc.OrganizationDisclosuresAndAttestation.OrgMalpracticeClaimsSud,
                doc.OrganizationDisclosuresAndAttestation.OrgMalpracticeClaimsSudExplanation,
                doc.OrganizationDisclosuresAndAttestation.CredentialingAcknowledgement,
                doc.OrganizationDisclosuresAndAttestation.AttestationSignature,
                doc.OrganizationDisclosuresAndAttestation.AttestationDate),
            new OrganizationPsvSectionDto(
                doc.OrganizationPsvDetails.PsvId,
                doc.OrganizationPsvDetails.PsvType,
                doc.OrganizationPsvDetails.PsvExpirationDate,
                doc.OrganizationPsvDetails.OneHundredEightyDaysPassed,
                doc.OrganizationPsvDetails.PsvSubscriptionDeadline,
                doc.OrganizationPsvDetails.DaysUntilSubscriptionDeadline,
                (OrganizationPsvStatusCode)doc.OrganizationPsvDetails.PsvRecordStatus,
                doc.OrganizationPsvDetails.PsvCreationDate,
                doc.OrganizationPsvDetails.PsvCompletionDate,
                doc.OrganizationPsvDetails.PrimarySourceVerifier,
                doc.OrganizationPsvDetails.PsvOwner,
                doc.OrganizationPsvDetails.VerifierAccreditingOrganization,
                doc.OrganizationPsvDetails.OtherAccreditingOrganization,
                doc.OrganizationPsvDetails.MdhhsSanctionedProviderCheck,
                doc.OrganizationPsvDetails.MdhhsSanctionedDocumentRef.ToContractDocumentRef(documentSizesById),
                doc.OrganizationPsvDetails.OfficeOfInspectorGeneralCheck,
                doc.OrganizationPsvDetails.OigDocumentRef.ToContractDocumentRef(documentSizesById),
                doc.OrganizationPsvDetails.SamGovCheck,
                doc.OrganizationPsvDetails.SamGovDocumentRef.ToContractDocumentRef(documentSizesById),
                doc.OrganizationPsvDetails.LaraUploaded,
                doc.OrganizationPsvDetails.LaraLicenseType,
                doc.OrganizationPsvDetails.LaraDocumentRef.ToContractDocumentRef(documentSizesById),
                doc.OrganizationPsvDetails.ProofOfAccreditationVerified,
                doc.OrganizationPsvDetails.DisciplinaryStatusChecked,
                doc.OrganizationPsvDetails.OrgLiabilityClaimsVerified,
                doc.OrganizationPsvDetails.OnSiteQualityAssessmentCompleted));

    private static OrganizationDocumentSlot ToDomainSlot(this OrganizationDocumentSlotDto slot) =>
        new()
        {
            DocumentRef = slot.DocumentRef.ToDomainDocumentRef(),
            ExpirationDate = slot.ExpirationDate,
            Status = slot.Status?.Trim(),
        };

    private static OrganizationDocumentSlotDto ToContractSlot(
        this OrganizationDocumentSlot slot,
        IReadOnlyDictionary<Guid, long>? documentSizesById = null) =>
        new(
            slot.DocumentRef.ToContractDocumentRef(documentSizesById),
            slot.ExpirationDate,
            slot.Status);

    private static OrganizationDocumentReference? ToDomainDocumentRef(
        this OrganizationDocumentReferenceDto? dto) =>
        dto is null
            ? null
            : new OrganizationDocumentReference
            {
                DocumentId = dto.DocumentId,
                FileName = dto.FileName?.Trim(),
                ExpirationDate = dto.ExpirationDate,
                Status = dto.Status?.Trim(),
                SizeBytes = dto.SizeBytes is > 0 ? dto.SizeBytes : null,
            };

    private static OrganizationDocumentReferenceDto? ToContractDocumentRef(
        this OrganizationDocumentReference? entity,
        IReadOnlyDictionary<Guid, long>? documentSizesById = null)
    {
        if (entity is null)
        {
            return null;
        }

        var resolvedSizeBytes = entity.SizeBytes is > 0
            ? entity.SizeBytes
            : documentSizesById is not null &&
              documentSizesById.TryGetValue(entity.DocumentId, out var hydratedSize) &&
              hydratedSize > 0
                ? hydratedSize
                : entity.SizeBytes;

        return new OrganizationDocumentReferenceDto(
            entity.DocumentId,
            entity.FileName,
            entity.ExpirationDate,
            entity.Status,
            resolvedSizeBytes);
    }
}
