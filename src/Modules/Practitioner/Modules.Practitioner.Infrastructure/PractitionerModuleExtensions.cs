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
