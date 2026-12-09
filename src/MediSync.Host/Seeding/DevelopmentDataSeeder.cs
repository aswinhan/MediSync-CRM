using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Modules.ActivityAudit.Infrastructure.Persistence;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.ActivityAudit.PublicApi.Contracts;
using Modules.Common.Application.Abstractions.Time;
using Modules.Documents.Domain.Entities;
using Modules.Documents.Domain.Enums;
using Modules.Documents.Features.Abstractions;
using Modules.Documents.Infrastructure.Persistence;
using Modules.Organization.Domain.Entities;
using Modules.Organization.Domain.Enums;
using Modules.Organization.Domain.ValueObjects;
using Modules.Organization.Infrastructure.Persistence;
using Modules.Organization.Infrastructure.Security;
using Modules.Practitioner.Domain.Entities;
using Modules.Practitioner.Domain.Enums;
using Modules.Practitioner.Domain.ValueObjects;
using Modules.Practitioner.Infrastructure.Persistence;
using Modules.Practitioner.Infrastructure.Security;
using Modules.SalesforceIntegration.Infrastructure.Persistence;
using Modules.Submissions.Domain.Entities;
using Modules.Submissions.Domain.Enums;
using Modules.Submissions.Domain.ValueObjects;
using Modules.Submissions.Infrastructure.Persistence;

namespace MediSync.Host.Seeding;

public static class DevelopmentDataSeeder
{
    public static readonly Guid EbonyPractitionerId = Guid.Parse("aaaa0001-0001-0001-0001-000000000001");
    public static readonly Guid MarissaPractitionerId = Guid.Parse("aaaa0001-0001-0001-0001-000000000002");
    public static readonly Guid AlexisPractitionerId = Guid.Parse("aaaa0001-0001-0001-0001-000000000003");

    public static readonly Guid GreatLakesOrganizationId = Guid.Parse("bbbb0001-0001-0001-0001-000000000001");
    public static readonly Guid DetroitRecoveryOrganizationId = Guid.Parse("bbbb0001-0001-0001-0001-000000000002");
    public static readonly Guid HuronValleyOrganizationId = Guid.Parse("bbbb0001-0001-0001-0001-000000000003");

    private static readonly Guid EbonyLaraDocId = Guid.Parse("cccc0001-0001-0001-0001-000000000001");
    private static readonly Guid MarissaCoiDocId = Guid.Parse("cccc0001-0001-0001-0001-000000000002");
    private static readonly Guid AlexisLaraDocId = Guid.Parse("cccc0001-0001-0001-0001-000000000003");
    private static readonly Guid GreatLakesW9DocId = Guid.Parse("dddd0001-0001-0001-0001-000000000001");
    private static readonly Guid DetroitProfLiabDocId = Guid.Parse("dddd0001-0001-0001-0001-000000000002");
    private static readonly Guid HuronW9DocId = Guid.Parse("dddd0001-0001-0001-0001-000000000003");

    private static readonly Guid SeedAdminActorId = Guid.Parse("eeee0001-0001-0001-0001-000000000001");

    public static async Task SeedAsync(
        IServiceProvider serviceProvider,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        var dateTimeProvider = serviceProvider.GetRequiredService<IDateTimeProvider>();
        var utcNow = dateTimeProvider.UtcNow;
        var today = DateOnly.FromDateTime(utcNow);

        var practitionerDb = serviceProvider.GetRequiredService<PractitionerDbContext>();
        var organizationDb = serviceProvider.GetRequiredService<OrganizationDbContext>();
        var documentsDb = serviceProvider.GetRequiredService<DocumentsDbContext>();
        var submissionsDb = serviceProvider.GetRequiredService<SubmissionsDbContext>();
        var salesforceDb = serviceProvider.GetRequiredService<SalesforceIntegrationDbContext>();
        var auditDb = serviceProvider.GetRequiredService<ActivityAuditDbContext>();

        await MigrateRelationalContextsAsync(
            [practitionerDb, organizationDb, documentsDb, submissionsDb, salesforceDb, auditDb],
            cancellationToken);

        await SeedPractitionersAsync(
            practitionerDb,
            serviceProvider.GetRequiredService<TaxIdProtector>(),
            utcNow,
            today,
            cancellationToken);

        await SeedOrganizationsAsync(
            organizationDb,
            serviceProvider.GetRequiredService<OrganizationTaxIdProtector>(),
            utcNow,
            today,
            cancellationToken);

        await SeedDocumentsAsync(
            documentsDb,
            serviceProvider.GetService<IDocumentBinaryStore>(),
            today,
            logger,
            cancellationToken);

        await SeedSubmissionsAsync(submissionsDb, utcNow, cancellationToken);

        await SeedAuditTrailAsync(
            auditDb,
            serviceProvider.GetRequiredService<IAuditModuleApi>(),
            cancellationToken);
    }

