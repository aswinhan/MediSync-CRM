using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Modules.Common.Infrastructure.Persistence;
using Modules.Common.Infrastructure.Persistence.Interceptors;
using Modules.Organization.Features;
using Modules.Organization.Features.Abstractions;
using Modules.Organization.Infrastructure.Abstractions;
using Modules.Organization.Infrastructure.Persistence;
using Modules.Organization.Infrastructure.Security;
using Modules.Organization.Infrastructure.Services;
using Modules.Organization.PublicApi.Abstractions;

namespace Modules.Organization.Infrastructure;

public static class OrganizationModuleExtensions
{
    public static IServiceCollection AddOrganizationModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOrganizationFeatures();
        services.AddDataProtection();

        var connectionString = configuration.GetConnectionString("MediSyncDb")
            ?? "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;";

        services.AddDbContext<OrganizationDbContext>((serviceProvider, optionsBuilder) =>
        {
            optionsBuilder
                .UseMediSyncSqlServer(connectionString, OrganizationDbContext.SchemaName)
                .AddInterceptors(
                    serviceProvider.GetRequiredService<AuditableInterceptor>(),
                    serviceProvider.GetRequiredService<SoftDeleteInterceptor>());
        });

        services.TryAddSingleton<OrganizationTaxIdProtector>();

        services.AddScoped<IOrganizationUnitOfWork>(serviceProvider =>
            serviceProvider.GetRequiredService<OrganizationDbContext>());

        services.AddScoped<OrganizationWorkflowAndApiService>();
        services.AddScoped<IOrganizationModuleApi>(serviceProvider =>
            serviceProvider.GetRequiredService<OrganizationWorkflowAndApiService>());
        services.AddScoped<IOrganizationWorkflowService>(serviceProvider =>
            serviceProvider.GetRequiredService<OrganizationWorkflowAndApiService>());
        services.AddScoped<IOrganizationReadService>(serviceProvider =>
            serviceProvider.GetRequiredService<OrganizationWorkflowAndApiService>());

        return services;
    }
}
