using Microsoft.Extensions.DependencyInjection.Extensions;
using Modules.SalesforceIntegration.Infrastructure.Http;

namespace MediSync.IntegrationTests;

[TestClass]
public sealed class SalesforceIntegrationWireMockTests : IDisposable
{
    private readonly WireMockServer _mockServer = WireMockServer.Start();

    public void Dispose()
    {
        _mockServer.Stop();
        _mockServer.Dispose();
    }

    [TestMethod]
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
                        { "body": { "Id": "a20BZ000001PRAC001" }, "httpHeaders": {}, "httpStatusCode": 200, "referenceId": "thisCredentialingProfile" },
                        { "body": {}, "httpHeaders": {}, "httpStatusCode": 204, "referenceId": "updateCredentialingProfile" },
                        { "body": { "id": "a21EDU000000001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "Education1" },
                        { "body": { "id": "a22TRN000000001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "PGMT1" },
                        { "body": { "id": "a23HSP000000001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "HA1" },
                        { "body": { "id": "a24LIC000000001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "PLC1" },
                        { "body": { "id": "068DOC000000001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "credFile1" },
                        { "body": { "id": "a25PSV000000001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "newPSVRecord" },
                        { "body": {}, "httpHeaders": {}, "httpStatusCode": 204, "referenceId": "updatePSVRecord" }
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
        var preflight = await workflow.PreflightPushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);
        preflight.IsSuccess.Should().BeTrue();
        preflight.Value.CompositeRequestPreviewJson.Should().Contain("\"allOrNone\": true");
        preflight.Value.CompositeRequestPreviewJson.Should().Contain("[Preview only: 512 bytes]");
        preflight.Value.CompositeRequestPreviewJson.Should().NotContain(Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nLARA\n%%EOF")));

        var pushResult = await workflow.PushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            new SalesforcePushRequest("idem-tier1-001", SalesforceEnvironmentCode.Production),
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
        tokenLog.RequestMessage!.Body.Should().Contain("grant_type=password");
        tokenLog.RequestMessage!.Body.Should().Contain("username=integration.production");

        var compositeLog = _mockServer.LogEntries.Should()
            .ContainSingle(entry => entry.RequestMessage!.Path == "/services/data/v59.0/composite").Subject;
        var sentJson = compositeLog.RequestMessage!.Body!;

        using var parsed = JsonDocument.Parse(sentJson);
        parsed.RootElement.GetProperty("allOrNone").GetBoolean().Should().BeTrue();
        parsed.RootElement.TryGetProperty("collateSubrequests", out _).Should().BeFalse();

        var subrequests = parsed.RootElement.GetProperty("compositeRequest").EnumerateArray().ToList();
        subrequests.Should().HaveCount(9);
        subrequests.Select(s => s.GetProperty("referenceId").GetString()).Should().Equal(
            "thisCredentialingProfile",
            "updateCredentialingProfile",
            "Education1",
            "PGMT1",
            "HA1",
            "PLC1",
            "credFile1",
            "newPSVRecord",
            "updatePSVRecord");
        subrequests[0].GetProperty("method").GetString().Should().Be("GET");
        subrequests[0].GetProperty("url").GetString().Should().Be("/services/data/v59.0/sobjects/Credentialing_Profile__c/a20BZ000001PRAC001");
        subrequests[1].GetProperty("method").GetString().Should().Be("PATCH");
        subrequests[2].GetProperty("url").GetString().Should().StartWith("/services/data/v59.0/sobjects/Education__c");
        subrequests[3].GetProperty("url").GetString().Should().StartWith("/services/data/v59.0/sobjects/Post_Graduate_Medical_Training__c");
        subrequests[4].GetProperty("url").GetString().Should().StartWith("/services/data/v59.0/sobjects/Hospital_Affiliations__c");
        subrequests[5].GetProperty("url").GetString().Should().StartWith("/services/data/v59.0/sobjects/Practitioner_Licenses_Certifications__c");
        subrequests[6].GetProperty("url").GetString().Should().StartWith("/services/data/v59.0/sobjects/ContentVersion");
        subrequests[7].GetProperty("url").GetString().Should().StartWith("/services/data/v59.0/sobjects/Primary_Source_Verification__c");
        subrequests[8].GetProperty("method").GetString().Should().Be("PATCH");

        // Practitioner must never emit Email__c or License_Number__c
        subrequests[1].GetProperty("body").TryGetProperty("Email__c", out _).Should().BeFalse();
        subrequests[5].GetProperty("body").TryGetProperty("License_Number__c", out _).Should().BeFalse();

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
        subrequests[2].GetProperty("body").TryGetProperty("Credentialing_Profile_ID__c", out _).Should().BeTrue();
        subrequests[3].GetProperty("body").TryGetProperty("Credentialing_Profile_Id__c", out _).Should().BeTrue();
        subrequests[4].GetProperty("body").TryGetProperty("Credentialing_Profile_Id__c", out _).Should().BeTrue();
        subrequests[5].GetProperty("body").TryGetProperty("Credentialing_Profile_Id__c", out _).Should().BeTrue();
        subrequests[7].GetProperty("body").TryGetProperty("Credentialing_Profile__c", out _).Should().BeTrue();

        // Fixed FirstPublishLocationId (never legacy " PublishLocationId") & default License picklist
        var contentVersionBody = subrequests[6].GetProperty("body");
        contentVersionBody.TryGetProperty("FirstPublishLocationId", out _).Should().BeTrue();
        sentJson.Should().NotContain(" PublishLocationId");
        contentVersionBody.TryGetProperty("LinkedEntityId__c", out _).Should().BeTrue();
        contentVersionBody.TryGetProperty("Associated_Provider__c", out _).Should().BeTrue();
        contentVersionBody.GetProperty("UC_Document_Type__c").GetString().Should().Be("License");
    }

    [TestMethod]
    public async Task Tier2_Practitioner_CompressedCollections_Should_Bundle_Into_Up_To_Five_CompositeSObjects_Batches()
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
                      "graphs": [{
                        "graphId": "medisync_graph_1",
                        "isSuccessful": true,
                        "graphResponse": { "compositeResponse": [] }
                      }]
                    }
                    """));

        var practitionerId = Guid.NewGuid();
        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        // The exact request sequence has 37 nodes, so it must use Composite Graph.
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
            new SalesforcePushRequest("idem-tier2-001", SalesforceEnvironmentCode.Production),
            SampleActor(),
            CancellationToken.None);

        pushResult.IsSuccess.Should().BeTrue(
            $"{pushResult.Error.Code}: {pushResult.Error.Description}");
        pushResult.Value.DispatchTier.Should().Be(SalesforceDispatchTierCode.CompositeGraphMultipart);

        var compositeLog = _mockServer.LogEntries.Should()
            .ContainSingle(entry => entry.RequestMessage!.Path == "/services/data/v59.0/composite/graph").Subject;
        using var parsed = JsonDocument.Parse(compositeLog.RequestMessage!.Body!);
        var subrequests = parsed.RootElement.GetProperty("graphs")[0]
            .GetProperty("compositeRequest").EnumerateArray().ToList();

        subrequests.Should().HaveCount(37);
        subrequests[0].GetProperty("referenceId").GetString().Should().Be("thisCredentialingProfile");
        subrequests[^1].GetProperty("referenceId").GetString().Should().Be("updatePSVRecord");
    }

    [TestMethod]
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
                              { "body": { "Id": "a20ORG000000999" }, "httpHeaders": {}, "httpStatusCode": 200, "referenceId": "thisCredentialingProfile" },
                              { "body": { "id": "a25PSV_ORG_999", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "newPSVRecord" }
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
            new SalesforcePushRequest("idem-tier3-001", SalesforceEnvironmentCode.Production),
            SampleActor(),
            CancellationToken.None);

        pushResult.IsSuccess.Should().BeTrue(
            $"{pushResult.Error.Code}: {pushResult.Error.Description}");
        pushResult.Value.DispatchTier.Should().Be(SalesforceDispatchTierCode.CompositeGraphMultipart);
        pushResult.Value.SalesforceProfileId.Should().Be("a20ORG000000999");

        var graphLog = _mockServer.LogEntries.Should()
            .ContainSingle(entry => entry.RequestMessage!.Path == "/services/data/v59.0/composite/graph").Subject;
        var graphJson = graphLog.RequestMessage!.Body!;

        graphJson.Should().Contain("\"referenceId\":\"thisCredentialingProfile\"");
        graphJson.Should().Contain("\"referenceId\":\"thisServiceLocation1\"");
        graphJson.Should().Contain("\"referenceId\":\"ServiceLocationLicense1\"");
        graphJson.Should().Contain("\"Operator__c\":\"@{thisServiceLocation1.Account_Site__c}\"");
        graphJson.Should().Contain("\"Service_Name__c\":\"@{DirectService1.id}\"");

        // Exact Organization typos preserved verbatim
        graphJson.Should().Contain("\"Accomodations_Accessibility__c\"");
        graphJson.Should().Contain("\"Accomodations_Accessibility_Other__c\"");
        graphJson.Should().Contain("\"Facility_License_Expiration_if_applicab__c\"");
        graphJson.Should().Contain("\"Service_Locations__c\":\"@{ServiceLocation1.id}\"");
        graphJson.Should().Contain("\"Org_medicare_sanctions__c\"");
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

    [TestMethod]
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
                          "referenceId": "thisCredentialingProfile"
                        },
                        {
                          "body": [{ "errorCode": "REQUIRED_FIELD_MISSING", "message": "Required fields are missing: [License_Number__c]" }],
                          "httpHeaders": {},
                          "httpStatusCode": 400,
                          "referenceId": "PLC1"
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
            new SalesforcePushRequest("idem-rollback-001", SalesforceEnvironmentCode.Production),
            SampleActor(),
            CancellationToken.None);

        pushResult.IsSuccess.Should().BeTrue(
            $"{pushResult.Error.Code}: {pushResult.Error.Description}");
        pushResult.Value.Status.Should().Be("RolledBack");
        pushResult.Value.AllOrNoneRolledBack.Should().BeTrue();
        pushResult.Value.FailedSubrequestReferenceId.Should().Be("PLC1");
        pushResult.Value.ErrorCode.Should().Be("REQUIRED_FIELD_MISSING");

        var submissionsDb = scope.ServiceProvider.GetRequiredService<SubmissionsDbContext>();
        var persistedJob = await submissionsDb.SubmissionJobs
            .AsNoTracking()
            .SingleAsync(job => job.Id == pushResult.Value.SubmissionJobId);

        persistedJob.Status.Should().Be(SubmissionJobStatus.RolledBack);
        persistedJob.SalesforceResponse.Should().NotBeNull();
        persistedJob.SalesforceResponse!.AllOrNoneRolledBack.Should().BeTrue();
        persistedJob.SalesforceResponse.FailedSubrequestReferenceId.Should().Be("PLC1");
    }

    [TestMethod]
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
            .Given(Request.Create().WithPath("/services/data/v59.0/composite/").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "compositeResponse": [
                        {
                          "body": {
                            "Id": "a20PRAC123",
                            "Application_Status__c": "Pending Provider Edits",
                            "Provider_Name__c": "Ebony Reynolds",
                            "Responsible_Credentialing_Coordinator__c": "coordinator@dwmha.org"
                          },
                          "httpHeaders": {},
                          "httpStatusCode": 200,
                          "referenceId": "thisCredentialingProfile"
                        }
                      ]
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
        var firstListings = await moduleApi.GetServiceListingsAsync(false, SalesforceEnvironmentCode.Production, CancellationToken.None);
        var secondListings = await moduleApi.GetServiceListingsAsync(false, SalesforceEnvironmentCode.Production, CancellationToken.None);
        firstListings.IsSuccess.Should().BeTrue(
            $"{firstListings.Error.Code}: {firstListings.Error.Description}");
        firstListings.Value.Should().ContainSingle(item => item.Id == "a18SERV0000001");
        secondListings.IsSuccess.Should().BeTrue();
        _mockServer.LogEntries.Count(entry => entry.RequestMessage!.Path == "/services/data/v59.0/query/").Should().Be(1);

        // 2. Account_Site__c Apex REST lookup
        var sites = await moduleApi.GetAccountSitesAsync("a20PRAC123", SalesforceEnvironmentCode.Production, CancellationToken.None);
        sites.IsSuccess.Should().BeTrue();
        sites.Value.Should().ContainSingle(site => site.Id == "001t000000e2Q8tAAE");

        // 3. Pull inspects Application_Status__c = "Pending Provider Edits" -> flags EditLockedInCrm
        var pullResult = await moduleApi.PullCredentialingProfileAsync(
            SalesforceSyncEntityType.Practitioner,
            "a20PRAC123",
            SalesforceEnvironmentCode.Production,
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

    [TestMethod]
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
        var result = await moduleApi.GetAccountSitesAsync("RETRY_TEST", SalesforceEnvironmentCode.Production, CancellationToken.None);

        result.IsSuccess.Should().BeTrue(
            $"{result.Error.Code}: {result.Error.Description}");
        result.Value.Should().ContainSingle(site => site.Id == "001tOK");
        _mockServer.LogEntries.Count(entry => entry.RequestMessage!.Path == "/services/oauth2/token").Should().Be(2);
    }

    [TestMethod]
    public async Task Settings_Secret_Should_Always_Be_Masked_And_Encrypted_With_TestConnection_And_CatalogSync()
    {
        ConfigureStandardOAuthMock();

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/limits").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "DailyApiRequests": { "Max": 100000, "Remaining": 99950 } }"""));

        _mockServer
            .Given(Request.Create()
                .WithPath("/services/data/v59.0/query/")
                .WithParam("q", new WireMock.Matchers.WildcardMatcher("*Service_Listing__c*"))
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "totalSize": 2,
                      "done": true,
                      "records": [
                        { "Id": "a10SRV000000001", "Name": "Outpatient Mental Health" },
                        { "Id": "a10SRV000000002", "Name": "Assertive Community Treatment" }
                      ]
                    }
                    """));

        _mockServer
            .Given(Request.Create()
                .WithPath("/services/data/v59.0/query/")
                .WithParam("q", new WireMock.Matchers.WildcardMatcher("*RecordType*"))
                .UsingGet())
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

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));

        using var provider = BuildServiceProvider(
            Substitute.For<IPractitionerModuleApi>(),
            Substitute.For<IOrganizationModuleApi>(),
            Substitute.For<IDocumentsModuleApi>(),
            auditApi);
        await using var scope = provider.CreateAsyncScope();

        var settingsService = scope.ServiceProvider.GetRequiredService<ISalesforceSettingsWorkflowService>();
        var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();
        var dbContext = scope.ServiceProvider.GetRequiredService<SalesforceIntegrationDbContext>();
        var actor = SampleActor();

        // 1. Initial GET exposes only Production and masks its configured secret
        var initialResult = await settingsService.GetSettingsAsync(CancellationToken.None);
        initialResult.IsSuccess.Should().BeTrue();
        initialResult.Value.ActiveEnvironmentKey.Should().Be("Production");
        initialResult.Value.Environments.Should().ContainSingle();

        var productionItem = initialResult.Value.Environments.Single(e => e.EnvironmentKey == "Production");
        productionItem.ClientSecretMasked.Should().Be("••••••••cret");
        productionItem.ClientSecretMasked.Should().NotContain("test-client-secret");

        // Prime caches before update to prove PUT evicts sf:active-env-config and sf:token:*
        await cache.SetStringAsync(SalesforceEnvironmentResolver.ActiveEnvConfigCacheKey, "stale");
        await cache.SetStringAsync("sf:token:production", "stale-token");

        // 2. PUT updates the Production connection with an encrypted secret
        var updateResult = await settingsService.UpdateSettingsAsync(
            "Production",
            new UpdateSalesforceEnvironmentSettingsRequest(
                _mockServer.Url!,
                $"{_mockServer.Url!}/services/oauth2/token",
                "v59.0",
                "production-client-id-001",
                "integration.production@medisync.local",
                true,
                "super-secret-production-8E81",
                "integration-password-production-7F2C"),
            actor,
            CancellationToken.None);

        updateResult.IsSuccess.Should().BeTrue($"{updateResult.Error.Code}: {updateResult.Error.Description}");
        updateResult.Value.ActiveEnvironmentKey.Should().Be("Production");
        var updatedProduction = updateResult.Value.Environments.Single(e => e.EnvironmentKey == "Production");
        updatedProduction.ClientSecretMasked.Should().Be("••••••••8E81");
        updatedProduction.ClientSecretMasked.Should().NotContain("super-secret-production");
        updatedProduction.IntegrationPasswordMasked.Should().Be("••••••••7F2C");
        updatedProduction.IntegrationPasswordMasked.Should().NotContain("integration-password-production");
        updatedProduction.IsActiveEnvironment.Should().BeTrue();
        updatedProduction.IntegrationUsername.Should().Be("integration.production@medisync.local");

        var productionEntity = await dbContext.EnvironmentConfigurations
            .AsNoTracking()
            .SingleAsync(e => e.EnvironmentKey == "Production");
        productionEntity.ClientSecretEncrypted.Should().NotBeNullOrWhiteSpace();
        productionEntity.ClientSecretEncrypted.Should().NotContain("super-secret-production-8E81");
        productionEntity.IntegrationPasswordEncrypted.Should().NotBeNullOrWhiteSpace();
        productionEntity.IntegrationPasswordEncrypted.Should().NotContain("integration-password-production-7F2C");

        (await cache.GetStringAsync(SalesforceEnvironmentResolver.ActiveEnvConfigCacheKey)).Should().BeNull();
        (await cache.GetStringAsync("sf:token:production")).Should().BeNull();

        // Masked placeholder must NOT overwrite encrypted secret
        var noopSecretUpdate = await settingsService.UpdateSettingsAsync(
            "Production",
            new UpdateSalesforceEnvironmentSettingsRequest(
                _mockServer.Url!,
                $"{_mockServer.Url!}/services/oauth2/token",
                "v59.0",
                "production-client-id-001",
                "integration.production@medisync.local",
                true,
                "••••••••8E81"),
            actor,
            CancellationToken.None);
        noopSecretUpdate.IsSuccess.Should().BeTrue();
        var unchangedProduction = noopSecretUpdate.Value.Environments.Single(e => e.EnvironmentKey == "Production");
        unchangedProduction.ClientSecretMasked.Should().Be("••••••••8E81");
        unchangedProduction.IntegrationPasswordMasked.Should().Be("••••••••7F2C");

        // 3. POST test-connection verifies OAuth + /limits and persists status
        var testResult = await settingsService.TestConnectionAsync("Production", CancellationToken.None);
        testResult.IsSuccess.Should().BeTrue();
        testResult.Value.Succeeded.Should().BeTrue(testResult.Value.ErrorMessage);
        testResult.Value.ErrorMessage.Should().BeNull();

        var testedProductionEntity = await dbContext.EnvironmentConfigurations
            .AsNoTracking()
            .SingleAsync(e => e.EnvironmentKey == "Production");
        testedProductionEntity.LastConnectionTestSucceeded.Should().BeTrue();
        testedProductionEntity.LastConnectionTestUtc.Should().NotBeNull();

        // 4. POST sync-catalog refreshes Service_Listing__c & RecordTypes and records count
        var syncCatalogResult = await settingsService.SyncCatalogAsync(actor, CancellationToken.None);
        syncCatalogResult.IsSuccess.Should().BeTrue($"{syncCatalogResult.Error.Code}: {syncCatalogResult.Error.Description}");
        syncCatalogResult.Value.ActiveServiceListingCount.Should().Be(2);
        syncCatalogResult.Value.RecordTypeCount.Should().Be(2);

        var syncedProductionEntity = await dbContext.EnvironmentConfigurations
            .AsNoTracking()
            .SingleAsync(e => e.EnvironmentKey == "Production");
        syncedProductionEntity.ActiveServiceListingCount.Should().Be(2);
        syncedProductionEntity.LastCatalogSyncUtc.Should().NotBeNull();
        var masterServiceListings = await dbContext.MasterPicklistItems
            .Where(item => item.Category == SalesforceConstants.PicklistCategories.ServiceListing && item.IsActive)
            .ToListAsync();
        masterServiceListings.Should().ContainSingle(item => item.Code == "a10SRV000000001" && item.Label == "Outpatient Mental Health");
        masterServiceListings.Should().ContainSingle(item => item.Code == "a10SRV000000002" && item.Label == "Assertive Community Treatment");

        await auditApi.Received().RecordEventAsync(
            Arg.Is<RecordAuditEventRequest>(req => req.Action == AuditActionCode.SalesforceSettingsUpdated),
            Arg.Any<CancellationToken>());
        await auditApi.Received().RecordEventAsync(
            Arg.Is<RecordAuditEventRequest>(req => req.Action == AuditActionCode.ServiceCatalogSynced),
            Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task SyncQueue_Summary_Query_And_BatchPush_Should_Dispatch_And_Mark_ContentVersions_Synced()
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
                        { "body": { "Id": "a20BZ000001PRAC001" }, "httpHeaders": {}, "httpStatusCode": 200, "referenceId": "thisCredentialingProfile" },
                        { "body": {}, "httpHeaders": {}, "httpStatusCode": 204, "referenceId": "updateCredentialingProfile" },
                        { "body": { "id": "a21EDU01", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "Education1" },
                        { "body": { "id": "a22TRN01", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "PGMT1" },
                        { "body": { "id": "a23HSP01", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "HA1" },
                        { "body": { "id": "a24LIC01", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "PLC1" },
                        { "body": { "id": "068PRACDOC001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "credFile1" },
                        { "body": { "id": "a25PSV01", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "newPSVRecord" },
                        { "body": {}, "httpHeaders": {}, "httpStatusCode": 204, "referenceId": "updatePSVRecord" }
                      ]
                    }
                    """));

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
                              { "body": { "Id": "a20ORGBATCH002" }, "httpHeaders": {}, "httpStatusCode": 200, "referenceId": "thisCredentialingProfile" },
                              { "body": { "id": "a25PSV_ORG_002", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "newPSVRecord" }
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
                .WithBody("""{ "id": "068ORGDOC00002", "success": true }"""));

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/sobjects/Primary_Source_Verification__c/a25PSV_ORG_002").UsingPatch())
            .RespondWith(Response.Create().WithStatusCode(204));

        var pracId = Guid.NewGuid();
        var failedPracId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var pracDocId = Guid.NewGuid();
        var orgDocId = Guid.NewGuid();

        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.GetSyncQueueCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<PractitionerSyncQueueCandidateDto>>(
            [
                new PractitionerSyncQueueCandidateDto(
                    pracId, "a20BZ000001PRAC001", "Ebony Reynolds",
                    PractitionerProfileStatusCode.Completed, PractitionerPsvStatusCode.Complete, PractitionerSyncStatusCode.NotSynced,
                    100, false, 4, DateTime.UtcNow, DateTime.UtcNow),
                new PractitionerSyncQueueCandidateDto(
                    failedPracId, "a20FAILED01", "Failed Practitioner",
                    PractitionerProfileStatusCode.Draft, PractitionerPsvStatusCode.InProgress, PractitionerSyncStatusCode.SyncFailed,
                    65, false, 1, DateTime.UtcNow.AddMinutes(-10), DateTime.UtcNow.AddMinutes(-10)),
            ]));
        practitionerApi.GetCanonicalSnapshotAsync(pracId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatePractitionerSnapshot(pracId, isAmendment: false, educationCount: 1, licenseCount: 1)));
        practitionerApi.GetCanonicalSnapshotAsync(failedPracId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatePractitionerSnapshot(failedPracId, isAmendment: false, educationCount: 1, licenseCount: 1)));
        practitionerApi.UpdateSyncOutcomeAsync(Arg.Any<Guid>(), Arg.Any<ApplySalesforceSyncResultRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var organizationApi = Substitute.For<IOrganizationModuleApi>();
        organizationApi.GetSyncQueueCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<OrganizationSyncQueueCandidateDto>>(
            [
                new OrganizationSyncQueueCandidateDto(
                    orgId, "a20ORGBATCH002", "Detroit Wayne Clinic",
                    OrganizationProfileStatusCode.Completed, OrganizationPsvStatusCode.Complete, OrganizationSyncStatusCode.NotSynced,
                    100, false, 4, DateTime.UtcNow, DateTime.UtcNow),
            ]));
        organizationApi.GetCanonicalSnapshotAsync(orgId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreateOrganizationSnapshot(orgId)));
        organizationApi.UpdateSyncOutcomeAsync(orgId, Arg.Any<ApplyOrganizationSyncResultRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Practitioner, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(
            [
                new HydratedBase64DocumentDto(
                    pracDocId, "LARA License", "Prac_Lara.pdf", "Prac_Lara.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nPRAC\n%%EOF")), 512),
            ]));
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Organization, orgId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(
            [
                new HydratedBase64DocumentDto(
                    orgDocId, "W9", "Org_W9.pdf", "Org_W9.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nORG\n%%EOF")), 26L * 1024L * 1024L),
            ]));
        documentsApi.MarkDocumentsSyncedAsync(Arg.Any<IReadOnlyDictionary<Guid, string>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));

        using var provider = BuildServiceProvider(practitionerApi, organizationApi, documentsApi, auditApi);
        await using var scope = provider.CreateAsyncScope();

        var syncQueueService = scope.ServiceProvider.GetRequiredService<Modules.Submissions.Features.Abstractions.ISyncQueueWorkflowService>();
        var submissionsDb = scope.ServiceProvider.GetRequiredService<SubmissionsDbContext>();

        // 1. Summary KPIs before push
        var summaryBefore = await syncQueueService.GetSummaryAsync(CancellationToken.None);
        summaryBefore.IsSuccess.Should().BeTrue();
        summaryBefore.Value.ReadyToSync.Should().Be(2);
        summaryBefore.Value.SyncFailed.Should().Be(1);
        summaryBefore.Value.SyncedToday.Should().Be(0);

        // 2. Query ready_and_failed tab
        var queueResult = await syncQueueService.QuerySyncQueueAsync("ready_and_failed", null, "All", 1, 25, CancellationToken.None);
        queueResult.IsSuccess.Should().BeTrue();
        queueResult.Value.TotalCount.Should().Be(3);

        var readyPracItem = queueResult.Value.Items.Single(i => i.EntityId == pracId);
        readyPracItem.ReadinessPassed.Should().BeTrue();
        readyPracItem.ValidationErrorCount.Should().Be(0);
        readyPracItem.EstimatedSubrequests.Should().BeGreaterThan(0);
        readyPracItem.EstimatedBase64Bytes.Should().BeGreaterThan(0);
        readyPracItem.RecommendedTier.Should().Be(SubmissionDispatchTierCode.StandardComposite);

        var failedPracItem = queueResult.Value.Items.Single(i => i.EntityId == failedPracId);
        failedPracItem.ReadinessPassed.Should().BeFalse();
        failedPracItem.ValidationErrorCount.Should().Be(2);

        // 3. Batch push Practitioner + Organization (Tier 1 + Tier 3 fallback via Organization)
        var batchResult = await syncQueueService.BatchPushAsync(
            new Modules.Submissions.PublicApi.Contracts.BatchSyncRequest(
            [
                new Modules.Submissions.PublicApi.Contracts.BatchSyncItemRequest(SubmissionEntityTypeCode.Practitioner, pracId),
                new Modules.Submissions.PublicApi.Contracts.BatchSyncItemRequest(SubmissionEntityTypeCode.Organization, orgId),
            ]),
            new Modules.Submissions.Features.Abstractions.SyncQueueActorContext(
                Guid.NewGuid(), "admin@medisync.local", "SuperAdmin", "127.0.0.1", "corr-batch-01"),
            CancellationToken.None);

        batchResult.IsSuccess.Should().BeTrue($"{batchResult.Error.Code}: {batchResult.Error.Description}");
        batchResult.Value.TotalRequested.Should().Be(2);
        batchResult.Value.SucceededCount.Should().Be(2);
        batchResult.Value.FailedCount.Should().Be(0);

        // 4. Verify ContentVersion IDs synced via IDocumentsModuleApi.MarkDocumentsSyncedAsync
        await documentsApi.Received().MarkDocumentsSyncedAsync(
            Arg.Is<IReadOnlyDictionary<Guid, string>>(map =>
                map.ContainsKey(pracDocId) && map[pracDocId] == "068PRACDOC001"),
            Arg.Any<CancellationToken>());
        await documentsApi.Received().MarkDocumentsSyncedAsync(
            Arg.Is<IReadOnlyDictionary<Guid, string>>(map =>
                map.ContainsKey(orgDocId) && map[orgDocId] == "068ORGDOC00002"),
            Arg.Any<CancellationToken>());

        // 5. Verify BatchId persisted in SubmissionsDbContext & history tab works
        var persistedJobs = await submissionsDb.SubmissionJobs
            .AsNoTracking()
            .Where(j => j.BatchId == batchResult.Value.BatchId)
            .ToListAsync();
        persistedJobs.Should().HaveCount(2);

        var historyResult = await syncQueueService.QuerySyncQueueAsync("history", null, "All", 1, 25, CancellationToken.None);
        historyResult.IsSuccess.Should().BeTrue();
        historyResult.Value.TotalCount.Should().Be(2);
        historyResult.Value.Items.Should().AllSatisfy(item => item.JobStatus.Should().Be("Succeeded"));

        var summaryAfter = await syncQueueService.GetSummaryAsync(CancellationToken.None);
        summaryAfter.IsSuccess.Should().BeTrue();
        summaryAfter.Value.SyncedToday.Should().Be(2);
    }

    [TestMethod]
    public async Task PractitionerComposite_Should_Map_AutoComputed_LicenseStatus_CulturalCompetencyDetails_And_McbapVerification()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        var practitionerId = Guid.NewGuid();
        var baseSnapshot = CreatePractitionerSnapshot(
            practitionerId,
            isAmendment: false,
            educationCount: 1,
            licenseCount: 0);

        var customDoc = baseSnapshot.ProfileDocument with
        {
            LicensesAndCertifications =
            [
                new LicenseCertificationDto(
                    LicenseCertificationTypeCode.License,
                    "Social Worker",
                    null, null, null, null,
                    new DateOnly(2029, 12, 31),
                    "Expired", // Stale value must be overridden to Active
                    null),
                new LicenseCertificationDto(
                    LicenseCertificationTypeCode.Certification,
                    null, null,
                    "ABPN",
                    null, null,
                    new DateOnly(2020, 1, 1),
                    "Active", // Stale value must be overridden to Expired
                    null),
            ],
            ProfessionalBackground = baseSnapshot.ProfileDocument.ProfessionalBackground with
            {
                CulturalCompetencyTrained = "Yes",
                CulturalCompetencyDetails = "MDHHS Cultural Humility 2026 Course",
            },
            PsvDetails = baseSnapshot.ProfileDocument.PsvDetails with
            {
                McbapVerification = true,
            },
        };

        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.GetCanonicalSnapshotAsync(practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(baseSnapshot with { ProfileDocument = customDoc }));
        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Practitioner, practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>([]));
        var auditApi = Substitute.For<IAuditModuleApi>();

        using var provider = BuildServiceProvider(practitionerApi, Substitute.For<IOrganizationModuleApi>(), documentsApi, auditApi);
        await using var scope = provider.CreateAsyncScope();

        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();
        var preflight = await workflow.PreflightPushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);

        preflight.IsSuccess.Should().BeTrue(
            $"{preflight.Error.Code}: {preflight.Error.Description}");

        using var parsed = JsonDocument.Parse(preflight.Value.CompositeRequestPreviewJson);
        var subrequests = parsed.RootElement.GetProperty("compositeRequest").EnumerateArray().ToList();

        var updateProfileBody = subrequests
            .Single(req => req.GetProperty("referenceId").GetString() == "updateCredentialingProfile")
            .GetProperty("body");
        updateProfileBody.GetProperty("Cultural_Competencies_Picklist__c").GetString().Should().Be("Yes");
        updateProfileBody.GetProperty("Cultural_Competences__c").GetString().Should().Be("MDHHS Cultural Humility 2026 Course");

        var plc1Body = subrequests
            .Single(req => req.GetProperty("referenceId").GetString() == "PLC1")
            .GetProperty("body");
        plc1Body.GetProperty("Expiration_Date__c").GetString().Should().Be("2029-12-31");
        plc1Body.GetProperty("LicenseCertification_Status__c").GetString().Should().Be("Active");

        var plc2Body = subrequests
            .Single(req => req.GetProperty("referenceId").GetString() == "PLC2")
            .GetProperty("body");
        plc2Body.GetProperty("Expiration_Date__c").GetString().Should().Be("2020-01-01");
        plc2Body.GetProperty("LicenseCertification_Status__c").GetString().Should().Be("Expired");

        var psvBody = subrequests
            .Single(req => req.GetProperty("referenceId").GetString() == "updatePSVRecord")
            .GetProperty("body");
        psvBody.GetProperty("MCBAP_Verification__c").GetBoolean().Should().BeTrue();
    }

    [TestMethod]
    public async Task PreflightPush_Should_Reject_Missing_Or_Invalid_Decrypted_TaxId()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        var practitionerId = Guid.NewGuid();
        var badPracSnapshot = CreatePractitionerSnapshot(practitionerId, isAmendment: false, educationCount: 0, licenseCount: 0) with
        {
            TaxIdDecrypted = "***-**-2043",
        };
        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.GetCanonicalSnapshotAsync(practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(badPracSnapshot));

        var organizationId = Guid.NewGuid();
        var badOrgSnapshot = CreateOrganizationSnapshot(organizationId) with
        {
            DecryptedTaxId = "",
        };
        var organizationApi = Substitute.For<IOrganizationModuleApi>();
        organizationApi.GetCanonicalSnapshotAsync(organizationId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(badOrgSnapshot));

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(Arg.Any<CredentialingEntityType>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>([]));

        using var provider = BuildServiceProvider(practitionerApi, organizationApi, documentsApi, Substitute.For<IAuditModuleApi>());
        await using var scope = provider.CreateAsyncScope();

        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();

        var pracPreflight = await workflow.PreflightPushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);
        pracPreflight.IsFailure.Should().BeTrue();
        pracPreflight.Error.Code.Should().Be("Salesforce.InvalidTaxId");

        var orgPreflight = await workflow.PreflightPushAsync(
            SalesforceSyncEntityType.Organization,
            organizationId,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);
        orgPreflight.IsFailure.Should().BeTrue();
        orgPreflight.Error.Code.Should().Be("Salesforce.InvalidTaxId");
    }

    [TestMethod]
    public async Task ExistingPsvRecord_Should_Patch_Existing_Psv_And_Always_Set_FirstPublishLocationId_For_ContentVersions()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock(includeDefaultEmptyPsvAndDocs: false);

        _mockServer
            .Given(Request.Create()
                .WithPath("/services/data/v59.0/query/")
                .UsingGet()
                .WithParam("q", new WireMock.Matchers.RegexMatcher("Primary_Source_Verification__c")))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "totalSize": 1,
                      "done": true,
                      "records": [
                        { "Id": "a26cs000005uvQXAAY", "Name": "PSV-0001" }
                      ]
                    }
                    """));

        var practitionerId = Guid.NewGuid();
        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.GetCanonicalSnapshotAsync(practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatePractitionerSnapshot(practitionerId, isAmendment: false, educationCount: 0, licenseCount: 1)));

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Practitioner, practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(
            [
                new HydratedBase64DocumentDto(
                    Guid.NewGuid(), "LARA License", "LARA.pdf", "LARA.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nLARA\n%%EOF")), 256,
                    DocumentCategoryCode.CvoApplication),
                new HydratedBase64DocumentDto(
                    Guid.NewGuid(), "Ichat Background Check", "ICHAT.pdf", "ICHAT.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nICHAT\n%%EOF")), 256,
                    DocumentCategoryCode.PsvVerification),
                new HydratedBase64DocumentDto(
                    Guid.NewGuid(), "MDHHS Sanctioned Provider Check", "MDHHS.pdf", "MDHHS.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nMDHHS\n%%EOF")), 256,
                    DocumentCategoryCode.PsvVerification),
            ]));

        using var provider = BuildServiceProvider(practitionerApi, Substitute.For<IOrganizationModuleApi>(), documentsApi, Substitute.For<IAuditModuleApi>());
        await using var scope = provider.CreateAsyncScope();

        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();
        var preflight = await workflow.PreflightPushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);

        preflight.IsSuccess.Should().BeTrue($"{preflight.Error.Code}: {preflight.Error.Description}");

        using var parsed = JsonDocument.Parse(preflight.Value.CompositeRequestPreviewJson);
        var subrequests = parsed.RootElement.GetProperty("compositeRequest").EnumerateArray().ToList();

        subrequests.Should().NotContain(req => req.GetProperty("referenceId").GetString() == "newPSVRecord");

        subrequests.Select(s => s.GetProperty("referenceId").GetString()).Should().Equal(
            "thisCredentialingProfile",
            "updateCredentialingProfile",
            "PGMT1",
            "HA1",
            "PLC1",
            "credFile1",
            "updatePSVRecord",
            "psvFile1",
            "psvFile2");

        var updatePsv = subrequests.Single(req => req.GetProperty("referenceId").GetString() == "updatePSVRecord");
        updatePsv.GetProperty("method").GetString().Should().Be("PATCH");
        updatePsv.GetProperty("url").GetString().Should().Be("/services/data/v59.0/sobjects/Primary_Source_Verification__c/a26cs000005uvQXAAY");

        // All ContentVersions must always set FirstPublishLocationId & LinkedEntityId__c and omit ContentDocumentId
        var credFile1Body = subrequests.Single(req => req.GetProperty("referenceId").GetString() == "credFile1").GetProperty("body");
        credFile1Body.GetProperty("FirstPublishLocationId").GetString().Should().Be("@{thisCredentialingProfile.Id}");
        credFile1Body.GetProperty("LinkedEntityId__c").GetString().Should().Be("@{thisCredentialingProfile.Id}");
        credFile1Body.TryGetProperty("ContentDocumentId", out _).Should().BeFalse();

        var psvFile1Body = subrequests.Single(req => req.GetProperty("referenceId").GetString() == "psvFile1").GetProperty("body");
        psvFile1Body.GetProperty("FirstPublishLocationId").GetString().Should().Be("a26cs000005uvQXAAY");
        psvFile1Body.GetProperty("LinkedEntityId__c").GetString().Should().Be("a26cs000005uvQXAAY");
        psvFile1Body.TryGetProperty("ContentDocumentId", out _).Should().BeFalse();

        var psvFile2Body = subrequests.Single(req => req.GetProperty("referenceId").GetString() == "psvFile2").GetProperty("body");
        psvFile2Body.GetProperty("FirstPublishLocationId").GetString().Should().Be("a26cs000005uvQXAAY");
        psvFile2Body.GetProperty("LinkedEntityId__c").GetString().Should().Be("a26cs000005uvQXAAY");
        psvFile2Body.TryGetProperty("ContentDocumentId", out _).Should().BeFalse();
    }

    [TestMethod]
    public async Task CredFile4_ApexTriggerFailure_Should_Log_Details_Persist_In_SubmissionJob_And_Surface_In_SyncQueue()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        const string apexFailureMessage =
            "ContentVersionTrigger: execution of BeforeInsert\n\n" +
            "caused by: System.QueryException: Implementation restriction: ContentDocumentLink requires a filter by a single Id on ContentDocumentId or LinkedEntityId using the equals operator or multiple Id's using the IN operator.\n\n" +
            "Class.ContentVersionTriggerHandler.replaceCV: line 34, column 1\n" +
            "Trigger.ContentVersionTrigger: line 2, column 1";

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/composite").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(400)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    compositeResponse = new object[]
                    {
                        new
                        {
                            body = new[] { new { errorCode = "PROCESSING_HALTED", message = "The transaction was rolled back since another operation in the same transaction failed." } },
                            httpHeaders = new { },
                            httpStatusCode = 400,
                            referenceId = "thisCredentialingProfile",
                        },
                        new
                        {
                            body = new[] { new { errorCode = "CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY", message = apexFailureMessage, fields = Array.Empty<string>() } },
                            httpHeaders = new { },
                            httpStatusCode = 400,
                            referenceId = "credFile4",
                        },
                    },
                })));

        var practitionerId = Guid.NewGuid();
        var baseSnapshot = CreatePractitionerSnapshot(practitionerId, isAmendment: false, educationCount: 1, licenseCount: 1);
        var pracSnapshot = baseSnapshot with
        {
            SalesforceProfileId = "a20cs00000MftThAAJ",
        };

        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.GetCanonicalSnapshotAsync(practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(pracSnapshot));
        practitionerApi.GetSyncQueueCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<PractitionerSyncQueueCandidateDto>>(
            [
                new PractitionerSyncQueueCandidateDto(
                    practitionerId, "a20cs00000MftThAAJ", "Ebony Reynolds",
                    PractitionerProfileStatusCode.Completed, PractitionerPsvStatusCode.Complete, PractitionerSyncStatusCode.SyncFailed,
                    100, false, 4, DateTime.UtcNow, DateTime.UtcNow),
            ]));
        practitionerApi.UpdateSyncOutcomeAsync(practitionerId, Arg.Any<ApplySalesforceSyncResultRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var organizationApi = Substitute.For<IOrganizationModuleApi>();
        organizationApi.GetSyncQueueCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<OrganizationSyncQueueCandidateDto>>([]));

        var cvoDocs = new[]
        {
            CreateTestDocument("Certificate of Liability", "a20cs00000MftThAAJ_Certificate_of_Liability.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.CertificateOfLiability),
            CreateTestDocument("Current Malpractice Insurance Coverage", "a20cs00000MftThAAJ_Malpractice_Insurance.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.CurrentMalpracticeInsuranceCoverage),
            CreateTestDocument("Five year work history", "a20cs00000MftThAAJ_Five_Year_Work_History.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.FiveYearWorkHistory),
            CreateTestDocument("LARA License", "a20cs00000MftThAAJ_License_Social_Worker.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.LaraLicense, "license_Social_Worker"),
            CreateTestDocument("Certification", "a20cs00000MftThAAJ_Board_Certification.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.Certification, "certification_0"),
        };
        var psvDocs = Enumerable.Range(1, 9)
            .Select(i => CreateTestDocument("Ichat Background Check", $"a20cs00000MftThAAJ_PSV_{i}.pdf", DocumentCategoryCode.PsvVerification, UcDocumentTypeCode.IchatBackgroundCheck))
            .ToArray();

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Practitioner, practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(cvoDocs.Concat(psvDocs).ToArray()));

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));

        var logSink = new CapturingLogger<SalesforceCompositeEngine>();
        using var provider = BuildServiceProvider(
            practitionerApi,
            organizationApi,
            documentsApi,
            auditApi,
            compositeLogger: logSink);
        await using var scope = provider.CreateAsyncScope();

        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();
        var pushResult = await workflow.PushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            new SalesforcePushRequest("idem-credfile4-001", SalesforceEnvironmentCode.Production),
            SampleActor(),
            CancellationToken.None);

        pushResult.IsSuccess.Should().BeTrue($"{pushResult.Error.Code}: {pushResult.Error.Description}");
        pushResult.Value.Status.Should().Be("RolledBack");
        pushResult.Value.AllOrNoneRolledBack.Should().BeTrue();
        pushResult.Value.FailedSubrequestReferenceId.Should().Be("credFile4");
        pushResult.Value.ErrorCode.Should().Be("CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY");
        pushResult.Value.ErrorMessage.Should().Contain("credFile4");
        pushResult.Value.ErrorMessage.Should().Contain("CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY");
        pushResult.Value.ErrorMessage.Should().Contain("ContentVersionTriggerHandler.replaceCV: line 34, column 1");

        // Verify outgoing Composite payload sent FirstPublishLocationId on all 5 credFiles & 9 psvFiles, and omitted collateSubrequests
        var compositeLog = _mockServer.LogEntries.Should()
            .ContainSingle(entry => entry.RequestMessage!.Path == "/services/data/v59.0/composite").Subject;
        using var sentDoc = JsonDocument.Parse(compositeLog.RequestMessage!.Body!);
        sentDoc.RootElement.TryGetProperty("collateSubrequests", out _).Should().BeFalse();

        var subrequests = sentDoc.RootElement.GetProperty("compositeRequest").EnumerateArray().ToList();
        var credFile4Body = subrequests.Single(req => req.GetProperty("referenceId").GetString() == "credFile4").GetProperty("body");
        credFile4Body.GetProperty("FirstPublishLocationId").GetString().Should().Be("@{thisCredentialingProfile.Id}");
        credFile4Body.GetProperty("LinkedEntityId__c").GetString().Should().Be("@{thisCredentialingProfile.Id}");
        credFile4Body.GetProperty("Associated_Provider__c").GetString().Should().Be("@{thisCredentialingProfile.Provider_Name__c}");
        credFile4Body.GetProperty("UC_Document_Type__c").GetString().Should().Be("License");
        credFile4Body.GetProperty("Title").GetString().Should().Be("a20cs00000MftThAAJ_License_Social_Worker.pdf");
        credFile4Body.TryGetProperty("ContentDocumentId", out _).Should().BeFalse();

        var psvFile9Body = subrequests.Single(req => req.GetProperty("referenceId").GetString() == "psvFile9").GetProperty("body");
        psvFile9Body.GetProperty("FirstPublishLocationId").GetString().Should().Be("@{newPSVRecord.id}");
        psvFile9Body.GetProperty("LinkedEntityId__c").GetString().Should().Be("@{newPSVRecord.id}");

        // Verify structured ILogger error entry recorded subrequest + errorCode + Apex line
        logSink.Messages.Should().ContainSingle(entry =>
            entry.Level == LogLevel.Error &&
            entry.Message.Contains("credFile4", StringComparison.Ordinal) &&
            entry.Message.Contains("CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY", StringComparison.Ordinal) &&
            entry.Message.Contains("ContentVersionTriggerHandler.replaceCV: line 34, column 1", StringComparison.Ordinal));

        // Verify SyncQueue exposes ReferenceId, ErrorCode, and full Apex message in both Ready & Failed and History
        var syncQueueService = scope.ServiceProvider.GetRequiredService<Modules.Submissions.Features.Abstractions.ISyncQueueWorkflowService>();
        var readyQueue = await syncQueueService.QuerySyncQueueAsync("ready_and_failed", null, "All", 1, 25, CancellationToken.None);
        readyQueue.IsSuccess.Should().BeTrue();
        var queueItem = readyQueue.Value.Items.Should().ContainSingle(i => i.EntityId == practitionerId).Subject;
        queueItem.FailedSubrequestReferenceId.Should().Be("credFile4");
        queueItem.ErrorCode.Should().Be("CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY");
        queueItem.ErrorMessage.Should().Contain("ContentVersionTriggerHandler.replaceCV: line 34, column 1");

        var historyQueue = await syncQueueService.QuerySyncQueueAsync("history", null, "All", 1, 25, CancellationToken.None);
        historyQueue.IsSuccess.Should().BeTrue();
        var historyItem = historyQueue.Value.Items.Should().ContainSingle(i => i.EntityId == practitionerId).Subject;
        historyItem.FailedSubrequestReferenceId.Should().Be("credFile4");
        historyItem.ErrorCode.Should().Be("CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY");
        historyItem.ErrorMessage.Should().Contain("ContentVersionTriggerHandler.replaceCV: line 34, column 1");
    }

    [TestMethod]
    public async Task Practitioner_InitialAndAmendmentDraft_Should_Order_NewPsv_Before_PsvFiles_And_Always_Include_Bounded_ChangeLog()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        var practitionerId = Guid.NewGuid();
        var baseSnapshot = CreatePractitionerSnapshot(practitionerId, isAmendment: false, educationCount: 1, licenseCount: 1);
        var amendmentDraftSnapshot = baseSnapshot with
        {
            ProfileStatus = PractitionerProfileStatusCode.AmendmentDraft,
            LastPublishedSnapshot = baseSnapshot.ProfileDocument,
        };

        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.GetCanonicalSnapshotAsync(practitionerId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(baseSnapshot),
                Result.Success(amendmentDraftSnapshot));

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Practitioner, practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(
            [
                new HydratedBase64DocumentDto(
                    Guid.NewGuid(), "LARA License", "LARA.pdf", "LARA.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nLARA\n%%EOF")), 256,
                    DocumentCategoryCode.CvoApplication, UcDocumentType: UcDocumentTypeCode.LaraLicense, ChildItemKey: "license-0"),
                new HydratedBase64DocumentDto(
                    Guid.NewGuid(), "Ichat Background Check", "ICHAT.pdf", "ICHAT.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nICHAT\n%%EOF")), 256,
                    DocumentCategoryCode.PsvVerification, UcDocumentType: UcDocumentTypeCode.IchatBackgroundCheck),
            ]));

        var auditApi = Substitute.For<IAuditModuleApi>();
        var oversizedChangeLog = new string('X', 35_000);
        auditApi.GenerateMdHhsChangeLogSummary(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>())
            .Returns(oversizedChangeLog);

        using var provider = BuildServiceProvider(practitionerApi, Substitute.For<IOrganizationModuleApi>(), documentsApi, auditApi);
        await using var scope = provider.CreateAsyncScope();
        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();

        // 1. Initial push (NotSynced, new PSV) -> Complete_ChangeLog__c included and newPSVRecord -> updatePSVRecord -> psvFile1
        var initialPreflight = await workflow.PreflightPushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);

        initialPreflight.IsSuccess.Should().BeTrue($"{initialPreflight.Error.Code}: {initialPreflight.Error.Description}");
        using (var parsedInitial = JsonDocument.Parse(initialPreflight.Value.CompositeRequestPreviewJson))
        {
            var refs = parsedInitial.RootElement.GetProperty("compositeRequest").EnumerateArray()
                .Select(s => s.GetProperty("referenceId").GetString()!)
                .ToList();
            refs.Should().Equal(
                "thisCredentialingProfile",
                "updateCredentialingProfile",
                "Education1",
                "PGMT1",
                "HA1",
                "PLC1",
                "credFile1",
                "newPSVRecord",
                "updatePSVRecord",
                "psvFile1");

            var patchBody = parsedInitial.RootElement.GetProperty("compositeRequest")[1].GetProperty("body");
            patchBody.TryGetProperty("Complete_ChangeLog__c", out var initialChangeLog).Should().BeTrue();
            initialChangeLog.GetString().Should().NotBeNullOrWhiteSpace();
            initialChangeLog.GetString()!.Length.Should().BeLessThanOrEqualTo(32_000);

            var psvFile1Body = parsedInitial.RootElement.GetProperty("compositeRequest").EnumerateArray()
                .Single(s => s.GetProperty("referenceId").GetString() == "psvFile1")
                .GetProperty("body");
            psvFile1Body.GetProperty("FirstPublishLocationId").GetString().Should().Be("@{newPSVRecord.id}");
            psvFile1Body.GetProperty("LinkedEntityId__c").GetString().Should().Be("@{newPSVRecord.id}");
        }

        // 2. Subsequent AmendmentDraft push -> Complete_ChangeLog__c clamped <= 32,000 chars
        var amendmentPreflight = await workflow.PreflightPushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);

        amendmentPreflight.IsSuccess.Should().BeTrue($"{amendmentPreflight.Error.Code}: {amendmentPreflight.Error.Description}");
        using (var parsedAmend = JsonDocument.Parse(amendmentPreflight.Value.CompositeRequestPreviewJson))
        {
            var patchBody = parsedAmend.RootElement.GetProperty("compositeRequest")[1].GetProperty("body");
            patchBody.GetProperty("Complete_ChangeLog__c").GetString()!.Length.Should().BeLessThanOrEqualTo(32_000);
        }
    }

    [TestMethod]
    public async Task Organization_ExistingPsv_Should_Emit_UpdatePsv_Before_PsvFiles_And_Include_Initial_ChangeLog()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock(includeDefaultEmptyPsvAndDocs: false);

        _mockServer
            .Given(Request.Create()
                .WithPath("/services/data/v59.0/query/")
                .UsingGet()
                .WithParam("q", new WireMock.Matchers.RegexMatcher("Primary_Source_Verification__c.*a20ORG000000999")))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "totalSize": 1, "done": true, "records": [{ "Id": "a26ORGEXISTINGPSV1", "Name": "PSV-ORG-01" }] }"""));

        _mockServer
            .Given(Request.Create()
                .WithPath("/services/data/v59.0/query/")
                .UsingGet()
                .WithParam("q", new WireMock.Matchers.RegexMatcher("ContentDocumentLink.*a20ORG000000999")))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "totalSize": 0, "done": true, "records": [] }"""));

        _mockServer
            .Given(Request.Create()
                .WithPath("/services/data/v59.0/query/")
                .UsingGet()
                .WithParam("q", new WireMock.Matchers.RegexMatcher("ContentDocumentLink.*a26ORGEXISTINGPSV1")))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "totalSize": 1,
                      "done": true,
                      "records": [
                        {
                          "ContentDocumentId": "069ORGLRA001",
                          "ContentDocument": { "LatestPublishedVersion": { "UC_Document_Type__c": "LARA Corporate Search" } }
                        }
                      ]
                    }
                    """));

        var organizationId = Guid.NewGuid();
        var organizationApi = Substitute.For<IOrganizationModuleApi>();
        organizationApi.GetCanonicalSnapshotAsync(organizationId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreateOrganizationSnapshot(organizationId)));

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Organization, organizationId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(
            [
                new HydratedBase64DocumentDto(
                    Guid.NewGuid(), "Professional Liability", "ProfLiab.pdf", "ProfLiab.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nPL\n%%EOF")), 256,
                    DocumentCategoryCode.CvoApplication),
                new HydratedBase64DocumentDto(
                    Guid.NewGuid(), "LARA Corporate Search", "LARA_Corp.pdf", "LARA_Corp.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nLARA_CORP\n%%EOF")), 256,
                    DocumentCategoryCode.PsvVerification),
                new HydratedBase64DocumentDto(
                    Guid.NewGuid(), "MDHHS Sanctioned Provider Check", "MDHHS_Org.pdf", "MDHHS_Org.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nMDHHS_ORG\n%%EOF")), 256,
                    DocumentCategoryCode.PsvVerification),
            ]));

        using var provider = BuildServiceProvider(Substitute.For<IPractitionerModuleApi>(), organizationApi, documentsApi, Substitute.For<IAuditModuleApi>());
        await using var scope = provider.CreateAsyncScope();
        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();

        var preflight = await workflow.PreflightPushAsync(
            SalesforceSyncEntityType.Organization,
            organizationId,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);

        preflight.IsSuccess.Should().BeTrue($"{preflight.Error.Code}: {preflight.Error.Description}");
        using var parsed = JsonDocument.Parse(preflight.Value.CompositeRequestPreviewJson);
        var subrequests = parsed.RootElement.GetProperty("compositeRequest").EnumerateArray().ToList();
        var refs = subrequests.Select(s => s.GetProperty("referenceId").GetString()!).ToList();

        refs.Should().NotContain("newPSVRecord");
        refs.IndexOf("thisCredentialingProfile").Should().Be(0);
        refs.IndexOf("updateCredentialingProfile").Should().Be(1);
        refs.IndexOf("credFile1").Should().BeGreaterThan(refs.IndexOf("updateCredentialingProfile"));
        refs.IndexOf("updatePSVRecord").Should().BeGreaterThan(refs.IndexOf("credFile1"));
        refs.IndexOf("psvFile1").Should().BeGreaterThan(refs.IndexOf("updatePSVRecord"));
        refs.IndexOf("psvFile2").Should().BeGreaterThan(refs.IndexOf("psvFile1"));

        var patchProfileBody = subrequests[1].GetProperty("body");
        patchProfileBody.TryGetProperty("Complete_ChangeLog__c", out var orgChangeLog).Should().BeTrue();
        orgChangeLog.GetString().Should().NotBeNullOrWhiteSpace();

        var updatePsv = subrequests.Single(s => s.GetProperty("referenceId").GetString() == "updatePSVRecord");
        updatePsv.GetProperty("method").GetString().Should().Be("PATCH");
        updatePsv.GetProperty("url").GetString().Should().Be("/services/data/v59.0/sobjects/Primary_Source_Verification__c/a26ORGEXISTINGPSV1");

        var psvFile1Body = subrequests.Single(s => s.GetProperty("referenceId").GetString() == "psvFile1").GetProperty("body");
        psvFile1Body.GetProperty("FirstPublishLocationId").GetString().Should().Be("a26ORGEXISTINGPSV1");
        psvFile1Body.GetProperty("LinkedEntityId__c").GetString().Should().Be("a26ORGEXISTINGPSV1");
        psvFile1Body.TryGetProperty("ContentDocumentId", out _).Should().BeFalse();

        var psvFile2Body = subrequests.Single(s => s.GetProperty("referenceId").GetString() == "psvFile2").GetProperty("body");
        psvFile2Body.GetProperty("FirstPublishLocationId").GetString().Should().Be("a26ORGEXISTINGPSV1");
        psvFile2Body.GetProperty("LinkedEntityId__c").GetString().Should().Be("a26ORGEXISTINGPSV1");
        psvFile2Body.TryGetProperty("ContentDocumentId", out _).Should().BeFalse();
    }

    [TestMethod]
    public async Task DocumentTypeMappings_Should_Differentiate_License_Vs_Certification_And_Surface_Picklist_Rollback_Details()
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
                          "referenceId": "thisCredentialingProfile"
                        },
                        {
                          "body": [{
                            "errorCode": "INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST",
                            "message": "UC Document Type: bad value for restricted picklist field: Configured Certification Value",
                            "fields": ["UC_Document_Type__c"]
                          }],
                          "httpHeaders": {},
                          "httpStatusCode": 400,
                          "referenceId": "credFile2"
                        }
                      ]
                    }
                    """));

        var practitionerId = Guid.NewGuid();
        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.GetCanonicalSnapshotAsync(practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatePractitionerSnapshot(practitionerId, isAmendment: false, educationCount: 0, licenseCount: 1)));

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Practitioner, practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(
            [
                new HydratedBase64DocumentDto(
                    Guid.NewGuid(), "LARA License", "prac_license.pdf", "prac_license.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nLIC\n%%EOF")), 256,
                    DocumentCategoryCode.CvoApplication, UcDocumentType: UcDocumentTypeCode.LaraLicense, ChildItemKey: "license-0"),
                new HydratedBase64DocumentDto(
                    Guid.NewGuid(), "Certification", "prac_cert.pdf", "prac_cert.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nCERT\n%%EOF")), 256,
                    DocumentCategoryCode.CvoApplication, UcDocumentType: UcDocumentTypeCode.Certification, ChildItemKey: "license-1"),
            ]));

        using var provider = BuildServiceProvider(
            practitionerApi,
            Substitute.For<IOrganizationModuleApi>(),
            documentsApi,
            Substitute.For<IAuditModuleApi>(),
            new Dictionary<string, string?>
            {
                ["Salesforce:DocumentTypeMappings:LaraLicense"] = "Configured License Value",
                ["Salesforce:DocumentTypeMappings:Certification"] = "Configured Certification Value",
            });
        await using var scope = provider.CreateAsyncScope();
        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();

        var pushResult = await workflow.PushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            new SalesforcePushRequest("idem-picklist-001", SalesforceEnvironmentCode.Production),
            SampleActor(),
            CancellationToken.None);

        pushResult.IsSuccess.Should().BeTrue($"{pushResult.Error.Code}: {pushResult.Error.Description}");
        pushResult.Value.Status.Should().Be("RolledBack");
        pushResult.Value.FailedSubrequestReferenceId.Should().Be("credFile2");
        pushResult.Value.ErrorCode.Should().Be("INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST");
        pushResult.Value.FailedFields.Should().Contain("UC_Document_Type__c");
        pushResult.Value.RejectedValue.Should().Be("Configured Certification Value");
        pushResult.Value.ErrorMessage.Should().Contain("credFile2");

        var compositeLog = _mockServer.LogEntries.Should()
            .ContainSingle(entry => entry.RequestMessage!.Path == "/services/data/v59.0/composite").Subject;
        using var sentDoc = JsonDocument.Parse(compositeLog.RequestMessage!.Body!);
        var subrequests = sentDoc.RootElement.GetProperty("compositeRequest").EnumerateArray().ToList();
        var credFile1Type = subrequests.Single(r => r.GetProperty("referenceId").GetString() == "credFile1")
            .GetProperty("body").GetProperty("UC_Document_Type__c").GetString();
        var credFile2Type = subrequests.Single(r => r.GetProperty("referenceId").GetString() == "credFile2")
            .GetProperty("body").GetProperty("UC_Document_Type__c").GetString();

        credFile1Type.Should().Be("Configured License Value");
        credFile2Type.Should().Be("Configured Certification Value");
    }

    [TestMethod]
    public async Task PsvFile1_PicklistFailure_Should_Preserve_ReferenceId_Field_And_RejectedValue()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/query/").UsingGet()
                .WithParam("q", new WireMock.Matchers.WildcardMatcher("*Primary_Source_Verification__c*")))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "totalSize": 0, "done": true, "records": [] }"""));

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/composite").UsingPost())
            .AtPriority(1)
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
                          "referenceId": "thisCredentialingProfile"
                        },
                        {
                          "body": [{
                            "errorCode": "INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST",
                            "message": "UC Document Type: bad value for restricted picklist field: Criminal Background Check",
                            "fields": ["UC_Document_Type__c"]
                          }],
                          "httpHeaders": {},
                          "httpStatusCode": 400,
                          "referenceId": "psvFile1"
                        }
                      ]
                    }
                    """));

        var practitionerId = Guid.NewGuid();
        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.GetCanonicalSnapshotAsync(practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatePractitionerSnapshot(practitionerId, isAmendment: false, educationCount: 0, licenseCount: 1)));
        practitionerApi.GetSyncQueueCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<PractitionerSyncQueueCandidateDto>>(
            [
                new PractitionerSyncQueueCandidateDto(
                    practitionerId, "a20cs00000MftThAAJ", "Ebony Reynolds",
                    PractitionerProfileStatusCode.Completed, PractitionerPsvStatusCode.Complete, PractitionerSyncStatusCode.NotSynced,
                    100, false, 1, DateTime.UtcNow, DateTime.UtcNow),
            ]));
        practitionerApi.UpdateSyncOutcomeAsync(practitionerId, Arg.Any<ApplySalesforceSyncResultRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var organizationApi = Substitute.For<IOrganizationModuleApi>();
        organizationApi.GetSyncQueueCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<OrganizationSyncQueueCandidateDto>>([]));

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Practitioner, practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(
            [
                CreateTestDocument("LARA License", "a20cs00000MftThAAJ_License_Social_Worker.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.LaraLicense, "license-0"),
                CreateTestDocument("Ichat Background Check", "a20cs00000MftThAAJ_Ichat_Background_Check.pdf", DocumentCategoryCode.PsvVerification, UcDocumentTypeCode.IchatBackgroundCheck),
            ]));

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));

        using var provider = BuildServiceProvider(practitionerApi, organizationApi, documentsApi, auditApi, loadHostAppSettings: true);
        await using var scope = provider.CreateAsyncScope();
        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();

        var failedPush = await workflow.PushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            new SalesforcePushRequest("idem-psvfile1-fail-001", SalesforceEnvironmentCode.Production),
            SampleActor(),
            CancellationToken.None);

        failedPush.IsSuccess.Should().BeTrue();
        failedPush.Value.Status.Should().Be("RolledBack");
        failedPush.Value.FailedSubrequestReferenceId.Should().Be("psvFile1");
        failedPush.Value.ErrorCode.Should().Be("INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST");
        failedPush.Value.FailedFields.Should().Contain("UC_Document_Type__c");
        failedPush.Value.RejectedValue.Should().Be("Criminal Background Check");
        failedPush.Value.ErrorMessage.Should().Contain("Subrequest 'psvFile1' · INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST · field UC_Document_Type__c · rejected value 'Criminal Background Check'");

        var syncQueueService = scope.ServiceProvider.GetRequiredService<Modules.Submissions.Features.Abstractions.ISyncQueueWorkflowService>();
        var readyQueue = await syncQueueService.QuerySyncQueueAsync("ready_and_failed", null, "All", 1, 25, CancellationToken.None);
        readyQueue.IsSuccess.Should().BeTrue();
        var queueItem = readyQueue.Value.Items.Should().ContainSingle(i => i.EntityId == practitionerId).Subject;
        queueItem.FailedSubrequestReferenceId.Should().Be("psvFile1");
        queueItem.ErrorCode.Should().Be("INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST");
        queueItem.ErrorMessage.Should().Contain("rejected value 'Criminal Background Check'");
    }

    [TestMethod]
    public async Task PsvFile1_DocumentTypeMappings_Should_Apply_HostAppSettings_And_UserSecrets_Overrides()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/query/").UsingGet()
                .WithParam("q", new WireMock.Matchers.WildcardMatcher("*Primary_Source_Verification__c*")))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "totalSize": 0, "done": true, "records": [] }"""));

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/composite").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "compositeResponse": [
                        { "body": { "Id": "a20cs00000MftThAAJ", "Provider_Name__c": "001PROV001" }, "httpHeaders": {}, "httpStatusCode": 200, "referenceId": "thisCredentialingProfile" },
                        { "body": null, "httpHeaders": {}, "httpStatusCode": 204, "referenceId": "updateCredentialingProfile" },
                        { "body": { "id": "a25PLC001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "PLC1" },
                        { "body": { "id": "068CVCRED1", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "credFile1" },
                        { "body": { "id": "a26PSV001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "newPSVRecord" },
                        { "body": null, "httpHeaders": {}, "httpStatusCode": 204, "referenceId": "updatePSVRecord" },
                        { "body": { "id": "068CVPSV1", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "psvFile1" },
                        { "body": { "id": "068CVPSV2", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "psvFile2" }
                      ]
                    }
                    """));

        var practitionerId = Guid.NewGuid();
        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.GetCanonicalSnapshotAsync(practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatePractitionerSnapshot(practitionerId, isAmendment: false, educationCount: 0, licenseCount: 1)));
        practitionerApi.UpdateSyncOutcomeAsync(practitionerId, Arg.Any<ApplySalesforceSyncResultRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Practitioner, practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(
            [
                CreateTestDocument("LARA License", "a20cs00000MftThAAJ_License_Social_Worker.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.LaraLicense, "license-0"),
                CreateTestDocument("Ichat Background Check", "a20cs00000MftThAAJ_Ichat_Background_Check.pdf", DocumentCategoryCode.PsvVerification, UcDocumentTypeCode.IchatBackgroundCheck),
                CreateTestDocument("Workforce Background Check", "a20cs00000MftThAAJ_Workforce_Background_Check.pdf", DocumentCategoryCode.PsvVerification, UcDocumentTypeCode.WorkforceBackgroundCheck),
            ]));

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));

        using var provider = BuildServiceProvider(
            practitionerApi,
            Substitute.For<IOrganizationModuleApi>(),
            documentsApi,
            auditApi,
            extraConfig: new Dictionary<string, string?>
            {
                ["Salesforce:DocumentTypeMappings:IchatBackgroundCheck"] = "ICHAT Background Check",
                ["Salesforce:DocumentTypeMappings:WorkforceBackgroundCheck"] = "Configured Workforce Check",
            },
            loadHostAppSettings: true);
        await using var scope = provider.CreateAsyncScope();
        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();

        var pushResult = await workflow.PushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            new SalesforcePushRequest("idem-psvfile1-ok-001", SalesforceEnvironmentCode.Production),
            SampleActor(),
            CancellationToken.None);

        pushResult.IsSuccess.Should().BeTrue($"{pushResult.Error.Code}: {pushResult.Error.Description}");
        pushResult.Value.Status.Should().Be("Succeeded");

        var compositeLog = _mockServer.LogEntries.Should()
            .ContainSingle(entry => entry.RequestMessage!.Path == "/services/data/v59.0/composite").Subject;
        using var sentDoc = JsonDocument.Parse(compositeLog.RequestMessage!.Body!);
        var subrequests = sentDoc.RootElement.GetProperty("compositeRequest").EnumerateArray().ToList();

        subrequests.Single(r => r.GetProperty("referenceId").GetString() == "credFile1")
            .GetProperty("body").GetProperty("UC_Document_Type__c").GetString().Should().Be("License");
        subrequests.Single(r => r.GetProperty("referenceId").GetString() == "psvFile1")
            .GetProperty("body").GetProperty("UC_Document_Type__c").GetString().Should().Be("ICHAT Background Check");
        subrequests.Single(r => r.GetProperty("referenceId").GetString() == "psvFile2")
            .GetProperty("body").GetProperty("UC_Document_Type__c").GetString().Should().Be("Configured Workforce Check");
    }

    [TestMethod]
    public async Task ContentVersion_Describe_AutoSync_Should_Validate_Defaults_For_CredFiles_And_PsvFiles()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/sobjects/ContentVersion/describe").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "name": "ContentVersion",
                      "fields": [
                        {
                          "name": "Title",
                          "picklistValues": []
                        },
                        {
                          "name": "UC_Document_Type__c",
                          "picklistValues": [
                            { "active": true, "value": "Certificate of Liability", "label": "Certificate of Liability" },
                            { "active": true, "value": "Current Malpractice Insurance Coverage", "label": "Current Malpractice Insurance Coverage" },
                            { "active": true, "value": "Five year work history", "label": "Five year work history" },
                            { "active": true, "value": "License", "label": "License" },
                            { "active": true, "value": "Certification", "label": "Certification" },
                            { "active": true, "value": "Nursing", "label": "Nursing" },
                            { "active": true, "value": "Criminal Background Check", "label": "Criminal Background Check" },
                            { "active": true, "value": "LARA License Verification", "label": "LARA License Verification" },
                            { "active": false, "value": "Ichat Background Check", "label": "Ichat Background Check" }
                          ]
                        }
                      ]
                    }
                    """));

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/query/").UsingGet()
                .WithParam("q", new WireMock.Matchers.WildcardMatcher("*Primary_Source_Verification__c*")))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{ "totalSize": 0, "done": true, "records": [] }"""));

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/composite").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "compositeResponse": [
                        { "body": { "Id": "a20cs00000MftThAAJ", "Provider_Name__c": "001PROV001" }, "httpHeaders": {}, "httpStatusCode": 200, "referenceId": "thisCredentialingProfile" },
                        { "body": null, "httpHeaders": {}, "httpStatusCode": 204, "referenceId": "updateCredentialingProfile" },
                        { "body": { "id": "a25PLC001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "PLC1" },
                        { "body": { "id": "068CVCRED1", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "credFile1" },
                        { "body": { "id": "068CVCRED2", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "credFile2" },
                        { "body": { "id": "068CVCRED3", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "credFile3" },
                        { "body": { "id": "068CVCRED4", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "credFile4" },
                        { "body": { "id": "068CVCRED5", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "credFile5" },
                        { "body": { "id": "a26PSV001", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "newPSVRecord" },
                        { "body": null, "httpHeaders": {}, "httpStatusCode": 204, "referenceId": "updatePSVRecord" },
                        { "body": { "id": "068CVPSV1", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "psvFile1" },
                        { "body": { "id": "068CVPSV2", "success": true }, "httpHeaders": {}, "httpStatusCode": 201, "referenceId": "psvFile2" }
                      ]
                    }
                    """));

        var practitionerId = Guid.NewGuid();
        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.GetCanonicalSnapshotAsync(practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatePractitionerSnapshot(practitionerId, isAmendment: false, educationCount: 0, licenseCount: 1)));
        practitionerApi.UpdateSyncOutcomeAsync(practitionerId, Arg.Any<ApplySalesforceSyncResultRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Practitioner, practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(
            [
                CreateTestDocument("Certificate of Liability", "a20cs00000MftThAAJ_COI.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.CertificateOfLiability),
                CreateTestDocument("Current Malpractice Insurance Coverage", "a20cs00000MftThAAJ_Malpractice.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.CurrentMalpracticeInsuranceCoverage),
                CreateTestDocument("Five year work history", "a20cs00000MftThAAJ_WorkHistory.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.FiveYearWorkHistory),
                CreateTestDocument("LARA License", "a20cs00000MftThAAJ_License_Social_Worker.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.LaraLicense, "license-0"),
                CreateTestDocument("Certification", "a20cs00000MftThAAJ_Board_Certification.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.Certification, "certification-0"),
                CreateTestDocument("Ichat Background Check", "a20cs00000MftThAAJ_Ichat_Background_Check.pdf", DocumentCategoryCode.PsvVerification, UcDocumentTypeCode.IchatBackgroundCheck, "psv-ichat"),
                CreateTestDocument("LARA License", "a20cs00000MftThAAJ_PSV_LARA_License.pdf", DocumentCategoryCode.PsvVerification, UcDocumentTypeCode.LaraLicense, "psv-laraLicense"),
            ]));

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));

        using var provider = BuildServiceProvider(
            practitionerApi,
            Substitute.For<IOrganizationModuleApi>(),
            documentsApi,
            auditApi,
            loadHostAppSettings: true);
        await using var scope = provider.CreateAsyncScope();
        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();
        var metadataService = scope.ServiceProvider.GetRequiredService<SalesforceMetadataService>();

        var pushResult = await workflow.PushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            new SalesforcePushRequest("idem-describe-sync-001", SalesforceEnvironmentCode.Production),
            SampleActor(),
            CancellationToken.None);

        pushResult.IsSuccess.Should().BeTrue($"{pushResult.Error.Code}: {pushResult.Error.Description}");
        pushResult.Value.Status.Should().Be("Succeeded");

        var compositeLog = _mockServer.LogEntries.Should()
            .ContainSingle(entry => entry.RequestMessage!.Path == "/services/data/v59.0/composite").Subject;
        using var sentDoc = JsonDocument.Parse(compositeLog.RequestMessage!.Body!);
        var subrequests = sentDoc.RootElement.GetProperty("compositeRequest").EnumerateArray().ToList();

        subrequests.Single(r => r.GetProperty("referenceId").GetString() == "credFile4")
            .GetProperty("body").GetProperty("UC_Document_Type__c").GetString().Should().Be("License");
        subrequests.Single(r => r.GetProperty("referenceId").GetString() == "credFile5")
            .GetProperty("body").GetProperty("UC_Document_Type__c").GetString().Should().Be("Certification");
        subrequests.Single(r => r.GetProperty("referenceId").GetString() == "psvFile1")
            .GetProperty("body").GetProperty("UC_Document_Type__c").GetString().Should().Be("Criminal Background Check");
        subrequests.Single(r => r.GetProperty("referenceId").GetString() == "psvFile2")
            .GetProperty("body").GetProperty("UC_Document_Type__c").GetString().Should().Be("LARA License Verification");

        // Second call should be served from distributed cache without hitting WireMock again and omit inactive values
        var cachedPicklist = await metadataService.GetContentVersionDocumentTypePicklistAsync(
            forceRefresh: false,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);
        cachedPicklist.IsSuccess.Should().BeTrue();
        cachedPicklist.Value.Should().Contain("Criminal Background Check");
        cachedPicklist.Value.Should().Contain("LARA License Verification");
        cachedPicklist.Value.Should().NotContain("Ichat Background Check");
        _mockServer.LogEntries.Count(entry => entry.RequestMessage!.Path == "/services/data/v59.0/sobjects/ContentVersion/describe")
            .Should().Be(1);
    }


    [TestMethod]
    public async Task SyncQueue_PreflightWarnings_And_AmendmentDraft_Should_Not_Inflate_ValidationErrorCount()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        var amendPracId = Guid.NewGuid();
        var baseSnapshot = CreatePractitionerSnapshot(amendPracId, isAmendment: false, educationCount: 1, licenseCount: 1);
        var amendSnapshot = baseSnapshot with
        {
            ProfileStatus = PractitionerProfileStatusCode.AmendmentDraft,
            LastPublishedSnapshot = baseSnapshot.ProfileDocument,
        };

        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.GetSyncQueueCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<PractitionerSyncQueueCandidateDto>>(
            [
                new PractitionerSyncQueueCandidateDto(
                    amendPracId, "a20BZ000001PRAC001", "Amendment Practitioner",
                    PractitionerProfileStatusCode.AmendmentDraft, PractitionerPsvStatusCode.Complete, PractitionerSyncStatusCode.NotSynced,
                    100, true, 4, DateTime.UtcNow, DateTime.UtcNow),
            ]));
        practitionerApi.GetCanonicalSnapshotAsync(amendPracId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(amendSnapshot));

        var organizationApi = Substitute.For<IOrganizationModuleApi>();
        organizationApi.GetSyncQueueCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<OrganizationSyncQueueCandidateDto>>([]));

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Practitioner, amendPracId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(
            [
                new HydratedBase64DocumentDto(
                    Guid.NewGuid(), "LARA License", "LARA.pdf", "LARA.pdf",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nLARA\n%%EOF")),
                    26L * 1024L * 1024L, // Large PDF triggers Tier 3 Warning!
                    DocumentCategoryCode.CvoApplication, UcDocumentType: UcDocumentTypeCode.LaraLicense, ChildItemKey: "license-0"),
            ]));

        using var provider = BuildServiceProvider(practitionerApi, organizationApi, documentsApi, Substitute.For<IAuditModuleApi>());
        await using var scope = provider.CreateAsyncScope();
        var syncQueueService = scope.ServiceProvider.GetRequiredService<Modules.Submissions.Features.Abstractions.ISyncQueueWorkflowService>();

        var queueResult = await syncQueueService.QuerySyncQueueAsync("ready_and_failed", null, "All", 1, 25, CancellationToken.None);
        queueResult.IsSuccess.Should().BeTrue();
        var item = queueResult.Value.Items.Should().ContainSingle(i => i.EntityId == amendPracId).Subject;
        item.ValidationErrorCount.Should().Be(0);
        item.ReadinessPassed.Should().BeTrue();
        item.RecommendedTier.Should().Be(SubmissionDispatchTierCode.CompositeGraphMultipart);
    }

    [TestMethod]
    public async Task Organization_AccountSiteId_AutoResolution_Should_Resolve_Single_Site_And_Reject_Multiple_Sites()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        _mockServer
            .Given(Request.Create().WithPath("/services/apexrest/api/Account/a20ORG000000999").UsingGet())
            .AtPriority(1)
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "sites": [
                        { "Id": "001SITEAUTO001", "Name": "Main Auto Site", "AddressSummary": "707 W Milwaukee Ave" }
                      ]
                    }
                    """));

        var organizationId = Guid.NewGuid();
        var baseSnapshot = CreateOrganizationSnapshot(organizationId);
        var snapshotWithoutSite = baseSnapshot with
        {
            ProfileDocument = baseSnapshot.ProfileDocument with
            {
                ServiceLocations =
                [
                    baseSnapshot.ProfileDocument.ServiceLocations[0] with { AccountSiteId = "" },
                ],
            },
        };

        var organizationApi = Substitute.For<IOrganizationModuleApi>();
        organizationApi.GetCanonicalSnapshotAsync(organizationId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(snapshotWithoutSite));

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Organization, organizationId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>([]));

        using var provider = BuildServiceProvider(Substitute.For<IPractitionerModuleApi>(), organizationApi, documentsApi, Substitute.For<IAuditModuleApi>());
        await using var scope = provider.CreateAsyncScope();

        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();
        var preflight = await workflow.PreflightPushAsync(
            SalesforceSyncEntityType.Organization,
            organizationId,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);

        preflight.IsSuccess.Should().BeTrue($"{preflight.Error.Code}: {preflight.Error.Description}");
        preflight.Value.CompositeRequestPreviewJson.Should().Contain("\"Account_Site__c\": \"001SITEAUTO001\"");
        preflight.Value.CompositeRequestPreviewJson.Should().Contain("\"Operator__c\": \"@{thisServiceLocation1.Account_Site__c}\"");

        // Now verify ambiguous multiple sites without selection fails clearly
        _mockServer
            .Given(Request.Create().WithPath("/services/apexrest/api/Account/a20ORG000000999").UsingGet())
            .AtPriority(0)
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "sites": [
                        { "Id": "001SITEAUTO001", "Name": "Site A" },
                        { "Id": "001SITEAUTO002", "Name": "Site B" }
                      ]
                    }
                    """));

        var multiPreflight = await workflow.PreflightPushAsync(
            SalesforceSyncEntityType.Organization,
            organizationId,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);

        multiPreflight.IsFailure.Should().BeTrue();
        multiPreflight.Error.Code.Should().Be("Salesforce.MultipleAccountSitesFound");
    }

    [TestMethod]
    public async Task MissingBlob_Should_Return_Structured_Error_With_Preview_In_Preflight_And_Fail_Fast_In_Live_Push()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        var practitionerId = Guid.NewGuid();
        var missingDocId = Guid.NewGuid();
        var validDocId = Guid.NewGuid();
        var missingErrorMessage =
            "Stored PDF file is missing on server for 'LARA License' (a20BZ000001PRAC001_LARA_License.pdf). Please re-upload or replace the file.";

        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        var organizationApi = Substitute.For<IOrganizationModuleApi>();
        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        var auditApi = Substitute.For<IAuditModuleApi>();

        practitionerApi.GetCanonicalSnapshotAsync(practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatePractitionerSnapshot(practitionerId, isAmendment: false, educationCount: 1, licenseCount: 1)));

        documentsApi.GetHydratedBase64DocumentsAsync(CredentialingEntityType.Practitioner, practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>(
            [
                new HydratedBase64DocumentDto(
                    validDocId,
                    "Certificate of Liability",
                    "a20BZ000001PRAC001_Certificate_of_Liability.pdf",
                    "a20BZ000001PRAC001_Certificate_of_Liability.pdf",
                    Convert.ToBase64String(new byte[256]),
                    256,
                    DocumentCategoryCode.CvoApplication),
                new HydratedBase64DocumentDto(
                    missingDocId,
                    "LARA License",
                    "a20BZ000001PRAC001_LARA_License.pdf",
                    "a20BZ000001PRAC001_LARA_License.pdf",
                    string.Empty,
                    0,
                    DocumentCategoryCode.CvoApplication,
                    IsBlobMissing: true,
                    MissingBlobError: missingErrorMessage),
            ]));

        await using var provider = BuildServiceProvider(practitionerApi, organizationApi, documentsApi, auditApi);
        await using var scope = provider.CreateAsyncScope();
        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();

        var preflight = await workflow.PreflightPushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);

        preflight.IsSuccess.Should().BeTrue();
        preflight.Value.CompositeRequestPreviewJson.Should().Contain("\"allOrNone\": true");
        preflight.Value.CompositeRequestPreviewJson.Should().Contain("[Missing PDF file on server]");
        preflight.Value.ValidationErrors.Should().NotBeNull();
        preflight.Value.ValidationErrors.Should().ContainSingle(err =>
            err.Code == "Documents.BlobNotFound" &&
            err.DocumentType == "LARA License" &&
            err.FileName == "a20BZ000001PRAC001_LARA_License.pdf" &&
            err.DocumentId == missingDocId &&
            err.Message == missingErrorMessage);

        var pushResult = await workflow.PushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            new SalesforcePushRequest("idemp-missing-blob", SalesforceEnvironmentCode.Production),
            SampleActor(),
            CancellationToken.None);

        pushResult.IsFailure.Should().BeTrue();
        pushResult.Error.Code.Should().Be("Documents.BlobNotFound");
        pushResult.Error.Description.Should().Contain("LARA License");
        pushResult.Error.Description.Should().Contain("a20BZ000001PRAC001_LARA_License.pdf");
        pushResult.Error.Description.Should().Be(missingErrorMessage);

        _mockServer.LogEntries.Should().NotContain(entry =>
            entry.RequestMessage != null &&
            entry.RequestMessage.Path != null &&
            entry.RequestMessage.Path.Contains("/composite", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task Pull_PartialNullFields_And_NonDefaultRecordTypeId_Should_Hydrate_NonNullFields_And_Preserve_LocalDraft()
    {
        ConfigureStandardOAuthMock();

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/composite/").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "compositeResponse": [
                        {
                          "body": {
                            "Id": "a20cs00000MftThAAJ",
                            "RecordTypeId": "0128z0000004eJRAAY",
                            "Application_Status__c": "Draft",
                            "Provider_Name__c": "Ebony Reynolds",
                            "First_Name__c": null,
                            "Last_Name__c": "Reynolds",
                            "Middle_Initial__c": "M",
                            "Former_Last_Name__c": "Smith",
                            "Date_of_Birth__c": "1986-05-14",
                            "Tax_ID__c": null,
                            "Practitioner_NPI__c": "1124391891",
                            "Office_Address_Street_1__c": "707 W. Milwaukee Ave",
                            "Office_Address_City__c": "Detroit",
                            "Office_Address_State__c": "Michigan",
                            "Office_Address_Zipcode__c": "48202",
                            "Office_Address_County__c": "Wayne",
                            "Home_Address_Street_1__c": "1420 Parker St",
                            "Home_Address_City__c": "Detroit",
                            "Home_Address_State__c": "MI",
                            "Home_Address_Zipcode__c": "48214",
                            "Home_Address_County__c": "Wayne",
                            "Languages_Spoken__c": "English;Spanish",
                            "Specialties__c": "Adult Psych;Child Psych",
                            "Certificate_of_Liability__c": true,
                            "Certificate_of_Liability_Expiration_Date__c": "2028-06-30",
                            "Current_Malpractice_Insurance_Coverage__c": "Yes",
                            "History_of_loss_of_license__c": "No",
                            "Please_acknowledge_If_denied_credential__c": true,
                            "Attestation_by_the_applicant_of_the_corr__c": "Ebony Reynolds",
                            "Responsible_Credentialing_Coordinator__c": "coordinator@dwmha.org"
                          },
                          "httpHeaders": {},
                          "httpStatusCode": 200,
                          "referenceId": "thisCredentialingProfile"
                        },
                        {
                          "body": {
                            "totalSize": 1,
                            "done": true,
                            "records": [
                              {
                                "Id": "a26PSV_PULL_01",
                                "Name": "PSV-9001",
                                "PSV_Status__c": "Complete",
                                "MDHHS_Sanctioned_Provider_Check__c": true,
                                "Office_of_Inspector_General_Check__c": true,
                                "SAM_gov_Check__c": true
                              }
                            ]
                          },
                          "httpHeaders": {},
                          "httpStatusCode": 200,
                          "referenceId": "thisPsvRecords"
                        }
                      ]
                    }
                    """));

        var pracDbOptions = new DbContextOptionsBuilder<PractitionerDbContext>()
            .UseInMemoryDatabase($"prac-wiremock-pull-{Guid.NewGuid():N}")
            .Options;
        await using var pracDb = new PractitionerDbContext(pracDbOptions);
        var protector = new TaxIdProtector(new EphemeralDataProtectionProvider(), new ConfigurationBuilder().Build());
        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Guid.NewGuid()));
        var docsApi = Substitute.For<IDocumentsModuleApi>();
        docsApi.GetNearestExpirationDateAsync(Arg.Any<CredentialingEntityType>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<DateOnly?>(null));
        docsApi.GetDocumentsByEntityAsync(Arg.Any<CredentialingEntityType>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<DocumentReferenceDto>>([]));

        var pracService = new PractitionerWorkflowAndApiService(
            pracDb,
            protector,
            auditApi,
            docsApi,
            new SystemDateTimeProvider(),
            new Modules.Practitioner.Features.Validation.PatchPractitionerDraftValidator(),
            new Modules.Practitioner.Features.Validation.CompletePractitionerValidator());

        var actor = new PractitionerActorContext(Guid.NewGuid(), "cvo@medisync.local", "CvoSpecialist", "127.0.0.1", "corr-wm-pull");
        var seedDraft = CreatePractitionerSnapshot(Guid.NewGuid(), false, 1, 1).ProfileDocument;
        seedDraft = seedDraft with
        {
            PractitionerIdentity = seedDraft.PractitionerIdentity with
            {
                FirstName = "Ebony",
                TaxIdRaw = "384922043",
            },
            OfficeAddress = seedDraft.OfficeAddress with { City = "Flint" },
        };
        var createdLocal = await pracService.CreateDraftAsync(new CreatePractitionerDraftRequest(seedDraft), actor, CancellationToken.None);
        createdLocal.IsSuccess.Should().BeTrue();

        using var provider = BuildServiceProvider(
            pracService,
            Substitute.For<IOrganizationModuleApi>(),
            docsApi,
            auditApi);
        await using var scope = provider.CreateAsyncScope();
        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();

        var pullResult = await workflow.PullCredentialingProfileAsync(
            SalesforceSyncEntityType.Practitioner,
            "a20cs00000MftThAAJ",
            SalesforceEnvironmentCode.Production,
            actor.ActorUserId,
            actor.ActorEmail,
            actor.ActorRoleSnapshot,
            actor.ClientIp,
            actor.CorrelationId,
            CancellationToken.None,
            createdLocal.Value.Id);

        pullResult.IsSuccess.Should().BeTrue($"{pullResult.Error.Code}: {pullResult.Error.Description}");
        pullResult.Value.LocalProfileId.Should().Be(createdLocal.Value.Id);
        pullResult.Value.RecordTypeId.Should().Be("0128z0000004eJRAAY");

        var reloaded = await pracService.GetByIdAsync(createdLocal.Value.Id, CancellationToken.None);
        reloaded.IsSuccess.Should().BeTrue();
        var doc = reloaded.Value.ProfileDocument;
        doc.SubmissionDetails.SalesforceProfileId.Should().Be("a20cs00000MftThAAJ");
        doc.SubmissionDetails.SalesforceRecordTypeId.Should().Be("0128z0000004eJRAAY");
        doc.PractitionerIdentity.FirstName.Should().Be("Ebony");
        doc.PractitionerIdentity.MiddleName.Should().Be("M");
        doc.PractitionerIdentity.LastName.Should().Be("Reynolds");
        doc.PractitionerIdentity.FormerLastName.Should().Be("Smith");
        doc.PractitionerIdentity.DateOfBirth.Should().Be(new DateOnly(1986, 5, 14));
        doc.PractitionerIdentity.IndividualNpi.Should().Be("1124391891");
        reloaded.Value.TaxIdLast4.Should().Be("2043");
        doc.OfficeAddress.City.Should().Be("Detroit");
        doc.OfficeAddress.State.Should().Be("MI");
        doc.SameAsOfficeAddress.Should().BeFalse();
        doc.HomeAddress.Street1.Should().Be("1420 Parker St");
        doc.HomeAddress.State.Should().Be("MI");
        doc.ProfessionalBackground.LanguagesSpoken.Should().BeEquivalentTo(["English", "Spanish"]);
        doc.ProfessionalBackground.Specialties.Should().BeEquivalentTo(["Adult Psych", "Child Psych"]);
        doc.ProfessionalBackground.CertificateOfLiability.Should().BeTrue();
        doc.ProfessionalBackground.CertificateOfLiabilityExpirationDate.Should().Be(new DateOnly(2028, 6, 30));
        doc.ProfessionalBackground.CurrentMalpracticeInsuranceCoverage.Should().Be("Yes");
        doc.DisclosuresAndAttestations.HistoryOfLossOfLicense.Should().Be("No");
        doc.DisclosuresAndAttestations.AppealNoticeAcknowledged.Should().BeTrue();
        doc.DisclosuresAndAttestations.AttestationSignature.Should().Be("Ebony Reynolds");
        doc.PsvDetails.PsvId.Should().Be("PSV-9001");
        doc.PsvDetails.PsvRecordStatus.Should().Be(PractitionerPsvStatusCode.Complete);
        doc.PsvDetails.MdhhsSanctionedProviderCheck.Should().BeTrue();
        doc.PsvDetails.OfficeOfInspectorGeneralCheck.Should().BeTrue();
        doc.PsvDetails.SamGovCheck.Should().BeTrue();
    }

    [TestMethod]
    public async Task UpdateCredentialingProfile_Patch_Should_Omit_Unconfigured_RecordTypeId_And_Emit_CompleteChangeLog_Last()
    {
        ConfigureStandardOAuthMock();
        ConfigureRecordTypesMock();

        var practitionerId = Guid.NewGuid();
        var organizationId = Guid.NewGuid();

        var practitionerApi = Substitute.For<IPractitionerModuleApi>();
        practitionerApi.GetCanonicalSnapshotAsync(practitionerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatePractitionerSnapshot(practitionerId, isAmendment: false, educationCount: 1, licenseCount: 1)));

        var organizationApi = Substitute.For<IOrganizationModuleApi>();
        organizationApi.GetCanonicalSnapshotAsync(organizationId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreateOrganizationSnapshot(organizationId)));

        var documentsApi = Substitute.For<IDocumentsModuleApi>();
        documentsApi.GetHydratedBase64DocumentsAsync(Arg.Any<CredentialingEntityType>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<HydratedBase64DocumentDto>>([]));

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi.GenerateMdHhsChangeLogSummary(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>())
            .Returns("INITIAL: Profile ready");

        using var provider = BuildServiceProvider(practitionerApi, organizationApi, documentsApi, auditApi);
        await using var scope = provider.CreateAsyncScope();
        var workflow = scope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();

        var pracPreflight = await workflow.PreflightPushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);
        pracPreflight.IsSuccess.Should().BeTrue();

        using (var parsedPrac = JsonDocument.Parse(pracPreflight.Value.CompositeRequestPreviewJson))
        {
            var patchBody = parsedPrac.RootElement.GetProperty("compositeRequest")
                .EnumerateArray()
                .Single(req => req.GetProperty("referenceId").GetString() == "updateCredentialingProfile")
                .GetProperty("body");

            patchBody.TryGetProperty("RecordTypeId", out _).Should().BeFalse();
            var propertyNames = patchBody.EnumerateObject().Select(p => p.Name).ToList();
            propertyNames[^1].Should().Be("Complete_ChangeLog__c");
            propertyNames[^2].Should().Be("Attestation_by_the_applicant_of_the_corr__c");
        }

        var orgPreflight = await workflow.PreflightPushAsync(
            SalesforceSyncEntityType.Organization,
            organizationId,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);
        orgPreflight.IsSuccess.Should().BeTrue();

        using (var parsedOrg = JsonDocument.Parse(orgPreflight.Value.CompositeRequestPreviewJson))
        {
            var patchBody = parsedOrg.RootElement.GetProperty("compositeRequest")
                .EnumerateArray()
                .Single(req => req.GetProperty("referenceId").GetString() == "updateCredentialingProfile")
                .GetProperty("body");

            patchBody.TryGetProperty("RecordTypeId", out _).Should().BeFalse();
            var propertyNames = patchBody.EnumerateObject().Select(p => p.Name).ToList();
            propertyNames[^1].Should().Be("Complete_ChangeLog__c");
            propertyNames[^2].Should().Be("Attestation_by_the_applicant_of_the_corr__c");
        }

        // Verify explicit RecordTypeId override in SalesforceOptions is respected when configured
        using var overrideProvider = BuildServiceProvider(
            practitionerApi,
            organizationApi,
            documentsApi,
            auditApi,
            new Dictionary<string, string?>
            {
                ["Salesforce:PractitionerProfileRecordTypeId"] = "0128z0000004eJRAAY",
            });
        await using var overrideScope = overrideProvider.CreateAsyncScope();
        var overrideWorkflow = overrideScope.ServiceProvider.GetRequiredService<ISalesforceSyncWorkflowService>();
        var overridePreflight = await overrideWorkflow.PreflightPushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            SalesforceEnvironmentCode.Production,
            CancellationToken.None);
        overridePreflight.IsSuccess.Should().BeTrue();

        using var parsedOverride = JsonDocument.Parse(overridePreflight.Value.CompositeRequestPreviewJson);
        var overrideBody = parsedOverride.RootElement.GetProperty("compositeRequest")
            .EnumerateArray()
            .Single(req => req.GetProperty("referenceId").GetString() == "updateCredentialingProfile")
            .GetProperty("body");
        overrideBody.GetProperty("RecordTypeId").GetString().Should().Be("0128z0000004eJRAAY");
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

    private void ConfigureRecordTypesMock(bool includeDefaultEmptyPsvAndDocs = true)
    {
        _mockServer
            .Given(Request.Create()
                .WithPath("/services/data/v59.0/query/")
                .UsingGet()
                .WithParam("q", new WireMock.Matchers.RegexMatcher("RecordType")))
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

        if (includeDefaultEmptyPsvAndDocs)
        {
            _mockServer
                .Given(Request.Create()
                    .WithPath("/services/data/v59.0/query/")
                    .UsingGet()
                    .WithParam("q", new WireMock.Matchers.RegexMatcher("Primary_Source_Verification__c|ContentDocumentLink")))
                .RespondWith(Response.Create()
                    .WithStatusCode(200)
                    .WithHeader("Content-Type", "application/json")
                    .WithBody("""{ "totalSize": 0, "done": true, "records": [] }"""));
        }
    }

    [TestMethod]
    public async Task SalesforceApiClient_WithServiceDefaults_Should_Have_Infinite_HttpClientTimeout_And_Not_Retry_Composite_Post()
    {
        ConfigureStandardOAuthMock();

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/composite").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(500)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""[{"message":"Simulated composite server error","errorCode":"SERVER_ERROR"}]"""));

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/limits").UsingGet())
            .InScenario("GetRetryWithModuleDefaults")
            .WillSetStateTo("First503")
            .RespondWith(Response.Create().WithStatusCode(503));

        _mockServer
            .Given(Request.Create().WithPath("/services/data/v59.0/limits").UsingGet())
            .InScenario("GetRetryWithModuleDefaults")
            .WhenStateIs("First503")
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"DailyApiRequests":{"Max":100000,"Remaining":99999}}"""));

        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:MediSyncDb"] = "Server=(localdb)\\mssqllocaldb;Database=MediSync_SfDiTest;Trusted_Connection=True;",
            ["Salesforce:ActiveEnvironment"] = "Production",
            ["Salesforce:ApiVersion"] = "v59.0",
            ["Salesforce:TokenRefreshBufferSeconds"] = "300",
            ["Salesforce:BaseUrl"] = _mockServer.Url!,
            ["Salesforce:TokenUrl"] = $"{_mockServer.Url!}/services/oauth2/token",
            ["Salesforce:ClientId"] = "test-client-id",
            ["Salesforce:ClientSecret"] = "test-client-secret",
            ["Salesforce:Username"] = "integration.production@medisync.local",
            ["Salesforce:Password"] = "test-password",
        });

        builder.AddServiceDefaults();
        builder.Services.AddCommonApplication();
        builder.Services.AddCommonInfrastructure();
        builder.Services.AddSalesforceIntegrationModule(builder.Configuration);

        builder.Services.RemoveAll<IDbContextOptionsConfiguration<SalesforceIntegrationDbContext>>();
        builder.Services.RemoveAll<DbContextOptions<SalesforceIntegrationDbContext>>();
        builder.Services.AddDbContext<SalesforceIntegrationDbContext>(options =>
            options.UseInMemoryDatabase($"sf-resilience-it-{Guid.NewGuid():N}"));

        builder.Services.AddSingleton(Substitute.For<IPractitionerModuleApi>());
        builder.Services.AddSingleton(Substitute.For<IOrganizationModuleApi>());
        builder.Services.AddSingleton(Substitute.For<IDocumentsModuleApi>());
        builder.Services.AddSingleton(Substitute.For<ISubmissionsModuleApi>());
        builder.Services.AddSingleton(Substitute.For<IAuditModuleApi>());

        await using var app = builder.Build();
        await using var scope = app.Services.CreateAsyncScope();

        var httpClientFactory = scope.ServiceProvider.GetRequiredService<IHttpClientFactory>();
        using var configuredClient = httpClientFactory.CreateClient(nameof(SalesforceApiClient));
        configuredClient.Timeout.Should().Be(Timeout.InfiniteTimeSpan);

        var apiClient = scope.ServiceProvider.GetRequiredService<SalesforceApiClient>();

        // Non-idempotent composite POST must NOT be blindly retried on 500
        var postResult = await apiClient.PostJsonAsync(
            SalesforceEnvironmentCode.Production,
            "/services/data/v59.0/composite",
            new { allOrNone = true },
            CancellationToken.None);

        postResult.IsSuccess.Should().BeTrue();
        postResult.Value.StatusCode.Should().Be(500);
        _mockServer.LogEntries.Count(entry => entry.RequestMessage!.Path == "/services/data/v59.0/composite").Should().Be(1);

        // Idempotent GET continues to retry on transient 503
        var getResult = await apiClient.GetAsync(
            SalesforceEnvironmentCode.Production,
            "/services/data/v59.0/limits",
            CancellationToken.None);

        getResult.IsSuccess.Should().BeTrue();
        getResult.Value.StatusCode.Should().Be(200);
        _mockServer.LogEntries.Count(entry => entry.RequestMessage!.Path == "/services/data/v59.0/limits").Should().Be(2);
    }

    private ServiceProvider BuildServiceProvider(
        IPractitionerModuleApi practitionerApi,
        IOrganizationModuleApi organizationApi,
        IDocumentsModuleApi documentsApi,
        IAuditModuleApi auditApi,
        IReadOnlyDictionary<string, string?>? extraConfig = null,
        ILogger<SalesforceCompositeEngine>? compositeLogger = null,
        bool loadHostAppSettings = false)
    {
        var services = new ServiceCollection();
        var configValues = new Dictionary<string, string?>
        {
            ["Salesforce:ActiveEnvironment"] = "Production",
            ["Salesforce:ApiVersion"] = "v59.0",
            ["Salesforce:TokenRefreshBufferSeconds"] = "300",
            ["Salesforce:BaseUrl"] = _mockServer.Url!,
            ["Salesforce:TokenUrl"] = $"{_mockServer.Url!}/services/oauth2/token",
            ["Salesforce:ClientId"] = "test-client-id",
            ["Salesforce:ClientSecret"] = "test-client-secret",
            ["Salesforce:Username"] = "integration.production@medisync.local",
            ["Salesforce:Password"] = "test-password",
        };
        if (extraConfig is not null)
        {
            foreach (var pair in extraConfig)
            {
                configValues[pair.Key] = pair.Value;
            }
        }

        var configurationBuilder = new ConfigurationBuilder();
        if (loadHostAppSettings)
        {
            configurationBuilder.AddJsonFile(
                Path.Combine(AppContext.BaseDirectory, "appsettings.json"),
                optional: false,
                reloadOnChange: false);
        }

        var configuration = configurationBuilder
            .AddInMemoryCollection(configValues)
            .Build();

        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
        services.AddSingleton<SalesforceSecretProtector>();
        services.AddSingleton<SalesforceEnvironmentResolver>();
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
        if (compositeLogger is not null)
        {
            services.AddSingleton(compositeLogger);
        }
        services.AddScoped<SalesforceCompositeEngine>();
        services.AddScoped<SalesforceSyncOrchestratorService>();
        services.AddScoped<Modules.SalesforceIntegration.PublicApi.Abstractions.ISalesforceIntegrationModuleApi>(
            sp => sp.GetRequiredService<SalesforceSyncOrchestratorService>());
        services.AddScoped<ISalesforceSyncWorkflowService>(sp => sp.GetRequiredService<SalesforceSyncOrchestratorService>());
        services.AddScoped<ISalesforceSettingsWorkflowService>(sp => sp.GetRequiredService<SalesforceSyncOrchestratorService>());
        services.AddScoped<Modules.Submissions.Features.Abstractions.ISyncQueueWorkflowService, SyncQueueWorkflowService>();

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
            .Select(_ => new LicenseCertificationDto(
                LicenseCertificationTypeCode.License,
                "Social Worker",
                null, null, null, null,
                new DateOnly(2028, 1, 1),
                "Active",
                null))
            .ToArray();

        var doc = new PractitionerDocumentDto(
            new SubmissionDetailsDto(new DateOnly(2026, 12, 8), "aswin@medisync.local", null),
            new PractitionerIdentityDto("Ebony", null, "Reynolds", null, new DateOnly(1986, 5, 14), "384922043", "1124391891", false, null),
            new AddressDetailsDto("707 W. Milwaukee Ave", null, "Detroit", "MI", "48202", "Wayne"),
            new AddressDetailsDto(null, null, null, null, null, null),
            true,
            educations,
            [new PostGraduateTrainingDto("2799 W Grand Blvd, Detroit, MI", "Henry Ford", "Residency", "Psychiatry", new DateOnly(2016, 7, 1), new DateOnly(2018, 6, 30))],
            [new HospitalAffiliationDto("Henry Ford Behavioral", "Detroit, MI", "Active", new DateOnly(2020, 1, 1), null, true)],
            licenses,
            new ProfessionalBackgroundDto(["Adult Psych"], null, ["English"], "Yes", true, new DateOnly(2028, 1, 1), null, "Yes", new DateOnly(2028, 12, 31), null, null, "MDHHS Cultural Humility Course"),
            new WorkHistoryDto(true, null, "No", null, null, null, null),
            new DisclosuresAndAttestationsDto("Yes", null, "Yes", "Test drug explanation", "No", "Test license explanation", "No", "Test felony explanation", "No", "Test privilege loss explanation", true, "Ebony Reynolds", DateTime.UtcNow),
            new PsvDetailsDto("PSV-001", "Initial", PractitionerPsvStatusCode.Complete, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 8), new DateOnly(2028, 12, 8), "Jane Verifier", "CVO", "CARF", null, true, null, false, null, false, true, "Social Worker", null, false, null, false, null, false, null, false, null, false, null, true, null, true, null, true, null, true, null, true, null));

        return            new PractitionerSnapshotForSyncDto(
            practitionerId,
            "a20BZ000001PRAC001",
            "Ebony Reynolds",
            "384922043",
            "2043",
            "1124391891",
            PractitionerProfileStatusCode.Completed,
            PractitionerPsvStatusCode.Complete,
            PractitionerSyncStatusCode.NotSynced,
            doc,
            isAmendment ? doc : null);
    }

    private static OrganizationSnapshotForSyncDto CreateOrganizationSnapshot(Guid organizationId)
    {
        var doc = new OrganizationDocumentDto(
            new OrganizationSubmissionDetailsDto("aswin@medisync.local", null),
            new OrganizationDetailsSectionDto(
                "Detroit Wayne Integrated Health Clinic", "384922043", "1234567890",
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
                "Marcus Vance", DateTime.UtcNow),
            new OrganizationPsvSectionDto(
                "PSV-ORG-01", "Initial", new DateOnly(2028, 12, 8), false, null, null,
                OrganizationPsvStatusCode.Complete, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 8),
                "Jane Verifier", "CVO", "CARF", null,
                true, null, true, null, true, null, false, null, null,
                true, true, true, true));

        return new OrganizationSnapshotForSyncDto(
            organizationId,
            "a20ORG000000999",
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

    private static HydratedBase64DocumentDto CreateTestDocument(
        string ucDocTypeApiName,
        string fileName,
        DocumentCategoryCode category,
        UcDocumentTypeCode ucDocType,
        string? childItemKey = null) =>
        new(
            Guid.NewGuid(),
            ucDocTypeApiName,
            fileName,
            fileName,
            Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nTEST\n%%EOF")),
            256,
            category,
            UcDocumentType: ucDocType,
            ChildItemKey: childItemKey);

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add((logLevel, formatter(state, exception)));
        }
    }
}
