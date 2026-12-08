namespace Modules.Organization.PublicApi.Contracts;

public sealed record OrganizationModuleStatusResponse(
    string ModuleName,
    string SchemaName,
    bool IsOperational,
    DateTime CheckedAtUtc);
