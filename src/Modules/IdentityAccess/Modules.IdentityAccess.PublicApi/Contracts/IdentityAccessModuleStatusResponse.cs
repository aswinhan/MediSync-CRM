namespace Modules.IdentityAccess.PublicApi.Contracts;

public sealed record IdentityAccessModuleStatusResponse(
    string ModuleName,
    string SchemaName,
    bool IsOperational,
    DateTime CheckedAtUtc);
