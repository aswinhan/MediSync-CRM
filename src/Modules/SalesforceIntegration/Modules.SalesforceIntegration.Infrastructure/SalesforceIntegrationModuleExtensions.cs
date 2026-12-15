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

#pragma warning disable EXTEXP0001
        services.AddHttpClient<SalesforceTokenService>(httpClient =>
            {
                httpClient.Timeout = Timeout.InfiniteTimeSpan;
            })
            .RemoveAllResilienceHandlers()
            .AddStandardResilienceHandler(resilienceOptions =>
            {
                resilienceOptions.AttemptTimeout.Timeout = TimeSpan.FromSeconds(30);
                resilienceOptions.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(2);
                resilienceOptions.CircuitBreaker.SamplingDuration = TimeSpan.FromMinutes(2);
                resilienceOptions.Retry.MaxRetryAttempts = 3;
                resilienceOptions.Retry.Delay = TimeSpan.FromMilliseconds(200);
                resilienceOptions.Retry.BackoffType = DelayBackoffType.Exponential;
                resilienceOptions.Retry.UseJitter = true;
            });

        services.AddHttpClient<SalesforceApiClient>(httpClient =>
            {
                httpClient.Timeout = Timeout.InfiniteTimeSpan;
            })
            .RemoveAllResilienceHandlers()
            .AddStandardResilienceHandler(resilienceOptions =>
#pragma warning restore EXTEXP0001
            {
                resilienceOptions.AttemptTimeout.Timeout = TimeSpan.FromMinutes(3);
                resilienceOptions.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(5);
                resilienceOptions.CircuitBreaker.SamplingDuration = TimeSpan.FromMinutes(6);
                resilienceOptions.Retry.MaxRetryAttempts = 4;
                resilienceOptions.Retry.Delay = TimeSpan.FromMilliseconds(250);
                resilienceOptions.Retry.BackoffType = DelayBackoffType.Exponential;
                resilienceOptions.Retry.UseJitter = true;
                resilienceOptions.Retry.ShouldHandle = async outcomeArgs =>
                {
                    var requestMessage = outcomeArgs.Context.GetRequestMessage()
                        ?? outcomeArgs.Outcome.Result?.RequestMessage;

                    // Do not blindly retry non-idempotent POST dispatches (Composite, Composite Graph, ContentVersion).
                    if (requestMessage?.Method == HttpMethod.Post)
                    {
                        return false;
                    }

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
        services.AddScoped<IMasterDataService, MasterDataService>();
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
