using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Modules.Common.Infrastructure.Persistence;
using Modules.Common.Infrastructure.Persistence.Interceptors;
using Modules.SalesforceIntegration.Features;
using Modules.SalesforceIntegration.Features.Abstractions;
using Modules.SalesforceIntegration.Infrastructure.Abstractions;
using Modules.SalesforceIntegration.Infrastructure.Configuration;
using Modules.SalesforceIntegration.Infrastructure.Http;
using Modules.SalesforceIntegration.Infrastructure.Persistence;
using Modules.SalesforceIntegration.Infrastructure.Security;
using Modules.SalesforceIntegration.Infrastructure.Services;
using Modules.SalesforceIntegration.PublicApi.Abstractions;
using Polly;

namespace Modules.SalesforceIntegration.Infrastructure;

public static class SalesforceIntegrationModuleExtensions
{
    public static IServiceCollection AddSalesforceIntegrationModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSalesforceIntegrationFeatures();
        services.AddDistributedMemoryCache();
        services.AddDataProtection();
        services.AddSingleton<SalesforceSecretProtector>();
        services.AddSingleton<SalesforceEnvironmentResolver>();

        services.AddOptions<SalesforceOptions>()
            .Bind(configuration.GetSection(SalesforceOptions.SectionName));

        var connectionString = configuration.GetConnectionString("MediSyncDb")
            ?? "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;";

        services.AddDbContext<SalesforceIntegrationDbContext>((serviceProvider, optionsBuilder) =>
        {
            optionsBuilder
                .UseMediSyncSqlServer(connectionString, SalesforceIntegrationDbContext.SchemaName)
                .AddInterceptors(
                    serviceProvider.GetRequiredService<AuditableInterceptor>(),
                    serviceProvider.GetRequiredService<SoftDeleteInterceptor>());
        });

        services.AddScoped<ISalesforceIntegrationUnitOfWork>(serviceProvider =>
            serviceProvider.GetRequiredService<SalesforceIntegrationDbContext>());

        services.AddHttpClient<SalesforceTokenService>()
            .AddStandardResilienceHandler(resilienceOptions =>
            {
                resilienceOptions.Retry.MaxRetryAttempts = 3;
                resilienceOptions.Retry.Delay = TimeSpan.FromMilliseconds(200);
                resilienceOptions.Retry.BackoffType = DelayBackoffType.Exponential;
                resilienceOptions.Retry.UseJitter = true;
            });

        services.AddHttpClient<SalesforceApiClient>()
            .AddStandardResilienceHandler(resilienceOptions =>
            {
                resilienceOptions.Retry.MaxRetryAttempts = 4;
                resilienceOptions.Retry.Delay = TimeSpan.FromMilliseconds(250);
                resilienceOptions.Retry.BackoffType = DelayBackoffType.Exponential;
                resilienceOptions.Retry.UseJitter = true;
                resilienceOptions.Retry.ShouldHandle = async outcomeArgs =>
                {
                    if (outcomeArgs.Outcome.Exception is HttpRequestException)
                    {
                        return true;
                    }

                    var response = outcomeArgs.Outcome.Result;
                    if (response is null)
                    {
                        return false;
                    }

                    if (response.StatusCode == HttpStatusCode.TooManyRequests ||
                        response.StatusCode == HttpStatusCode.RequestTimeout ||
                        (int)response.StatusCode >= 500)
                    {
                        return true;
                    }

                    if (response.StatusCode == HttpStatusCode.Forbidden)
                    {
                        await response.Content.LoadIntoBufferAsync();
                        var body = await response.Content.ReadAsStringAsync(outcomeArgs.Context.CancellationToken);
                        return body.Contains("REQUEST_LIMIT_EXCEEDED", StringComparison.OrdinalIgnoreCase);
                    }

                    return false;
                };
            });

        services.AddScoped<SalesforceMetadataService>();
        services.AddScoped<SalesforceCompositeEngine>();
        services.AddScoped<SalesforceSyncOrchestratorService>();

        services.AddScoped<ISalesforceIntegrationModuleApi>(serviceProvider =>
            serviceProvider.GetRequiredService<SalesforceSyncOrchestratorService>());
        services.AddScoped<ISalesforceIntegrationReadService>(serviceProvider =>
            serviceProvider.GetRequiredService<SalesforceSyncOrchestratorService>());
        services.AddScoped<ISalesforceSyncWorkflowService>(serviceProvider =>
            serviceProvider.GetRequiredService<SalesforceSyncOrchestratorService>());
        services.AddScoped<ISalesforceSettingsWorkflowService>(serviceProvider =>
            serviceProvider.GetRequiredService<SalesforceSyncOrchestratorService>());

        return services;
    }
}
