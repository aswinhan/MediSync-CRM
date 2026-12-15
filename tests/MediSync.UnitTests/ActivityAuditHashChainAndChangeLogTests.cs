namespace MediSync.UnitTests;

[TestClass]
public sealed class ActivityAuditHashChainAndChangeLogTests
{
    [TestMethod]
    public async Task HashChain_Should_Verify_Intact_Chain_And_Detect_Tampering_At_Exact_Sequence()
    {
        var dbOptions = new DbContextOptionsBuilder<ActivityAuditDbContext>()
            .UseInMemoryDatabase($"audit-chain-{Guid.NewGuid():N}")
            .Options;

        await using var dbContext = new ActivityAuditDbContext(dbOptions);
        var memoryCache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var auditService = new AuditModuleApi(
            dbContext,
            memoryCache,
            new JsonDiffEngine(),
            new SystemDateTimeProvider());

        var targetId = Guid.NewGuid();
        var actorId = Guid.NewGuid();

        await auditService.RecordEventAsync(
            new RecordAuditEventRequest(
                actorId,
                "aswin@medisync.local",
                "SuperAdmin",
                "10.0.0.10",
                "corr-01",
                AuditCategoryCode.ProfileLifecycle,
                AuditActionCode.Created,
                "Practitioner",
                targetId,
                "Ebony Reynolds",
                null,
                null,
                """{"fullName":"Ebony Reynolds","taxId":"38-4922043"}"""),
            CancellationToken.None);

        await auditService.RecordEventAsync(
            new RecordAuditEventRequest(
                actorId,
                "aswin@medisync.local",
                "SuperAdmin",
                "10.0.0.10",
                "corr-02",
                AuditCategoryCode.ProfileLifecycle,
                AuditActionCode.Updated,
                "Practitioner",
                targetId,
                "Ebony Reynolds",
                null,
                """{"specialty":"MSW"}""",
                """{"specialty":"LMSW"}"""),
            CancellationToken.None);

        await auditService.RecordEventAsync(
            new RecordAuditEventRequest(
                actorId,
                "aswin@medisync.local",
                "SuperAdmin",
                "10.0.0.10",
                "corr-03",
                AuditCategoryCode.SalesforceIntegration,
                AuditActionCode.PushSucceeded,
                "Practitioner",
                targetId,
                "Ebony Reynolds",
                "Pushed Composite v59.0 payload"),
            CancellationToken.None);

        var intactResult = await auditService.VerifyHashChainAsync(CancellationToken.None);
        intactResult.IsSuccess.Should().BeTrue();
        intactResult.Value.IsValid.Should().BeTrue();
        intactResult.Value.VerifiedCount.Should().Be(3);
        intactResult.Value.BrokenAtSequenceNumber.Should().BeNull();

        // Simulate out-of-band tampering on sequence #2
        var secondRow = await dbContext.ActivityEvents
            .OrderBy(item => item.SequenceNumber)
            .Skip(1)
            .FirstAsync();

        dbContext.Entry(secondRow).Property(item => item.CurrentRowHash).CurrentValue = new string('f', 64);
        await dbContext.SaveChangesAsync();

        var tamperedResult = await auditService.VerifyHashChainAsync(CancellationToken.None);
        tamperedResult.IsSuccess.Should().BeTrue();
        tamperedResult.Value.IsValid.Should().BeFalse();
        tamperedResult.Value.VerifiedCount.Should().Be(1);
        tamperedResult.Value.BrokenAtSequenceNumber.Should().Be(secondRow.SequenceNumber);
    }

    [TestMethod]
    public async Task CoalescedDraftCheckpoint_Should_Suppress_Rapid_Autosaves_And_Flush_On_WizardExit()
    {
        var dbOptions = new DbContextOptionsBuilder<ActivityAuditDbContext>()
            .UseInMemoryDatabase($"audit-coalesce-{Guid.NewGuid():N}")
            .Options;

        await using var dbContext = new ActivityAuditDbContext(dbOptions);
        var memoryCache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var auditService = new AuditModuleApi(
            dbContext,
            memoryCache,
            new JsonDiffEngine(),
            new SystemDateTimeProvider());

        var actorId = Guid.NewGuid();
        var entityId = Guid.NewGuid();

        var firstAutosave = await auditService.RecordCoalescedDraftCheckpointAsync(
            new RecordDraftCheckpointRequest(
                actorId,
                "specialist@medisync.local",
                "CvoSpecialist",
                "10.0.0.12",
                "corr-auto-1",
                "Organization",
                entityId,
                "Great Lakes BH",
                1,
                IsWizardExit: false),
            CancellationToken.None);

        var secondAutosave = await auditService.RecordCoalescedDraftCheckpointAsync(
            new RecordDraftCheckpointRequest(
                actorId,
                "specialist@medisync.local",
                "CvoSpecialist",
                "10.0.0.12",
                "corr-auto-2",
                "Organization",
                entityId,
                "Great Lakes BH",
                2,
                IsWizardExit: false),
            CancellationToken.None);

        secondAutosave.Value.Should().Be(firstAutosave.Value);
        (await dbContext.ActivityEvents.CountAsync()).Should().Be(1);

        var wizardExitSave = await auditService.RecordCoalescedDraftCheckpointAsync(
            new RecordDraftCheckpointRequest(
                actorId,
                "specialist@medisync.local",
                "CvoSpecialist",
                "10.0.0.12",
                "corr-exit",
                "Organization",
                entityId,
                "Great Lakes BH",
                3,
                IsWizardExit: true),
            CancellationToken.None);

        wizardExitSave.Value.Should().NotBe(firstAutosave.Value);
        (await dbContext.ActivityEvents.CountAsync()).Should().Be(2);
    }

