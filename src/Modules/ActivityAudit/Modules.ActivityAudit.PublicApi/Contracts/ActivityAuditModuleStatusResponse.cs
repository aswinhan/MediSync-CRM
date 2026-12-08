namespace Modules.ActivityAudit.PublicApi.Contracts;

public sealed record ActivityAuditModuleStatusResponse(
    string ModuleName,
    string SchemaName,
    bool IsOperational,
    DateTime CheckedAtUtc);