    private static async Task MigrateRelationalContextsAsync(
        DbContext[] contexts,
        CancellationToken cancellationToken)
    {
        foreach (var context in contexts)
        {
            if (context.Database.IsRelational())
            {
                await context.Database.MigrateAsync(cancellationToken);
            }
        }
    }

    private static async Task SeedPractitionersAsync(
        PractitionerDbContext dbContext,
        TaxIdProtector taxIdProtector,
        DateTime utcNow,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        if (await dbContext.PractitionerProfiles.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var (ebonyEnc, ebonyLast4, ebonyHash) = taxIdProtector.Protect("384922043");
        var ebonyDoc = BuildPractitionerDocument(
            "Ebony",
            "Reynolds",
            "ebony.reynolds@detroitwayne.org",
            "1124391891",
            ebonyLast4,
            "6801094821",
            "Social Worker",
            today.AddDays(180),
            EbonyLaraDocId,
            "Ebony_Reynolds_LARA.pdf",
            UcDocumentType.LaraLicense,
            isCompleted: true,
            psvStatus: PractitionerPsvStatus.Complete,
            sfId: "a20BZ000001sVvXYAU",
            today);
        var ebonyEntity = PractitionerProfileEntity.CreateDraft(
            EbonyPractitionerId,
            ebonyDoc,
            ebonyEnc,
            ebonyLast4,
            ebonyHash);
        ebonyEntity.MarkCompleted();
        ebonyEntity.ApplySyncOutcome(
            PractitionerSyncStatus.Synced,
            "a20BZ000001sVvXYAU",
            ebonyDoc,
            utcNow.AddHours(-3));

        var (marissaEnc, marissaLast4, marissaHash) = taxIdProtector.Protect("419558812");
        var marissaDoc = BuildPractitionerDocument(
            "Marissa",
            "Preston",
            "m.preston@oaklandcmh.org",
            "1487203914",
            marissaLast4,
            "4301105298",
            "Adult Psych",
            today.AddDays(45),
            MarissaCoiDocId,
            "Marissa_Preston_COI.pdf",
            UcDocumentType.CertificateOfLiability,
            isCompleted: false,
            psvStatus: PractitionerPsvStatus.InProgress,
            sfId: null,
            today);
        var marissaEntity = PractitionerProfileEntity.CreateDraft(
            MarissaPractitionerId,
            marissaDoc,
            marissaEnc,
            marissaLast4,
            marissaHash);

        var (alexisEnc, alexisLast4, alexisHash) = taxIdProtector.Protect("502185519");
        var alexisDoc = BuildPractitionerDocument(
            "Alexis",
            "Mitchell",
            "amitchell@network180.org",
            "1938472015",
            alexisLast4,
            "5101048290",
            "Child Psych",
            today.AddDays(20),
            AlexisLaraDocId,
            "Alexis_Mitchell_LARA.pdf",
            UcDocumentType.LaraLicense,
            isCompleted: true,
            psvStatus: PractitionerPsvStatus.Complete,
            sfId: null,
            today);
        var alexisEntity = PractitionerProfileEntity.CreateDraft(
            AlexisPractitionerId,
            alexisDoc,
            alexisEnc,
            alexisLast4,
            alexisHash);
        alexisEntity.MarkCompleted();

        dbContext.PractitionerProfiles.AddRange(ebonyEntity, marissaEntity, alexisEntity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedOrganizationsAsync(
        OrganizationDbContext dbContext,
        OrganizationTaxIdProtector taxIdProtector,
        DateTime utcNow,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        if (await dbContext.OrganizationProfiles.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var (glEnc, glLast4, glHash) = taxIdProtector.Protect("382914821");
        var glDoc = BuildOrganizationDocument(
            "Great Lakes Behavioral Health Network",
            "John",
            "Smith",
            "jsmith@greatlakesbh.org",
            "1093847561",
            glLast4,
            "Lansing",
            "Ingham",
            "CARF",
            GreatLakesW9DocId,
            "GreatLakes_W9_2026.pdf",
            UcDocumentType.W9,
            today.AddDays(240),
            isCompleted: true,
            psvStatus: OrganizationPsvStatus.Complete,
            sfId: "a20BZ000001sOrg1AU",
            today);
        var glEntity = OrganizationProfileEntity.CreateDraft(
            GreatLakesOrganizationId,
            glDoc,
            glEnc,
            glLast4,
            glHash);
        glEntity.MarkCompleted();
        glEntity.ApplySyncOutcome(
            OrganizationSyncStatus.Synced,
            "a20BZ000001sOrg1AU",
            glDoc,
            utcNow.AddHours(-4));

        var (detEnc, detLast4, detHash) = taxIdProtector.Protect("384107309");
        var detDoc = BuildOrganizationDocument(
            "Detroit Community Recovery Center",
            "Angela",
            "Carter",
            "acarter@detroitrecovery.org",
            "1582910432",
            detLast4,
            "Detroit",
            "Wayne",
            "MDCH",
            DetroitProfLiabDocId,
            "DetroitRecovery_ProfLiability.pdf",
            UcDocumentType.ProfessionalLiability,
            today.AddDays(18),
            isCompleted: false,
            psvStatus: OrganizationPsvStatus.InProgress,
            sfId: null,
            today);
        var detEntity = OrganizationProfileEntity.CreateDraft(
            DetroitRecoveryOrganizationId,
            detDoc,
            detEnc,
            detLast4,
            detHash);

        var (huronEnc, huronLast4, huronHash) = taxIdProtector.Protect("384481194");
        var huronDoc = BuildOrganizationDocument(
            "Huron Valley Outpatient Services",
            "Robert",
            "Chen",
            "rchen@huronvalley.org",
            "1847209153",
            huronLast4,
            "Ann Arbor",
            "Washtenaw",
            "TJC",
            HuronW9DocId,
            "HuronValley_W9_2026.pdf",
            UcDocumentType.W9,
            today.AddDays(75),
            isCompleted: true,
            psvStatus: OrganizationPsvStatus.Complete,
            sfId: null,
            today);
        var huronEntity = OrganizationProfileEntity.CreateDraft(
            HuronValleyOrganizationId,
            huronDoc,
            huronEnc,
            huronLast4,
            huronHash);
        huronEntity.MarkCompleted();

        dbContext.OrganizationProfiles.AddRange(glEntity, detEntity, huronEntity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedDocumentsAsync(
        DocumentsDbContext dbContext,
        IDocumentBinaryStore? binaryStore,
        DateOnly today,
        ILogger? logger,
        CancellationToken cancellationToken)
    {
        if (await dbContext.CredentialingDocuments.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var seedSpecs = new[]
        {
            new DocSeedSpec(EbonyLaraDocId, OwnerEntityType.Practitioner, EbonyPractitionerId, "lic-0", UcDocumentType.LaraLicense, "Ebony_Reynolds_LARA.pdf", today.AddDays(180), "068DOC000000001"),
            new DocSeedSpec(MarissaCoiDocId, OwnerEntityType.Practitioner, MarissaPractitionerId, null, UcDocumentType.CertificateOfLiability, "Marissa_Preston_COI.pdf", today.AddDays(45), null),
            new DocSeedSpec(AlexisLaraDocId, OwnerEntityType.Practitioner, AlexisPractitionerId, "lic-0", UcDocumentType.LaraLicense, "Alexis_Mitchell_LARA.pdf", today.AddDays(20), null),
            new DocSeedSpec(GreatLakesW9DocId, OwnerEntityType.Organization, GreatLakesOrganizationId, null, UcDocumentType.W9, "GreatLakes_W9_2026.pdf", today.AddDays(240), "068DOC000000002"),
            new DocSeedSpec(DetroitProfLiabDocId, OwnerEntityType.Organization, DetroitRecoveryOrganizationId, null, UcDocumentType.ProfessionalLiability, "DetroitRecovery_ProfLiability.pdf", today.AddDays(18), null),
            new DocSeedSpec(HuronW9DocId, OwnerEntityType.Organization, HuronValleyOrganizationId, null, UcDocumentType.W9, "HuronValley_W9_2026.pdf", today.AddDays(75), null),
        };

        foreach (var spec in seedSpecs)
        {
            var pdfBytes = Encoding.ASCII.GetBytes($"%PDF-1.7\n% MediSync Seed Document: {spec.FileName}\n%%EOF\n");
            var hash = Convert.ToHexString(SHA256.HashData(pdfBytes)).ToLowerInvariant();
            var blobPath = $"development/{spec.OwnerType.ToString().ToLowerInvariant()}/{spec.OwnerId:D}/{spec.DocType.ToString().ToLowerInvariant()}/{spec.DocId:D}.pdf";

            if (binaryStore is not null)
            {
                try
                {
                    using var stream = new MemoryStream(pdfBytes);
                    await binaryStore.UploadEncryptedAsync(blobPath, stream, cancellationToken);
                }
                catch (Exception ex)
                {
                    logger?.LogWarning(ex, "Skipped seed blob upload for {BlobPath}; SQL document metadata was still seeded.", blobPath);
                }
            }

            var entity = CredentialingDocumentEntity.Create(
                spec.DocId,
                spec.OwnerType,
                spec.OwnerId,
                spec.ChildKey,
                spec.DocType,
                spec.FileName,
                pdfBytes.Length,
                hash,
                blobPath,
                spec.ExpirationDate,
                today,
                SeedAdminActorId,
                "aswin@medisync.local");

            if (!string.IsNullOrWhiteSpace(spec.SalesforceContentVersionId))
            {
                entity.MarkSynced(spec.SalesforceContentVersionId);
            }

            dbContext.CredentialingDocuments.Add(entity);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedSubmissionsAsync(
        SubmissionsDbContext dbContext,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        if (await dbContext.SubmissionJobs.AnyAsync(cancellationToken))
        {
            return;
        }

        var pracJob = SubmissionJobEntity.CreatePending(
            Guid.Parse("eeee1001-0001-0001-0001-000000000001"),
            "seed-prac-ebony-001",
            "corr-seed-prac-001",
            SubmissionEntityType.Practitioner,
            EbonyPractitionerId,
            "SIT",
            "a20BZ000001sVvXYAU",
            SubmissionDispatchTier.StandardComposite,
            SeedAdminActorId,
            "aswin@medisync.local",
            new SubmissionRequestSummary
            {
                EntityType = "Practitioner",
                EntityId = EbonyPractitionerId,
                EntityDisplayName = "Ebony Reynolds",
                SalesforceEnvironment = "SIT",
                SalesforceProfileId = "a20BZ000001sVvXYAU",
                DispatchTier = "StandardComposite",
                TotalSubrequests = 6,
                TotalAttachments = 1,
                TotalRawPdfBytes = 64,
                IsPostPublishAmendment = false,
            });
        pracJob.MarkInProgress(utcNow.AddHours(-3));
        pracJob.MarkOutcome(
            SubmissionJobStatus.Succeeded,
            "a20BZ000001sVvXYAU",
            null,
            null,
            new SubmissionSalesforceResponse
            {
                HttpStatusCode = 200,
                OverallSuccess = true,
                AllOrNoneRolledBack = false,
                CreatedRecords =
                [
                    new SubmissionCreatedRecord
                    {
                        ReferenceId = "refProfile",
                        SalesforceId = "a20BZ000001sVvXYAU",
                        ObjectApiName = "Credentialing_Profile__c",
                        HttpStatusCode = 201,
                    },
                ],
            },
            utcNow.AddHours(-3));

        var orgJob = SubmissionJobEntity.CreatePending(
            Guid.Parse("eeee1001-0001-0001-0001-000000000002"),
            "seed-org-greatlakes-001",
            "corr-seed-org-001",
            SubmissionEntityType.Organization,
            GreatLakesOrganizationId,
            "SIT",
            "a20BZ000001sOrg1AU",
            SubmissionDispatchTier.CompositeGraphMultipart,
            SeedAdminActorId,
            "aswin@medisync.local",
            new SubmissionRequestSummary
            {
                EntityType = "Organization",
                EntityId = GreatLakesOrganizationId,
                EntityDisplayName = "Great Lakes Behavioral Health Network",
                SalesforceEnvironment = "SIT",
                SalesforceProfileId = "a20BZ000001sOrg1AU",
                DispatchTier = "CompositeGraphMultipart",
                TotalSubrequests = 8,
                TotalAttachments = 1,
                TotalRawPdfBytes = 64,
                IsPostPublishAmendment = false,
            });
        orgJob.MarkInProgress(utcNow.AddHours(-4));
        orgJob.MarkOutcome(
            SubmissionJobStatus.Succeeded,
            "a20BZ000001sOrg1AU",
            null,
            null,
            new SubmissionSalesforceResponse
            {
                HttpStatusCode = 200,
                OverallSuccess = true,
                AllOrNoneRolledBack = false,
                CreatedRecords =
                [
                    new SubmissionCreatedRecord
                    {
                        ReferenceId = "refProfile",
                        SalesforceId = "a20BZ000001sOrg1AU",
                        ObjectApiName = "Credentialing_Profile__c",
                        HttpStatusCode = 201,
                    },
                ],
            },
            utcNow.AddHours(-4));

        dbContext.SubmissionJobs.AddRange(pracJob, orgJob);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedAuditTrailAsync(
        ActivityAuditDbContext dbContext,
        IAuditModuleApi auditApi,
        CancellationToken cancellationToken)
    {
        if (await dbContext.ActivityEvents.AnyAsync(cancellationToken))
        {
            return;
        }

        await auditApi.RecordEventAsync(
            new RecordAuditEventRequest(
                SeedAdminActorId,
                "aswin@medisync.local",
                "SuperAdmin",
                "127.0.0.1",
                "corr-seed-audit-01",
                AuditCategoryCode.ProfileLifecycle,
                AuditActionCode.Created,
                "Practitioner",
                AlexisPractitionerId,
                "Alexis Mitchell",
                "Initial practitioner application completed for CVO/PSV review",
                ExplicitDiffs:
                [
                    new AuditFieldDiffDto("ProfileStatus", "Profile Status", "Draft", "Completed"),
                ]),
            cancellationToken);

        await auditApi.RecordEventAsync(
            new RecordAuditEventRequest(
                SeedAdminActorId,
                "aswin@medisync.local",
                "SuperAdmin",
                "127.0.0.1",
                "corr-seed-audit-02",
                AuditCategoryCode.SalesforceIntegration,
                AuditActionCode.PushSucceeded,
                "Practitioner",
                EbonyPractitionerId,
                "Ebony Reynolds",
                "Synced to Salesforce 'SIT' as a20BZ000001sVvXYAU",
                ExplicitDiffs:
                [
                    new AuditFieldDiffDto("SyncStatus", "Sync Status", "NotSynced", "Synced"),
                    new AuditFieldDiffDto("SalesforceProfileId", "Salesforce Profile ID", "—", "a20BZ000001sVvXYAU"),
                ]),
            cancellationToken);

        await auditApi.RecordEventAsync(
            new RecordAuditEventRequest(
                SeedAdminActorId,
                "aswin@medisync.local",
                "SuperAdmin",
                "127.0.0.1",
                "corr-seed-audit-03",
                AuditCategoryCode.SalesforceIntegration,
                AuditActionCode.PushSucceeded,
                "Organization",
                GreatLakesOrganizationId,
                "Great Lakes Behavioral Health Network",
                "Synced to Salesforce 'SIT' as a20BZ000001sOrg1AU",
                ExplicitDiffs:
                [
                    new AuditFieldDiffDto("SyncStatus", "Sync Status", "NotSynced", "Synced"),
                    new AuditFieldDiffDto("SalesforceProfileId", "Salesforce Profile ID", "—", "a20BZ000001sOrg1AU"),
                ]),
            cancellationToken);

        await auditApi.RecordEventAsync(
            new RecordAuditEventRequest(
                SeedAdminActorId,
                "aswin@medisync.local",
                "SuperAdmin",
                "127.0.0.1",
                "corr-seed-audit-04",
                AuditCategoryCode.DocumentCustody,
                AuditActionCode.DocumentUploaded,
                "Organization",
                DetroitRecoveryOrganizationId,
                "Detroit Community Recovery Center",
                "Uploaded ProfessionalLiability PDF (DetroitRecovery_ProfLiability.pdf)"),
            cancellationToken);

        await auditApi.RecordEventAsync(
            new RecordAuditEventRequest(
                SeedAdminActorId,
                "aswin@medisync.local",
                "SuperAdmin",
                "127.0.0.1",
                "corr-seed-audit-05",
                AuditCategoryCode.SecurityRbac,
                AuditActionCode.RolePermissionUpdated,
                "Role",
                SeedAdminActorId,
                "CvoSpecialist",
                "Verified enterprise RBAC permission matrix on initial boot"),
            cancellationToken);
    }

    private static PractitionerProfileDocument BuildPractitionerDocument(
        string firstName,
        string lastName,
        string email,
        string npi,
        string taxIdLast4,
        string licenseNumber,
        string specialty,
        DateOnly expiryDate,
        Guid docId,
        string docFileName,
        UcDocumentType docType,
        bool isCompleted,
        PractitionerPsvStatus psvStatus,
        string? sfId,
        DateOnly today)
    {
        var docRef = new PractitionerDocumentReference
        {
            DocumentId = docId,
            FileName = docFileName,
            ExpirationDate = expiryDate,
            Status = "Active",
        };

        return new PractitionerProfileDocument
        {
            SubmissionDetails = new SubmissionDetailsSection
            {
                SubmissionDate = today,
                SubmittedByEmail = "aswin@medisync.local",
                SalesforceProfileId = sfId,
            },
            PractitionerIdentity = new PractitionerIdentitySection
            {
                FirstName = firstName,
                LastName = lastName,
                DateOfBirth = new DateOnly(1985, 4, 15),
                TaxIdLast4 = taxIdLast4,
                IndividualNpi = npi,
                PrimaryEmail = email,
                PhoneNumber = "313-555-0190",
            },
            OfficeAddress = new AddressDetailsSection
            {
                Street1 = "707 W. Milwaukee Ave",
                City = "Detroit",
                State = "MI",
                ZipCode = "48202",
                County = "Wayne",
            },
            SameAsOfficeAddress = true,
            EducationRecords =
            [
                new EducationRecordItem
                {
                    Degree = "MSW",
                    CollegeName = "University of Michigan",
                    CollegeAddress = "Ann Arbor, MI",
                    GraduationDate = new DateOnly(2012, 5, 1),
                },
            ],
            LicensesAndCertifications =
            [
                new LicenseCertificationItem
                {
                    LicenseCertificationType = LicenseCertificationType.License,
                    LaraLicenseType = "Social Worker",
                    LicenseNumber = licenseNumber,
                    IssueDate = new DateOnly(2024, 1, 1),
                    ExpirationDate = expiryDate,
                    IssuingState = "MI",
                    Status = "Active",
                    DocumentRef = docType == UcDocumentType.LaraLicense ? docRef : null,
                },
            ],
            ProfessionalBackground = new ProfessionalBackgroundSection
            {
                Specialties = [specialty],
                LanguagesSpoken = ["English"],
                CulturalCompetencyTrained = "Yes",
                CertificateOfLiability = true,
                CertificateOfLiabilityExpirationDate = expiryDate,
                CertificateOfLiabilityDocumentRef = docType == UcDocumentType.CertificateOfLiability ? docRef : null,
                CurrentMalpracticeInsuranceCoverage = "Yes",
                MalpracticeExpirationDate = expiryDate,
                MalpracticeCarrier = "CoverMD",
                MalpracticePolicyNumber = $"POL-{licenseNumber}",
                MalpracticeCoverageAmount = "$1M/$3M",
            },
            WorkHistory = new WorkHistorySection
            {
                FiveYearWorkHistory = isCompleted,
                SixMonthEmploymentGap = "No",
            },
            DisclosuresAndAttestations = new DisclosuresAndAttestationsSection
            {
                CanPerformEssentialDuties = "Yes",
                LackOfPresentIllegalDrugUse = "Yes",
                HistoryOfLossOfLicense = "No",
                HistoryOfFelonyConvictions = "No",
                HistoryOfLossOrLimitationsOfPrivileges = "No",
                AppealNoticeAcknowledged = isCompleted,
                CredentialingAcknowledgement = isCompleted,
                AttestationSignature = isCompleted ? $"{firstName} {lastName}" : null,
                AttestationSignedAtUtc = isCompleted ? DateTime.UtcNow : null,
            },
            PsvDetails = new PsvDetailsSection
            {
                PsvId = $"PSV-{licenseNumber[^4..]}",
                PsvType = "Initial",
                PsvRecordStatus = psvStatus,
                PsvCreationDate = today.AddDays(-7),
                PsvCompletionDate = psvStatus == PractitionerPsvStatus.Complete ? today : null,
                PsvExpirationDate = today.AddYears(2),
                PrimarySourceVerifier = "Priya Patel",
                PsvOwner = "CVO",
                VerifierAccreditingOrganization = "CARF",
                MdhhsSanctionedProviderCheck = isCompleted,
                OfficeOfInspectorGeneralCheck = isCompleted,
                SamGovCheck = isCompleted,
            },
        };
    }

    private static OrganizationProfileDocument BuildOrganizationDocument(
        string legalName,
        string contactFirstName,
        string contactLastName,
        string contactEmail,
        string npi,
        string taxIdLast4,
        string city,
        string county,
        string accreditingBody,
        Guid docId,
        string docFileName,
        UcDocumentType docType,
        DateOnly expiryDate,
        bool isCompleted,
        OrganizationPsvStatus psvStatus,
        string? sfId,
        DateOnly today)
    {
        var orgDocRef = new OrganizationDocumentReference
        {
            DocumentId = docId,
            FileName = docFileName,
            ExpirationDate = expiryDate,
            Status = "Active",
        };

        return new OrganizationProfileDocument
        {
            SubmissionDetails = new OrganizationSubmissionDetails
            {
                SubmissionDate = today,
                SubmittedByEmail = "aswin@medisync.local",
                SalesforceProfileId = sfId,
            },
            OrganizationDetails = new OrganizationDetailsSection
            {
                LegalOrganizationName = legalName,
                SalesforceProfileId = sfId,
                TaxIdLast4 = taxIdLast4,
                OrganizationNpi = npi,
                PrimaryEmail = contactEmail,
                CulturalCompetencyTrained = true,
                LanguagesSpoken = ["English"],
                MedicaidEnrolled = true,
                MedicareEnrolled = true,
                IsOrganizationAccredited = true,
            },
            OfficeAddress = new OrganizationAddressDetails
            {
                Street1 = "100 Main Behavioral Way",
                City = city,
                State = "MI",
                ZipCode = "48933",
                County = county,
            },
            CredentialingContacts =
            [
                new CredentialingContactRecord
                {
                    FirstName = contactFirstName,
                    LastName = contactLastName,
                    Role = "Credentialing Contact",
                    Email = contactEmail,
                    Phone = "517-555-0140",
                    IsPrimary = true,
                },
            ],
            ServiceLocations =
            [
                new ServiceLocationRecord
                {
                    AccountSiteId = "001t000000e2Q8tAAE",
                    AccountSiteLabel = $"{city} Main Center",
                    HoursOfOperation = "Mon-Fri 8am-5pm",
                    LicensedFacility = true,
                    FacilityLicenseConfirmed = true,
                    FacilityLicenseNumber = $"FAC-{npi[^4..]}",
                    FacilityLicenseExpiration = expiryDate,
                    FacilityLicenseStatus = "Active",
                    DirectServices =
                    [
                        new DirectServiceRecord
                        {
                            ServiceListingId = "a10SRV000000001",
                            ServiceName = "Outpatient Behavioral Health",
                            IsCertification = true,
                        },
                    ],
                },
            ],
            AccreditationInfo = new OrganizationAccreditationSection
            {
                IsOrganizationAccredited = true,
                AccreditingBody = accreditingBody,
                LastAccreditationSurveyDate = today.AddYears(-1),
                AccreditationStartDate = today.AddYears(-1),
                AccreditationEndDate = expiryDate,
                ProofOfAccreditation = true,
                ProofOfAccreditationExpiration = expiryDate,
                ProofOfAccreditationStatus = "Active",
                ProofOfAccreditationDocumentRef = orgDocRef,
            },
            OrganizationDocuments = new OrganizationDocumentsSection
            {
                W9 = new OrganizationDocumentSlot { DocumentRef = docType == UcDocumentType.W9 ? orgDocRef : null, ExpirationDate = expiryDate, Status = "Active" },
                DisclosureForm = new OrganizationDocumentSlot { DocumentRef = isCompleted ? orgDocRef : null, ExpirationDate = expiryDate, Status = "Active" },
                ProfessionalLiability = new OrganizationDocumentSlot { DocumentRef = docType == UcDocumentType.ProfessionalLiability ? orgDocRef : (isCompleted ? orgDocRef : null), ExpirationDate = expiryDate, Status = "Active" },
                CommercialLiability = new OrganizationDocumentSlot { DocumentRef = isCompleted ? orgDocRef : null, ExpirationDate = expiryDate, Status = "Active" },
                WorkersCompensation = new OrganizationDocumentSlot { DocumentRef = isCompleted ? orgDocRef : null, ExpirationDate = expiryDate, Status = "Active" },
                CyberLiabilityApplicable = false,
            },
            OrganizationDisclosuresAndAttestation = new OrganizationDisclosuresSection
            {
                CredentialingAcknowledgement = isCompleted,
                AttestationSignature = isCompleted ? $"{contactFirstName} {contactLastName}" : null,
                AttestationDate = isCompleted ? today : null,
            },
            OrganizationPsvDetails = new OrganizationPsvSection
            {
                PsvId = $"PSV-ORG-{npi[^4..]}",
                PsvType = "Initial",
                PsvRecordStatus = psvStatus,
                PsvCreationDate = today.AddDays(-7),
                PsvCompletionDate = psvStatus == OrganizationPsvStatus.Complete ? today : null,
                PsvExpirationDate = today.AddYears(2),
                PrimarySourceVerifier = "Priya Patel",
                PsvOwner = "CVO",
                VerifierAccreditingOrganization = accreditingBody,
                MdhhsSanctionedProviderCheck = isCompleted,
                OfficeOfInspectorGeneralCheck = isCompleted,
                SamGovCheck = isCompleted,
            },
        };
    }

    private sealed record DocSeedSpec(
        Guid DocId,
        OwnerEntityType OwnerType,
        Guid OwnerId,
        string? ChildKey,
        UcDocumentType DocType,
        string FileName,
        DateOnly ExpirationDate,
        string? SalesforceContentVersionId);
}