    [TestMethod]
    public void GenerateMdHhsChangeLogSummary_Should_Redact_Sensitive_Fields_And_Enforce_32000_Char_Cap()
    {
        var diffEngine = new JsonDiffEngine();

        var smallBefore = """{"legalName":"Old Org","taxId":"38-1111111","clientSecret":"abc","office":{"city":"Flint"}}""";
        var smallAfter = """{"legalName":"New Org","taxId":"38-2222222","clientSecret":"xyz","office":{"city":"Detroit"}}""";

        var summary = diffEngine.GenerateMdHhsChangeLogSummary(
            smallBefore,
            smallAfter,
            ["W-9", "Professional Liability COI"]);

        summary.Should().Contain("MDHHS Credentialing Change Summary:");
        summary.Should().Contain("Legal Name: \"Old Org\" -> \"New Org\"");
        summary.Should().Contain("Office → City: \"Flint\" -> \"Detroit\"");
        summary.Should().Contain("Document Attached/Updated: W-9");
        summary.Should().NotContain("38-1111111");
        summary.Should().NotContain("38-2222222");
        summary.Should().NotContain("abc");
        summary.Should().NotContain("xyz");

        // Verify strict 32,000-char cap on massive diffs
        var massiveBeforeEntries = Enumerable.Range(1, 700)
            .Select(index => $"\"field{index}\":\"{new string('a', 30)}\"");
        var massiveAfterEntries = Enumerable.Range(1, 700)
            .Select(index => $"\"field{index}\":\"{new string('b', 30)}\"");

        var massiveSummary = diffEngine.GenerateMdHhsChangeLogSummary(
            "{" + string.Join(',', massiveBeforeEntries) + "}",
            "{" + string.Join(',', massiveAfterEntries) + "}",
            ["Accreditation PDF"]);

        massiveSummary.Length.Should().BeLessThanOrEqualTo(JsonDiffEngine.SalesforceChangeLogMaxLength);
        massiveSummary.Should().Contain("truncated to comply with 32,000-char");
    }

