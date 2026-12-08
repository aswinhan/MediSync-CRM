namespace Modules.Documents.PublicApi.Contracts;

public sealed record DocumentsModuleStatusResponse(
    string ModuleName,
    string SchemaName,
    bool IsOperational,
    DateTime CheckedAtUtc);
