using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.ActivityAudit.PublicApi.Contracts;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Primitives;
using Modules.Common.Infrastructure.Time;
using Modules.Documents.PublicApi.Abstractions;
using Modules.Documents.PublicApi.Contracts;
using Modules.Organization.PublicApi.Abstractions;
using Modules.Organization.PublicApi.Contracts;
using Modules.Practitioner.PublicApi.Abstractions;
using Modules.Practitioner.PublicApi.Contracts;
using Modules.SalesforceIntegration.Features.Abstractions;
using Modules.SalesforceIntegration.Infrastructure;
using Modules.SalesforceIntegration.Infrastructure.Configuration;
using Modules.SalesforceIntegration.Infrastructure.Persistence;
using Modules.SalesforceIntegration.Infrastructure.Services;
using Modules.SalesforceIntegration.PublicApi.Contracts;
using Modules.Submissions.Domain.Enums;
using Modules.Submissions.Infrastructure.Persistence;
using Modules.Submissions.Infrastructure.Services;
using Modules.Submissions.PublicApi.Abstractions;
using NSubstitute;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using Xunit;

namespace MediSync.IntegrationTests;

public sealed class SalesforceIntegrationWireMockTests : IDisposable
{
    private readonly WireMockServer _mockServer = WireMockServer.Start();

    public void Dispose()
    {
        _mockServer.Stop();
        _mockServer.Dispose();
    }

