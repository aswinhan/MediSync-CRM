namespace MediSync.IntegrationTests;

[TestClass]
public sealed class DirectoryUniformAndSeedingTests
{
    [TestMethod]
    public async Task MasterPicklistSeeder_Should_Seed_Complete_WorkbookCatalogIdempotently()
    {
        var options = new DbContextOptionsBuilder<SalesforceIntegrationDbContext>()
            .UseInMemoryDatabase($"master-data-{Guid.NewGuid():N}")
            .Options;
        await using var dbContext = new SalesforceIntegrationDbContext(options);

        await MasterPicklistSeeder.SeedAsync(dbContext);
        await MasterPicklistSeeder.SeedAsync(dbContext);

        var nursingRows = await dbContext.MasterPicklistItems
            .Where(item => item.Category == "NursingCertification")
            .ToArrayAsync();
        nursingRows.Should().HaveCount(187);
        nursingRows.Should().Contain(item =>
            item.Code == "RN-BC" &&
            item.Label == "Cardiac-Vascular Nursing" &&
            item.SubCategoryOrOrg == "www.nursingworld.org");
        nursingRows.Where(item => item.Code == "RN-BC").Select(item => item.Label)
            .Should().Contain(new[] { "Cardiac-Vascular Nursing", "Ambulatory Care Nursing" });

        var languages = await dbContext.MasterPicklistItems
            .Where(item => item.Category == "LanguageSpoken")
            .Select(item => item.Code)
            .ToArrayAsync();
        languages.Should().Contain(new[] { "Kurdish/Kurdî", "Volapük", "Võro" });
        languages.Should().NotContain(language => language.Contains("Ã", StringComparison.Ordinal));

        var categoryCounts = await dbContext.MasterPicklistItems
            .GroupBy(item => item.Category)
            .Select(group => new { Category = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Category, group => group.Count);
        categoryCounts["BoardCertification"].Should().Be(20);
        categoryCounts["LaraLicenseType"].Should().Be(23);
        categoryCounts["AccessibilityAccommodation"].Should().Be(21);
    }

    [TestMethod]
    public async Task EmptyDatabase_Should_NotExposeLegacyDemoProfilesDocumentsOrAuditRows()
    {
        var services = new ServiceCollection();
        var tag = Guid.NewGuid().ToString("N");

        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
        services.AddDistributedMemoryCache();

        services.AddDbContext<PractitionerDbContext>(options => options.UseInMemoryDatabase($"seed-prac-{tag}"));
        services.AddDbContext<OrganizationDbContext>(options => options.UseInMemoryDatabase($"seed-org-{tag}"));
        services.AddDbContext<DocumentsDbContext>(options => options.UseInMemoryDatabase($"seed-doc-{tag}"));
        services.AddDbContext<SubmissionsDbContext>(options => options.UseInMemoryDatabase($"seed-sub-{tag}"));
        services.AddDbContext<SalesforceIntegrationDbContext>(options => options.UseInMemoryDatabase($"seed-sf-{tag}"));
        services.AddDbContext<ActivityAuditDbContext>(options => options.UseInMemoryDatabase($"seed-aud-{tag}"));

        services.AddSingleton<TaxIdProtector>();
        services.AddSingleton<OrganizationTaxIdProtector>();
        services.AddSingleton<JsonDiffEngine>();
        services.AddSingleton(Substitute.For<IDocumentBinaryStore>());

        var hostEnv = Substitute.For<IHostEnvironment>();
        hostEnv.EnvironmentName.Returns("Development");
        services.AddSingleton(hostEnv);

        services.AddSingleton(Substitute.For<IValidator<PatchPractitionerDraftRequest>>());
        services.AddSingleton(Substitute.For<IValidator<PractitionerDocumentDto>>());
        services.AddSingleton(Substitute.For<IValidator<PatchOrganizationDraftRequest>>());
        services.AddSingleton(Substitute.For<IValidator<OrganizationDocumentDto>>());

        services.AddScoped<AuditModuleApi>();
        services.AddScoped<IAuditModuleApi>(sp => sp.GetRequiredService<AuditModuleApi>());
        services.AddScoped<IAuditQueryAndExportService>(sp => sp.GetRequiredService<AuditModuleApi>());

        services.AddScoped<DocumentsModuleApi>();
        services.AddScoped<IDocumentsModuleApi>(sp => sp.GetRequiredService<DocumentsModuleApi>());
        services.AddScoped<DocumentsWorkflowAndApiService>();

        services.AddScoped<PractitionerWorkflowAndApiService>();
        services.AddScoped<IPractitionerModuleApi>(sp => sp.GetRequiredService<PractitionerWorkflowAndApiService>());
        services.AddScoped<IPractitionerWorkflowService>(sp => sp.GetRequiredService<PractitionerWorkflowAndApiService>());

        services.AddScoped<OrganizationWorkflowAndApiService>();
        services.AddScoped<IOrganizationModuleApi>(sp => sp.GetRequiredService<OrganizationWorkflowAndApiService>());
        services.AddScoped<IOrganizationWorkflowService>(sp => sp.GetRequiredService<OrganizationWorkflowAndApiService>());

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var practitionerService = scope.ServiceProvider.GetRequiredService<IPractitionerWorkflowService>();
        var organizationService = scope.ServiceProvider.GetRequiredService<IOrganizationWorkflowService>();
        var documentsApi = scope.ServiceProvider.GetRequiredService<IDocumentsModuleApi>();
        var auditService = scope.ServiceProvider.GetRequiredService<IAuditQueryAndExportService>();

        var pracAll = await practitionerService.QueryPagedAsync(
            new PractitionerQueryParameters(null, null, null, null, null, "displayname", "asc", 1, 25),
            CancellationToken.None);

        pracAll.IsSuccess.Should().BeTrue();
        pracAll.Value.TotalCount.Should().Be(0);
        pracAll.Value.Items.Should().BeEmpty();

        var pracExpiring30 = await practitionerService.QueryPagedAsync(
            new PractitionerQueryParameters(null, null, null, "30", null, null, null, 1, 25),
            CancellationToken.None);
        pracExpiring30.Value.Items.Should().BeEmpty();

        var orgAll = await organizationService.QueryPagedAsync(
            new OrganizationQueryParameters(null, null, null, null, null, "legalorganizationname", "asc", 1, 25),
            CancellationToken.None);

        orgAll.IsSuccess.Should().BeTrue();
        orgAll.Value.TotalCount.Should().Be(0);
        orgAll.Value.Items.Should().BeEmpty();

        var orgExpiring30 = await organizationService.QueryPagedAsync(
            new OrganizationQueryParameters(null, null, null, "30", null, null, null, 1, 25),
            CancellationToken.None);
        orgExpiring30.Value.Items.Should().BeEmpty();

        var vaultSummary = await documentsApi.GetDocumentVaultSummaryAsync(CancellationToken.None);
        vaultSummary.IsSuccess.Should().BeTrue();
        vaultSummary.Value.TotalActivePdfs.Should().Be(0);

        var auditChain = await auditService.VerifyHashChainAsync(CancellationToken.None);
        auditChain.IsSuccess.Should().BeTrue();
        auditChain.Value.IsValid.Should().BeTrue();
        auditChain.Value.VerifiedCount.Should().Be(0);

        var auditSummary = await auditService.GetSummaryAsync(Guid.NewGuid(), hasFullAuditAccess: true, CancellationToken.None);
        auditSummary.IsSuccess.Should().BeTrue();
        auditSummary.Value.TotalLoggedEvents30d.Should().Be(0);
        auditSummary.Value.SalesforceDispatchesCount.Should().Be(0);
    }

    [TestMethod]
    public void All_Seven_Module_DbContexts_Should_Have_Migrations_And_Zero_Pending_Model_Changes_At_Runtime()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:MediSyncDb"] =
                    "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddCommonApplication();
        services.AddCommonInfrastructure();
        services.AddIdentityAccessModule(configuration);
        services.AddPractitionerModule(configuration);
        services.AddOrganizationModule(configuration);
        services.AddDocumentsModule(configuration);
        services.AddSubmissionsModule(configuration);
        services.AddSalesforceIntegrationModule(configuration);
        services.AddActivityAuditModule(configuration);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        DbContext[] contexts =
        [
            scope.ServiceProvider.GetRequiredService<IdentityAccessDbContext>(),
            scope.ServiceProvider.GetRequiredService<ActivityAuditDbContext>(),
            scope.ServiceProvider.GetRequiredService<DocumentsDbContext>(),
            scope.ServiceProvider.GetRequiredService<PractitionerDbContext>(),
            scope.ServiceProvider.GetRequiredService<OrganizationDbContext>(),
            scope.ServiceProvider.GetRequiredService<SalesforceIntegrationDbContext>(),
            scope.ServiceProvider.GetRequiredService<SubmissionsDbContext>(),
        ];

        foreach (var dbContext in contexts)
        {
            dbContext.Database.IsRelational().Should().BeTrue($"{dbContext.GetType().Name} must use SQL Server");
            dbContext.Database.GetMigrations().Should().NotBeEmpty($"{dbContext.GetType().Name} must discover compiled EF migrations");
            dbContext.Database.HasPendingModelChanges().Should().BeFalse($"{dbContext.GetType().Name} must match its compiled snapshot at runtime");
            var historyTable = dbContext.GetService<IHistoryRepository>();
            historyTable.Should().NotBeNull();
        }
    }

