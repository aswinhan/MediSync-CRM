namespace Modules.Practitioner.PublicApi.Contracts;

public sealed record PractitionerModuleStatusResponse(
    string ModuleName,
    string SchemaName,
    bool IsOperational,
    DateTime CheckedAtUtc);
