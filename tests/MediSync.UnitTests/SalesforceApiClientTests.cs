using System.Net;
using Modules.SalesforceIntegration.Domain;
using Modules.SalesforceIntegration.Domain.Enums;
using Modules.SalesforceIntegration.Infrastructure;
using Modules.SalesforceIntegration.Infrastructure.Configuration;
using Modules.SalesforceIntegration.Infrastructure.Http;
using Modules.SalesforceIntegration.Infrastructure.Persistence;
using Modules.SalesforceIntegration.Infrastructure.Security;
using Modules.SalesforceIntegration.Infrastructure.Services;
using Modules.SalesforceIntegration.PublicApi.Contracts;
using Polly.Timeout;

namespace MediSync.UnitTests;

[TestClass]
public sealed class SalesforceApiClientTests
{
    [TestMethod]
    public async Task ExecuteAuthenticatedRequestAsync_Should_Return_TimeoutFailure_On_TimeoutRejectedException_And_NonCallerTaskCanceledException()
    {
        var tokenCache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var tokenKey = SalesforceTokenService.BuildCacheKey(SalesforceEnvironmentCode.Production);
        await tokenCache.SetStringAsync(
            tokenKey,
            JsonSerializer.Serialize(new
            {
                AccessToken = "cached-token",
                ExpiresAtUtc = DateTime.UtcNow.AddHours(1),
            }));

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Salesforce:ActiveEnvironment"] = "Production",
                ["Salesforce:BaseUrl"] = "https://example.salesforce.test",
                ["Salesforce:TokenUrl"] = "https://example.salesforce.test/services/oauth2/token",
                ["Salesforce:ClientId"] = "client-id",
                ["Salesforce:ClientSecret"] = "client-secret",
            })
            .Build();

        var dbOptions = new DbContextOptionsBuilder<SalesforceIntegrationDbContext>()
            .UseInMemoryDatabase($"sf-timeout-unit-{Guid.NewGuid():N}")
            .Options;
        await using var dbContext = new SalesforceIntegrationDbContext(dbOptions);

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton<IDistributedCache>(tokenCache);
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
        services.AddSingleton<SalesforceSecretProtector>();
        services.AddSingleton<SalesforceEnvironmentResolver>();
        services.AddSingleton(dbContext);
        services.AddOptions<SalesforceOptions>().Bind(config.GetSection(SalesforceOptions.SectionName));
        services.AddHttpClient<SalesforceTokenService>();

        var handler = new StubDelegatingHandler();
        services.AddSingleton(handler);
        services.AddHttpClient<SalesforceApiClient>()
            .ConfigurePrimaryHttpMessageHandler(sp => sp.GetRequiredService<StubDelegatingHandler>());

        await using var provider = services.BuildServiceProvider();
        var apiClient = provider.GetRequiredService<SalesforceApiClient>();

        // 1. Polly TimeoutRejectedException -> structured Result.Failure
        handler.Handler = (_, _) => throw new TimeoutRejectedException("Polly attempt timed out after 30s");
        var pollyTimeoutResult = await apiClient.PostJsonAsync(
            SalesforceEnvironmentCode.Production,
            "/services/data/v59.0/composite",
            new { allOrNone = true },
            CancellationToken.None);

        pollyTimeoutResult.IsFailure.Should().BeTrue();
        pollyTimeoutResult.Error.Code.Should().Be("Salesforce.RequestTimeout");
        pollyTimeoutResult.Error.Description.Should().Contain("/services/data/v59.0/composite");

        // 2. Internal HttpClient TaskCanceledException when caller token was NOT canceled -> structured Result.Failure
        handler.Handler = (_, _) => throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout.");
        var taskCanceledTimeoutResult = await apiClient.PostJsonAsync(
            SalesforceEnvironmentCode.Production,
            "/services/data/v59.0/composite/graph",
            new { graphs = Array.Empty<object>() },
            CancellationToken.None);

        taskCanceledTimeoutResult.IsFailure.Should().BeTrue();
        taskCanceledTimeoutResult.Error.Code.Should().Be("Salesforce.RequestTimeout");
        taskCanceledTimeoutResult.Error.Description.Should().Contain("/services/data/v59.0/composite/graph");

        // 3. Caller-initiated cancellation -> still propagates OperationCanceledException/TaskCanceledException
        using var callerCts = new CancellationTokenSource();
        callerCts.Cancel();
        handler.Handler = (_, ct) => Task.FromCanceled<HttpResponseMessage>(ct);

        Func<Task> callerCanceledAction = () => apiClient.GetAsync(
            SalesforceEnvironmentCode.Production,
            "/services/data/v59.0/limits",
            callerCts.Token);

        await callerCanceledAction.Should().ThrowAsync<OperationCanceledException>();
    }

    private sealed class StubDelegatingHandler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Handler { get; set; } =
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Handler(request, cancellationToken);
    }
}
