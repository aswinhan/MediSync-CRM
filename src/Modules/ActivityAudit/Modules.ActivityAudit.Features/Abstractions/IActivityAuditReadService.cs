namespace Modules.ActivityAudit.Features.Abstractions;

public interface IActivityAuditReadService
{
    Task<Result<ActivityAuditModuleStatusResponse>> ReadModuleStatusAsync(CancellationToken cancellationToken);
}
