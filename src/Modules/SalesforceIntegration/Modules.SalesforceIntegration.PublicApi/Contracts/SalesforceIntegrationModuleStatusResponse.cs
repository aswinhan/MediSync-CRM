namespace Modules.SalesforceIntegration.PublicApi.Contracts;

public sealed record SalesforceIntegrationModuleStatusResponse(
    string ModuleName,
    string SchemaName,
    bool IsOperational,
    DateTime CheckedAtUtc);
