namespace Modules.SalesforceIntegration.Infrastructure.Services;

public sealed record SalesforceExecutionPlan(
    SalesforceSyncEntityType EntityType,
    Guid EntityId,
    string EntityDisplayName,
    SalesforceEnvironmentCode Environment,
    string? ExistingSalesforceProfileId,
    string? ExistingPsvId,
    IReadOnlyDictionary<string, string> ExistingProfileContentDocumentIdsByType,
    IReadOnlyDictionary<string, string> ExistingPsvContentDocumentIdsByType,
    SalesforceDispatchTierCode DispatchTier,
    SalesforceCredentialingProfileSObject ProfilePayload,
    List<(string ReferenceId, string ObjectApiName, SalesforceSObjectPayload Payload)> ChildOperations,
    SalesforcePrimarySourceVerificationSObject PsvPayload,
    IReadOnlyList<HydratedBase64DocumentDto> Attachments,
    int TotalSubrequests,
    long TotalRawPdfBytes,
    int EstimatedCollectionsBatches,
    bool WillUseMultipartPdfUpload,
    bool IsPostPublishAmendment,
    string? GeneratedChangeLogSummary,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<SalesforcePreflightValidationErrorDto>? ValidationErrors = null,
    IReadOnlyDictionary<Guid, string>? ResolvedUcDocumentTypes = null);

public sealed record SalesforceDispatchOutcome(
    bool OverallSuccess,
    bool AllOrNoneRolledBack,
    int HttpStatusCode,
    string? SalesforceProfileId,
    string? FailedSubrequestReferenceId,
    string? ErrorCode,
    string? ErrorMessage,
    string RawResponseExcerpt,
    IReadOnlyList<SalesforceCreatedRecordDto> CreatedRecords,
    IReadOnlyDictionary<Guid, string>? DocumentToContentVersionIdMap = null,
    IReadOnlyList<string>? FailedFields = null,
    string? RejectedValue = null,
    string? AssociatedProviderId = null);

