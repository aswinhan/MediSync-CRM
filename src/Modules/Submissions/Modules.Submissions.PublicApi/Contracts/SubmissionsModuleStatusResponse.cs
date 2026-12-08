namespace Modules.Submissions.PublicApi.Contracts;

public sealed record SubmissionsModuleStatusResponse(
    string ModuleName,
    string SchemaName,
    bool IsOperational,
    DateTime CheckedAtUtc);
