using System.Text.Json;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.Documents.PublicApi.Abstractions;
using Modules.Documents.PublicApi.Contracts;
using Modules.Organization.PublicApi.Abstractions;
using Modules.Organization.PublicApi.Contracts;
using Modules.Practitioner.PublicApi.Abstractions;
using Modules.Practitioner.PublicApi.Contracts;
using Modules.SalesforceIntegration.Infrastructure.Http;
using Modules.SalesforceIntegration.Infrastructure.Serialization;
using Modules.SalesforceIntegration.PublicApi.Contracts;
using Modules.Common.Domain.Primitives;

namespace Modules.SalesforceIntegration.Infrastructure.Services;

public sealed record SalesforceExecutionPlan(
    SalesforceSyncEntityType EntityType,
    Guid EntityId,
    string EntityDisplayName,
    SalesforceEnvironmentCode Environment,
    string? ExistingSalesforceProfileId,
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
    IReadOnlyList<string> Warnings);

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
    IReadOnlyDictionary<Guid, string>? DocumentToContentVersionIdMap = null);

public sealed class SalesforceCompositeEngine(
    SalesforceApiClient apiClient,
    SalesforceMetadataService metadataService,
    IPractitionerModuleApi practitionerModuleApi,
    IOrganizationModuleApi organizationModuleApi,
    IDocumentsModuleApi documentsModuleApi,
    IAuditModuleApi auditModuleApi)
{
    public const long MaxInlinePayloadBytes = 25L * 1024L * 1024L;
    private const int StandardCompositeMaxSubrequests = 25;
    private const int MaxCollectionsSubrequests = 5;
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

        IReadOnlyList<HydratedBase64DocumentDto> attachments = hydratedDocsResult.IsSuccess
            ? hydratedDocsResult.Value
            : [];

        var totalRawPdfBytes = attachments.Sum(doc => doc.RawBytesLength);
        var updatedDocumentTypes = attachments
            .Select(doc => doc.UcDocumentTypeApiName)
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
                totalRawPdfBytes,
                updatedDocumentTypes,
                recordTypes,
                cancellationToken);
        }

        return await BuildOrganizationPlanAsync(
            entityId,
            environment,
            attachments,
            totalRawPdfBytes,
            updatedDocumentTypes,
            recordTypes,
            cancellationToken);
    }

    public async Task<Result<SalesforceDispatchOutcome>> DispatchAsync(
        SalesforceExecutionPlan plan,
        CancellationToken cancellationToken)
    {
        return plan.DispatchTier switch
        {
            SalesforceDispatchTierCode.StandardComposite =>
                await DispatchStandardCompositeAsync(plan, cancellationToken),
            SalesforceDispatchTierCode.CompressedCollections =>
                await DispatchCompressedCollectionsAsync(plan, cancellationToken),
            SalesforceDispatchTierCode.CompositeGraphMultipart =>
                await DispatchCompositeGraphMultipartAsync(plan, cancellationToken),
            _ => await DispatchStandardCompositeAsync(plan, cancellationToken),
        };
    }

    private async Task<Result<SalesforceExecutionPlan>> BuildPractitionerPlanAsync(
        Guid practitionerId,
        SalesforceEnvironmentCode environment,
        IReadOnlyList<HydratedBase64DocumentDto> attachments,
        long totalRawPdfBytes,
        IReadOnlyList<string> updatedDocumentTypes,
        IReadOnlyList<SalesforceRecordTypeItemDto> recordTypes,
        CancellationToken cancellationToken)
    {
        var snapshotResult = await practitionerModuleApi.GetCanonicalSnapshotAsync(practitionerId, cancellationToken);
        if (snapshotResult.IsFailure)
        {
            return snapshotResult.Error;
        }

        var snapshot = snapshotResult.Value;
        var doc = snapshot.ProfileDocument;
        var sfProfileId = snapshot.SalesforceProfileId;
        var profileRefToken = string.IsNullOrWhiteSpace(sfProfileId) ? "@{refProfile.id}" : sfProfileId;

        var isAmendment = snapshot.ProfileStatus == PractitionerProfileStatusCode.AmendmentDraft ||
            snapshot.LastPublishedSnapshot is not null;

        string? changeLog = null;
        if (isAmendment)
        {
            var previousJson = snapshot.LastPublishedSnapshot is null
                ? "{}"
                : JsonSerializer.Serialize(snapshot.LastPublishedSnapshot);
            var currentJson = JsonSerializer.Serialize(doc);
            changeLog = auditModuleApi.GenerateMdHhsChangeLogSummary(
                previousJson,
                currentJson,
                updatedDocumentTypes);
        }

        var profileRecordTypeId = ResolveRecordTypeId(recordTypes, "Credentialing_Profile__c", "Practitioner");
        var licenseRecordTypeId = ResolveRecordTypeId(recordTypes, "Practitioner_Licenses_Certifications__c", null);

        var profileSObject = new SalesforceCredentialingProfileSObject
        {
            Attributes = new SalesforceSObjectTypeDescriptor { Type = "Credentialing_Profile__c" },
            RecordTypeId = profileRecordTypeId,
            ProviderName = snapshot.DisplayName,
            TaxId = snapshot.TaxIdDecrypted,
            IndividualNpi = snapshot.NpiNumber,
            CaqhId = doc.PractitionerIdentity.CaqhId,
            Email = doc.PractitionerIdentity.PrimaryEmail,
            Phone = doc.PractitionerIdentity.PhoneNumber,
            CulturalCompetences = doc.ProfessionalBackground.CulturalCompetencyTrained,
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

        var childOperations = new List<(string ReferenceId, string ObjectApiName, SalesforceSObjectPayload Payload)>();

        for (var index = 0; index < doc.EducationRecords.Count; index++)
        {
            var edu = doc.EducationRecords[index];
            childOperations.Add((
                $"refEducation{index + 1}",
                "Education__c",
                new SalesforceEducationSObject
                {
                    Attributes = new SalesforceSObjectTypeDescriptor { Type = "Education__c" },
                    CredentialingProfileFk = profileRefToken,
                    Degree = edu.Degree,
                    InstitutionName = edu.CollegeName,
                    InstitutionLocation = edu.CollegeAddress,
                    DateCompleted = edu.GraduationDate?.ToString("yyyy-MM-dd"),
                }));
        }

        for (var index = 0; index < doc.PostGraduateMedicalTrainingRecords.Count; index++)
        {
            var training = doc.PostGraduateMedicalTrainingRecords[index];
            childOperations.Add((
                $"refTraining{index + 1}",
                "Post_Graduate_Medical_Training__c",
                new SalesforceTrainingSObject
                {
                    Attributes = new SalesforceSObjectTypeDescriptor { Type = "Post_Graduate_Medical_Training__c" },
                    CredentialingProfileFk = profileRefToken,
                    TrainingType = training.TrainingType,
                    FacilityName = training.InstitutionName,
                    Address = training.ProgramName,
                    Specialty = training.Specialty,
                    StartDate = training.StartDate?.ToString("yyyy-MM-dd"),
                    CompletionDate = training.EndDate?.ToString("yyyy-MM-dd"),
                }));
        }

        for (var index = 0; index < doc.HospitalAffiliations.Count; index++)
        {
            var hospital = doc.HospitalAffiliations[index];
            childOperations.Add((
                $"refHospital{index + 1}",
                "Hospital_Affiliations__c",
                new SalesforceHospitalAffiliationSObject
                {
                    Attributes = new SalesforceSObjectTypeDescriptor { Type = "Hospital_Affiliations__c" },
                    CredentialingProfileFk = profileRefToken,
                    HospitalName = hospital.HospitalName,
                    Location = hospital.HospitalAddress,
                    PrivilegeStatus = hospital.Category,
                    StartDate = hospital.StartDate?.ToString("yyyy-MM-dd"),
                    EndDate = hospital.EndDate?.ToString("yyyy-MM-dd"),
                    CurrentlyAffiliated = hospital.IsCurrentAffiliation,
                }));
        }

        for (var index = 0; index < doc.LicensesAndCertifications.Count; index++)
        {
            var license = doc.LicensesAndCertifications[index];
            childOperations.Add((
                $"refLicense{index + 1}",
                "Practitioner_Licenses_Certifications__c",
                new SalesforceLicenseCertificationSObject
                {
                    Attributes = new SalesforceSObjectTypeDescriptor { Type = "Practitioner_Licenses_Certifications__c" },
                    CredentialingProfileFk = profileRefToken,
                    RecordTypeId = licenseRecordTypeId,
                    LicenseCertificationType = license.LicenseCertificationType.ToString(),
                    LicenseNumber = license.LicenseNumber,
                    ExpirationDate = license.ExpirationDate?.ToString("yyyy-MM-dd"),
                    Status = license.Status,
                }));
        }

        var psvSObject = new SalesforcePrimarySourceVerificationSObject
        {
            Attributes = new SalesforceSObjectTypeDescriptor { Type = "Primary_Source_Verification__c" },
            CredentialingProfileFk = profileRefToken,
            PsvStatus = doc.PsvDetails.PsvRecordStatus.ToString(),
            PrimarySourceVerifier = doc.PsvDetails.PrimarySourceVerifier,
            VerifiersCredentialingOrganization = doc.PsvDetails.VerifierAccreditingOrganization,
            MdhhsSanctionedProviderCheck = doc.PsvDetails.MdhhsSanctionedProviderCheck,
            OigCheck = doc.PsvDetails.OfficeOfInspectorGeneralCheck,
            SamGovCheck = doc.PsvDetails.SamGovCheck,
            IChatBackgroundCheck = doc.PsvDetails.IchatBackgroundCheck,
            WorkforceBackgroundCheck = doc.PsvDetails.WorkforceBackgroundCheck,
            LaraUploaded = doc.PsvDetails.LaraUploaded,
            AttachmentsFinalized = totalRawPdfBytes <= MaxInlinePayloadBytes,
        };

        var totalSubrequests = 1 + childOperations.Count + 1 + attachments.Count;
        var tier = ResolveDispatchTier(SalesforceSyncEntityType.Practitioner, totalSubrequests, totalRawPdfBytes);
        var willUseMultipart = tier == SalesforceDispatchTierCode.CompositeGraphMultipart &&
            totalRawPdfBytes > MaxInlinePayloadBytes;

        var estimatedCollectionsBatches = tier == SalesforceDispatchTierCode.CompressedCollections
            ? CalculateCollectionsBatchCount(childOperations.Count + attachments.Count)
            : 0;

        var warnings = BuildPreflightWarnings(tier, totalSubrequests, totalRawPdfBytes, isAmendment);

        return Result.Success(new SalesforceExecutionPlan(
            SalesforceSyncEntityType.Practitioner,
            snapshot.Id,
            snapshot.DisplayName,
            environment,
            sfProfileId,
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
            warnings));
    }

    private async Task<Result<SalesforceExecutionPlan>> BuildOrganizationPlanAsync(
        Guid organizationId,
        SalesforceEnvironmentCode environment,
        IReadOnlyList<HydratedBase64DocumentDto> attachments,
        long totalRawPdfBytes,
        IReadOnlyList<string> updatedDocumentTypes,
        IReadOnlyList<SalesforceRecordTypeItemDto> recordTypes,
        CancellationToken cancellationToken)
    {
        var snapshotResult = await organizationModuleApi.GetCanonicalSnapshotAsync(organizationId, cancellationToken);
        if (snapshotResult.IsFailure)
        {
            return snapshotResult.Error;
        }

        var snapshot = snapshotResult.Value;
        var doc = snapshot.ProfileDocument;
        var sfProfileId = snapshot.SalesforceProfileId;
        var profileRefToken = string.IsNullOrWhiteSpace(sfProfileId) ? "@{refProfile.id}" : sfProfileId;

        var isAmendment = snapshot.ProfileStatus == OrganizationProfileStatusCode.AmendmentDraft ||
            snapshot.LastPublishedSnapshot is not null;

        string? changeLog = null;
        if (isAmendment)
        {
            var previousJson = snapshot.LastPublishedSnapshot is null
                ? "{}"
                : JsonSerializer.Serialize(snapshot.LastPublishedSnapshot);
            var currentJson = JsonSerializer.Serialize(doc);
            changeLog = auditModuleApi.GenerateMdHhsChangeLogSummary(
                previousJson,
                currentJson,
                updatedDocumentTypes);
        }

        var profileRecordTypeId = ResolveRecordTypeId(recordTypes, "Credentialing_Profile__c", "Organization");

        var profileSObject = new SalesforceCredentialingProfileSObject
        {
            Attributes = new SalesforceSObjectTypeDescriptor { Type = "Credentialing_Profile__c" },
            RecordTypeId = profileRecordTypeId,
            LegalOrganizationName = snapshot.LegalOrganizationName,
            TaxId = snapshot.DecryptedTaxId,
            OrganizationNpi = snapshot.OrganizationNpi,
            Email = doc.OrganizationDetails.PrimaryEmail,
            Phone = doc.OrganizationDetails.OfficePhone,
            Website = doc.OrganizationDetails.Website,
            CulturalCompetences = doc.OrganizationDetails.CulturalCompetencyTrained ? "Yes" : "No",
            HasTheOrganizationSanctionsMedicare = doc.OrganizationDisclosuresAndAttestation.OrgMedicareSanctionsExplanation,
            CyberLiabilityExpirationIfApplicable = doc.OrganizationDocuments.CyberLiabilityApplicable
                ? doc.OrganizationDocuments.CyberLiability.ExpirationDate?.ToString("yyyy-MM-dd")
                : null,
            CompleteChangeLog = changeLog,
            OfficeStreet1 = doc.OfficeAddress.Street1,
            OfficeCity = doc.OfficeAddress.City,
            OfficeState = doc.OfficeAddress.State,
            OfficeZip = doc.OfficeAddress.ZipCode,
            OfficeCounty = doc.OfficeAddress.County,
        };

        var childOperations = new List<(string ReferenceId, string ObjectApiName, SalesforceSObjectPayload Payload)>();

        for (var index = 0; index < doc.CredentialingContacts.Count; index++)
        {
            var contact = doc.CredentialingContacts[index];
            childOperations.Add((
                $"refContact{index + 1}",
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

        for (var locationIndex = 0; locationIndex < doc.ServiceLocations.Count; locationIndex++)
        {
            var location = doc.ServiceLocations[locationIndex];
            var locationRefId = $"refServiceLocation{locationIndex + 1}";

            childOperations.Add((
                locationRefId,
                "Service_Locations__c",
                new SalesforceServiceLocationSObject
                {
                    Attributes = new SalesforceSObjectTypeDescriptor { Type = "Service_Locations__c" },
                    CredentialingProfileFk = profileRefToken,
                    AccountSiteId = location.AccountSiteId,
                    HoursOfOperation = location.HoursOfOperation,
                    AccomodationsAccessibility = string.Join(';', location.AccessibilityAccommodations),
                    AccomodationsAccessibilityOther = location.AccessibilityOther,
                    LicensedFacility = location.LicensedFacility,
                    FacilityLicenseNumber = location.FacilityLicenseNumber,
                    FacilityLicenseExpirationIfApplicable = location.FacilityLicenseExpiration?.ToString("yyyy-MM-dd"),
                }));

            // Eliminate redundant GET Service_Locations__c/@{...} by passing Account_Site__c directly to Direct_Service__c.Operator__c
            for (var serviceIndex = 0; serviceIndex < location.DirectServices.Count; serviceIndex++)
            {
                var directService = location.DirectServices[serviceIndex];
                childOperations.Add((
                    $"refDirectService{locationIndex + 1}_{serviceIndex + 1}",
                    "Direct_Service__c",
                    new SalesforceDirectServiceSObject
                    {
                        Attributes = new SalesforceSObjectTypeDescriptor { Type = "Direct_Service__c" },
                        ServiceLocationId = $"@{{{locationRefId}.id}}",
                        OperatorId = location.AccountSiteId,
                        ServiceListingId = directService.ServiceListingId,
                    }));

                if (!string.IsNullOrWhiteSpace(directService.ServiceLocationLicenseNumber))
                {
                    childOperations.Add((
                        $"refServiceLicense{locationIndex + 1}_{serviceIndex + 1}",
                        "Service_Location_License__c",
                        new SalesforceServiceLocationLicenseSObject
                        {
                            Attributes = new SalesforceSObjectTypeDescriptor { Type = "Service_Location_License__c" },
                            CredentialingProfileFk = profileRefToken,
                            ServiceLocationId = $"@{{{locationRefId}.id}}",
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
            PsvStatus = doc.OrganizationPsvDetails.PsvRecordStatus.ToString(),
            PrimarySourceVerifier = doc.OrganizationPsvDetails.PrimarySourceVerifier,
            VerifiersCredentialingOrganization = doc.OrganizationPsvDetails.VerifierAccreditingOrganization,
            MdhhsSanctionedProviderCheck = doc.OrganizationPsvDetails.MdhhsSanctionedProviderCheck,
            OigCheck = doc.OrganizationPsvDetails.OfficeOfInspectorGeneralCheck,
            SamGovCheck = doc.OrganizationPsvDetails.SamGovCheck,
            LaraUploaded = doc.OrganizationPsvDetails.LaraUploaded,
            AttachmentsFinalized = totalRawPdfBytes <= MaxInlinePayloadBytes,
        };

        var totalSubrequests = 1 + childOperations.Count + 1 + attachments.Count;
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
            warnings));
    }

    private async Task<Result<SalesforceDispatchOutcome>> DispatchStandardCompositeAsync(
        SalesforceExecutionPlan plan,
        CancellationToken cancellationToken)
    {
        var envelope = new SalesforceCompositeRequestEnvelope
        {
            AllOrNone = true,
            CollateSubrequests = false,
            CompositeRequest = BuildOrderedSubrequests(plan, includeAttachments: true),
        };

        var httpResult = await apiClient.PostJsonAsync(
            plan.Environment,
            $"{ApiPrefix}/composite",
            envelope,
            cancellationToken);

        if (httpResult.IsFailure)
        {
            return httpResult.Error;
        }

        var outcome = ParseCompositeResponse(httpResult.Value, plan.ExistingSalesforceProfileId);
        if (outcome.OverallSuccess)
        {
            outcome = outcome with
            {
                DocumentToContentVersionIdMap = BuildInlineDocumentMap(plan, outcome.CreatedRecords),
            };
        }

        return Result.Success(outcome);
    }

    private async Task<Result<SalesforceDispatchOutcome>> DispatchCompressedCollectionsAsync(
        SalesforceExecutionPlan plan,
        CancellationToken cancellationToken)
    {
        var subrequests = new List<SalesforceCompositeSubrequest>
        {
            CreateRootProfileSubrequest(plan),
        };

        var profileFkToken = string.IsNullOrWhiteSpace(plan.ExistingSalesforceProfileId)
            ? "@{refProfile.id}"
            : plan.ExistingSalesforceProfileId;

        var allBatchableRecords = new List<SalesforceSObjectPayload>(
            plan.ChildOperations.Count + plan.Attachments.Count);

        foreach (var child in plan.ChildOperations)
        {
            allBatchableRecords.Add(child.Payload);
        }

        foreach (var attachment in plan.Attachments)
        {
            allBatchableRecords.Add(CreateContentVersionSObject(attachment, profileFkToken, includeBase64Data: true));
        }

        // Partition evenly into at most 5 /services/data/v59.0/composite/sobjects subrequests ("allOrNone": true)
        var batchCount = CalculateCollectionsBatchCount(allBatchableRecords.Count);
        var recordsPerBatch = Math.Max(1, (int)Math.Ceiling(allBatchableRecords.Count / (double)batchCount));

        for (var batchIndex = 0; batchIndex < batchCount; batchIndex++)
        {
            var slice = allBatchableRecords
                .Skip(batchIndex * recordsPerBatch)
                .Take(recordsPerBatch)
                .ToList();

            if (slice.Count == 0)
            {
                continue;
            }

            subrequests.Add(new SalesforceCompositeSubrequest
            {
                Method = "POST",
                Url = $"{ApiPrefix}/composite/sobjects",
                ReferenceId = $"refCollectionsBatch{batchIndex + 1}",
                Body = new SalesforceCollectionsBatchPayload
                {
                    AllOrNone = true,
                    Records = slice,
                },
            });
        }

        subrequests.Add(new SalesforceCompositeSubrequest
        {
            Method = "POST",
            Url = $"{ApiPrefix}/sobjects/Primary_Source_Verification__c",
            ReferenceId = "refPsv",
            Body = plan.PsvPayload,
        });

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
            return httpResult.Error;
        }

        var outcome = ParseCompositeResponse(httpResult.Value, plan.ExistingSalesforceProfileId);
        if (outcome.OverallSuccess)
        {
            outcome = outcome with
            {
                DocumentToContentVersionIdMap = BuildCompressedDocumentMap(
                    plan,
                    outcome.CreatedRecords,
                    plan.ChildOperations.Count,
                    recordsPerBatch),
            };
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
            return graphHttpResult.Error;
        }

        var outcome = ParseCompositeGraphResponse(graphHttpResult.Value, plan.ExistingSalesforceProfileId);
        if (!outcome.OverallSuccess)
        {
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
        var resolvedPsvId = outcome.CreatedRecords
            .FirstOrDefault(record => string.Equals(record.ReferenceId, "refPsv", StringComparison.OrdinalIgnoreCase))
            ?.SalesforceId;

        var createdList = outcome.CreatedRecords.ToList();
        var multipartDocMap = new Dictionary<Guid, string>();

        for (var index = 0; index < plan.Attachments.Count; index++)
        {
            var attachment = plan.Attachments[index];
            var metadataOnly = CreateContentVersionSObject(attachment, resolvedProfileId, includeBase64Data: false);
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
                return Result.Success(outcome with
                {
                    OverallSuccess = false,
                    ErrorCode = uploadResult.Error.Code,
                    ErrorMessage = uploadResult.Error.Description,
                });
            }

            if (uploadResult.Value.StatusCode < 200 || uploadResult.Value.StatusCode >= 300)
            {
                return Result.Success(outcome with
                {
                    OverallSuccess = false,
                    HttpStatusCode = uploadResult.Value.StatusCode,
                    FailedSubrequestReferenceId = $"refAttachment{index + 1}",
                    ErrorCode = "Salesforce.MultipartUploadFailed",
                    ErrorMessage = $"Multipart ContentVersion upload failed ({uploadResult.Value.StatusCode}): {uploadResult.Value.ResponseBody}",
                    RawResponseExcerpt = Truncate(uploadResult.Value.ResponseBody, 1000),
                });
            }

            var contentVersionId = ExtractSingleCreateId(uploadResult.Value.ResponseBody);
            if (!string.IsNullOrWhiteSpace(contentVersionId))
            {
                multipartDocMap[attachment.DocumentId] = contentVersionId;
            }

            createdList.Add(new SalesforceCreatedRecordDto(
                $"refAttachment{index + 1}",
                contentVersionId,
                "ContentVersion",
                uploadResult.Value.StatusCode));
        }

        // Finalize Primary_Source_Verification__c after multipart PDF uploads complete
        if (!string.IsNullOrWhiteSpace(resolvedPsvId))
        {
            var finalizePayload = new SalesforcePrimarySourceVerificationSObject
            {
                PsvStatus = plan.PsvPayload.PsvStatus,
                AttachmentsFinalized = true,
            };

            var finalizeResult = await apiClient.PatchJsonAsync(
                plan.Environment,
                $"{ApiPrefix}/sobjects/Primary_Source_Verification__c/{Uri.EscapeDataString(resolvedPsvId)}",
                finalizePayload,
                cancellationToken);

            if (finalizeResult.IsFailure || finalizeResult.Value.StatusCode >= 300)
            {
                var errMsg = finalizeResult.IsFailure
                    ? finalizeResult.Error.Description
                    : $"PATCH Primary_Source_Verification__c finalize failed ({finalizeResult.Value.StatusCode})";

                return Result.Success(outcome with
                {
                    OverallSuccess = false,
                    ErrorCode = "Salesforce.PsvFinalizeFailed",
                    ErrorMessage = errMsg,
                    CreatedRecords = createdList,
                });
            }
        }

        return Result.Success(outcome with
        {
            CreatedRecords = createdList,
            DocumentToContentVersionIdMap = multipartDocMap,
        });
    }

    private static List<SalesforceCompositeSubrequest> BuildOrderedSubrequests(
        SalesforceExecutionPlan plan,
        bool includeAttachments)
    {
        var list = new List<SalesforceCompositeSubrequest>
        {
            CreateRootProfileSubrequest(plan),
        };

        foreach (var child in plan.ChildOperations)
        {
            list.Add(new SalesforceCompositeSubrequest
            {
                Method = "POST",
                Url = $"{ApiPrefix}/sobjects/{child.ObjectApiName}",
                ReferenceId = child.ReferenceId,
                Body = child.Payload,
            });
        }

        list.Add(new SalesforceCompositeSubrequest
        {
            Method = "POST",
            Url = $"{ApiPrefix}/sobjects/Primary_Source_Verification__c",
            ReferenceId = "refPsv",
            Body = plan.PsvPayload,
        });

        if (includeAttachments)
        {
            var profileFkToken = string.IsNullOrWhiteSpace(plan.ExistingSalesforceProfileId)
                ? "@{refProfile.id}"
                : plan.ExistingSalesforceProfileId;

            for (var index = 0; index < plan.Attachments.Count; index++)
            {
                var attachment = plan.Attachments[index];
                list.Add(new SalesforceCompositeSubrequest
                {
                    Method = "POST",
                    Url = $"{ApiPrefix}/sobjects/ContentVersion",
                    ReferenceId = $"refAttachment{index + 1}",
                    Body = CreateContentVersionSObject(attachment, profileFkToken, includeBase64Data: true),
                });
            }
        }

        return list;
    }

    private static SalesforceCompositeSubrequest CreateRootProfileSubrequest(SalesforceExecutionPlan plan)
    {
        var isUpdate = !string.IsNullOrWhiteSpace(plan.ExistingSalesforceProfileId);
        return new SalesforceCompositeSubrequest
        {
            Method = isUpdate ? "PATCH" : "POST",
            Url = isUpdate
                ? $"{ApiPrefix}/sobjects/Credentialing_Profile__c/{plan.ExistingSalesforceProfileId}"
                : $"{ApiPrefix}/sobjects/Credentialing_Profile__c",
            ReferenceId = "refProfile",
            Body = plan.ProfilePayload,
        };
    }

    private static SalesforceContentVersionSObject CreateContentVersionSObject(
        HydratedBase64DocumentDto attachment,
        string profileFkToken,
        bool includeBase64Data) =>
        new()
        {
            Attributes = new SalesforceSObjectTypeDescriptor { Type = "ContentVersion" },
            FirstPublishLocationId = profileFkToken,
            LinkedEntityId = profileFkToken,
            AssociatedProvider = profileFkToken,
            UcDocumentType = attachment.UcDocumentTypeApiName,
            Title = attachment.Title,
            PathOnClient = attachment.PathOnClient,
            VersionData = includeBase64Data ? attachment.Base64VersionData : null,
        };

    public static SalesforceDispatchTierCode ResolveDispatchTier(
        SalesforceSyncEntityType entityType,
        int totalSubrequests,
        long totalRawPdfBytes)
    {
        if (totalRawPdfBytes > MaxInlinePayloadBytes ||
            (entityType == SalesforceSyncEntityType.Organization && totalSubrequests > StandardCompositeMaxSubrequests))
        {
            return SalesforceDispatchTierCode.CompositeGraphMultipart;
        }

        if (totalSubrequests > StandardCompositeMaxSubrequests)
        {
            return SalesforceDispatchTierCode.CompressedCollections;
        }

        return SalesforceDispatchTierCode.StandardComposite;
    }

    private static int CalculateCollectionsBatchCount(int totalRecords) =>
        totalRecords <= 0
            ? 0
            : Math.Min(MaxCollectionsSubrequests, Math.Max(1, (int)Math.Ceiling(totalRecords / 200.0)));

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

    private static SalesforceDispatchOutcome ParseCompositeResponse(
        SalesforceRawHttpResult rawHttpResult,
        string? fallbackProfileId)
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
        if (document.RootElement.TryGetProperty("compositeResponse", out var compositeResponseElement) &&
            compositeResponseElement.ValueKind == JsonValueKind.Array)
        {
            return ParseCompositeItems(
                compositeResponseElement,
                rawHttpResult.StatusCode,
                rawHttpResult.ResponseBody,
                fallbackProfileId);
        }

        var excerpt = Truncate(rawHttpResult.ResponseBody, 1000);
        return new SalesforceDispatchOutcome(
            false,
            false,
            rawHttpResult.StatusCode,
            fallbackProfileId,
            null,
            rawHttpResult.IsRateLimitExceeded ? "REQUEST_LIMIT_EXCEEDED" : "Salesforce.HttpError",
            $"Salesforce composite request failed ({rawHttpResult.StatusCode}): {excerpt}",
            excerpt,
            []);
    }

    private static SalesforceDispatchOutcome ParseCompositeGraphResponse(
        SalesforceRawHttpResult rawHttpResult,
        string? fallbackProfileId)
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
                        fallbackProfileId);
                }
            }
        }

        var excerpt = Truncate(rawHttpResult.ResponseBody, 1000);
        return new SalesforceDispatchOutcome(
            false,
            false,
            rawHttpResult.StatusCode,
            fallbackProfileId,
            null,
            rawHttpResult.IsRateLimitExceeded ? "REQUEST_LIMIT_EXCEEDED" : "Salesforce.GraphError",
            $"Salesforce composite graph failed ({rawHttpResult.StatusCode}): {excerpt}",
            excerpt,
            []);
    }

    private static SalesforceDispatchOutcome ParseCompositeItems(
        JsonElement compositeResponseArray,
        int topLevelStatusCode,
        string rawBody,
        string? fallbackProfileId)
    {
        var createdRecords = new List<SalesforceCreatedRecordDto>();
        string? profileId = fallbackProfileId;
        string? rootFailureRefId = null;
        string? rootErrorCode = null;
        string? rootErrorMessage = null;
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
                            var (errCode, errMsg) = ExtractErrorFromObjectOrArray(collectionEntry);
                            if (string.Equals(errCode, "PROCESSING_HALTED", StringComparison.OrdinalIgnoreCase))
                            {
                                hasProcessingHalted = true;
                            }
                            else if (rootErrorCode is null)
                            {
                                rootFailureRefId = $"{referenceId}[{batchIndex - 1}]";
                                rootErrorCode = errCode;
                                rootErrorMessage = errMsg;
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
                if (string.Equals(referenceId, "refProfile", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(createdId))
                {
                    profileId = createdId;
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
                var (errorCode, errorMessage) = ExtractErrorFromObjectOrArray(bodyElement);

                if (string.Equals(errorCode, "PROCESSING_HALTED", StringComparison.OrdinalIgnoreCase))
                {
                    hasProcessingHalted = true;
                }
                else if (rootErrorCode is null)
                {
                    rootFailureRefId = referenceId;
                    rootErrorCode = errorCode;
                    rootErrorMessage = errorMessage;
                }
            }
        }

        if (hasAnyFailure)
        {
            var rolledBack = hasProcessingHalted || createdRecords.Count > 0;
            return new SalesforceDispatchOutcome(
                OverallSuccess: false,
                AllOrNoneRolledBack: rolledBack,
                HttpStatusCode: topLevelStatusCode,
                SalesforceProfileId: rolledBack ? fallbackProfileId : profileId,
                FailedSubrequestReferenceId: rootFailureRefId,
                ErrorCode: rootErrorCode ?? "Salesforce.CompositeFailure",
                ErrorMessage: rootErrorMessage ?? "Salesforce transaction failed and rolled back.",
                RawResponseExcerpt: Truncate(rawBody, 1000),
                CreatedRecords: rolledBack ? [] : createdRecords);
        }

        return new SalesforceDispatchOutcome(
            OverallSuccess: true,
            AllOrNoneRolledBack: false,
            HttpStatusCode: topLevelStatusCode,
            SalesforceProfileId: profileId,
            FailedSubrequestReferenceId: null,
            ErrorCode: null,
            ErrorMessage: null,
            RawResponseExcerpt: Truncate(rawBody, 1000),
            CreatedRecords: createdRecords);
    }

    private static (string? ErrorCode, string? Message) ExtractErrorFromObjectOrArray(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in element.EnumerateArray())
            {
                var (code, message) = ExtractErrorFromObjectOrArray(entry);
                if (!string.IsNullOrWhiteSpace(code) || !string.IsNullOrWhiteSpace(message))
                {
                    return (code, message);
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("errors", out var errorsArray) &&
                errorsArray.ValueKind == JsonValueKind.Array)
            {
                foreach (var nestedError in errorsArray.EnumerateArray())
                {
                    var code = GetString(nestedError, "statusCode") ?? GetString(nestedError, "errorCode");
                    var msg = GetString(nestedError, "message");
                    return (code, msg);
                }
            }

            var directCode = GetString(element, "errorCode") ?? GetString(element, "statusCode");
            var directMsg = GetString(element, "message");
            if (!string.IsNullOrWhiteSpace(directCode) || !string.IsNullOrWhiteSpace(directMsg))
            {
                return (directCode, directMsg);
            }
        }

        return (null, null);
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
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(propertyName, out var propertyValue) &&
            propertyValue.ValueKind == JsonValueKind.String)
        {
            return propertyValue.GetString();
        }

        return null;
    }

    private static string InferObjectNameFromReferenceId(string referenceId)
    {
        if (referenceId.StartsWith("refProfile", StringComparison.OrdinalIgnoreCase))
        {
            return "Credentialing_Profile__c";
        }
        if (referenceId.StartsWith("refEducation", StringComparison.OrdinalIgnoreCase))
        {
            return "Education__c";
        }
        if (referenceId.StartsWith("refTraining", StringComparison.OrdinalIgnoreCase))
        {
            return "Post_Graduate_Medical_Training__c";
        }
        if (referenceId.StartsWith("refHospital", StringComparison.OrdinalIgnoreCase))
        {
            return "Hospital_Affiliations__c";
        }
        if (referenceId.StartsWith("refLicense", StringComparison.OrdinalIgnoreCase))
        {
            return "Practitioner_Licenses_Certifications__c";
        }
        if (referenceId.StartsWith("refContact", StringComparison.OrdinalIgnoreCase))
        {
            return "Credentialing_Contacts__c";
        }
        if (referenceId.StartsWith("refServiceLocation", StringComparison.OrdinalIgnoreCase))
        {
            return "Service_Locations__c";
        }
        if (referenceId.StartsWith("refDirectService", StringComparison.OrdinalIgnoreCase))
        {
            return "Direct_Service__c";
        }
        if (referenceId.StartsWith("refServiceLicense", StringComparison.OrdinalIgnoreCase))
        {
            return "Service_Location_License__c";
        }
        if (referenceId.StartsWith("refPsv", StringComparison.OrdinalIgnoreCase))
        {
            return "Primary_Source_Verification__c";
        }
        if (referenceId.StartsWith("refAttachment", StringComparison.OrdinalIgnoreCase))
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
        for (var index = 0; index < plan.Attachments.Count; index++)
        {
            var refId = $"refAttachment{index + 1}";
            var matched = createdRecords.FirstOrDefault(record =>
                string.Equals(record.ReferenceId, refId, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(record.SalesforceId));

            if (matched is not null)
            {
                map[plan.Attachments[index].DocumentId] = matched.SalesforceId!;
            }
        }

        return map;
    }

    private static IReadOnlyDictionary<Guid, string> BuildCompressedDocumentMap(
        SalesforceExecutionPlan plan,
        IReadOnlyList<SalesforceCreatedRecordDto> createdRecords,
        int childOperationCount,
        int recordsPerBatch)
    {
        var map = new Dictionary<Guid, string>();
        if (plan.Attachments.Count == 0 || recordsPerBatch <= 0)
        {
            return map;
        }

        foreach (var record in createdRecords)
        {
            if (string.IsNullOrWhiteSpace(record.SalesforceId) ||
                !record.ReferenceId.StartsWith("refCollectionsBatch", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var bracketOpen = record.ReferenceId.IndexOf('[');
            var bracketClose = record.ReferenceId.IndexOf(']');
            if (bracketOpen <= "refCollectionsBatch".Length || bracketClose <= bracketOpen + 1)
            {
                continue;
            }

            if (!int.TryParse(record.ReferenceId["refCollectionsBatch".Length..bracketOpen], out var batchNumber) ||
                !int.TryParse(record.ReferenceId[(bracketOpen + 1)..bracketClose], out var localIndex))
            {
                continue;
            }

            var globalIndex = ((batchNumber - 1) * recordsPerBatch) + localIndex;
            var attachmentIndex = globalIndex - childOperationCount;
            if (attachmentIndex >= 0 && attachmentIndex < plan.Attachments.Count)
            {
                map[plan.Attachments[attachmentIndex].DocumentId] = record.SalesforceId!;
            }
        }

        return map;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
