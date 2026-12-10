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
