namespace Modules.Submissions.Infrastructure;

public static class SubmissionsModuleExtensions
{
    public static IServiceCollection AddSubmissionsModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSubmissionsFeatures();

        var connectionString = configuration.GetConnectionString("MediSyncDb")
            ?? "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;";

        services.AddDbContext<SubmissionsDbContext>((serviceProvider, optionsBuilder) =>
        {
            optionsBuilder
                .UseMediSyncSqlServer(connectionString, SubmissionsDbContext.SchemaName)
                .AddInterceptors(
                    serviceProvider.GetRequiredService<AuditableInterceptor>(),
                    serviceProvider.GetRequiredService<SoftDeleteInterceptor>());
        });

        services.AddScoped<ISubmissionsUnitOfWork>(serviceProvider =>
            serviceProvider.GetRequiredService<SubmissionsDbContext>());

        services.AddScoped<SubmissionsService>();
        services.AddScoped<ISubmissionsModuleApi>(serviceProvider =>
            serviceProvider.GetRequiredService<SubmissionsService>());
        services.AddScoped<ISubmissionsReadService>(serviceProvider =>
            serviceProvider.GetRequiredService<SubmissionsService>());
        services.AddScoped<ISyncQueueWorkflowService, SyncQueueWorkflowService>();

        return services;
    }
}
