using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Modules.Common.Infrastructure.Persistence;
using Modules.Common.Infrastructure.Persistence.Interceptors;
using Modules.Practitioner.Features;
using Modules.Practitioner.Features.Abstractions;
using Modules.Practitioner.Infrastructure.Abstractions;
using Modules.Practitioner.Infrastructure.Persistence;
using Modules.Practitioner.Infrastructure.Security;
using Modules.Practitioner.Infrastructure.Services;
using Modules.Practitioner.PublicApi.Abstractions;

namespace Modules.Practitioner.Infrastructure;

public static class PractitionerModuleExtensions
{
    public static IServiceCollection AddPractitionerModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddPractitionerFeatures();
        services.AddDataProtection();

        var connectionString = configuration.GetConnectionString("MediSyncDb")
            ?? "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;";

        services.AddDbContext<PractitionerDbContext>((serviceProvider, optionsBuilder) =>
        {
            optionsBuilder
                .UseMediSyncSqlServer(connectionString, PractitionerDbContext.SchemaName)
                .AddInterceptors(
                    serviceProvider.GetRequiredService<AuditableInterceptor>(),
                    serviceProvider.GetRequiredService<SoftDeleteInterceptor>());
        });

        services.AddScoped<IPractitionerUnitOfWork>(serviceProvider =>
            serviceProvider.GetRequiredService<PractitionerDbContext>());

        services.TryAddSingleton<TaxIdProtector>();
        services.TryAddScoped<PractitionerWorkflowAndApiService>();
        services.TryAddScoped<IPractitionerModuleApi>(serviceProvider =>
            serviceProvider.GetRequiredService<PractitionerWorkflowAndApiService>());
        services.TryAddScoped<IPractitionerWorkflowService>(serviceProvider =>
            serviceProvider.GetRequiredService<PractitionerWorkflowAndApiService>());
        services.TryAddScoped<IPractitionerReadService>(serviceProvider =>
            serviceProvider.GetRequiredService<PractitionerWorkflowAndApiService>());

        return services;
    }
}