    [TestMethod]
    public async Task SwaggerDocument_Should_Expose_Csrf_Header_On_Mutating_Protected_Endpoints()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:MediSyncDb"] =
                    "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;",
            })
            .Build();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddConfiguration(configuration);
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new() { Title = "MediSync Test", Version = "v1" });
            options.OperationFilter<CsrfHeaderOperationFilter>();
        });

        builder.Services.AddCommonApplication();
        builder.Services.AddCommonInfrastructure();
        builder.Services.AddIdentityAccessModule(builder.Configuration);
        builder.Services.AddPractitionerModule(builder.Configuration);
        builder.Services.AddOrganizationModule(builder.Configuration);
        builder.Services.AddDocumentsModule(builder.Configuration);
        builder.Services.AddSubmissionsModule(builder.Configuration);
        builder.Services.AddSalesforceIntegrationModule(builder.Configuration);
        builder.Services.AddActivityAuditModule(builder.Configuration);
        builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblies(
            IdentityAccessFeaturesAssembly.Reference,
            PractitionerFeaturesAssembly.Reference,
            OrganizationFeaturesAssembly.Reference,
            DocumentsFeaturesAssembly.Reference,
            SubmissionsFeaturesAssembly.Reference,
            SalesforceIntegrationFeaturesAssembly.Reference,
            ActivityAuditFeaturesAssembly.Reference));

        builder.Services.AddApiEndpointsFromAssemblies(
            IdentityAccessFeaturesAssembly.Reference,
            PractitionerFeaturesAssembly.Reference,
            OrganizationFeaturesAssembly.Reference,
            DocumentsFeaturesAssembly.Reference,
            SubmissionsFeaturesAssembly.Reference,
            SalesforceIntegrationFeaturesAssembly.Reference,
            ActivityAuditFeaturesAssembly.Reference);

        await using var app = builder.Build();
        app.UseSwagger();
        var apiGroup = app.MapGroup("/api/v1");
        app.MapRegisteredApiEndpoints(apiGroup);
        await app.StartAsync();

        var client = app.GetTestClient();
        var swaggerJson = await client.GetStringAsync("/swagger/v1/swagger.json");
        using var jsonDoc = System.Text.Json.JsonDocument.Parse(swaggerJson);
        var paths = jsonDoc.RootElement.GetProperty("paths");

        paths.TryGetProperty("/api/v1/rbac/users/{userId}/role", out var rolePath).Should().BeTrue();
        var putOp = rolePath.GetProperty("put");
        var putParams = putOp.GetProperty("parameters").EnumerateArray().ToArray();

        putParams.Should().Contain(param =>
            param.GetProperty("name").GetString() == "X-CSRF-TOKEN" &&
            param.GetProperty("in").GetString() == "header" &&
            param.GetProperty("schema").GetProperty("type").GetString() == "string");

        var loginPost = paths.GetProperty("/api/v1/auth/login").GetProperty("post");
        if (loginPost.TryGetProperty("parameters", out var loginParams))
        {
            loginParams.EnumerateArray().Should().NotContain(param =>
                param.GetProperty("name").GetString() == "X-CSRF-TOKEN");
        }

        var practitionersGet = paths.GetProperty("/api/v1/practitioners").GetProperty("get");
        if (practitionersGet.TryGetProperty("parameters", out var pracParams))
        {
            pracParams.EnumerateArray().Should().NotContain(param =>
                param.GetProperty("name").GetString() == "X-CSRF-TOKEN");
        }
    }
}