    [TestMethod]
    public async Task Summary_ActionFilter_Sorting_And_ChangeLogPreview_Should_Work_Correctly()
    {
        var dbOptions = new DbContextOptionsBuilder<ActivityAuditDbContext>()
            .UseInMemoryDatabase($"audit-summary-{Guid.NewGuid():N}")
            .Options;

        await using var dbContext = new ActivityAuditDbContext(dbOptions);
        var memoryCache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var auditService = new AuditModuleApi(
            dbContext,
            memoryCache,
            new JsonDiffEngine(),
            new SystemDateTimeProvider());

        var actorId = Guid.NewGuid();
        var pracId = Guid.NewGuid();
        var orgId = Guid.NewGuid();

        await auditService.RecordEventAsync(
            new RecordAuditEventRequest(
                actorId, "aswin@medisync.local", "SuperAdmin", "127.0.0.1", "c-1",
                AuditCategoryCode.ProfileLifecycle, AuditActionCode.Created,
                "Practitioner", pracId, "Alexis Mitchell", "Created draft"),
            CancellationToken.None);

        var pushSucceededId = (await auditService.RecordEventAsync(
            new RecordAuditEventRequest(
                actorId, "aswin@medisync.local", "SuperAdmin", "127.0.0.1", "c-2",
                AuditCategoryCode.SalesforceIntegration, AuditActionCode.PushSucceeded,
                "Practitioner", pracId, "Ebony Reynolds", "Synced to SIT",
                PreviousSnapshotJson: """{"profileStatus":"Completed"}""",
                CurrentSnapshotJson: """{"profileStatus":"Published"}"""),
            CancellationToken.None)).Value;

        await auditService.RecordEventAsync(
            new RecordAuditEventRequest(
                actorId, "aswin@medisync.local", "SuperAdmin", "127.0.0.1", "c-3",
                AuditCategoryCode.SalesforceIntegration, AuditActionCode.PushFailed,
                "Organization", orgId, "Detroit Community Recovery Center", "Timeout"),
            CancellationToken.None);

        await auditService.RecordEventAsync(
            new RecordAuditEventRequest(
                actorId, "aswin@medisync.local", "SuperAdmin", "127.0.0.1", "c-4",
                AuditCategoryCode.SecurityRbac, AuditActionCode.UserRoleChanged,
                "User", actorId, "Samantha Reed", "Promoted to CvoSpecialist"),
            CancellationToken.None);

        var summaryResult = await auditService.GetSummaryAsync(actorId, hasFullAuditAccess: true, CancellationToken.None);
        summaryResult.IsSuccess.Should().BeTrue();
        summaryResult.Value.TotalLoggedEvents30d.Should().Be(4);
        summaryResult.Value.ProfilesCreatedAndPublished.Should().Be(2);
        summaryResult.Value.SalesforceDispatchesCount.Should().Be(2);
        summaryResult.Value.SalesforceSuccessRatePercent.Should().Be(50.0);
        summaryResult.Value.AdminDeletesAndRbacChangesCount.Should().Be(1);

        var filteredPaged = await auditService.GetPagedAuditEventsAsync(
            new Modules.ActivityAudit.Features.Abstractions.AuditQueryParameters(
                Search: null,
                Category: null,
                EntityType: null,
                EntityId: null,
                FromUtc: null,
                ToUtc: null,
                Page: 1,
                PageSize: 10,
                Action: AuditActionCode.PushSucceeded,
                SortBy: "entitydisplayname",
                SortDir: "asc"),
            actorId,
            hasFullAuditAccess: true,
            CancellationToken.None);

        filteredPaged.IsSuccess.Should().BeTrue();
        filteredPaged.Value.TotalCount.Should().Be(1);
        filteredPaged.Value.Items.Single().EntityDisplayName.Should().Be("Ebony Reynolds");

        var detailResult = await auditService.GetAuditEventByIdAsync(
            pushSucceededId,
            actorId,
            hasFullAuditAccess: true,
            CancellationToken.None);

        detailResult.IsSuccess.Should().BeTrue();
        detailResult.Value.BeforeAfterDiff.Should().ContainSingle(d => d.FieldPath == "profileStatus");
        detailResult.Value.CompleteChangeLogPreview.Should().Contain("MDHHS Complete_ChangeLog__c Preview");
        detailResult.Value.CompleteChangeLogPreview.Should().Contain("Completed");
        detailResult.Value.CompleteChangeLogPreview.Should().Contain("Published");
    }

    [TestMethod]
    public async Task UtcDateTimeConverters_And_CsvExport_Should_Preserve_UtcKind_And_Emit_Z_Suffix()
    {
        var converter = new Modules.Common.Infrastructure.Persistence.UtcDateTimeConverter();
        var providerConverter = converter.ConvertFromProviderTyped;
        var unspecified = new DateTime(2026, 12, 15, 14, 30, 0, DateTimeKind.Unspecified);
        var materialized = providerConverter(unspecified);
        materialized.Kind.Should().Be(DateTimeKind.Utc);
        materialized.Should().Be(new DateTime(2026, 12, 15, 14, 30, 0, DateTimeKind.Utc));

        var dbOptions = new DbContextOptionsBuilder<ActivityAuditDbContext>()
            .UseInMemoryDatabase($"audit-utc-csv-{Guid.NewGuid():N}")
            .Options;

        await using var dbContext = new ActivityAuditDbContext(dbOptions);
        var dateTimeProvider = Substitute.For<IDateTimeProvider>();
        dateTimeProvider.UtcNow.Returns(unspecified);

        var auditService = new AuditModuleApi(
            dbContext,
            new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())),
            new JsonDiffEngine(),
            dateTimeProvider);

        await auditService.RecordEventAsync(
            new RecordAuditEventRequest(
                Guid.NewGuid(),
                "aswin@medisync.local",
                "SuperAdmin",
                "127.0.0.1",
                "corr-utc-1",
                AuditCategoryCode.ProfileLifecycle,
                AuditActionCode.Created,
                "Practitioner",
                Guid.NewGuid(),
                "Test Practitioner",
                "Check UTC timestamp export"),
            CancellationToken.None);

        var csvResult = await auditService.ExportFilteredCsvAsync(
            new Modules.ActivityAudit.Features.Abstractions.AuditQueryParameters(
                Search: null,
                Category: null,
                EntityType: null,
                EntityId: null,
                FromUtc: null,
                ToUtc: null),
            Guid.NewGuid(),
            hasFullAuditAccess: true,
            CancellationToken.None);

        csvResult.IsSuccess.Should().BeTrue();
        Encoding.UTF8.GetString(csvResult.Value).Should().Contain("2026-12-15T14:30:00.0000000Z");
    }
}
