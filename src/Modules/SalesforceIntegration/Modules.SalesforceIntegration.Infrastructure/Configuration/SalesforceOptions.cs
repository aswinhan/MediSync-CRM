using Modules.SalesforceIntegration.PublicApi.Contracts;

namespace Modules.SalesforceIntegration.Infrastructure.Configuration;

public sealed class SalesforceOptions
{
    public const string SectionName = "Salesforce";

    public SalesforceEnvironmentCode ActiveEnvironment { get; set; } = SalesforceEnvironmentCode.SIT;

    public string ApiVersion { get; set; } = "v59.0";

    public int TokenRefreshBufferSeconds { get; set; } = 300;

    public Dictionary<string, SalesforceEnvironmentEndpointOptions> Environments { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public SalesforceEnvironmentEndpointOptions ResolveEnvironment(SalesforceEnvironmentCode environment)
    {
        var key = environment.ToString();
        if (Environments.TryGetValue(key, out var configured) && configured is not null)
        {
            return configured;
        }

        return new SalesforceEnvironmentEndpointOptions();
    }
}

public sealed class SalesforceEnvironmentEndpointOptions
{
    public string BaseUrl { get; set; } = string.Empty;

    public string TokenUrl { get; set; } = string.Empty;

    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;

    public string ApiVersion { get; set; } = "v59.0";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(BaseUrl) &&
        !string.IsNullOrWhiteSpace(TokenUrl) &&
        !string.IsNullOrWhiteSpace(ClientId) &&
        !string.IsNullOrWhiteSpace(ClientSecret);
}