    [Fact]
    public async Task Tier1_Practitioner_StandardComposite_Should_Emit_Exact_V59_Paths_Typos_FkCasing_FirstPublishLocationId_And_ChangeLog()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/composite").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "compositeResponse": [
                        { "body": { "id": "a20BZ000001PRAC001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "refProfile" },
                        { "body": { "id": "a21EDU000000001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "refEducation1" },
                        { "body": { "id": "a22TRN000000001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "refTraining1" },
                        { "body": { "id": "a23HSP000000001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "refHospital1" },
                        { "body": { "id": "a24LIC000000001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "refLicense1" },
                        { "body": { "id": "a25PSV000000001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "refPsv" },
                        { "body": { "id": "068DOC000000001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "refAttachment1" }
                      ]
                    }
                    """));

        var practitionerId = Guid.NewGuid();
        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.GetCanonicalSnapshotAsync(practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatePractitionerSnapshot(
                practitionerId,
                isAmendment: true,
                educationCount: 1,
                licenseCount: 1)));
        practitionerApi.UpdateSyncOutcomeAsync(practitionerId, Arg.Any<ApplySalesforceSyncResultRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Practitioner, practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(
            [
                new HydratedBase64DocumentDto(
                    Guid.NewGuid(),
                    "LARA License",
                    "Ebony_Reynolds_LARA.pdf",
                    "Ebony_Reynolds_LARA.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nLARA\n%%EOF")),
                    512),
            ]));

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.GenerateMdHhsChangeLogSummary(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>())
            .Returns("AMENDMENT: License expiration updated; LARA License re-attached.");
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));

        using var provider = BuildServiceProvider(practitionerApi, Substitute.For<IOrganizationModuleApi>(), documentsApi, auditApi);
        await using var scope = provider.CreateAsyncScope();

        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();
        var pushResult = await workflow.PushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            new SalesforcePushRequest("idem-tier1-001", SalesforceEnvironmentCode.SIT),
            SampleActor(),
            CancellationToken.None);

        pushResult.IsSuccess.Should().BeTrue(
            $"{pushResult.Error.Code}: {pushResult.Error.Description}");
        pushResult.Value.DispatchTier.Should().Be(SalesforceDispatchTierCode.StandardComposite);
        pushResult.Value.SalesforceProfileId.Should().Be("a20BZ000001PRAC001");
        pushResult.Value.AllOrNoneRolledBack.Should().BeFalse();

        // Inspect exact WireMock token & composite HTTP bodies
        var tokenLog = _mockServer.LogEntries.Should()
            .ContainSingle(entry => entry.RequestMessage!.Path == "/services/oauth2/token").Subject;
        tokenLog.RequestMessage!.Body.Should().Contain("grant_type=client_credentials");
        tokenLog.RequestMessage!.Body.Should().NotContain("password_credentials");

        var compositeLog = _mockServer.LogEntries.Should()
            .ContainSingle(entry => entry.RequestMessage!.Path == "/services/data/v59.0/composite").Subject;
        var sentJson = compositeLog.RequestMessage!.Body!;

        using var parsed = JsonDocument.Parse(sentJson);
        parsed.RootElement.GetProperty("allOrNone").GetBoolean().Should().BeTrue();
        parsed.RootElement.GetProperty("collateSubrequests").GetBoolean().Should().BeFalse();

        var subrequests = parsed.RootElement.GetProperty("compositeRequest").EnumerateArray().ToList();
        subrequests.Should().HaveCount(7);
        subrequests.Should().AllSatisfy(sub =>
            sub.GetProperty("url").GetString()!.Should().StartWith("/services/data/v59.0/"));

        // Exact Practitioner typos & ChangeLog on Credentialing_Profile__c
        sentJson.Should().Contain("\"Cultural_Competences__c\"");
        sentJson.Should().Contain("\"MalpracticeInsurance_Coverage_Expiration__c\"");
        sentJson.Should().Contain("\"ExplanationHistoryoflossoflicense__c\"");
        sentJson.Should().Contain("\"Explanation_Lackofpresentillegaldrug__c\"");
        sentJson.Should().Contain("\"ExplanationHistory_of_felony_convictions__c\"");
        sentJson.Should().Contain("\"ExplanationHistory_of_loss__c\"");
        sentJson.Should().Contain("\"Complete_ChangeLog__c\":\"AMENDMENT: License expiration updated; LARA License re-attached.\"");
        sentJson.Should().Contain("\"Verifier_s_Credentialing_Organization__c\"");

        // Per-object FK casing
        subrequests[1].GetProperty("body").TryGetProperty("Credentialing_Profile_ID__c", out _).Should().BeTrue();
        subrequests[2].GetProperty("body").TryGetProperty("Credentialing_Profile_Id__c", out _).Should().BeTrue();
        subrequests[3].GetProperty("body").TryGetProperty("Credentialing_Profile_Id__c", out _).Should().BeTrue();
        subrequests[4].GetProperty("body").TryGetProperty("Credentialing_Profile_Id__c", out _).Should().BeTrue();
        subrequests[5].GetProperty("body").TryGetProperty("Credentialing_Profile__c", out _).Should().BeTrue();

        // Fixed FirstPublishLocationId (never legacy " PublishLocationId")
        var contentVersionBody = subrequests[6].GetProperty("body");
        contentVersionBody.TryGetProperty("FirstPublishLocationId", out _).Should().BeTrue();
        sentJson.Should().NotContain(" PublishLocationId");
        contentVersionBody.TryGetProperty("LinkedEntityId__c", out _).Should().BeTrue();
        contentVersionBody.TryGetProperty("Associated_Provider__c", out _).Should().BeTrue();
        contentVersionBody.GetProperty("UC_Document_Type__c").GetString().Should().Be("LARA License");
    }

    [Fact]
    public async Task Tier2_Practitioner_CompressedCollections_Should_Bundle_Into_Up_To_Five_CompositeSObjects_Batches()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/composite").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "compositeResponse": [
                        { "body": { "id": "a20BZ000002PRAC028", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "refProfile" },
                        { "body": [ { "id": "a240001", "success": true } ], "httpHeaders": {}, "httpStatusCode": 200, "referenceId": "refCollectionsBatch1" },
                        { "body": { "id": "a25PSV002", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "refPsv" }
                      ]
                    }
                    """));

        var practitionerId = Guid.NewGuid();
        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        // 15 education + 15 licenses + root + psv + 1 attachment = 33 subrequests (>25) -> Tier 2!
        practitionerApi.GetCanonicalSnapshotAsync(practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatePractitionerSnapshot(
                practitionerId,
                isAmendment: false,
                educationCount: 15,
                licenseCount: 15)));
        practitionerApi.UpdateSyncOutcomeAsync(practitionerId, Arg.Any<ApplySalesforceSyncResultRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Practitioner, practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(
            [
                new HydratedBase64DocumentDto(
                    Guid.NewGuid(),
                    "Certificate of Liability",
                    "COL.pdf",
                    "COL.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nCOL\n%%EOF")),
                    1024),
            ]));

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));

        using var provider = BuildServiceProvider(practitionerApi, Substitute.For<IOrganizationModuleApi>(), documentsApi, auditApi);
        await using var scope = provider.CreateAsyncScope();

        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();
        var pushResult = await workflow.PushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            new SalesforcePushRequest("idem-tier2-001", SalesforceEnvironmentCode.SIT),
            SampleActor(),
            CancellationToken.None);

        pushResult.IsSuccess.Should().BeTrue(
            $"{pushResult.Error.Code}: {pushResult.Error.Description}");
        pushResult.Value.DispatchTier.Should().Be(SalesforceDispatchTierCode.CompressedCollections);

        var compositeLog = _mockServer.LogEntries.Should()
            .ContainSingle(entry => entry.RequestMessage!.Path == "/services/data/v59.0/composite").Subject;
        using var parsed = JsonDocument.Parse(compositeLog.RequestMessage!.Body!);
        var subrequests = parsed.RootElement.GetProperty("compositeRequest").EnumerateArray().ToList();

        var collectionsSubrequests = subrequests
            .Where(sub => sub.GetProperty("url").GetString() == "/services/data/v59.0/composite/sobjects")
            .ToList();

        collectionsSubrequests.Count.Should().BeInRange(1, 5);
        collectionsSubrequests[0].GetProperty("body").GetProperty("allOrNone").GetBoolean().Should().BeTrue();
        collectionsSubrequests[0].GetProperty("body").GetProperty("records").GetArrayLength().Should().Be(33);
    }

    [Fact]
    public async Task Tier3_Organization_CompositeGraph_Plus_LargePdfMultipart_Should_Stream_Multipart_Before_Patching_Psv_And_Omit_Redundant_Get()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/composite/graph").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "graphs": [
                        {
                          "graphId": "medisync_graph_1",
                          "isSuccessful": true,
                          "graphResponse": {
                            "compositeResponse": [
                              { "body": { "id": "a20ORG000000999", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "refProfile" },
                              { "body": { "id": "a25PSV_ORG_999", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "refPsv" }
                            ]
                          }
                        }
                      ]
                    }
                    """));

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/sobjects/ContentVersion").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(201)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "id": "068MULTIPART999", "success": true }"""));

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/sobjects/Primary_Source_Verification__c/a25PSV_ORG_999").UsingPatch())
            .RespondWith(Response.Create().WithStatusCode(204));

        var organizationId = Guid.NewGuid();
        var organizationApi = Substitute.For<IOrganizationModuleApi>();
        organizationApi.GetCanonicalSnapshotAsync(organizationId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreateOrganizationSnapshot(organizationId)));
        organizationApi.UpdateSyncOutcomeAsync(organizationId, Arg.Any<ApplyOrganizationSyncResultRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        // RawBytesLength > 25 MB (26 * 1024 * 1024) triggers Tier 3 multipart streaming!
        const long twentySixMegabytes = 26L * 1024L * 1024L;
        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Organization, organizationId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(
            [
                new HydratedBase64DocumentDto(
                    Guid.NewGuid(),
                    "Professional Liability",
                    "Large_Prof_Liability.pdf",
                    "Large_Prof_Liability.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nLARGE_ORG_PDF\n%%EOF")),
                    twentySixMegabytes),
            ]));

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));

        using var provider = BuildServiceProvider(Substitute.For<IPractitionerModuleApi>(), organizationApi, documentsApi, auditApi);
        await using var scope = provider.CreateAsyncScope();

        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();
        var pushResult = await workflow.PushAsync(
            SalesforceSyncEntityType.Organization,
            organizationId,
            new SalesforcePushRequest("idem-tier3-001", SalesforceEnvironmentCode.SIT),
            SampleActor(),
            CancellationToken.None);

        pushResult.IsSuccess.Should().BeTrue(
            $"{pushResult.Error.Code}: {pushResult.Error.Description}");
        pushResult.Value.DispatchTier.Should().Be(SalesforceDispatchTierCode.CompositeGraphMultipart);
        pushResult.Value.SalesforceProfileId.Should().Be("a20ORG000000999");

        var graphLog = _mockServer.LogEntries.Should()
            .ContainSingle(entry => entry.RequestMessage!.Path == "/services/data/v59.0/composite/graph").Subject;
        var graphJson = graphLog.RequestMessage!.Body!;

        // Eliminated redundant GET Service_Locations__c/@{...} and injected Operator__c directly
        graphJson.Should().NotContain("\"method\":\"GET\"");
        graphJson.Should().Contain("\"Operator__c\":\"001t000000e2Q8tAAE\"");

        // Exact Organization typos preserved verbatim
        graphJson.Should().Contain("\"Accomodations_Accessibility__c\"");
        graphJson.Should().Contain("\"Accomodations_Accessibility_Other__c\"");
        graphJson.Should().Contain("\"Facility_License_Expiration_if_applicab__c\"");
        graphJson.Should().Contain("\"Has_the_organizatio_sanctions_Medicare__c\"");
        graphJson.Should().Contain("\"Cyber_Liability_Expiration_if_applicabl__c\"");

        var multipartLog = _mockServer.LogEntries.Should()
            .ContainSingle(entry => entry.RequestMessage!.Path == "/services/data/v59.0/sobjects/ContentVersion").Subject;
        multipartLog.RequestMessage!.Headers!["Content-Type"].First().Should().Contain("multipart/form-data");
        multipartLog.RequestMessage!.Body.Should().Contain("FirstPublishLocationId");

        _mockServer.LogEntries.Should()
            .ContainSingle(entry =>
                entry.RequestMessage!.Path == "/services/data/v59.0/sobjects/Primary_Source_Verification__c/a25PSV_ORG_999" &&
                entry.RequestMessage!.Method == "PATCH");
    }

    [Fact]
    public async Task AllOrNone_Rollback_Response_Should_Record_RolledBack_SubmissionJob_With_Exact_Failing_Subrequest()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/composite").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(400)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "compositeResponse": [
                        {
                          "body": [{ "errorCode": "PROCESSING_HALTED", "message": "The transaction was rolled back since another operation in the same transaction failed." }],
                          "httpHeaders": {},
                          "httpStatusCode": 400,
                          "referenceId": "refProfile"
                        },
                        {
                          "body": [{ "errorCode": "REQUIRED_FIELD_MISSING", "message": "Required fields are missing: [License_Number__c]" }],
                          "httpHeaders": {},
                          "httpStatusCode": 400,
                          "referenceId": "refLicense1"
                        }
                      ]
                    }
                    """));

        var practitionerId = Guid.NewGuid();
        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.GetCanonicalSnapshotAsync(practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatePractitionerSnapshot(practitionerId, isAmendment: false, educationCount: 1, licenseCount: 1)));

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Practitioner, practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>([]));

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));

        using var provider = BuildServiceProvider(practitionerApi, Substitute.For<IOrganizationModuleApi>(), documentsApi, auditApi);
        await using var scope = provider.CreateAsyncScope();

        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();
        var pushResult = await workflow.PushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            new SalesforcePushRequest("idem-rollback-001", SalesforceEnvironmentCode.SIT),
            SampleActor(),
            CancellationToken.None);

        pushResult.IsSuccess.Should().BeTrue(
            $"{pushResult.Error.Code}: {pushResult.Error.Description}");
        pushResult.Value.Status.Should().Be("RolledBack");
        pushResult.Value.AllOrNoneRolledBack.Should().BeTrue();
        pushResult.Value.FailedSubrequestReferenceId.Should().Be("refLicense1");
        pushResult.Value.ErrorCode.Should().Be("REQUIRED_FIELD_MISSING");

        var submissionsDb = scope.ServiceProvider.GetRequiredService<SubmissionsDbContext>();
        var persistedJob = await submissionsDb.SubmissionJobs
            .AsNoTracking()
            .SingleAsync(job => job.Id == pushResult.Value.SubmissionJobId);

        persistedJob.Status.Should().Be(SubmissionJobStatus.RolledBack);
        persistedJob.SalesforceResponse.Should().NotBeNull();
        persistedJob.SalesforceResponse!.AllOrNoneRolledBack.Should().BeTrue();
        persistedJob.SalesforceResponse.FailedSubrequestReferenceId.Should().Be("refLicense1");
    }

    [Fact]
    public async Task Lookups_And_Pull_Should_Cache_ServiceListings_Resolve_AccountSites_And_Flag_EditLocked()
    {
        ConfigureStandardOAuthMock();

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/query/").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "totalSize": 1,
                      "done": true,
                      "records": [
                        { "Id": "a18SERV0000001", "Name": "Outpatient Mental Health Therapy" }
                      ]
                    }
                    """));

        _mockServer
            .Given(Request.Create().WithPath("/services/apexrest/api/Account/a20PRAC123").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    [
                      { "Id": "001t000000e2Q8tAAE", "Name": "Detroit Main Clinic", "AddressSummary": "707 W. Milwaukee Ave" }
                    ]
                    """));

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/sobjects/Credentialing_Profile__c/a20PRAC123").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "Id": "a20PRAC123",
                      "Application_Status__c": "Pending Provider Edits",
                      "Provider_Name__c": "Ebony Reynolds",
                      "Responsible_Credentialing_Coordinator__c": "coordinator@dwmha.org"
                    }
                    """));

        var localPractitionerId = Guid.NewGuid();
        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.ApplySalesforcePullAsync(Arg.Any<ApplySalesforcePullRequest>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var doc = callInfo.Arg<ApplySalesforcePullRequest>().PulledDocument;
                return Result.Success(new PractitionerDetailDto(
                    localPractitionerId, "a20PRAC123", "Ebony Reynolds", "0000", null,
                    PractitionerProfileStatusCode.Published, PractitionerPsvStatusCode.NotStarted,
                    PractitionerSyncStatusCode.Synced, 50, null, string.Empty, doc, doc, DateTime.UtcNow, null));
            });
        practitionerApi.UpdateSyncOutcomeAsync(localPractitionerId, Arg.Any<ApplySalesforceSyncResultRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));

        using var provider = BuildServiceProvider(
            practitionerApi,
            Substitute.For<IOrganizationModuleApi>(),
            Substitute.For<IDocumentsModuleApi>(),
            auditApi);
        await using var scope = provider.CreateAsyncScope();

        var moduleApi = scope.ServiceProvider.GetRequiredService<Modules.SalesforceIntegration.PublicApi.Abstractions.ISalesforceIntegrationModuleApi>();

        // 1. Service Listings query cached in Redis/IDistributedCache (2nd call skips WireMock)
        var firstListings = await moduleApi.GetServiceListingsAsync(false, SalesforceEnvironmentCode.SIT, CancellationToken.None);
        var secondListings = await moduleApi.GetServiceListingsAsync(false, SalesforceEnvironmentCode.SIT, CancellationToken.None);
        firstListings.IsSuccess.Should().BeTrue(
            $"{firstListings.Error.Code}: {firstListings.Error.Description}");
        firstListings.Value.Should().ContainSingle(item => item.Id == "a18SERV0000001");
        secondListings.IsSuccess.Should().BeTrue();
        _mockServer.LogEntries.Count(entry => entry.RequestMessage!.Path == "/services/data/v59.0/query/").Should().Be(1);

        // 2. Account_Site__c Apex REST lookup
        var sites = await moduleApi.GetAccountSitesAsync("a20PRAC123", SalesforceEnvironmentCode.SIT, CancellationToken.None);
        sites.IsSuccess.Should().BeTrue();
        sites.Value.Should().ContainSingle(site => site.Id == "001t000000e2Q8tAAE");

        // 3. Pull inspects Application_Status__c = "Pending Provider Edits" -> flags EditLockedInCrm
        var pullResult = await moduleApi.PullCredentialingProfileAsync(
            SalesforceSyncEntityType.Practitioner,
            "a20PRAC123",
            SalesforceEnvironmentCode.SIT,
            Guid.NewGuid(),
            "cvo@medisync.local",
            "CvoSpecialist",
            "127.0.0.1",
            "corr-pull",
            CancellationToken.None);

        pullResult.IsSuccess.Should().BeTrue();
        pullResult.Value.IsEditLockedInCrm.Should().BeTrue();
        pullResult.Value.ProviderName.Should().Be("Ebony Reynolds");
        pullResult.Value.ResponsibleCoordinator.Should().Be("coordinator@dwmha.org");

        await practitionerApi.Received(1).UpdateSyncOutcomeAsync(
            localPractitionerId,
            Arg.Is<ApplySalesforceSyncResultRequest>(req => req.SyncStatus == PractitionerSyncStatusCode.EditLockedInCrm),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TokenRefreshOn401_And_ExponentialBackoffOn429_Should_Recover_Transparently()
    {
        _mockServer
            .Given(Request.Create().WithPath("/services/oauth2/token").UsingPost())
            .InScenario("TokenScenario")
            .WillSetStateTo("FirstTokenIssued")
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "access_token": "expired_or_revoked_token", "expires_in": 3600, "token_type": "Bearer" }"""));

        _mockServer
            .Given(Request.Create().WithPath("/services/oauth2/token").UsingPost())
            .InScenario("TokenScenario")
            .WhenStateIs("FirstTokenIssued")
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "access_token": "fresh_token_after_401", "expires_in": 3600, "token_type": "Bearer" }"""));

        _mockServer
            .Given(Request.Create().WithPath("/services/apexrest/api/Account/RETRY_TEST").UsingGet())
            .InScenario("ApiRetryScenario")
            .WillSetStateTo("401Sent")
            .RespondWith(Response.Create().WithStatusCode(401));

        _mockServer
            .Given(Request.Create().WithPath("/services/apexrest/api/Account/RETRY_TEST").UsingGet())
            .InScenario("ApiRetryScenario")
            .WhenStateIs("401Sent")
            .WillSetStateTo("429Sent")
            .RespondWith(Response.Create().WithStatusCode(429).WithBody("[{\"errorCode\":\"REQUEST_LIMIT_EXCEEDED\"}]"));

        _mockServer
            .Given(Request.Create().WithPath("/services/apexrest/api/Account/RETRY_TEST").UsingGet())
            .InScenario("ApiRetryScenario")
            .WhenStateIs("429Sent")
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""[{ "Id": "001tOK", "Name": "Recovered Clinic" }]"""));

        using var provider = BuildServiceProvider(
            Substitute.For<IPractitionerModuleApi>(),
            Substitute.For<IOrganizationModuleApi>(),
            Substitute.For<IDocumentsModuleApi>(),
            Substitute.For<IAuditModuleApi>());
        await using var scope = provider.CreateAsyncScope();

        var moduleApi = scope.ServiceProvider.GetRequiredService<Modules.SalesforceIntegration.PublicApi.Abstractions.ISalesforceIntegrationModuleApi>();
        var result = await moduleApi.GetAccountSitesAsync("RETRY_TEST", SalesforceEnvironmentCode.SIT, CancellationToken.None);

        result.IsSuccess.Should().BeTrue(
            $"{result.Error.Code}: {result.Error.Description}");
        result.Value.Should().ContainSingle(site => site.Id == "001tOK");
        _mockServer.LogEntries.Count(entry => entry.RequestMessage!.Path == "/services/oauth2/token").Should().Be(2);
    }

    private void ConfigureStandardOAuthMock()
    {
        _mockServer
            .Given(Request.Create().WithPath("/services/oauth2/token").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "access_token": "mock_sf_bearer_token_v59", "expires_in": 3600, "token_type": "Bearer" }"""));
    }

    private void ConfigureRecordTypesMock()
    {
        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/query/").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "totalSize": 2,
                      "done": true,
                      "records": [
                        { "Id": "012RT_PRAC_001", "DeveloperName": "Practitioner", "SobjectType": "Credentialing_Profile__c" },
                        { "Id": "012RT_LIC_001", "DeveloperName": "License", "SobjectType": "Practitioner_Licenses_Certifications__c" }
                      ]
                    }
                    """));
    }

    private ServiceProvider BuildServiceProvider(
        IPractitionerModuleApi practitionerApi,
        IOrganizationModuleApi organizationApi,
        IDocumentsModuleApi documentsApi,
        IAuditModuleApi auditApi)
    {
        var services = new ServiceCollection();
        var configValues = new Dictionary<string, string?>
        {
            ["Salesforce:ActiveEnvironment"] = "SIT",
            ["Salesforce:ApiVersion"] = "v59.0",
            ["Salesforce:TokenRefreshBufferSeconds"] = "300",
            ["Salesforce:Environments:SIT:BaseUrl"] = _mockServer.Url!,
            ["Salesforce:Environments:SIT:TokenUrl"] = $"{_mockServer.Url!}/services/oauth2/token",
            ["Salesforce:Environments:SIT:ClientId"] = "test-client-id",
            ["Salesforce:Environments:SIT:ClientSecret"] = "test-client-secret",
            ["Salesforce:Environments:SIT:ApiVersion"] = "v59.0",
        };

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configValues)
            .Build();

        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddDistributedMemoryCache();

        var dbTag = Guid.NewGuid().ToString("N");
        services.AddDbContext<SalesforceIntegrationDbContext>(options =>
            options.UseInMemoryDatabase($"sf-it-{dbTag}"));
        services.AddDbContext<SubmissionsDbContext>(options =>
            options.UseInMemoryDatabase($"sub-it-{dbTag}"));

        services.AddSingleton(practitionerApi);
        services.AddSingleton(organizationApi);
        services.AddSingleton(documentsApi);
        services.AddSingleton(auditApi);

        services.AddScoped<SubmissionsService>();
        services.AddScoped<ISubmissionsModuleApi>(sp => sp.GetRequiredService<SubmissionsService>());

        services.AddOptions<SalesforceOptions>()
            .Bind(configuration.GetSection(SalesforceOptions.SectionName));

        services.AddHttpClient<Modules.SalesforceIntegration.Infrastructure.Http.SalesforceTokenService>();
        services.AddHttpClient<Modules.SalesforceIntegration.Infrastructure.Http.SalesforceApiClient>()
            .AddStandardResilienceHandler(options =>
            {
                options.Retry.MaxRetryAttempts = 3;
                options.Retry.Delay = TimeSpan.FromMilliseconds(20);
                options.Retry.BackoffType = Polly.DelayBackoffType.Exponential;
            });
        services.AddScoped<SalesforceMetadataService>();
        services.AddScoped<SalesforceCompositeEngine>();
        services.AddScoped<SalesforceSyncOrchestratorService>();
        services.AddScoped<Modules.SalesforceIntegration.PublicApi.Abstractions.ISalesforceIntegrationModuleApi>(
            sp => sp.GetRequiredService<SalesforceSyncOrchestratorService>());
        services.AddScoped<ISalesforceSyncWorkflowService>(sp => sp.GetRequiredService<SalesforceSyncOrchestratorService>());

        return services.BuildServiceProvider();
    }

    private static SalesforceActorContext SampleActor() =>
        new(Guid.NewGuid(), "admin@medisync.local", "SuperAdmin", "127.0.0.1", "corr-wiremock");

    private static PractitionerSnapshotForSyncDto CreatePractitionerSnapshot(
        Guid practitionerId,
        bool isAmendment,
        int educationCount,
        int licenseCount)
    {
        var educations = Enumerable.Range(1, educationCount)
            .Select(index => new EducationRecordDto("MSW", $"University {index}", "Detroit, MI", new DateOnly(2015, 5, 1)))
            .ToArray();

        var licenses = Enumerable.Range(1, licenseCount)
            .Select(index => new LicenseCertificationDto(
                LicenseCertificationTypeCode.License,
                "Social Worker",
                null, null, null, null,
                $"LIC-6801-{index:0000}",
                new DateOnly(2024, 1, 1),
                new DateOnly(2028, 1, 1),
                "MI",
                "Active",
                null))
            .ToArray();

        var doc = new PractitionerDocumentDto(
            new SubmissionDetailsDto(new DateOnly(2026, 12, 8), "aswin@medisync.local", null),
            new PractitionerIdentityDto("Ebony", null, "Reynolds", null, new DateOnly(1986, 5, 14), "384922043", "1124391891", false, null, "14892011", "ebony@dwmha.org", "313-555-0100"),
            new AddressDetailsDto("707 W. Milwaukee Ave", null, "Detroit", "MI", "48202", "Wayne"),
            new AddressDetailsDto(null, null, null, null, null, null),
            true,
            educations,
            [new PostGraduateTrainingDto("Residency", "Henry Ford", "Residency", "Psychiatry", new DateOnly(2016, 7, 1), new DateOnly(2018, 6, 30))],
            [new HospitalAffiliationDto("Henry Ford Behavioral", "Detroit, MI", "Active", new DateOnly(2020, 1, 1), null, true)],
            licenses,
            new ProfessionalBackgroundDto(["Adult Psychiatry"], null, ["English"], "Yes", true, new DateOnly(2028, 1, 1), null, "Yes", new DateOnly(2028, 12, 31), null, null, "CoverMD", "POL-1", "$1M/$3M"),
            new WorkHistoryDto(true, null, "No", null, null, null, null),
            new DisclosuresAndAttestationsDto("Yes", null, "Yes", "Test drug explanation", "No", "Test license explanation", "No", "Test felony explanation", "No", "Test privilege loss explanation", true, true, "Ebony Reynolds", DateTime.UtcNow),
            new PsvDetailsDto("PSV-001", "Initial", PractitionerPsvStatusCode.Complete, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 8), new DateOnly(2028, 12, 8), "Jane Verifier", "CVO", "CARF", null, true, null, false, null, false, null, true, "Social Worker", null, false, null, false, null, false, null, false, null, false, null, true, null, true, null, true, null, true, null, true, null));

        return new PractitionerSnapshotForSyncDto(
            practitionerId,
            null,
            "Ebony Reynolds",
            "384922043",
            "2043",
            "1124391891",
            isAmendment ? PractitionerProfileStatusCode.AmendmentDraft : PractitionerProfileStatusCode.Completed,
            PractitionerPsvStatusCode.Complete,
            PractitionerSyncStatusCode.NotSynced,
            doc,
            isAmendment ? doc : null);
    }

    private static OrganizationSnapshotForSyncDto CreateOrganizationSnapshot(Guid organizationId)
    {
        var doc = new OrganizationDocumentDto(
            new OrganizationSubmissionDetailsDto(new DateOnly(2026, 12, 8), "aswin@medisync.local", null),
            new OrganizationDetailsSectionDto(
                "Detroit Wayne Integrated Health Clinic", null, "384922043", "1234567890",
                "DWIHN", "https://dwclinic.org", "cred@dwclinic.org", true, ["English"],
                true, true, true, true, false, [], null, null, "313-555-0100", null),
            new OrganizationAddressDetailsDto("707 W. Milwaukee Ave", null, "Detroit", "MI", "48202", "Wayne"),
            [new CredentialingContactDto("Marcus", "Vance", "Credentialing Contact", "mvance@dwclinic.org", "313-555-0144", true)],
            [
                new ServiceLocationDto(
                    "001t000000e2Q8tAAE",
                    "Detroit Main Clinic",
                    "Mon-Fri 8am-5pm",
                    ["Wheelchair", "Other"],
                    "Sensory Room",
                    true,
                    true,
                    "MI-FAC-991",
                    new DateOnly(2028, 10, 1),
                    "Active",
                    null,
                    [new DirectServiceDto("srv-omh-01", "Outpatient MH", true, "SL-100", new DateOnly(2028, 10, 1), "Active")]),
            ],
            new OrganizationAccreditationSectionDto(true, "CARF", null, new DateOnly(2025, 10, 1), new DateOnly(2025, 11, 1), new DateOnly(2028, 10, 31), false, null, null, null),
            new OrganizationDocumentsSectionDto(
                new OrganizationDocumentSlotDto(null, null, null),
                new OrganizationDocumentSlotDto(null, null, null),
                new OrganizationDocumentSlotDto(null, null, null),
                new OrganizationDocumentSlotDto(null, null, null),
                new OrganizationDocumentSlotDto(null, null, null),
                true,
                new OrganizationDocumentSlotDto(null, new DateOnly(2028, 5, 15), "Active")),
            new OrganizationDisclosuresSectionDto(
                true,
                ThreeOptionDisclosureChoice.No, null,
                ThreeOptionDisclosureChoice.No, null,
                ThreeOptionDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                YesNoDisclosureChoice.Yes, "Resolved historical Medicare adjustment",
                YesNoDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                true, "Marcus Vance", new DateOnly(2026, 12, 8)),
            new OrganizationPsvSectionDto(
                "PSV-ORG-01", "Initial", new DateOnly(2028, 12, 8), false, null, null,
                OrganizationPsvStatusCode.Complete, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 8),
                "Jane Verifier", "CVO", "CARF", null,
                true, null, true, null, true, null, false, null, null,
                true, true, true, true));

        return new OrganizationSnapshotForSyncDto(
            organizationId,
            null,
            "Detroit Wayne Integrated Health Clinic",
            "384922043",
            "2043",
            "1234567890",
            OrganizationProfileStatusCode.Completed,
            OrganizationPsvStatusCode.Complete,
            OrganizationSyncStatusCode.NotSynced,
            doc,
            null);
    }
}
