namespace Modules.ActivityAudit.PublicApi.Abstractions;

public interface IActivityAuditModuleApi
{
    Task<Result<ActivityAuditModuleStatusResponse>> GetStatusAsync(CancellationToken cancellationToken);
}
