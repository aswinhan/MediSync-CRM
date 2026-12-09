using FluentAssertions;
using FluentValidation;
using MediSync.Host.Seeding;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Modules.ActivityAudit.Features.Abstractions;
using Modules.ActivityAudit.Infrastructure.Diffing;
using Modules.ActivityAudit.Infrastructure.Persistence;
using Modules.ActivityAudit.Infrastructure.Services;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Infrastructure.Time;
using Modules.Documents.Features.Abstractions;
using Modules.Documents.Infrastructure.Persistence;
using Modules.Documents.Infrastructure.Services;
using Modules.Documents.PublicApi.Abstractions;
using Modules.Organization.Features.Abstractions;
using Modules.Organization.Infrastructure.Persistence;
using Modules.Organization.Infrastructure.Security;
using Modules.Organization.Infrastructure.Services;
using Modules.Organization.PublicApi.Abstractions;
using Modules.Organization.PublicApi.Contracts;
using Modules.Practitioner.Features.Abstractions;
using Modules.Practitioner.Infrastructure.Persistence;
using Modules.Practitioner.Infrastructure.Security;
using Modules.Practitioner.Infrastructure.Services;
using Modules.Practitioner.PublicApi.Abstractions;
using Modules.Practitioner.PublicApi.Contracts;
using Modules.SalesforceIntegration.Infrastructure.Persistence;
using Modules.Submissions.Infrastructure.Persistence;
using NSubstitute;
using Xunit;

namespace MediSync.IntegrationTests;

public sealed class DirectoryUniformAndSeedingTests
{
    [Fact]
    public async Task DevelopmentDataSeeder_Should_Seed_Profiles_And_Support_Uniform_Directory_And_Audit_Queries()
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

        // Seed twice to confirm idempotency
        await DevelopmentDataSeeder.SeedAsync(scope.ServiceProvider);
        await DevelopmentDataSeeder.SeedAsync(scope.ServiceProvider);

        var practitionerService = scope.ServiceProvider.GetRequiredService<IPractitionerWorkflowService>();
        var organizationService = scope.ServiceProvider.GetRequiredService<IOrganizationWorkflowService>();
        var documentsApi = scope.ServiceProvider.GetRequiredService<IDocumentsModuleApi>();
        var auditService = scope.ServiceProvider.GetRequiredService<IAuditQueryAndExportService>();

        // 1. Uniform Practitioners query & Summary DTO shape
        var pracAll = await practitionerService.QueryPagedAsync(
            new PractitionerQueryParameters(null, null, null, null, null, "displayname", "asc", 1, 25),
            CancellationToken.None);

        pracAll.IsSuccess.Should().BeTrue();
        pracAll.Value.TotalCount.Should().Be(3);
        pracAll.Value.Items.Select(p => p.DisplayName).Should().BeEquivalentTo(
            ["Alexis Mitchell", "Ebony Reynolds", "Marissa Preston"]);

        var ebonySummary = pracAll.Value.Items.Single(p => p.DisplayName == "Ebony Reynolds");
        ebonySummary.Email.Should().Be("ebony.reynolds@detroitwayne.org");
        ebonySummary.ProfileStatus.Should().Be("Published");
        ebonySummary.PsvStatus.Should().Be("Complete");
        ebonySummary.SyncStatus.Should().Be("Synced");
        ebonySummary.LastSyncedAtUtc.Should().NotBeNull();

        var pracExpiring30 = await practitionerService.QueryPagedAsync(
            new PractitionerQueryParameters(null, null, null, "30", null, null, null, 1, 25),
            CancellationToken.None);
        pracExpiring30.Value.Items.Should().ContainSingle(p => p.DisplayName == "Alexis Mitchell");

        // 2. Uniform Organizations query & Summary DTO shape
        var orgAll = await organizationService.QueryPagedAsync(
            new OrganizationQueryParameters(null, null, null, null, null, "legalorganizationname", "asc", 1, 25),
            CancellationToken.None);

        orgAll.IsSuccess.Should().BeTrue();
        orgAll.Value.TotalCount.Should().Be(3);
        orgAll.Value.Items.Select(o => o.LegalOrganizationName).Should().BeEquivalentTo(
        [
            "Detroit Community Recovery Center",
            "Great Lakes Behavioral Health Network",
            "Huron Valley Outpatient Services",
        ]);

        var greatLakes = orgAll.Value.Items.Single(o => o.LegalOrganizationName == "Great Lakes Behavioral Health Network");
        greatLakes.PrimaryContactName.Should().Be("John Smith");
        greatLakes.ProfileStatus.Should().Be("Published");
        greatLakes.PsvStatus.Should().Be("Complete");
        greatLakes.SyncStatus.Should().Be("Synced");
        greatLakes.LastSyncedAtUtc.Should().NotBeNull();

        var orgExpiring30 = await organizationService.QueryPagedAsync(
            new OrganizationQueryParameters(null, null, null, "30", null, null, null, 1, 25),
            CancellationToken.None);
        orgExpiring30.Value.Items.Should().ContainSingle(o => o.LegalOrganizationName == "Detroit Community Recovery Center");

        // 3. Seeded Documents Vault & ActivityAudit Integrity
        var vaultSummary = await documentsApi.GetDocumentVaultSummaryAsync(CancellationToken.None);
        vaultSummary.IsSuccess.Should().BeTrue();
        vaultSummary.Value.TotalActivePdfs.Should().Be(6);

        var auditChain = await auditService.VerifyHashChainAsync(CancellationToken.None);
        auditChain.IsSuccess.Should().BeTrue();
        auditChain.Value.IsValid.Should().BeTrue();
        auditChain.Value.VerifiedCount.Should().Be(5);

        var auditSummary = await auditService.GetSummaryAsync(Guid.NewGuid(), hasFullAuditAccess: true, CancellationToken.None);
        auditSummary.IsSuccess.Should().BeTrue();
        auditSummary.Value.TotalLoggedEvents30d.Should().Be(5);
        auditSummary.Value.SalesforceDispatchesCount.Should().Be(2);
        auditSummary.Value.SalesforceSuccessRatePercent.Should().Be(100.0);
    }
}
