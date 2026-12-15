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
        services.TryAddSingleton<ISqlDatabaseBackupExecutor, SqlDatabaseBackupExecutor>();
        services.TryAddScoped<AuditModuleApi>();
        services.TryAddScoped<IAuditModuleApi>(serviceProvider =>
            serviceProvider.GetRequiredService<AuditModuleApi>());
        services.TryAddScoped<IAuditQueryAndExportService>(serviceProvider =>
            serviceProvider.GetRequiredService<AuditModuleApi>());
        services.TryAddScoped<IActivityAuditModuleApi>(serviceProvider =>
            serviceProvider.GetRequiredService<AuditModuleApi>());
        services.TryAddScoped<IDatabaseBackupService, DatabaseBackupService>();

        return services;
    }
}
