namespace Modules.SalesforceIntegration.Infrastructure.Configuration;

public sealed class SalesforceOptions
{
    public const string SectionName = "Salesforce";

    public SalesforceEnvironmentCode ActiveEnvironment { get; set; } = SalesforceEnvironmentCode.Production;

    public string ApiVersion { get; set; } = "v59.0";

    public int TokenRefreshBufferSeconds { get; set; } = 300;

    public string BaseUrl { get; set; } = string.Empty;

    public string TokenUrl { get; set; } = string.Empty;

    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string? CredentialingProfileRecordTypeId { get; set; }

    public string? PractitionerProfileRecordTypeId { get; set; }

    public string? OrganizationProfileRecordTypeId { get; set; }

    public string? PractitionerLicenseRecordTypeId { get; set; }

    public Dictionary<string, string> DocumentTypeMappings { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public SalesforceEnvironmentEndpointOptions ResolveEnvironment(SalesforceEnvironmentCode environment) => new()
    {
        BaseUrl = BaseUrl,
        TokenUrl = TokenUrl,
        ClientId = ClientId,
        ClientSecret = ClientSecret,
        Username = Username,
        Password = Password,
        ApiVersion = ApiVersion,
    };
}

public sealed class SalesforceEnvironmentEndpointOptions
{
    public string BaseUrl { get; set; } = string.Empty;

    public string TokenUrl { get; set; } = string.Empty;

    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string ApiVersion { get; set; } = "v59.0";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(BaseUrl) &&
        !string.IsNullOrWhiteSpace(TokenUrl) &&
        !string.IsNullOrWhiteSpace(ClientId) &&
        !string.IsNullOrWhiteSpace(ClientSecret) &&
        (string.IsNullOrWhiteSpace(Username) == string.IsNullOrWhiteSpace(Password));
}