public sealed class SalesforceCompositeEngine(
    SalesforceApiClient apiClient,
    SalesforceMetadataService metadataService,
    IPractitionerModuleApi practitionerModuleApi,
    IOrganizationModuleApi organizationModuleApi,
    IDocumentsModuleApi documentsModuleApi,
    IAuditModuleApi auditModuleApi,
    IOptionsMonitor<SalesforceOptions>? optionsMonitor = null,
    ILogger<SalesforceCompositeEngine>? logger = null)
{
    public const long MaxInlinePayloadBytes = 25L * 1024L * 1024L;
    private const int StandardCompositeMaxSubrequests = 25;
    private const int MaxCompleteChangeLogLength = 32_000;
    private const int MaxContentVersionTitleLength = 255;
    private const int MaxRawResponseExcerptLength = 4_000;
    private const string ApiPrefix = "/services/data/v59.0";

    public async Task<Result<SalesforceExecutionPlan>> BuildExecutionPlanAsync(
        SalesforceSyncEntityType entityType,
        Guid entityId,
        SalesforceEnvironmentCode environment,
        CancellationToken cancellationToken)
    {
        var hydratedDocsResult = await documentsModuleApi.GetHydratedBase64DocumentsAsync(
            entityType == SalesforceSyncEntityType.Practitioner
                ? CredentialingEntityType.Practitioner
                : CredentialingEntityType.Organization,
            entityId,
            cancellationToken);

        if (hydratedDocsResult.IsFailure)
        {
            return hydratedDocsResult.Error;
        }

        IReadOnlyList<HydratedBase64DocumentDto> attachments = hydratedDocsResult.Value;

        var validationErrors = attachments
            .Where(doc => doc.IsBlobMissing)
            .Select(doc =>
            {
                var message = string.IsNullOrWhiteSpace(doc.MissingBlobError)
                    ? $"Stored PDF file is missing on server for '{doc.UcDocumentTypeApiName}' ({doc.Title}). Please re-upload or replace the file."
                    : doc.MissingBlobError;
                return new SalesforcePreflightValidationErrorDto(
                    "Documents.BlobNotFound",
                    doc.UcDocumentTypeApiName,
                    doc.Title,
                    doc.DocumentId,
                    message);
            })
            .ToArray();

        IReadOnlyList<string> activeUcDocumentTypes = [];
        var ucDocTypeLookup = await metadataService.GetContentVersionDocumentTypePicklistAsync(
            forceRefresh: false,
            environment,
            cancellationToken);
        if (ucDocTypeLookup.IsSuccess)
        {
            activeUcDocumentTypes = ucDocTypeLookup.Value;
        }

        var salesforceOptions = optionsMonitor?.CurrentValue;
        var resolvedDocTypes = new Dictionary<Guid, string>(attachments.Count);
        foreach (var doc in attachments)
        {
            var resolved = ResolveSalesforceDocumentType(
                doc,
                salesforceOptions,
                activeUcDocumentTypes,
                out var fallbackWarning);
            resolvedDocTypes[doc.DocumentId] = resolved;
            if (!string.IsNullOrWhiteSpace(fallbackWarning))
            {
                logger?.LogWarning("{FallbackWarning}", fallbackWarning);
            }
        }

        var totalRawPdfBytes = attachments.Sum(doc => doc.RawBytesLength);
        var updatedDocumentTypes = attachments
            .Select(doc => resolvedDocTypes[doc.DocumentId])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        IReadOnlyList<SalesforceRecordTypeItemDto> recordTypes = [];
        var recordTypeLookup = await metadataService.GetRecordTypesAsync(
            forceRefresh: false,
            environment,
            cancellationToken);
        if (recordTypeLookup.IsSuccess)
        {
            recordTypes = recordTypeLookup.Value;
        }

        if (entityType == SalesforceSyncEntityType.Practitioner)
        {
            return await BuildPractitionerPlanAsync(
                entityId,
                environment,
                attachments,
                resolvedDocTypes,
                totalRawPdfBytes,
                updatedDocumentTypes,
                recordTypes,
                validationErrors,
                cancellationToken);
        }

        return await BuildOrganizationPlanAsync(
            entityId,
            environment,
            attachments,
            resolvedDocTypes,
            totalRawPdfBytes,
            updatedDocumentTypes,
            recordTypes,
            validationErrors,
            cancellationToken);
    }

    public static Error BuildMissingBlobValidationError(
        IReadOnlyList<SalesforcePreflightValidationErrorDto> validationErrors) =>
        Error.Validation(
            "Documents.BlobNotFound",
            string.Join(" ", validationErrors.Select(err => err.Message)),
            validationErrors.Select(err => Error.Validation(err.Code, err.Message)).ToArray());

    public async Task<Result<SalesforceDispatchOutcome>> DispatchAsync(
        SalesforceExecutionPlan plan,
        CancellationToken cancellationToken)
    {
        if (plan.ValidationErrors is { Count: > 0 })
        {
            return BuildMissingBlobValidationError(plan.ValidationErrors);
        }

        return plan.DispatchTier switch
        {
            SalesforceDispatchTierCode.StandardComposite =>
                await DispatchStandardCompositeAsync(plan, cancellationToken),
            SalesforceDispatchTierCode.CompressedCollections =>
                await DispatchCompositeGraphMultipartAsync(plan, cancellationToken),
            SalesforceDispatchTierCode.CompositeGraphMultipart =>
                await DispatchCompositeGraphMultipartAsync(plan, cancellationToken),
            _ => await DispatchStandardCompositeAsync(plan, cancellationToken),
        };
    }

    private async Task<Result<SalesforceExecutionPlan>> BuildPractitionerPlanAsync(
        Guid practitionerId,
        SalesforceEnvironmentCode environment,
        IReadOnlyList<HydratedBase64DocumentDto> attachments,
        IReadOnlyDictionary<Guid, string> resolvedDocTypes,
        long totalRawPdfBytes,
        IReadOnlyList<string> updatedDocumentTypes,
        IReadOnlyList<SalesforceRecordTypeItemDto> recordTypes,
        IReadOnlyList<SalesforcePreflightValidationErrorDto> validationErrors,
        CancellationToken cancellationToken)
    {
        var snapshotResult = await practitionerModuleApi.GetCanonicalSnapshotAsync(practitionerId, cancellationToken);
        if (snapshotResult.IsFailure)
        {
            return snapshotResult.Error;
        }

        var snapshot = snapshotResult.Value;
        if (snapshot.ProfileStatus is not (PractitionerProfileStatusCode.Completed or PractitionerProfileStatusCode.AmendmentDraft) ||
            snapshot.PsvStatus != PractitionerPsvStatusCode.Complete)
        {
            return Error.Validation(
                "Salesforce.PractitionerNotComplete",
                "Complete all required CVO and PSV details and mark the profile Completed before pushing to Salesforce.",
                [
                    Error.Validation("profileStatus", "Practitioner profile must be Completed."),
                    Error.Validation("psvStatus", "Practitioner PSV status must be Complete."),
                ]);
        }

        var doc = snapshot.ProfileDocument;
        var sfProfileId = snapshot.SalesforceProfileId;
        if (string.IsNullOrWhiteSpace(sfProfileId))
        {
            return Error.Validation(
                "Salesforce.ProfileIdRequired",
                "A Salesforce Credentialing_Profile__c ID is required before building the production Composite request.",
                [Error.Validation("salesforceProfileId", "Link the profile to its Salesforce record before pushing.")]);
        }

        if (CountDigits(snapshot.TaxIdDecrypted) != 9)
        {
            return Error.Validation(
                "Salesforce.InvalidTaxId",
                "A valid 9-digit Tax ID # is required before pushing to Salesforce.",
                [Error.Validation("taxId", "Tax ID # must be exactly 9 numeric digits.")]);
        }

        const string profileRefToken = "@{thisCredentialingProfile.Id}";

        var isAmendment = snapshot.ProfileStatus == PractitionerProfileStatusCode.AmendmentDraft ||
            snapshot.LastPublishedSnapshot is not null;

        var changeLog = BuildCompleteChangeLog(
            snapshot.LastPublishedSnapshot is null
                ? "{}"
                : JsonSerializer.Serialize(snapshot.LastPublishedSnapshot),
            JsonSerializer.Serialize(doc),
            updatedDocumentTypes,
            isAmendment);

        var salesforceOptions = optionsMonitor?.CurrentValue;
        var profileRecordTypeId = ResolveConfiguredProfileRecordTypeId(salesforceOptions, isPractitioner: true);
        var licenseRecordTypeId = ResolvePractitionerLicenseRecordTypeId(salesforceOptions, recordTypes);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var malpracticeStatus = string.Equals(doc.ProfessionalBackground.CurrentMalpracticeInsuranceCoverage, "Yes", StringComparison.OrdinalIgnoreCase) &&
            doc.ProfessionalBackground.MalpracticeExpirationDate.HasValue
                ? (doc.ProfessionalBackground.MalpracticeExpirationDate.Value < today ? "Expired" : "Active")
                : null;

        var profileSObject = new SalesforceCredentialingProfileSObject
        {
            Attributes = new SalesforceSObjectTypeDescriptor { Type = "Credentialing_Profile__c" },
            RecordTypeId = profileRecordTypeId,
            TaxId = ParseNumericOrNull(snapshot.TaxIdDecrypted),
            PractitionerNpi = doc.PractitionerIdentity.IndividualNpi ?? snapshot.NpiNumber,
            CulturalCompetenciesPicklist = doc.ProfessionalBackground.CulturalCompetencyTrained,
            CulturalCompetences = !string.IsNullOrWhiteSpace(doc.ProfessionalBackground.CulturalCompetencyDetails)
                ? doc.ProfessionalBackground.CulturalCompetencyDetails
                : doc.ProfessionalBackground.CulturalCompetencyTrained,
            MalpracticeInsuranceCoverageExpiration = doc.ProfessionalBackground.MalpracticeExpirationDate?.ToString("yyyy-MM-dd"),
            ExplanationHistoryOfLossOfLicense = doc.DisclosuresAndAttestations.HistoryOfLossOfLicenseExplanation,
            ExplanationLackOfPresentIllegalDrug = doc.DisclosuresAndAttestations.LackOfPresentIllegalDrugUseExplanation,
            ExplanationHistoryOfFelonyConvictions = doc.DisclosuresAndAttestations.HistoryOfFelonyConvictionsExplanation,
            ExplanationHistoryOfLoss = doc.DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivilegesExplanation,
            CompleteChangeLog = changeLog,
            OfficeStreet1 = doc.OfficeAddress.Street1,
            OfficeCity = doc.OfficeAddress.City,
            OfficeState = doc.OfficeAddress.State,
            OfficeZip = doc.OfficeAddress.ZipCode,
            OfficeCounty = doc.OfficeAddress.County,
        };

        AddProfileField(profileSObject, "Submission_Date__c", doc.SubmissionDetails.SubmissionDate);
        AddProfileField(profileSObject, "First_Name__c", doc.PractitionerIdentity.FirstName);
        AddProfileField(profileSObject, "Middle_Initial__c", doc.PractitionerIdentity.MiddleName);
        AddProfileField(profileSObject, "Last_Name__c", doc.PractitionerIdentity.LastName);
        AddProfileField(profileSObject, "Former_Last_Name__c", doc.PractitionerIdentity.FormerLastName);
        AddProfileField(profileSObject, "Date_of_Birth__c", doc.PractitionerIdentity.DateOfBirth);
        AddProfileField(profileSObject, "Medicare_Provider__c", doc.PractitionerIdentity.IsMedicareProvider);
        AddNumericOrStringProfileField(profileSObject, "Medicare_Number__c", doc.PractitionerIdentity.MedicareNumber);
        AddProfileField(profileSObject, "Office_Address_Street_2__c", doc.OfficeAddress.Street2);
        AddProfileField(profileSObject, "Home_Address_Street_1__c", doc.HomeAddress.Street1);
        AddProfileField(profileSObject, "Home_Address_Street_2__c", doc.HomeAddress.Street2);
        AddProfileField(profileSObject, "Home_Address_City__c", doc.HomeAddress.City);
        AddProfileField(profileSObject, "Home_Address_State__c", doc.HomeAddress.State);
        AddProfileField(profileSObject, "Home_Address_Zipcode__c", doc.HomeAddress.ZipCode);
        AddProfileField(profileSObject, "Home_Address_County__c", doc.HomeAddress.County);
        AddProfileField(profileSObject, "Specialties__c", JoinMultiPicklist(doc.ProfessionalBackground.Specialties));
        AddProfileField(profileSObject, "Other_Specialty__c", doc.ProfessionalBackground.OtherSpecialty);
        AddProfileField(profileSObject, "Languages_Spoken__c", JoinMultiPicklist(doc.ProfessionalBackground.LanguagesSpoken));
        AddProfileField(profileSObject, "Certificate_of_Liability__c", doc.ProfessionalBackground.CertificateOfLiability);
        AddProfileField(profileSObject, "Certificate_of_Liability_Expiration_Date__c", doc.ProfessionalBackground.CertificateOfLiabilityExpirationDate);
        AddProfileField(profileSObject, "Current_Malpractice_Insurance_Coverage__c", doc.ProfessionalBackground.CurrentMalpracticeInsuranceCoverage);
        AddProfileField(profileSObject, "Malpractice_Insurance_Coverage_Status__c", malpracticeStatus);
        AddProfileField(profileSObject, "Explanation_Current_Malpractice__c", doc.ProfessionalBackground.MalpracticeExplanation);
        AddProfileField(profileSObject, "Five_year_work_history__c", doc.WorkHistory.FiveYearWorkHistory);
        AddProfileField(profileSObject, "X6_month_gap_in_employment_since_profess__c", doc.WorkHistory.SixMonthEmploymentGap);
        AddProfileField(profileSObject, "X6_Month_Gap_Start_Date__c", doc.WorkHistory.GapStartDate);
        AddProfileField(profileSObject, "X6_Month_Gap_End_Date__c", doc.WorkHistory.GapEndDate);
        AddProfileField(profileSObject, "X6_Month_Gap_Activity__c", doc.WorkHistory.GapActivity);
        AddProfileField(profileSObject, "X6_Month_Gap_Reason__c", doc.WorkHistory.GapReason);
        AddProfileField(profileSObject, "Please_acknowledge_If_denied_credential__c", doc.DisclosuresAndAttestations.AppealNoticeAcknowledged);
        AddProfileField(profileSObject, "Can_you_perform_the_essential_duties_of__c", doc.DisclosuresAndAttestations.CanPerformEssentialDuties);
        AddProfileField(profileSObject, "Reason_for_inability_to_perform_essentia__c", doc.DisclosuresAndAttestations.CanPerformEssentialDutiesReason);
        AddProfileField(profileSObject, "Lack_of_present_illegal_drug_use__c", doc.DisclosuresAndAttestations.LackOfPresentIllegalDrugUse);
        AddProfileField(profileSObject, "History_of_loss_of_license__c", doc.DisclosuresAndAttestations.HistoryOfLossOfLicense);
        AddProfileField(profileSObject, "History_of_felony_convictions__c", doc.DisclosuresAndAttestations.HistoryOfFelonyConvictions);
        AddProfileField(profileSObject, "History_of_loss_or_limitations_of_privil__c", doc.DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivileges);
        AddProfileField(profileSObject, "Attestation_by_the_applicant_of_the_corr__c", doc.DisclosuresAndAttestations.AttestationSignature);
        AddProfileField(profileSObject, "Complete_ChangeLog__c", changeLog);

        var childOperations = new List<(string ReferenceId, string ObjectApiName, SalesforceSObjectPayload Payload)>();

        for (var index = 0; index < doc.EducationRecords.Count; index++)
        {
            var edu = doc.EducationRecords[index];
            childOperations.Add((
                $"Education{index + 1}",
                "Education__c",
                new SalesforceEducationSObject
                {
                    Attributes = new SalesforceSObjectTypeDescriptor { Type = "Education__c" },
                    CredentialingProfileFk = profileRefToken,
                    Degree = edu.Degree,
                    CollegeName = edu.CollegeName,
                    CollegeAddress = edu.CollegeAddress,
                    GraduationDate = edu.GraduationDate?.ToString("yyyy-MM-dd"),
                }));
        }

        for (var index = 0; index < doc.PostGraduateMedicalTrainingRecords.Count; index++)
        {
            var training = doc.PostGraduateMedicalTrainingRecords[index];
            childOperations.Add((
                $"PGMT{index + 1}",
                "Post_Graduate_Medical_Training__c",
                new SalesforceTrainingSObject
                {
                    Attributes = new SalesforceSObjectTypeDescriptor { Type = "Post_Graduate_Medical_Training__c" },
                    CredentialingProfileFk = profileRefToken,
                    TrainingType = training.TrainingType,
                    HospitalName = training.InstitutionName,
                    HospitalAddress = training.HospitalAddress,
                    Specialty = training.Specialty,
                    StartDate = training.StartDate?.ToString("yyyy-MM-dd"),
                    EndDate = training.EndDate?.ToString("yyyy-MM-dd"),
                }));
        }

        for (var index = 0; index < doc.HospitalAffiliations.Count; index++)
        {
            var hospital = doc.HospitalAffiliations[index];
            childOperations.Add((
                $"HA{index + 1}",
                "Hospital_Affiliations__c",
                new SalesforceHospitalAffiliationSObject
                {
                    Attributes = new SalesforceSObjectTypeDescriptor { Type = "Hospital_Affiliations__c" },
                    CredentialingProfileFk = profileRefToken,
                    HospitalName = hospital.HospitalName,
                    HospitalAddress = hospital.HospitalAddress,
                    CategoryOfMembership = hospital.Category,
                    StartDate = hospital.StartDate?.ToString("yyyy-MM-dd"),
                    EndDate = hospital.IsCurrentAffiliation ? null : hospital.EndDate?.ToString("yyyy-MM-dd"),
                }));
        }

        for (var index = 0; index < doc.LicensesAndCertifications.Count; index++)
        {
            var license = doc.LicensesAndCertifications[index];
            var effectiveExpirationDate = license.ExpirationDate ?? license.DocumentRef?.ExpirationDate;
            var computedLicenseStatus = effectiveExpirationDate.HasValue && effectiveExpirationDate.Value < today
                ? "Expired"
                : "Active";

            childOperations.Add((
                $"PLC{index + 1}",
                "Practitioner_Licenses_Certifications__c",
                new SalesforceLicenseCertificationSObject
                {
                    Attributes = new SalesforceSObjectTypeDescriptor { Type = "Practitioner_Licenses_Certifications__c" },
                    CredentialingProfileFk = profileRefToken,
                    RecordTypeId = licenseRecordTypeId,
                    LicenseCertificationType = FormatLicenseCertificationType(license.LicenseCertificationType),
                    LaraLicenseType = license.LaraLicenseType,
                    OtherLicenseType = license.OtherLicenseType,
                    BoardCertification = license.BoardCertification,
                    OtherBoardCertification = license.OtherBoardCertification,
                    NursingCertification = license.NursingCertification,
                    ExpirationDate = effectiveExpirationDate?.ToString("yyyy-MM-dd"),
                    LicenseCertificationStatus = computedLicenseStatus,
                    FileUploaded = license.DocumentRef?.DocumentId.HasValue == true,
                }));
        }

        var psvSObject = new SalesforcePrimarySourceVerificationSObject
        {
            Attributes = new SalesforceSObjectTypeDescriptor { Type = "Primary_Source_Verification__c" },
            CredentialingProfileFk = profileRefToken,
            Cvo = true,
            PsvStatus = FormatPractitionerPsvStatus(doc.PsvDetails.PsvRecordStatus),
            CreationDate = doc.PsvDetails.PsvCreationDate?.ToString("yyyy-MM-dd"),
            CompletionDate = doc.PsvDetails.PsvCompletionDate?.ToString("yyyy-MM-dd"),
            PrimarySourceVerifier = doc.PsvDetails.PrimarySourceVerifier,
            VerifiersCredentialingOrganization = doc.PsvDetails.VerifierAccreditingOrganization,
            MdhhsSanctionedProviderCheck = doc.PsvDetails.MdhhsSanctionedProviderCheck,
            OigCheck = doc.PsvDetails.OfficeOfInspectorGeneralCheck,
            SamGovCheck = doc.PsvDetails.SamGovCheck,
            IChatBackgroundCheck = doc.PsvDetails.IchatBackgroundCheck,
            WorkforceBackgroundCheck = doc.PsvDetails.WorkforceBackgroundCheck,
            MedicareBaseEnrollment = doc.PsvDetails.MedicareBaseEnrollment,
            LaraUploaded = doc.PsvDetails.LaraUploaded,
            LaraLicenseType = doc.PsvDetails.LaraLicenseType,
            OtherAccreditingOrganization = doc.PsvDetails.OtherAccreditingOrganization,
            MedicareOptOut = doc.PsvDetails.MedicareOptOut,
            OfficialTranscript = doc.PsvDetails.OfficialTranscript,
            DegreeVerification = doc.PsvDetails.DegreeVerification,
            Ecfmg = doc.PsvDetails.Ecfmg,
            AmaVerification = doc.PsvDetails.AmaVerification,
            AoaVerification = doc.PsvDetails.AoaVerification,
            McbapVerification = doc.PsvDetails.McbapVerification,
            MiPublicSexOffenderRegistryCheck = doc.PsvDetails.MiPublicSexOffenderRegistryCheck,
            NationalSexOffenderRegistryCheck = doc.PsvDetails.NationalSexOffenderRegistryCheck,
        };

        var existingPsvResult = await ResolveExistingPsvIdAsync(environment, sfProfileId, cancellationToken);
        if (existingPsvResult.IsFailure)
        {
            return existingPsvResult.Error;
        }

        var existingPsvId = existingPsvResult.ValueOrDefault;
        IReadOnlyDictionary<string, string> existingProfileDocs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        IReadOnlyDictionary<string, string> existingPsvDocs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var totalSubrequests = (string.IsNullOrWhiteSpace(existingPsvId) ? 4 : 3) +
            childOperations.Count +
            attachments.Count;
        var tier = ResolveDispatchTier(SalesforceSyncEntityType.Practitioner, totalSubrequests, totalRawPdfBytes);
        var willUseMultipart = tier == SalesforceDispatchTierCode.CompositeGraphMultipart &&
            totalRawPdfBytes > MaxInlinePayloadBytes;

        const int estimatedCollectionsBatches = 0;

        var warnings = BuildPreflightWarnings(tier, totalSubrequests, totalRawPdfBytes, isAmendment);

        return Result.Success(new SalesforceExecutionPlan(
            SalesforceSyncEntityType.Practitioner,
            snapshot.Id,
            snapshot.DisplayName,
            environment,
            sfProfileId,
            existingPsvId,
            existingProfileDocs,
            existingPsvDocs,
            tier,
            profileSObject,
            childOperations,
            psvSObject,
            attachments,
            totalSubrequests,
            totalRawPdfBytes,
            estimatedCollectionsBatches,
            willUseMultipart,
            isAmendment,
            changeLog,
            warnings,
            validationErrors,
            resolvedDocTypes));
    }

    private async Task<Result<SalesforceExecutionPlan>> BuildOrganizationPlanAsync(
        Guid organizationId,
        SalesforceEnvironmentCode environment,
        IReadOnlyList<HydratedBase64DocumentDto> attachments,
        IReadOnlyDictionary<Guid, string> resolvedDocTypes,
        long totalRawPdfBytes,
        IReadOnlyList<string> updatedDocumentTypes,
        IReadOnlyList<SalesforceRecordTypeItemDto> recordTypes,
        IReadOnlyList<SalesforcePreflightValidationErrorDto> validationErrors,
        CancellationToken cancellationToken)
    {
        var snapshotResult = await organizationModuleApi.GetCanonicalSnapshotAsync(organizationId, cancellationToken);
        if (snapshotResult.IsFailure)
        {
            return snapshotResult.Error;
        }

        var snapshot = snapshotResult.Value;
        if (snapshot.ProfileStatus is not (OrganizationProfileStatusCode.Completed or OrganizationProfileStatusCode.AmendmentDraft) ||
            snapshot.PsvStatus != OrganizationPsvStatusCode.Complete)
        {
            return Error.Validation(
                "Salesforce.OrganizationNotComplete",
                "Complete all required CVO and PSV details and mark the profile Completed before pushing to Salesforce.",
                [
                    Error.Validation("profileStatus", "Organization profile must be Completed."),
                    Error.Validation("psvStatus", "Organization PSV status must be Complete."),
                ]);
        }

        var doc = snapshot.ProfileDocument;
        var sfProfileId = snapshot.SalesforceProfileId;
        if (string.IsNullOrWhiteSpace(sfProfileId))
        {
            return Error.Validation(
                "Salesforce.ProfileIdRequired",
                "A Salesforce Credentialing_Profile__c ID is required before building the production Composite request.",
                [Error.Validation("salesforceProfileId", "Link the profile to its Salesforce record before pushing.")]);
        }

        if (CountDigits(snapshot.DecryptedTaxId) != 9)
        {
            return Error.Validation(
                "Salesforce.InvalidTaxId",
                "A valid 9-digit Tax ID # is required before pushing to Salesforce.",
                [Error.Validation("taxId", "Tax ID # must be exactly 9 numeric digits.")]);
        }

        const string profileRefToken = "@{thisCredentialingProfile.Id}";

        var isAmendment = snapshot.ProfileStatus == OrganizationProfileStatusCode.AmendmentDraft ||
            snapshot.LastPublishedSnapshot is not null;

        var changeLog = BuildCompleteChangeLog(
            snapshot.LastPublishedSnapshot is null
                ? "{}"
                : JsonSerializer.Serialize(snapshot.LastPublishedSnapshot),
            JsonSerializer.Serialize(doc),
            updatedDocumentTypes,
            isAmendment);

        var salesforceOptions = optionsMonitor?.CurrentValue;
        var profileRecordTypeId = ResolveConfiguredProfileRecordTypeId(salesforceOptions, isPractitioner: false);

        var docs = doc.OrganizationDocuments;
        var profileSObject = new SalesforceCredentialingProfileSObject
        {
            Attributes = new SalesforceSObjectTypeDescriptor { Type = "Credentialing_Profile__c" },
            RecordTypeId = profileRecordTypeId,
            TaxId = ParseNumericOrNull(snapshot.DecryptedTaxId),
            OrganizationNpi = ParseNumericOrNull(doc.OrganizationDetails.OrganizationNpi ?? snapshot.OrganizationNpi),
            Email = doc.OrganizationDetails.PrimaryEmail,
            Website = doc.OrganizationDetails.Website,
            CulturalCompetences = doc.OrganizationDetails.CulturalCompetencyTrained ? "Yes" : "No",
            CyberLiabilityExpirationIfApplicable = docs.CyberLiabilityApplicable
                ? docs.CyberLiability.ExpirationDate?.ToString("yyyy-MM-dd")
                : null,
            CompleteChangeLog = changeLog,
            OfficeStreet1 = doc.OfficeAddress.Street1,
            OfficeCity = doc.OfficeAddress.City,
            OfficeState = doc.OfficeAddress.State,
            OfficeZip = doc.OfficeAddress.ZipCode,
            OfficeCounty = doc.OfficeAddress.County,
        };

        AddProfileField(profileSObject, "Group_Affiliation__c", doc.OrganizationDetails.GroupAffiliation);
        AddProfileField(profileSObject, "Please_indicate_if_you_have_a_speciality__c", doc.OrganizationDetails.HasSpecialtyKnownFor);
        AddProfileField(profileSObject, "Specialty__c", JoinMultiPicklist(doc.OrganizationDetails.Specialties));
        AddProfileField(profileSObject, "Specialty_Other__c", doc.OrganizationDetails.SpecialtyOther);
        AddProfileField(profileSObject, "Enrollment_in_Medicaid__c", doc.OrganizationDetails.MedicaidEnrolled);
        AddProfileField(profileSObject, "Enrollment_in_Medicare__c", doc.OrganizationDetails.MedicareEnrolled);
        AddProfileField(profileSObject, "Languages_Spoken__c", JoinMultiPicklist(doc.OrganizationDetails.LanguagesSpoken));
        AddProfileField(profileSObject, "Cultural_Competencies_Picklist__c", doc.OrganizationDetails.CulturalCompetencyTrained ? "Yes" : "No");
        AddProfileField(profileSObject, "Please_indicate_whether_interpretation_s__c", doc.OrganizationDetails.InterpretationServicesOffered);
        AddProfileField(profileSObject, "Office_Phone_Number__c", doc.OrganizationDetails.OfficePhone);
        AddProfileField(profileSObject, "Office_Secondary_Phone_Number__c", doc.OrganizationDetails.OfficeSecondaryPhone);
        AddProfileField(profileSObject, "Office_Fax_Number__c", doc.OrganizationDetails.OfficeFax);
        AddProfileField(profileSObject, "Office_Address_Street_2__c", doc.OfficeAddress.Street2);
        AddProfileField(profileSObject, "Is_the_organization_accredited__c", doc.AccreditationInfo.IsOrganizationAccredited || doc.OrganizationDetails.IsOrganizationAccredited);
        AddProfileField(profileSObject, "Accrediting_Body__c", doc.AccreditationInfo.AccreditingBody);
        AddProfileField(profileSObject, "Accrediting_Body_Other__c", doc.AccreditationInfo.AccreditingBodyOther);
        AddProfileField(profileSObject, "Accreditation_Start__c", doc.AccreditationInfo.AccreditationStartDate);
        AddProfileField(profileSObject, "Accreditation_End__c", doc.AccreditationInfo.AccreditationEndDate);
        AddProfileField(profileSObject, "When_was_the_last_accreditation_survey__c", doc.AccreditationInfo.LastAccreditationSurveyDate);
        AddProfileField(profileSObject, "Proof_of_Accreditation__c", doc.AccreditationInfo.ProofOfAccreditation);
        AddProfileField(profileSObject, "Proof_of_Accreditation_Expiration__c", doc.AccreditationInfo.ProofOfAccreditationExpiration);
        AddProfileField(profileSObject, "Proof_of_Accreditation_Status__c", doc.AccreditationInfo.ProofOfAccreditationStatus);
        AddProfileField(profileSObject, "W9__c", docs.W9.DocumentRef is not null);
        AddProfileField(profileSObject, "W9_Expiration__c", docs.W9.ExpirationDate);
        AddProfileField(profileSObject, "W9_Status__c", docs.W9.Status);
        AddProfileField(profileSObject, "Disclosure_Form__c", docs.DisclosureForm.ExpirationDate);
        AddProfileField(profileSObject, "Disclosure_Form_Expiration__c", docs.DisclosureForm.ExpirationDate);
        AddProfileField(profileSObject, "Disclosure_Form_Status__c", docs.DisclosureForm.Status);
        AddProfileField(profileSObject, "Professional_Liability__c", docs.ProfessionalLiability.DocumentRef is not null);
        AddProfileField(profileSObject, "Professional_Liability_Expiration__c", docs.ProfessionalLiability.ExpirationDate);
        AddProfileField(profileSObject, "Professional_Liability_Status__c", docs.ProfessionalLiability.Status);
        AddProfileField(profileSObject, "Commercial_Liability__c", docs.CommercialLiability.DocumentRef is not null);
        AddProfileField(profileSObject, "Commercial_Liability_Expiration__c", docs.CommercialLiability.ExpirationDate);
        AddProfileField(profileSObject, "Commercial_Liability_Status__c", docs.CommercialLiability.Status);
        AddProfileField(profileSObject, "Workers_Compensation__c", docs.WorkersCompensation.DocumentRef is not null);
        AddProfileField(profileSObject, "Workers_Compensation_Expiration__c", docs.WorkersCompensation.ExpirationDate);
        AddProfileField(profileSObject, "Workers_Compensation_Status__c", docs.WorkersCompensation.Status);
        AddProfileField(profileSObject, "Cyber_Liability_if_applicable__c", docs.CyberLiabilityApplicable);
        if (docs.CyberLiabilityApplicable)
        {
            AddProfileField(profileSObject, "Cyber_Liability_Status_if_applicable__c", docs.CyberLiability.Status);
        }

        var disclosures = doc.OrganizationDisclosuresAndAttestation;
        AddProfileField(profileSObject, "Please_acknowledge_If_denied_credential__c", disclosures.AppealNoticeAcknowledged);
        AddProfileField(profileSObject, "Five_year_history_org_liability__c", FormatThreeOptionDisclosure(disclosures.FiveYearOrgLiabilityClaims));
        AddProfileField(profileSObject, "Explanation_five_year_history__c", disclosures.FiveYearOrgLiabilityClaimsExplanation);
        AddProfileField(profileSObject, "Action_pending_org_license__c", disclosures.ActionPendingOrgLicense.ToString());
        AddProfileField(profileSObject, "Explanation_org_license__c", disclosures.ActionPendingOrgLicenseExplanation);
        AddProfileField(profileSObject, "Org_accreditation_limited__c", FormatThreeOptionDisclosure(disclosures.OrgAccreditationRevokedOrLimited));
        AddProfileField(profileSObject, "Explanation_org_accreditation_limited__c", disclosures.OrgAccreditationRevokedOrLimitedExplanation);
        AddProfileField(profileSObject, "Action_pending_current_accreditation__c", FormatThreeOptionDisclosure(disclosures.ActionPendingCurrentAccreditation));
        AddProfileField(profileSObject, "Explanation_current_accreditation__c", disclosures.ActionPendingCurrentAccreditationExplanation);
        AddProfileField(profileSObject, "Org_medicaid_sanctions__c", disclosures.OrgMedicaidSanctions.ToString());
        AddProfileField(profileSObject, "Explanation_org_medicaid_sanctions__c", disclosures.OrgMedicaidSanctionsExplanation);
        AddProfileField(profileSObject, "Org_medicare_sanctions__c", disclosures.OrgMedicareSanctions.ToString());
        AddProfileField(profileSObject, "Explanation_org_medicare_sanctions__c", disclosures.OrgMedicareSanctionsExplanation);
        AddProfileField(profileSObject, "Org_insurance_initially_refused__c", disclosures.OrgInsuranceInitiallyRefused.ToString());
        AddProfileField(profileSObject, "Explanation_org_insurance_initially_refu__c", disclosures.OrgInsuranceInitiallyRefusedExplanation);
        AddProfileField(profileSObject, "Org_defendant_SUD_payment__c", disclosures.OrgDefendantSudPayment50k.ToString());
        AddProfileField(profileSObject, "Explanation_org_defendant_SUD_payment__c", disclosures.OrgDefendantSudPayment50kExplanation);
        AddProfileField(profileSObject, "Org_malpractice_claims_SUD__c", disclosures.OrgMalpracticeClaimsSud.ToString());
        AddProfileField(profileSObject, "Explanation_org_malpractice_claims_SUD__c", disclosures.OrgMalpracticeClaimsSudExplanation);
        AddProfileField(profileSObject, "Attestation_by_the_applicant_of_the_corr__c", disclosures.AttestationSignature);
        AddProfileField(profileSObject, "Complete_ChangeLog__c", changeLog);

        var childOperations = new List<(string ReferenceId, string ObjectApiName, SalesforceSObjectPayload Payload)>();

        for (var index = 0; index < doc.CredentialingContacts.Count; index++)
        {
            var contact = doc.CredentialingContacts[index];
            childOperations.Add((
                $"CredContact{index + 1}",
                "Credentialing_Contacts__c",
                new SalesforceCredentialingContactSObject
                {
                    Attributes = new SalesforceSObjectTypeDescriptor { Type = "Credentialing_Contacts__c" },
                    CredentialingProfileFk = profileRefToken,
                    FirstName = contact.FirstName,
                    LastName = contact.LastName,
                    Role = contact.Role,
                    Email = contact.Email,
                    Phone = contact.Phone,
                    IsPrimary = contact.IsPrimary,
                }));
        }

        string? autoResolvedAccountSiteId = null;
        if (doc.ServiceLocations.Any(location => string.IsNullOrWhiteSpace(location.AccountSiteId)))
        {
            var accountSitesResult = await metadataService.GetAccountSitesAsync(
                sfProfileId,
                environment,
                cancellationToken);
            if (accountSitesResult.IsFailure)
            {
                return accountSitesResult.Error;
            }

            if (accountSitesResult.Value.Count == 0)
            {
                return Error.Validation(
                    "Salesforce.AccountSiteRequired",
                    "No Account_Site__c record was found in Salesforce for this Credentialing Profile.",
                    [Error.Validation("serviceLocations", "Select or create an Account Site in Salesforce before pushing.")]);
            }

            if (accountSitesResult.Value.Count > 1)
            {
                return Error.Validation(
                    "Salesforce.MultipleAccountSitesFound",
                    "Multiple Account_Site__c records exist for this Credentialing Profile. Select the Account Site for each Service Location before pushing.",
                    [Error.Validation("serviceLocations", "Account Site selection is required when multiple sites exist.")]);
            }

            autoResolvedAccountSiteId = accountSitesResult.Value[0].Id;
        }

        var directServiceSequence = 0;
        for (var locationIndex = 0; locationIndex < doc.ServiceLocations.Count; locationIndex++)
        {
            var location = doc.ServiceLocations[locationIndex];
            var locationRefId = $"ServiceLocation{locationIndex + 1}";
            var resolvedAccountSiteId = !string.IsNullOrWhiteSpace(location.AccountSiteId)
                ? location.AccountSiteId.Trim()
                : autoResolvedAccountSiteId;

            childOperations.Add((
                locationRefId,
                "Service_Locations__c",
                new SalesforceServiceLocationSObject
                {
                    Attributes = new SalesforceSObjectTypeDescriptor { Type = "Service_Locations__c" },
                    CredentialingProfileFk = profileRefToken,
                    AccountId = "@{thisCredentialingProfile.Provider_Name__c}",
                    AccountSiteId = resolvedAccountSiteId,
                    HoursOfOperation = location.HoursOfOperation,
                    AccomodationsAccessibility = JoinMultiPicklist(location.AccessibilityAccommodations),
                    AccomodationsAccessibilityOther = location.AccessibilityOther,
                    LicensedFacility = location.LicensedFacility,
                    FacilityLicenseIfApplicable = location.FacilityLicenseConfirmed,
                    FacilityLicenseNumber = location.FacilityLicenseNumber,
                    FacilityLicenseExpirationIfApplicable = location.FacilityLicenseExpiration?.ToString("yyyy-MM-dd"),
                    FacilityLicenseStatusIfApplicable = location.FacilityLicenseStatus,
                }));

            for (var serviceIndex = 0; serviceIndex < location.DirectServices.Count; serviceIndex++)
            {
                var directService = location.DirectServices[serviceIndex];
                directServiceSequence++;
                childOperations.Add((
                    $"DirectService{directServiceSequence}",
                    "Direct_Service__c",
                    new SalesforceDirectServiceSObject
                    {
                        Attributes = new SalesforceSObjectTypeDescriptor { Type = "Direct_Service__c" },
                        OperatorId = $"@{{thisServiceLocation{locationIndex + 1}.Account_Site__c}}",
                        ServiceListingId = directService.ServiceListingId,
                        IsCertification = directService.IsCertification,
                    }));

                if (!string.IsNullOrWhiteSpace(directService.ServiceLocationLicenseNumber))
                {
                    childOperations.Add((
                        $"ServiceLocationLicense{directServiceSequence}",
                        "Service_Location_License__c",
                        new SalesforceServiceLocationLicenseSObject
                        {
                            Attributes = new SalesforceSObjectTypeDescriptor { Type = "Service_Location_License__c" },
                            CredentialingProfileFk = profileRefToken,
                            ServiceLocationId = $"@{{{locationRefId}.id}}",
                            ServiceName = $"@{{DirectService{directServiceSequence}.id}}",
                            LicenseNumber = directService.ServiceLocationLicenseNumber,
                            ExpirationDate = directService.ServiceLocationLicenseExpiration?.ToString("yyyy-MM-dd"),
                            Status = directService.ServiceLocationLicenseStatus,
                        }));
                }
            }
        }

        var psvSObject = new SalesforcePrimarySourceVerificationSObject
        {
            Attributes = new SalesforceSObjectTypeDescriptor { Type = "Primary_Source_Verification__c" },
            CredentialingProfileFk = profileRefToken,
            Cvo = true,
            PsvStatus = FormatOrganizationPsvStatus(doc.OrganizationPsvDetails.PsvRecordStatus),
            CreationDate = doc.OrganizationPsvDetails.PsvCreationDate?.ToString("yyyy-MM-dd"),
            CompletionDate = doc.OrganizationPsvDetails.PsvCompletionDate?.ToString("yyyy-MM-dd"),
            PrimarySourceVerifier = doc.OrganizationPsvDetails.PrimarySourceVerifier,
            VerifiersCredentialingOrganization = doc.OrganizationPsvDetails.VerifierAccreditingOrganization,
            MdhhsSanctionedProviderCheck = doc.OrganizationPsvDetails.MdhhsSanctionedProviderCheck,
            OigCheck = doc.OrganizationPsvDetails.OfficeOfInspectorGeneralCheck,
            SamGovCheck = doc.OrganizationPsvDetails.SamGovCheck,
            LaraUploaded = doc.OrganizationPsvDetails.LaraUploaded,
            LaraLicenseType = doc.OrganizationPsvDetails.LaraLicenseType,
            OtherAccreditingOrganization = doc.OrganizationPsvDetails.OtherAccreditingOrganization,
            ProofOfAccreditation = doc.OrganizationPsvDetails.ProofOfAccreditationVerified,
            DisciplinaryStatusWithRegulatoryBoard = doc.OrganizationPsvDetails.DisciplinaryStatusChecked,
            AtLeastFiveYearHistoryOfOrganizationalLiability = doc.OrganizationPsvDetails.OrgLiabilityClaimsVerified,
            OnSiteQualityAssessmentRecredentialing = doc.OrganizationPsvDetails.OnSiteQualityAssessmentCompleted,
        };

        var existingPsvResult = await ResolveExistingPsvIdAsync(environment, sfProfileId, cancellationToken);
        if (existingPsvResult.IsFailure)
        {
            return existingPsvResult.Error;
        }

        var existingPsvId = existingPsvResult.ValueOrDefault;
        IReadOnlyDictionary<string, string> existingProfileDocs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        IReadOnlyDictionary<string, string> existingPsvDocs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var totalSubrequests = (string.IsNullOrWhiteSpace(existingPsvId) ? 4 : 3) +
            childOperations.Count +
            doc.ServiceLocations.Count +
            attachments.Count;
        var tier = ResolveDispatchTier(SalesforceSyncEntityType.Organization, totalSubrequests, totalRawPdfBytes);
        var willUseMultipart = tier == SalesforceDispatchTierCode.CompositeGraphMultipart &&
            totalRawPdfBytes > MaxInlinePayloadBytes;

        var warnings = BuildPreflightWarnings(tier, totalSubrequests, totalRawPdfBytes, isAmendment);

        return Result.Success(new SalesforceExecutionPlan(
            SalesforceSyncEntityType.Organization,
            snapshot.Id,
            snapshot.LegalOrganizationName,
            environment,
            sfProfileId,
            existingPsvId,
            existingProfileDocs,
            existingPsvDocs,
            tier,
            profileSObject,
            childOperations,
            psvSObject,
            attachments,
            totalSubrequests,
            totalRawPdfBytes,
            0,
            willUseMultipart,
            isAmendment,
            changeLog,
            warnings,
            validationErrors,
            resolvedDocTypes));
    }

    private async Task<Result<SalesforceDispatchOutcome>> DispatchStandardCompositeAsync(
        SalesforceExecutionPlan plan,
        CancellationToken cancellationToken)
    {
        var subrequests = BuildOrderedSubrequests(plan, includeAttachments: true);
        var envelope = new SalesforceCompositeRequestEnvelope
        {
            AllOrNone = true,
            CollateSubrequests = false,
            CompositeRequest = subrequests,
        };

        var httpResult = await apiClient.PostJsonAsync(
            plan.Environment,
            $"{ApiPrefix}/composite",
            envelope,
            cancellationToken);

        if (httpResult.IsFailure)
        {
            logger?.LogError(
                "Salesforce Standard Composite HTTP dispatch failed for {EntityType} {EntityId} ({Environment}): {ErrorCode} - {ErrorMessage}",
                plan.EntityType,
                plan.EntityId,
                plan.Environment,
                httpResult.Error.Code,
                httpResult.Error.Description);
            return httpResult.Error;
        }

        var outcome = ParseCompositeResponse(httpResult.Value, plan.ExistingSalesforceProfileId, subrequests);
        if (outcome.OverallSuccess)
        {
            outcome = outcome with
            {
                DocumentToContentVersionIdMap = BuildInlineDocumentMap(plan, outcome.CreatedRecords),
            };
        }
        else
        {
            LogDispatchFailure(plan, outcome);
        }

        return Result.Success(outcome);
    }

    private async Task<Result<SalesforceDispatchOutcome>> DispatchCompositeGraphMultipartAsync(
        SalesforceExecutionPlan plan,
        CancellationToken cancellationToken)
    {
        var useMultipartStreaming = plan.TotalRawPdfBytes > MaxInlinePayloadBytes;
        var graphSubrequests = BuildOrderedSubrequests(plan, includeAttachments: !useMultipartStreaming);

        var graphEnvelope = new SalesforceCompositeGraphRequestEnvelope
        {
            Graphs =
            [
                new SalesforceCompositeGraphItem
                {
                    GraphId = "medisync_graph_1",
                    CompositeRequest = graphSubrequests,
                },
            ],
        };

        var graphHttpResult = await apiClient.PostJsonAsync(
            plan.Environment,
            $"{ApiPrefix}/composite/graph",
            graphEnvelope,
            cancellationToken);

        if (graphHttpResult.IsFailure)
        {
            logger?.LogError(
                "Salesforce Composite Graph HTTP dispatch failed for {EntityType} {EntityId} ({Environment}): {ErrorCode} - {ErrorMessage}",
                plan.EntityType,
                plan.EntityId,
                plan.Environment,
                graphHttpResult.Error.Code,
                graphHttpResult.Error.Description);
            return graphHttpResult.Error;
        }

        var outcome = ParseCompositeGraphResponse(graphHttpResult.Value, plan.ExistingSalesforceProfileId, graphSubrequests);
        if (!outcome.OverallSuccess)
        {
            LogDispatchFailure(plan, outcome);
            return Result.Success(outcome);
        }

        if (!useMultipartStreaming || plan.Attachments.Count == 0)
        {
            if (outcome.OverallSuccess && plan.Attachments.Count > 0)
            {
                outcome = outcome with
                {
                    DocumentToContentVersionIdMap = BuildInlineDocumentMap(plan, outcome.CreatedRecords),
                };
            }

            return Result.Success(outcome);
        }

        var resolvedProfileId = outcome.SalesforceProfileId ?? plan.ExistingSalesforceProfileId ?? string.Empty;
        var resolvedPsvId = plan.ExistingPsvId ?? outcome.CreatedRecords
            .FirstOrDefault(record => string.Equals(record.ReferenceId, "newPSVRecord", StringComparison.OrdinalIgnoreCase))
            ?.SalesforceId;

        var createdList = outcome.CreatedRecords.ToList();
        var multipartDocMap = new Dictionary<Guid, string>();

        var cvoAttachments = plan.Attachments
            .Where(item => item.DocumentCategory == DocumentCategoryCode.CvoApplication)
            .ToArray();
        var psvAttachments = plan.Attachments
            .Where(item => item.DocumentCategory == DocumentCategoryCode.PsvVerification)
            .ToArray();
        var multipartAttachments = cvoAttachments
            .Select((attachment, index) => (
                Attachment: attachment,
                ReferenceId: $"credFile{index + 1}",
                TargetId: resolvedProfileId))
            .Concat(psvAttachments.Select((attachment, index) => (
                Attachment: attachment,
                ReferenceId: $"psvFile{index + 1}",
                TargetId: resolvedPsvId ?? string.Empty)))
            .ToArray();

        foreach (var (attachment, referenceId, targetId) in multipartAttachments)
        {
            if (string.IsNullOrWhiteSpace(targetId))
            {
                var missingTargetOutcome = outcome with
                {
                    OverallSuccess = false,
                    FailedSubrequestReferenceId = referenceId,
                    ErrorCode = "Salesforce.MissingAttachmentTarget",
                    ErrorMessage = FormatSubrequestErrorMessage(
                        referenceId,
                        "Salesforce.MissingAttachmentTarget",
                        [],
                        null,
                        $"Salesforce did not return the target record ID for {referenceId}."),
                };
                LogDispatchFailure(plan, missingTargetOutcome);
                return Result.Success(missingTargetOutcome);
            }

            var resolvedUcDocType = ResolvePlanDocumentType(plan, attachment);
            var metadataOnly = CreateContentVersionSObject(
                attachment,
                resolvedUcDocType,
                targetId,
                outcome.AssociatedProviderId,
                includeBase64Data: false);
            var metadataJson = JsonSerializer.Serialize(metadataOnly);
            var rawBytes = Convert.FromBase64String(attachment.Base64VersionData);

            var uploadResult = await apiClient.PostMultipartContentVersionAsync(
                plan.Environment,
                metadataJson,
                attachment.PathOnClient,
                rawBytes,
                cancellationToken);

            if (uploadResult.IsFailure)
            {
                var failedUploadOutcome = outcome with
                {
                    OverallSuccess = false,
                    FailedSubrequestReferenceId = referenceId,
                    ErrorCode = uploadResult.Error.Code,
                    ErrorMessage = FormatSubrequestErrorMessage(
                        referenceId,
                        uploadResult.Error.Code,
                        [],
                        null,
                        uploadResult.Error.Description),
                };
                LogDispatchFailure(plan, failedUploadOutcome);
                return Result.Success(failedUploadOutcome);
            }

            if (uploadResult.Value.StatusCode < 200 || uploadResult.Value.StatusCode >= 300)
            {
                var (parsedCode, parsedMessage, parsedFields) = ParseErrorFromRawJson(uploadResult.Value.ResponseBody);
                var effectiveErrorCode = parsedCode ?? "Salesforce.MultipartUploadFailed";
                var rejectedValue = ResolveRejectedFieldValue(metadataOnly, parsedFields, parsedMessage);
                var formattedMessage = FormatSubrequestErrorMessage(
                    referenceId,
                    effectiveErrorCode,
                    parsedFields,
                    rejectedValue,
                    parsedMessage ?? $"Multipart ContentVersion upload failed ({uploadResult.Value.StatusCode}): {uploadResult.Value.ResponseBody}");

                var uploadErrorOutcome = outcome with
                {
                    OverallSuccess = false,
                    HttpStatusCode = uploadResult.Value.StatusCode,
                    FailedSubrequestReferenceId = referenceId,
                    ErrorCode = effectiveErrorCode,
                    ErrorMessage = formattedMessage,
                    RawResponseExcerpt = Truncate(uploadResult.Value.ResponseBody, MaxRawResponseExcerptLength),
                    FailedFields = parsedFields,
                    RejectedValue = rejectedValue,
                };
                LogDispatchFailure(plan, uploadErrorOutcome);
                return Result.Success(uploadErrorOutcome);
            }

            var contentVersionId = ExtractSingleCreateId(uploadResult.Value.ResponseBody);
            if (!string.IsNullOrWhiteSpace(contentVersionId))
            {
                multipartDocMap[attachment.DocumentId] = contentVersionId;
            }

            createdList.Add(new SalesforceCreatedRecordDto(
                referenceId,
                contentVersionId,
                "ContentVersion",
                uploadResult.Value.StatusCode));
        }

        // Finalize Primary_Source_Verification__c after multipart PDF uploads complete
        if (!string.IsNullOrWhiteSpace(resolvedPsvId))
        {
            var finalizePayload = CreatePsvUpdatePayload(plan.PsvPayload, plan.ExistingSalesforceProfileId);

            var finalizeResult = await apiClient.PatchJsonAsync(
                plan.Environment,
                $"{ApiPrefix}/sobjects/Primary_Source_Verification__c/{Uri.EscapeDataString(resolvedPsvId)}",
                finalizePayload,
                cancellationToken);

            if (finalizeResult.IsFailure || finalizeResult.Value.StatusCode >= 300)
            {
                var (parsedCode, parsedMessage, parsedFields) = finalizeResult.IsFailure
                    ? (finalizeResult.Error.Code, finalizeResult.Error.Description, (IReadOnlyList<string>)[])
                    : ParseErrorFromRawJson(finalizeResult.Value.ResponseBody);

                var effectiveCode = parsedCode ?? "Salesforce.PsvFinalizeFailed";
                var rawErrMsg = parsedMessage ?? (finalizeResult.IsFailure
                    ? finalizeResult.Error.Description
                    : $"PATCH Primary_Source_Verification__c finalize failed ({finalizeResult.Value.StatusCode}): {finalizeResult.Value.ResponseBody}");

                var finalizeOutcome = outcome with
                {
                    OverallSuccess = false,
                    HttpStatusCode = finalizeResult.IsFailure ? outcome.HttpStatusCode : finalizeResult.Value.StatusCode,
                    FailedSubrequestReferenceId = "updatePSVRecord",
                    ErrorCode = effectiveCode,
                    ErrorMessage = FormatSubrequestErrorMessage("updatePSVRecord", effectiveCode, parsedFields, null, rawErrMsg),
                    RawResponseExcerpt = finalizeResult.IsFailure
                        ? outcome.RawResponseExcerpt
                        : Truncate(finalizeResult.Value.ResponseBody, MaxRawResponseExcerptLength),
                    FailedFields = parsedFields.Count > 0 ? parsedFields : null,
                    CreatedRecords = createdList,
                };
                LogDispatchFailure(plan, finalizeOutcome);
                return Result.Success(finalizeOutcome);
            }
        }

        return Result.Success(outcome with
        {
            CreatedRecords = createdList,
            DocumentToContentVersionIdMap = multipartDocMap,
        });
    }

    public static string BuildPreviewJson(SalesforceExecutionPlan plan) =>
        JsonSerializer.Serialize(
            new SalesforceCompositeRequestEnvelope
            {
                AllOrNone = true,
                CollateSubrequests = false,
                CompositeRequest = BuildOrderedSubrequests(plan, includeAttachments: true, includeBase64Data: false),
            },
            new JsonSerializerOptions { WriteIndented = true });

    public static List<SalesforceCompositeSubrequest> BuildOrderedSubrequests(
        SalesforceExecutionPlan plan,
        bool includeAttachments,
        bool includeBase64Data = true)
    {
        var profileId = Uri.EscapeDataString(plan.ExistingSalesforceProfileId ?? string.Empty);
        var list = new List<SalesforceCompositeSubrequest>
        {
            new()
            {
                Method = "GET",
                Url = $"{ApiPrefix}/sobjects/Credentialing_Profile__c/{profileId}",
                ReferenceId = "thisCredentialingProfile",
            },
            new()
            {
                Method = "PATCH",
                Url = $"{ApiPrefix}/sobjects/Credentialing_Profile__c/@{{thisCredentialingProfile.Id}}",
                ReferenceId = "updateCredentialingProfile",
                Body = plan.ProfilePayload,
            },
        };

        if (plan.EntityType == SalesforceSyncEntityType.Organization)
        {
            AddOrganizationChildRequests(list, plan.ChildOperations);
        }
        else
        {
            AddPractitionerChildRequests(list, plan.ChildOperations);
        }

        var cvoAttachments = plan.Attachments
            .Where(item => item.DocumentCategory == DocumentCategoryCode.CvoApplication)
            .ToArray();
        var psvAttachments = plan.Attachments
            .Where(item => item.DocumentCategory == DocumentCategoryCode.PsvVerification)
            .ToArray();

        if (includeAttachments)
        {
            AddAttachmentRequests(
                list,
                plan,
                cvoAttachments,
                "credFile",
                "@{thisCredentialingProfile.Id}",
                "@{thisCredentialingProfile.Provider_Name__c}",
                includeBase64Data);
        }

        var psvUpdate = CreatePsvUpdatePayload(plan.PsvPayload);
        if (string.IsNullOrWhiteSpace(plan.ExistingPsvId))
        {
            list.Add(new SalesforceCompositeSubrequest
            {
                Method = "POST",
                Url = $"{ApiPrefix}/sobjects/Primary_Source_Verification__c",
                ReferenceId = "newPSVRecord",
                Body = new SalesforcePrimarySourceVerificationSObject
                {
                    CredentialingProfileFk = "@{thisCredentialingProfile.Id}",
                    Cvo = true,
                },
            });

            list.Add(new SalesforceCompositeSubrequest
            {
                Method = "PATCH",
                Url = $"{ApiPrefix}/sobjects/Primary_Source_Verification__c/@{{newPSVRecord.id}}",
                ReferenceId = "updatePSVRecord",
                Body = psvUpdate,
            });

            if (includeAttachments)
            {
                AddAttachmentRequests(
                    list,
                    plan,
                    psvAttachments,
                    "psvFile",
                    "@{newPSVRecord.id}",
                    "@{thisCredentialingProfile.Provider_Name__c}",
                    includeBase64Data);
            }
        }
        else
        {
            var trimmedPsvId = plan.ExistingPsvId.Trim();
            var escapedPsvId = Uri.EscapeDataString(trimmedPsvId);
            list.Add(new SalesforceCompositeSubrequest
            {
                Method = "PATCH",
                Url = $"{ApiPrefix}/sobjects/Primary_Source_Verification__c/{escapedPsvId}",
                ReferenceId = "updatePSVRecord",
                Body = psvUpdate,
            });

            if (includeAttachments)
            {
                AddAttachmentRequests(
                    list,
                    plan,
                    psvAttachments,
                    "psvFile",
                    trimmedPsvId,
                    "@{thisCredentialingProfile.Provider_Name__c}",
                    includeBase64Data);
            }
        }

        return list;
    }

    private static void AddPractitionerChildRequests(
        ICollection<SalesforceCompositeSubrequest> requests,
        IReadOnlyList<(string ReferenceId, string ObjectApiName, SalesforceSObjectPayload Payload)> children)
    {
        foreach (var child in children)
        {
            requests.Add(new SalesforceCompositeSubrequest
            {
                Method = "POST",
                Url = $"{ApiPrefix}/sobjects/{child.ObjectApiName}",
                ReferenceId = child.ReferenceId,
                Body = child.Payload,
            });
        }
    }

    private static void AddOrganizationChildRequests(
        ICollection<SalesforceCompositeSubrequest> requests,
        IReadOnlyList<(string ReferenceId, string ObjectApiName, SalesforceSObjectPayload Payload)> children)
    {
        foreach (var child in children)
        {
            if (child.ObjectApiName == "Credentialing_Contacts__c")
            {
                requests.Add(new SalesforceCompositeSubrequest
                {
                    Method = "POST",
                    Url = $"{ApiPrefix}/sobjects/{child.ObjectApiName}",
                    ReferenceId = child.ReferenceId,
                    Body = child.Payload,
                });
                continue;
            }

            if (child.ObjectApiName == "Service_Locations__c")
            {
                requests.Add(new SalesforceCompositeSubrequest
                {
                    Method = "POST",
                    Url = $"{ApiPrefix}/sobjects/Service_Locations__c",
                    ReferenceId = child.ReferenceId,
                    Body = child.Payload,
                });
                var suffix = child.ReferenceId["ServiceLocation".Length..];
                requests.Add(new SalesforceCompositeSubrequest
                {
                    Method = "GET",
                    Url = $"{ApiPrefix}/sobjects/Service_Locations__c/@{{{child.ReferenceId}.id}}",
                    ReferenceId = $"thisServiceLocation{suffix}",
                });
                continue;
            }

            requests.Add(new SalesforceCompositeSubrequest
            {
                Method = "POST",
                Url = $"{ApiPrefix}/sobjects/{child.ObjectApiName}",
                ReferenceId = child.ReferenceId,
                Body = child.Payload,
            });
        }
    }

    private static void AddAttachmentRequests(
        ICollection<SalesforceCompositeSubrequest> requests,
        SalesforceExecutionPlan plan,
        IReadOnlyList<HydratedBase64DocumentDto> attachments,
        string referencePrefix,
        string linkedEntityId,
        string? associatedProvider,
        bool includeBase64Data)
    {
        for (var index = 0; index < attachments.Count; index++)
        {
            var attachment = attachments[index];
            var resolvedUcDocType = ResolvePlanDocumentType(plan, attachment);

            requests.Add(new SalesforceCompositeSubrequest
            {
                Method = "POST",
                Url = $"{ApiPrefix}/sobjects/ContentVersion",
                ReferenceId = $"{referencePrefix}{index + 1}",
                Body = CreateContentVersionSObject(
                    attachment,
                    resolvedUcDocType,
                    linkedEntityId,
                    associatedProvider,
                    includeBase64Data),
            });
        }
    }

    private static SalesforcePrimarySourceVerificationSObject CreatePsvUpdatePayload(
        SalesforcePrimarySourceVerificationSObject source,
        string? explicitCredentialingProfileId = null) =>
        new()
        {
            CredentialingProfileFk = explicitCredentialingProfileId ?? source.CredentialingProfileFk,
            Cvo = true,
            PrimarySourceVerifier = "@{thisCredentialingProfile.Responsible_Credentialing_Coordinator__c}",
            PsvStatus = source.PsvStatus,
            CreationDate = source.CreationDate,
            CompletionDate = source.CompletionDate,
            VerifiersCredentialingOrganization = source.VerifiersCredentialingOrganization,
            OtherAccreditingOrganization = source.OtherAccreditingOrganization,
            LaraLicenseType = source.LaraLicenseType,
            MdhhsSanctionedProviderCheck = source.MdhhsSanctionedProviderCheck,
            OigCheck = source.OigCheck,
            SamGovCheck = source.SamGovCheck,
            IChatBackgroundCheck = source.IChatBackgroundCheck,
            WorkforceBackgroundCheck = source.WorkforceBackgroundCheck,
            MedicareBaseEnrollment = source.MedicareBaseEnrollment,
            LaraUploaded = source.LaraUploaded,
            MedicareOptOut = source.MedicareOptOut,
            OfficialTranscript = source.OfficialTranscript,
            DegreeVerification = source.DegreeVerification,
            Ecfmg = source.Ecfmg,
            AmaVerification = source.AmaVerification,
            AoaVerification = source.AoaVerification,
            McbapVerification = source.McbapVerification,
            MiPublicSexOffenderRegistryCheck = source.MiPublicSexOffenderRegistryCheck,
            NationalSexOffenderRegistryCheck = source.NationalSexOffenderRegistryCheck,
            ProofOfAccreditation = source.ProofOfAccreditation,
            DisciplinaryStatusWithRegulatoryBoard = source.DisciplinaryStatusWithRegulatoryBoard,
            AtLeastFiveYearHistoryOfOrganizationalLiability = source.AtLeastFiveYearHistoryOfOrganizationalLiability,
            OnSiteQualityAssessmentRecredentialing = source.OnSiteQualityAssessmentRecredentialing,
        };

    private static SalesforceContentVersionSObject CreateContentVersionSObject(
        HydratedBase64DocumentDto attachment,
        string resolvedUcDocumentType,
        string linkedEntityId,
        string? associatedProvider,
        bool includeBase64Data)
    {
        if (string.IsNullOrWhiteSpace(linkedEntityId))
        {
            throw new InvalidOperationException(
                $"ContentVersion attachment '{attachment.Title}' requires a non-empty FirstPublishLocationId / LinkedEntityId__c.");
        }

        if (string.IsNullOrWhiteSpace(resolvedUcDocumentType))
        {
            throw new InvalidOperationException(
                $"ContentVersion attachment '{attachment.Title}' requires a non-empty UC_Document_Type__c.");
        }

        var normalizedLinkedEntityId = linkedEntityId.Trim();
        var normalizedTitle = !string.IsNullOrWhiteSpace(attachment.Title)
            ? attachment.Title.Trim()
            : attachment.PathOnClient.Trim();
        if (normalizedTitle.Length > MaxContentVersionTitleLength)
        {
            normalizedTitle = normalizedTitle[..MaxContentVersionTitleLength];
        }

        var normalizedPath = !string.IsNullOrWhiteSpace(attachment.PathOnClient)
            ? attachment.PathOnClient.Trim()
            : normalizedTitle;

        // Never populate ContentDocumentId on insert: ContentVersionTriggerHandler.replaceCV
        // runs onBeforeInsert and queries ContentDocumentLink using FirstPublishLocationId,
        // throwing System.QueryException if FirstPublishLocationId is null/omitted.
        return new()
        {
            ContentDocumentId = null,
            FirstPublishLocationId = normalizedLinkedEntityId,
            LinkedEntityId = normalizedLinkedEntityId,
            AssociatedProvider = string.IsNullOrWhiteSpace(associatedProvider) ? null : associatedProvider.Trim(),
            UcDocumentType = resolvedUcDocumentType.Trim(),
            Title = normalizedTitle,
            PathOnClient = normalizedPath,
            VersionData = includeBase64Data
                ? attachment.Base64VersionData
                : attachment.IsBlobMissing
                    ? "[Missing PDF file on server]"
                    : $"[Preview only: {attachment.RawBytesLength} bytes]",
        };
    }

    private async Task<Result<string?>> ResolveExistingPsvIdAsync(
        SalesforceEnvironmentCode environment,
        string salesforceProfileId,
        CancellationToken cancellationToken)
    {
        var escapedProfileId = EscapeSoqlLiteral(salesforceProfileId);
        var soql = $"SELECT Id, Name FROM Primary_Source_Verification__c WHERE Credentialing_Profile__c = '{escapedProfileId}'";
        var path = $"{ApiPrefix}/query/?q={Uri.EscapeDataString(soql)}";

        var httpResult = await apiClient.GetAsync(environment, path, cancellationToken);
        if (httpResult.IsFailure)
        {
            return httpResult.Error;
        }

        if (httpResult.Value.StatusCode < 200 || httpResult.Value.StatusCode >= 300)
        {
            return Error.Failure(
                "Salesforce.PsvQueryFailed",
                $"Salesforce SOQL query for Primary_Source_Verification__c failed ({httpResult.Value.StatusCode}): {httpResult.Value.ResponseBody}");
        }

        if (string.IsNullOrWhiteSpace(httpResult.Value.ResponseBody))
        {
            return Result.Success<string?>(null);
        }

        using var document = JsonDocument.Parse(httpResult.Value.ResponseBody);
        var root = document.RootElement;
        var totalSize = root.TryGetProperty("totalSize", out var totalSizeEl) && totalSizeEl.TryGetInt32(out var parsedTotal)
            ? parsedTotal
            : 0;

        if (totalSize > 0 &&
            root.TryGetProperty("records", out var recordsEl) &&
            recordsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var record in recordsEl.EnumerateArray())
            {
                var id = GetString(record, "Id");
                if (!string.IsNullOrWhiteSpace(id))
                {
                    return Result.Success<string?>(id.Trim());
                }
            }
        }

        return Result.Success<string?>(null);
    }

    private static string EscapeSoqlLiteral(string rawValue) =>
        rawValue.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("'", "\\'", StringComparison.Ordinal);

    public static SalesforceDispatchTierCode ResolveDispatchTier(
        SalesforceSyncEntityType entityType,
        int totalSubrequests,
        long totalRawPdfBytes)
    {
        if (totalRawPdfBytes > MaxInlinePayloadBytes || totalSubrequests > StandardCompositeMaxSubrequests)
        {
            return SalesforceDispatchTierCode.CompositeGraphMultipart;
        }

        return SalesforceDispatchTierCode.StandardComposite;
    }

    private static void AddProfileField(
        SalesforceCredentialingProfileSObject profile,
        string apiFieldName,
        object? value)
    {
        if (value is not null)
        {
            profile.AdditionalFields[apiFieldName] = JsonSerializer.SerializeToElement(value);
        }
    }

    private static void AddNumericOrStringProfileField(
        SalesforceCredentialingProfileSObject profile,
        string apiFieldName,
        string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return;
        }

        var trimmed = rawValue.Trim();
        var digits = new string(trimmed.Where(char.IsDigit).ToArray());
        var onlyNumericPunctuation = trimmed.All(ch => char.IsDigit(ch) || ch == '-' || ch == ' ');
        if (onlyNumericPunctuation && digits.Length > 0 && long.TryParse(digits, out var numericValue))
        {
            profile.AdditionalFields[apiFieldName] = JsonSerializer.SerializeToElement(numericValue);
            return;
        }

        profile.AdditionalFields[apiFieldName] = JsonSerializer.SerializeToElement(trimmed);
    }

    private static long? ParseNumericOrNull(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return null;
        }

        var digits = new string(rawValue.Where(char.IsDigit).ToArray());
        return digits.Length > 0 && long.TryParse(digits, out var numericValue)
            ? numericValue
            : null;
    }

    private static string? JoinMultiPicklist(IReadOnlyList<string> values)
    {
        var nonEmpty = values
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item.Trim())
            .ToArray();
        return nonEmpty.Length > 0 ? string.Join(';', nonEmpty) : null;
    }

    private static string FormatLicenseCertificationType(LicenseCertificationTypeCode type) =>
        type switch
        {
            LicenseCertificationTypeCode.License => "License",
            LicenseCertificationTypeCode.Certification => "Certification",
            LicenseCertificationTypeCode.NursingCertification => "Nursing Certification",
            _ => type.ToString(),
        };

    private static string FormatThreeOptionDisclosure(ThreeOptionDisclosureChoice choice) =>
        choice switch
        {
            ThreeOptionDisclosureChoice.NotApplicable => "N/A",
            ThreeOptionDisclosureChoice.Yes => "Yes",
            ThreeOptionDisclosureChoice.No => "No",
            _ => choice.ToString(),
        };

    private static string FormatPractitionerPsvStatus(PractitionerPsvStatusCode status) =>
        status switch
        {
            PractitionerPsvStatusCode.InProgress => "In-Progress",
            PractitionerPsvStatusCode.Complete => "Complete",
            PractitionerPsvStatusCode.ExpiredLicensure => "Expired Licensure/Certification",
            PractitionerPsvStatusCode.Expired => "Expired",
            _ => "In-Progress",
        };

    private static string FormatOrganizationPsvStatus(OrganizationPsvStatusCode status) =>
        status switch
        {
            OrganizationPsvStatusCode.InProgress => "In-Progress",
            OrganizationPsvStatusCode.Complete => "Complete",
            OrganizationPsvStatusCode.ExpiredLicensure => "Expired Licensure/Certification",
            OrganizationPsvStatusCode.Expired => "Expired",
            _ => "In-Progress",
        };

    private static string? ResolveConfiguredProfileRecordTypeId(
        SalesforceOptions? options,
        bool isPractitioner)
    {
        var specific = isPractitioner
            ? options?.PractitionerProfileRecordTypeId
            : options?.OrganizationProfileRecordTypeId;

        return NormalizeOptionalId(specific) ?? NormalizeOptionalId(options?.CredentialingProfileRecordTypeId);
    }

    private static string ResolvePractitionerLicenseRecordTypeId(
        SalesforceOptions? options,
        IReadOnlyList<SalesforceRecordTypeItemDto> recordTypes) =>
        NormalizeOptionalId(options?.PractitionerLicenseRecordTypeId)
        ?? ResolveRecordTypeId(recordTypes, SalesforceConstants.PractitionerLicensesCertifications, "License")
        ?? SalesforceConstants.LicenseCertificationRecordTypeId;

    private static string? NormalizeOptionalId(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? ResolveRecordTypeId(
        IReadOnlyList<SalesforceRecordTypeItemDto> recordTypes,
        string sobjectType,
        string? developerNameHint)
    {
        var candidates = recordTypes
            .Where(item => string.Equals(item.SobjectType, sobjectType, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (candidates.Length == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(developerNameHint))
        {
            var matched = candidates.FirstOrDefault(item =>
                item.DeveloperName.Contains(developerNameHint, StringComparison.OrdinalIgnoreCase));
            if (matched is not null)
            {
                return matched.Id;
            }
        }

        return candidates[0].Id;
    }

    private static IReadOnlyList<string> BuildPreflightWarnings(
        SalesforceDispatchTierCode tier,
        int totalSubrequests,
        long totalRawPdfBytes,
        bool isAmendment)
    {
        var warnings = new List<string>();
        if (tier == SalesforceDispatchTierCode.CompressedCollections)
        {
            warnings.Add($"Total subrequests ({totalSubrequests}) exceed 25; auto-routed to Tier 2 Compressed Collections batching.");
        }
        else if (tier == SalesforceDispatchTierCode.CompositeGraphMultipart)
        {
            warnings.Add($"Routed to Tier 3 Composite Graph + Multipart ({totalSubrequests} nodes, {totalRawPdfBytes} raw PDF bytes).");
        }

        if (isAmendment)
        {
            warnings.Add("Post-publish amendment detected: Complete_ChangeLog__c summary will be injected into Credentialing_Profile__c.");
        }

        return warnings;
    }

    private static string ResolvePlanDocumentType(
        SalesforceExecutionPlan plan,
        HydratedBase64DocumentDto attachment) =>
        plan.ResolvedUcDocumentTypes is not null &&
        plan.ResolvedUcDocumentTypes.TryGetValue(attachment.DocumentId, out var resolved) &&
        !string.IsNullOrWhiteSpace(resolved)
            ? resolved
            : ResolveSalesforceDocumentType(attachment, null);

    public static string ResolveSalesforceDocumentType(
        HydratedBase64DocumentDto attachment,
        SalesforceOptions? options) =>
        ResolveSalesforceDocumentType(attachment, options, activeOrgPicklistValues: null, out _);

    public static string ResolveSalesforceDocumentType(
        HydratedBase64DocumentDto attachment,
        SalesforceOptions? options,
        IReadOnlyList<string>? activeOrgPicklistValues,
        out string? fallbackWarning)
    {
        fallbackWarning = null;
        var apiName = attachment.UcDocumentTypeApiName?.Trim() ?? string.Empty;
        var enumName = attachment.UcDocumentType?.ToString();
        if (string.IsNullOrWhiteSpace(enumName) &&
            SalesforceConstants.DocumentTypes.TryResolveEnumKey(apiName, out var inferredEnumKey))
        {
            enumName = inferredEnumKey;
        }

        // Distinguish certification PDFs from license PDFs even for legacy records uploaded under LaraLicense.
        if (attachment.DocumentCategory == DocumentCategoryCode.CvoApplication &&
            (string.Equals(apiName, SalesforceConstants.DocumentTypes.LaraLicense, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(apiName, SalesforceConstants.DocumentTypes.License, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(enumName, "LaraLicense", StringComparison.OrdinalIgnoreCase)))
        {
            if (attachment.Title.Contains("_Nursing_Certification_", StringComparison.OrdinalIgnoreCase) ||
                (attachment.ChildItemKey?.StartsWith("nursing", StringComparison.OrdinalIgnoreCase) ?? false))
            {
                enumName = "NursingCertification";
                apiName = SalesforceConstants.DocumentTypes.NursingCertification;
            }
            else if (attachment.Title.Contains("_Certification_", StringComparison.OrdinalIgnoreCase) ||
                     (attachment.ChildItemKey?.StartsWith("certification", StringComparison.OrdinalIgnoreCase) ?? false))
            {
                enumName = "Certification";
                apiName = SalesforceConstants.DocumentTypes.Certification;
            }
        }

        var hasDefault = TryLookupDocumentMapping(
            SalesforceConstants.DocumentTypes.DefaultMappings,
            attachment.DocumentCategory,
            apiName,
            enumName,
            attachment.ChildItemKey,
            defaultValueToBeat: null,
            out var defaultResolved);

        if (!hasDefault)
        {
            hasDefault = SalesforceConstants.DocumentTypes.TryResolveDefaultValue(apiName, enumName, out defaultResolved);
        }

        string candidateResolved;
        if (options?.DocumentTypeMappings is { Count: > 0 } configured &&
            TryLookupDocumentMapping(
                configured,
                attachment.DocumentCategory,
                apiName,
                enumName,
                attachment.ChildItemKey,
                hasDefault ? defaultResolved : null,
                out var configuredValue))
        {
            candidateResolved = configuredValue;
        }
        else if (hasDefault && !string.IsNullOrWhiteSpace(defaultResolved))
        {
            candidateResolved = defaultResolved;
        }
        else
        {
            candidateResolved = apiName;
        }

        if (activeOrgPicklistValues is not { Count: > 0 })
        {
            return candidateResolved;
        }

        if (TryMatchActivePicklistValue(activeOrgPicklistValues, candidateResolved, out var canonicalMatch))
        {
            return canonicalMatch;
        }

        if (hasDefault &&
            !string.IsNullOrWhiteSpace(defaultResolved) &&
            TryMatchActivePicklistValue(activeOrgPicklistValues, defaultResolved, out var defaultMatch))
        {
            fallbackWarning =
                $"Configured UC_Document_Type__c '{candidateResolved}' for '{attachment.Title}' is not in the active Salesforce ContentVersion picklist; falling back to '{defaultMatch}'.";
            return defaultMatch;
        }

        if (attachment.DocumentCategory == DocumentCategoryCode.PsvVerification &&
            string.Equals(enumName, "LaraLicense", StringComparison.OrdinalIgnoreCase) &&
            TryMatchActivePicklistValue(activeOrgPicklistValues, SalesforceConstants.DocumentTypes.License, out var licenseFallback))
        {
            fallbackWarning =
                $"Resolved UC_Document_Type__c '{candidateResolved}' for '{attachment.Title}' is not in the active Salesforce ContentVersion picklist; falling back to '{licenseFallback}'.";
            return licenseFallback;
        }

        if (string.Equals(enumName, "NursingCertification", StringComparison.OrdinalIgnoreCase) &&
            TryMatchActivePicklistValue(activeOrgPicklistValues, SalesforceConstants.DocumentTypes.Certification, out var certFallback))
        {
            fallbackWarning =
                $"Resolved UC_Document_Type__c '{candidateResolved}' for '{attachment.Title}' is not in the active Salesforce ContentVersion picklist; falling back to '{certFallback}'.";
            return certFallback;
        }

        if (TryMatchActivePicklistValue(activeOrgPicklistValues, "Other", out var otherFallback))
        {
            fallbackWarning =
                $"Resolved UC_Document_Type__c '{candidateResolved}' for '{attachment.Title}' is not in the active Salesforce ContentVersion picklist; falling back to '{otherFallback}'.";
            return otherFallback;
        }

        fallbackWarning =
            $"Resolved UC_Document_Type__c '{candidateResolved}' for '{attachment.Title}' was not found in the active Salesforce ContentVersion picklist.";
        return candidateResolved;
    }

    private static bool TryMatchActivePicklistValue(
        IReadOnlyList<string> activeOrgPicklistValues,
        string? candidate,
        out string canonicalValue)
    {
        if (!string.IsNullOrWhiteSpace(candidate))
        {
            var trimmed = candidate.Trim();
            foreach (var active in activeOrgPicklistValues)
            {
                if (string.Equals(active, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    canonicalValue = active;
                    return true;
                }
            }
        }

        canonicalValue = string.Empty;
        return false;
    }

    private static bool TryLookupDocumentMapping(
        IReadOnlyDictionary<string, string> mappings,
        DocumentCategoryCode category,
        string apiName,
        string? enumName,
        string? childItemKey,
        string? defaultValueToBeat,
        out string mappedValue)
    {
        var categoryPrefix = category.ToString();
        var candidateKeys = new List<string>(6);

        if (!string.IsNullOrWhiteSpace(childItemKey))
        {
            var trimmedChildKey = childItemKey.Trim();
            candidateKeys.Add($"{categoryPrefix}:{trimmedChildKey}");
            candidateKeys.Add(trimmedChildKey);
        }

        if (!string.IsNullOrWhiteSpace(apiName))
        {
            candidateKeys.Add($"{categoryPrefix}:{apiName}");
        }

        if (!string.IsNullOrWhiteSpace(enumName))
        {
            candidateKeys.Add($"{categoryPrefix}:{enumName}");
        }

        if (!string.IsNullOrWhiteSpace(apiName))
        {
            candidateKeys.Add(apiName);
        }

        if (!string.IsNullOrWhiteSpace(enumName))
        {
            candidateKeys.Add(enumName);
        }

        // Prefer any explicit non-default override (Ordinal comparison so case-only picklist adjustments
        // like "ICHAT Background Check" vs "Criminal Background Check" take precedence over base defaults),
        // without letting a lower-specificity default key (e.g. "LaraLicense" -> "License") override a
        // higher-specificity default key (e.g. "PsvVerification:psv-laraLicense" -> "LARA License Verification").
        if (!string.IsNullOrWhiteSpace(defaultValueToBeat))
        {
            foreach (var candidateKey in candidateKeys)
            {
                if (!TryGetDocumentMappingValue(mappings, candidateKey, out var candidateValue))
                {
                    continue;
                }

                var baselineForKey = SalesforceConstants.DocumentTypes.DefaultMappings.TryGetValue(candidateKey, out var keyDefault)
                    ? keyDefault
                    : defaultValueToBeat;

                if (!string.Equals(candidateValue, baselineForKey, StringComparison.Ordinal))
                {
                    mappedValue = candidateValue;
                    return true;
                }
            }
        }

        foreach (var candidateKey in candidateKeys)
        {
            if (TryGetDocumentMappingValue(mappings, candidateKey, out var candidateValue))
            {
                mappedValue = candidateValue;
                return true;
            }
        }

        mappedValue = string.Empty;
        return false;
    }

    private static bool TryGetDocumentMappingValue(
        IReadOnlyDictionary<string, string> mappings,
        string key,
        out string value)
    {
        if (mappings.TryGetValue(key, out var directValue) && !string.IsNullOrWhiteSpace(directValue))
        {
            value = directValue.Trim();
            return true;
        }

        if (mappings is Dictionary<string, string> concrete &&
            ReferenceEquals(concrete.Comparer, StringComparer.OrdinalIgnoreCase))
        {
            value = string.Empty;
            return false;
        }

        foreach (var entry in mappings)
        {
            if (string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(entry.Value))
            {
                value = entry.Value.Trim();
                return true;
            }
        }

        value = string.Empty;
        return false;
    }

    private string BuildCompleteChangeLog(
        string previousJson,
        string currentJson,
        IReadOnlyList<string> updatedDocumentTypes,
        bool isAmendment)
    {
        var summary = auditModuleApi.GenerateMdHhsChangeLogSummary(
            previousJson,
            currentJson,
            updatedDocumentTypes);

        if (string.IsNullOrWhiteSpace(summary))
        {
            summary = isAmendment
                ? "MDHHS Credentialing Amendment Push"
                : "MDHHS Initial Credentialing Profile Push";
        }

        return summary.Length <= MaxCompleteChangeLogLength
            ? summary
            : summary[..MaxCompleteChangeLogLength];
    }

    internal static SalesforceDispatchOutcome ParseCompositeResponse(
        SalesforceRawHttpResult rawHttpResult,
        string? fallbackProfileId,
        IReadOnlyList<SalesforceCompositeSubrequest>? sentSubrequests = null)
    {
        if (string.IsNullOrWhiteSpace(rawHttpResult.ResponseBody))
        {
            return new SalesforceDispatchOutcome(
                false,
                false,
                rawHttpResult.StatusCode,
                fallbackProfileId,
                null,
                "Salesforce.EmptyResponse",
                $"Salesforce returned empty response ({rawHttpResult.StatusCode}).",
                string.Empty,
                []);
        }

        using var document = JsonDocument.Parse(rawHttpResult.ResponseBody);
        if (document.RootElement.ValueKind == JsonValueKind.Object &&
            document.RootElement.TryGetProperty("compositeResponse", out var compositeResponseElement) &&
            compositeResponseElement.ValueKind == JsonValueKind.Array)
        {
            return ParseCompositeItems(
                compositeResponseElement,
                rawHttpResult.StatusCode,
                rawHttpResult.ResponseBody,
                fallbackProfileId,
                sentSubrequests);
        }

        var (parsedCode, parsedMessage, parsedFields) = ExtractErrorFromObjectOrArray(document.RootElement);
        var excerpt = Truncate(rawHttpResult.ResponseBody, MaxRawResponseExcerptLength);
        var effectiveCode = rawHttpResult.IsRateLimitExceeded
            ? "REQUEST_LIMIT_EXCEEDED"
            : parsedCode ?? "Salesforce.HttpError";
        var formattedError = FormatSubrequestErrorMessage(
            null,
            effectiveCode,
            parsedFields,
            null,
            parsedMessage ?? $"Salesforce composite request failed ({rawHttpResult.StatusCode}): {excerpt}");

        return new SalesforceDispatchOutcome(
            false,
            false,
            rawHttpResult.StatusCode,
            fallbackProfileId,
            null,
            effectiveCode,
            formattedError,
            excerpt,
            [],
            FailedFields: parsedFields.Count > 0 ? parsedFields : null);
    }

    internal static SalesforceDispatchOutcome ParseCompositeGraphResponse(
        SalesforceRawHttpResult rawHttpResult,
        string? fallbackProfileId,
        IReadOnlyList<SalesforceCompositeSubrequest>? sentSubrequests = null)
    {
        if (string.IsNullOrWhiteSpace(rawHttpResult.ResponseBody))
        {
            return new SalesforceDispatchOutcome(
                false,
                false,
                rawHttpResult.StatusCode,
                fallbackProfileId,
                null,
                "Salesforce.EmptyResponse",
                $"Salesforce graph returned empty response ({rawHttpResult.StatusCode}).",
                string.Empty,
                []);
        }

        using var document = JsonDocument.Parse(rawHttpResult.ResponseBody);
        if (document.RootElement.TryGetProperty("graphs", out var graphsElement) &&
            graphsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var graphItem in graphsElement.EnumerateArray())
            {
                if (graphItem.TryGetProperty("graphResponse", out var graphResponse) &&
                    graphResponse.TryGetProperty("compositeResponse", out var compositeResponseElement) &&
                    compositeResponseElement.ValueKind == JsonValueKind.Array)
                {
                    return ParseCompositeItems(
                        compositeResponseElement,
                        rawHttpResult.StatusCode,
                        rawHttpResult.ResponseBody,
                        fallbackProfileId,
                        sentSubrequests);
                }
            }
        }

        var (parsedCode, parsedMessage, parsedFields) = ExtractErrorFromObjectOrArray(document.RootElement);
        var excerpt = Truncate(rawHttpResult.ResponseBody, MaxRawResponseExcerptLength);
        var effectiveCode = rawHttpResult.IsRateLimitExceeded
            ? "REQUEST_LIMIT_EXCEEDED"
            : parsedCode ?? "Salesforce.GraphError";
        var formattedError = FormatSubrequestErrorMessage(
            null,
            effectiveCode,
            parsedFields,
            null,
            parsedMessage ?? $"Salesforce composite graph failed ({rawHttpResult.StatusCode}): {excerpt}");

        return new SalesforceDispatchOutcome(
            false,
            false,
            rawHttpResult.StatusCode,
            fallbackProfileId,
            null,
            effectiveCode,
            formattedError,
            excerpt,
            [],
            FailedFields: parsedFields.Count > 0 ? parsedFields : null);
    }

    private static SalesforceDispatchOutcome ParseCompositeItems(
        JsonElement compositeResponseArray,
        int topLevelStatusCode,
        string rawBody,
        string? fallbackProfileId,
        IReadOnlyList<SalesforceCompositeSubrequest>? sentSubrequests = null)
    {
        var createdRecords = new List<SalesforceCreatedRecordDto>();
        string? profileId = fallbackProfileId;
        string? associatedProviderId = null;
        string? rootFailureRefId = null;
        string? rootErrorCode = null;
        string? rootErrorMessage = null;
        IReadOnlyList<string> rootFailedFields = [];
        var hasProcessingHalted = false;
        var hasAnyFailure = topLevelStatusCode < 200 || topLevelStatusCode >= 300;

        foreach (var item in compositeResponseArray.EnumerateArray())
        {
            var referenceId = GetString(item, "referenceId") ?? string.Empty;
            var itemStatus = item.TryGetProperty("httpStatusCode", out var statusElement) &&
                statusElement.TryGetInt32(out var parsedStatus)
                    ? parsedStatus
                    : 500;

            item.TryGetProperty("body", out var bodyElement);

            if (itemStatus >= 200 && itemStatus < 300)
            {
                // Inspect nested SObject Collections batch arrays if present
                if (bodyElement.ValueKind == JsonValueKind.Array)
                {
                    var batchIndex = 0;
                    foreach (var collectionEntry in bodyElement.EnumerateArray())
                    {
                        batchIndex++;
                        var entrySuccess = !collectionEntry.TryGetProperty("success", out var successProp) ||
                            successProp.ValueKind != JsonValueKind.False;

                        if (!entrySuccess)
                        {
                            hasAnyFailure = true;
                            var (errCode, errMsg, errFields) = ExtractErrorFromObjectOrArray(collectionEntry);
                            if (string.Equals(errCode, "PROCESSING_HALTED", StringComparison.OrdinalIgnoreCase))
                            {
                                hasProcessingHalted = true;
                            }
                            else if (rootFailureRefId is null)
                            {
                                rootFailureRefId = $"{referenceId}[{batchIndex - 1}]";
                                rootErrorCode = errCode;
                                rootErrorMessage = errMsg;
                                rootFailedFields = errFields;
                            }
                        }
                        else
                        {
                            var recordId = GetString(collectionEntry, "id");
                            createdRecords.Add(new SalesforceCreatedRecordDto(
                                $"{referenceId}[{batchIndex - 1}]",
                                recordId,
                                "CollectionsItem",
                                itemStatus));
                        }
                    }

                    continue;
                }

                var createdId = bodyElement.ValueKind == JsonValueKind.Object ? GetString(bodyElement, "id") : null;
                if (string.Equals(referenceId, "thisCredentialingProfile", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrWhiteSpace(createdId))
                    {
                        profileId = createdId;
                    }

                    if (bodyElement.ValueKind == JsonValueKind.Object)
                    {
                        var providerNameId = GetString(bodyElement, "Provider_Name__c");
                        if (!string.IsNullOrWhiteSpace(providerNameId))
                        {
                            associatedProviderId = providerNameId.Trim();
                        }
                    }
                }

                createdRecords.Add(new SalesforceCreatedRecordDto(
                    referenceId,
                    createdId,
                    InferObjectNameFromReferenceId(referenceId),
                    itemStatus));
            }
            else
            {
                hasAnyFailure = true;
                var (errorCode, errorMessage, errorFields) = ExtractErrorFromObjectOrArray(bodyElement);

                if (string.Equals(errorCode, "PROCESSING_HALTED", StringComparison.OrdinalIgnoreCase))
                {
                    hasProcessingHalted = true;
                }
                else if (rootFailureRefId is null)
                {
                    rootFailureRefId = referenceId;
                    rootErrorCode = errorCode;
                    rootErrorMessage = errorMessage;
                    rootFailedFields = errorFields;
                }
            }
        }

        if (hasAnyFailure)
        {
            var rolledBack = hasProcessingHalted || createdRecords.Count > 0;
            var effectiveErrorCode = rootErrorCode ?? "Salesforce.CompositeFailure";
            var failedPayload = sentSubrequests?.FirstOrDefault(req =>
                string.Equals(req.ReferenceId, rootFailureRefId, StringComparison.OrdinalIgnoreCase))?.Body;
            var rejectedValue = ResolveRejectedFieldValue(failedPayload, rootFailedFields, rootErrorMessage);
            var formattedMessage = FormatSubrequestErrorMessage(
                rootFailureRefId,
                effectiveErrorCode,
                rootFailedFields,
                rejectedValue,
                rootErrorMessage ?? "Salesforce transaction failed and rolled back.");

            return new SalesforceDispatchOutcome(
                OverallSuccess: false,
                AllOrNoneRolledBack: rolledBack,
                HttpStatusCode: topLevelStatusCode,
                SalesforceProfileId: rolledBack ? fallbackProfileId : profileId,
                FailedSubrequestReferenceId: rootFailureRefId,
                ErrorCode: effectiveErrorCode,
                ErrorMessage: formattedMessage,
                RawResponseExcerpt: Truncate(rawBody, MaxRawResponseExcerptLength),
                CreatedRecords: rolledBack ? [] : createdRecords,
                FailedFields: rootFailedFields.Count > 0 ? rootFailedFields : null,
                RejectedValue: rejectedValue,
                AssociatedProviderId: associatedProviderId);
        }

        return new SalesforceDispatchOutcome(
            OverallSuccess: true,
            AllOrNoneRolledBack: false,
            HttpStatusCode: topLevelStatusCode,
            SalesforceProfileId: profileId,
            FailedSubrequestReferenceId: null,
            ErrorCode: null,
            ErrorMessage: null,
            RawResponseExcerpt: Truncate(rawBody, MaxRawResponseExcerptLength),
            CreatedRecords: createdRecords,
            AssociatedProviderId: associatedProviderId);
    }

    private static (string? ErrorCode, string? Message, IReadOnlyList<string> Fields) ParseErrorFromRawJson(string? responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return (null, null, []);
        }

        try
        {
            using var doc = JsonDocument.Parse(responseBody);
            return ExtractErrorFromObjectOrArray(doc.RootElement);
        }
        catch (JsonException)
        {
            return (null, responseBody, []);
        }
    }

    private static (string? ErrorCode, string? Message, IReadOnlyList<string> Fields) ExtractErrorFromObjectOrArray(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            string? primaryCode = null;
            var messages = new List<string>();
            var fields = new List<string>();

            foreach (var entry in element.EnumerateArray())
            {
                var (code, message, entryFields) = ExtractErrorFromObjectOrArray(entry);
                if (primaryCode is null && !string.IsNullOrWhiteSpace(code))
                {
                    primaryCode = code;
                }

                if (!string.IsNullOrWhiteSpace(message) &&
                    !messages.Contains(message, StringComparer.Ordinal))
                {
                    messages.Add(message);
                }

                foreach (var field in entryFields)
                {
                    if (!fields.Contains(field, StringComparer.OrdinalIgnoreCase))
                    {
                        fields.Add(field);
                    }
                }
            }

            if (primaryCode is not null || messages.Count > 0)
            {
                return (primaryCode, messages.Count > 0 ? string.Join(" | ", messages) : null, fields);
            }
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("errors", out var errorsArray) &&
                errorsArray.ValueKind == JsonValueKind.Array)
            {
                var (nestedCode, nestedMsg, nestedFields) = ExtractErrorFromObjectOrArray(errorsArray);
                if (nestedCode is not null || !string.IsNullOrWhiteSpace(nestedMsg))
                {
                    return (nestedCode, nestedMsg, nestedFields);
                }
            }

            var directCode = GetString(element, "errorCode") ?? GetString(element, "statusCode");
            var directMsg = GetString(element, "message");
            var directFields = ExtractFieldsArray(element);
            if (!string.IsNullOrWhiteSpace(directCode) || !string.IsNullOrWhiteSpace(directMsg))
            {
                return (directCode, directMsg, directFields);
            }
        }
        else if (element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString();
            if (!string.IsNullOrWhiteSpace(text))
            {
                return (null, text, []);
            }
        }

        return (null, null, []);
    }

    private static IReadOnlyList<string> ExtractFieldsArray(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty("fields", out var fieldsElement) ||
            fieldsElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return fieldsElement.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString()!)
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .ToArray();
    }

    private static string? ResolveRejectedFieldValue(
        SalesforceSObjectPayload? failedPayload,
        IReadOnlyList<string> failedFields,
        string? errorMessage)
    {
        if (failedPayload is not null && failedFields.Count > 0)
        {
            var json = JsonSerializer.SerializeToElement(failedPayload);
            if (json.ValueKind == JsonValueKind.Object)
            {
                foreach (var fieldName in failedFields)
                {
                    foreach (var prop in json.EnumerateObject())
                    {
                        if (string.Equals(prop.Name, fieldName, StringComparison.OrdinalIgnoreCase))
                        {
                            return prop.Value.ValueKind switch
                            {
                                JsonValueKind.String => prop.Value.GetString(),
                                JsonValueKind.Null or JsonValueKind.Undefined => null,
                                _ => prop.Value.GetRawText(),
                            };
                        }
                    }
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(errorMessage))
        {
            const string picklistMarker = "bad value for restricted picklist field:";
            var idx = errorMessage.IndexOf(picklistMarker, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                var extracted = errorMessage[(idx + picklistMarker.Length)..].Trim();
                if (!string.IsNullOrWhiteSpace(extracted))
                {
                    return extracted;
                }
            }
        }

        return null;
    }

    private static string FormatSubrequestErrorMessage(
        string? referenceId,
        string? errorCode,
        IReadOnlyList<string> failedFields,
        string? rejectedValue,
        string rawMessage)
    {
        var contextParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(referenceId))
        {
            contextParts.Add($"Subrequest '{referenceId}'");
        }

        if (!string.IsNullOrWhiteSpace(errorCode) &&
            !rawMessage.Contains(errorCode, StringComparison.OrdinalIgnoreCase))
        {
            contextParts.Add(errorCode);
        }

        if (failedFields.Count > 0)
        {
            contextParts.Add($"field {string.Join(", ", failedFields)}");
        }

        if (!string.IsNullOrWhiteSpace(rejectedValue))
        {
            contextParts.Add($"rejected value '{rejectedValue}'");
        }

        return contextParts.Count > 0
            ? $"{string.Join(" · ", contextParts)}: {rawMessage}"
            : rawMessage;
    }

    private void LogDispatchFailure(SalesforceExecutionPlan plan, SalesforceDispatchOutcome outcome)
    {
        if (logger is null)
        {
            return;
        }

        var apexLocation = ExtractApexLocation(outcome.ErrorMessage ?? outcome.RawResponseExcerpt);
        var failedFields = outcome.FailedFields is { Count: > 0 }
            ? string.Join(", ", outcome.FailedFields)
            : "(none)";

        logger.LogError(
            "Salesforce composite push failed for {EntityType} {EntityId} (ProfileId={SalesforceProfileId}, Env={Environment}, Tier={DispatchTier}, HttpStatus={HttpStatusCode}, RolledBack={AllOrNoneRolledBack}, ReferenceId={FailedSubrequestReferenceId}, ErrorCode={ErrorCode}, FailedFields={FailedFields}, ApexLocation={ApexLocation}): {ErrorMessage} | Excerpt={RawResponseExcerpt}",
            plan.EntityType,
            plan.EntityId,
            plan.ExistingSalesforceProfileId ?? outcome.SalesforceProfileId,
            plan.Environment,
            plan.DispatchTier,
            outcome.HttpStatusCode,
            outcome.AllOrNoneRolledBack,
            outcome.FailedSubrequestReferenceId ?? "(top-level)",
            outcome.ErrorCode ?? "Salesforce.CompositeFailure",
            failedFields,
            apexLocation ?? "(none)",
            outcome.ErrorMessage,
            outcome.RawResponseExcerpt);
    }

    internal static string? ExtractApexLocation(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return null;
        }

        var lines = message
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line =>
                line.StartsWith("Class.", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Trigger.", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return lines.Length > 0 ? string.Join(" <- ", lines) : null;
    }

    private static string? ExtractSingleCreateId(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return null;
        }

        using var doc = JsonDocument.Parse(responseBody);
        return doc.RootElement.ValueKind == JsonValueKind.Object
            ? GetString(doc.RootElement, "id")
            : null;
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase) &&
                property.Value.ValueKind == JsonValueKind.String)
            {
                return property.Value.GetString();
            }
        }

        return null;
    }

    private static string InferObjectNameFromReferenceId(string referenceId)
    {
        if (referenceId.StartsWith("thisCredentialingProfile", StringComparison.OrdinalIgnoreCase) ||
            referenceId.StartsWith("updateCredentialingProfile", StringComparison.OrdinalIgnoreCase))
        {
            return "Credentialing_Profile__c";
        }
        if (referenceId.StartsWith("Education", StringComparison.OrdinalIgnoreCase))
        {
            return "Education__c";
        }
        if (referenceId.StartsWith("PGMT", StringComparison.OrdinalIgnoreCase))
        {
            return "Post_Graduate_Medical_Training__c";
        }
        if (referenceId.StartsWith("HA", StringComparison.OrdinalIgnoreCase))
        {
            return "Hospital_Affiliations__c";
        }
        if (referenceId.StartsWith("PLC", StringComparison.OrdinalIgnoreCase))
        {
            return "Practitioner_Licenses_Certifications__c";
        }
        if (referenceId.StartsWith("CredContact", StringComparison.OrdinalIgnoreCase))
        {
            return "Credentialing_Contacts__c";
        }
        if (referenceId.StartsWith("ServiceLocationLicense", StringComparison.OrdinalIgnoreCase))
        {
            return "Service_Location_License__c";
        }
        if (referenceId.StartsWith("thisServiceLocation", StringComparison.OrdinalIgnoreCase) ||
            referenceId.StartsWith("ServiceLocation", StringComparison.OrdinalIgnoreCase))
        {
            return "Service_Locations__c";
        }
        if (referenceId.StartsWith("DirectService", StringComparison.OrdinalIgnoreCase))
        {
            return "Direct_Service__c";
        }
        if (referenceId.StartsWith("newPSVRecord", StringComparison.OrdinalIgnoreCase) ||
            referenceId.StartsWith("updatePSVRecord", StringComparison.OrdinalIgnoreCase))
        {
            return "Primary_Source_Verification__c";
        }
        if (referenceId.StartsWith("credFile", StringComparison.OrdinalIgnoreCase) ||
            referenceId.StartsWith("psvFile", StringComparison.OrdinalIgnoreCase))
        {
            return "ContentVersion";
        }

        return "SObject";
    }

    private static IReadOnlyDictionary<Guid, string> BuildInlineDocumentMap(
        SalesforceExecutionPlan plan,
        IReadOnlyList<SalesforceCreatedRecordDto> createdRecords)
    {
        var map = new Dictionary<Guid, string>();
        var cvoIndex = 0;
        var psvIndex = 0;
        foreach (var attachment in plan.Attachments)
        {
            var referenceId = attachment.DocumentCategory == DocumentCategoryCode.PsvVerification
                ? $"psvFile{++psvIndex}"
                : $"credFile{++cvoIndex}";
            var matched = createdRecords.FirstOrDefault(record =>
                string.Equals(record.ReferenceId, referenceId, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(record.SalesforceId));

            if (matched is not null)
            {
                map[attachment.DocumentId] = matched.SalesforceId!;
            }
        }

        return map;
    }

    private static int CountDigits(string? rawValue) =>
        string.IsNullOrWhiteSpace(rawValue) ? 0 : rawValue.Count(char.IsDigit);

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
