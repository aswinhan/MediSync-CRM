namespace Modules.SalesforceIntegration.Domain.Entities;

public sealed class SalesforceEnvironmentConfigEntity : ISalesforceIntegrationDomainEntity
{
    public const string DefaultApiVersion = "v59.0";

    public Guid Id { get; init; }

    public string EnvironmentKey { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    public string BaseUrl { get; private set; } = string.Empty;

    public string TokenUrl { get; private set; } = string.Empty;

    public string ApiVersion { get; private set; } = DefaultApiVersion;

    public string ClientId { get; private set; } = string.Empty;

    public string? ClientSecretEncrypted { get; private set; }

    public string IntegrationUsername { get; private set; } = string.Empty;

    public string? IntegrationPasswordEncrypted { get; private set; }

    public bool IsActiveEnvironment { get; private set; }

    public DateTime? LastConnectionTestUtc { get; private set; }

    public bool? LastConnectionTestSucceeded { get; private set; }

    public DateTime? LastCatalogSyncUtc { get; private set; }

    public int ActiveServiceListingCount { get; private set; }

    public string? ModifiedBy { get; private set; }

    public DateTime? ModifiedOnUtc { get; private set; }

    private SalesforceEnvironmentConfigEntity()
    {
    }

    public static SalesforceEnvironmentConfigEntity Create(
        Guid id,
        string environmentKey,
        string displayName,
        string baseUrl,
        string tokenUrl,
        string apiVersion,
        string clientId,
        string? clientSecretEncrypted,
        string integrationUsername,
        bool isActiveEnvironment,
        string? integrationPasswordEncrypted = null)
    {
        return new SalesforceEnvironmentConfigEntity
        {
            Id = id,
            EnvironmentKey = environmentKey.Trim(),
            DisplayName = displayName.Trim(),
            BaseUrl = baseUrl.Trim(),
            TokenUrl = tokenUrl.Trim(),
            ApiVersion = string.IsNullOrWhiteSpace(apiVersion) ? DefaultApiVersion : apiVersion.Trim(),
            ClientId = clientId.Trim(),
            ClientSecretEncrypted = string.IsNullOrWhiteSpace(clientSecretEncrypted)
                ? null
                : clientSecretEncrypted,
            IntegrationUsername = integrationUsername.Trim(),
            IntegrationPasswordEncrypted = string.IsNullOrWhiteSpace(integrationPasswordEncrypted)
                ? null
                : integrationPasswordEncrypted,
            IsActiveEnvironment = isActiveEnvironment,
            ActiveServiceListingCount = 0,
        };
    }

    public void UpdateSettings(
        string baseUrl,
        string tokenUrl,
        string apiVersion,
        string clientId,
        string integrationUsername,
        bool isActiveEnvironment,
        string? newClientSecretEncrypted,
        string? newIntegrationPasswordEncrypted,
        string modifiedBy,
        DateTime modifiedOnUtc)
    {
        BaseUrl = baseUrl.Trim().TrimEnd('/');
        TokenUrl = tokenUrl.Trim();
        ApiVersion = string.IsNullOrWhiteSpace(apiVersion) ? DefaultApiVersion : apiVersion.Trim();
        ClientId = clientId.Trim();
        IntegrationUsername = integrationUsername.Trim();
        IsActiveEnvironment = isActiveEnvironment;

        if (!string.IsNullOrWhiteSpace(newClientSecretEncrypted))
        {
            ClientSecretEncrypted = newClientSecretEncrypted;
        }

        if (!string.IsNullOrWhiteSpace(newIntegrationPasswordEncrypted))
        {
            IntegrationPasswordEncrypted = newIntegrationPasswordEncrypted;
        }

        ModifiedBy = modifiedBy.Trim();
        ModifiedOnUtc = modifiedOnUtc;
    }

    public void SetActive(bool isActive, string modifiedBy, DateTime modifiedOnUtc)
    {
        IsActiveEnvironment = isActive;
        ModifiedBy = modifiedBy.Trim();
        ModifiedOnUtc = modifiedOnUtc;
    }

    public void RecordConnectionTest(bool succeeded, DateTime utcNow)
    {
        LastConnectionTestUtc = utcNow;
        LastConnectionTestSucceeded = succeeded;
    }

    public void RecordCatalogSync(int activeServiceListingCount, DateTime utcNow)
    {
        ActiveServiceListingCount = Math.Max(0, activeServiceListingCount);
        LastCatalogSyncUtc = utcNow;
    }
}
