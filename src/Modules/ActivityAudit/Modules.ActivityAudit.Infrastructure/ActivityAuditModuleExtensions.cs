using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Modules.ActivityAudit.Features;
using Modules.ActivityAudit.Features.Abstractions;
using Modules.ActivityAudit.Infrastructure.Abstractions;
using Modules.ActivityAudit.Infrastructure.Diffing;
using Modules.ActivityAudit.Infrastructure.Persistence;
using Modules.ActivityAudit.Infrastructure.Services;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.Common.Infrastructure.Persistence;
using Modules.Common.Infrastructure.Persistence.Interceptors;

namespace Modules.ActivityAudit.Infrastructure;

public static class ActivityAuditModuleExtensions
{
    public static IServiceCollection AddActivityAuditModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddActivityAuditFeatures();

        var connectionString = configuration.GetConnectionString("MediSyncDb")
            ?? "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;";

        services.AddDbContext<ActivityAuditDbContext>((serviceProvider, optionsBuilder) =>
        {
            optionsBuilder
                .UseMediSyncSqlServer(connectionString, ActivityAuditDbContext.SchemaName)
                .AddInterceptors(
                    serviceProvider.GetRequiredService<AuditableInterceptor>(),
                    serviceProvider.GetRequiredService<SoftDeleteInterceptor>());
        });

        services.AddScoped<IActivityAuditUnitOfWork>(serviceProvider =>
            serviceProvider.GetRequiredService<ActivityAuditDbContext>());

        services.AddOptions<MemoryDistributedCacheOptions>();
        services.TryAddSingleton<IDistributedCache, MemoryDistributedCache>();

        services.TryAddSingleton<JsonDiffEngine>();
        services.TryAddScoped<AuditModuleApi>();
        services.TryAddScoped<IAuditModuleApi>(serviceProvider =>
            serviceProvider.GetRequiredService<AuditModuleApi>());
        services.TryAddScoped<IAuditQueryAndExportService>(serviceProvider =>
            serviceProvider.GetRequiredService<AuditModuleApi>());
        services.TryAddScoped<IActivityAuditModuleApi>(serviceProvider =>
            serviceProvider.GetRequiredService<AuditModuleApi>());

        return services;
    }
}
