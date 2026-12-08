using Modules.Common.Domain.Primitives;
using Modules.ActivityAudit.PublicApi.Contracts;

namespace Modules.ActivityAudit.PublicApi.Abstractions;

public interface IActivityAuditModuleApi
{
    Task<Result<ActivityAuditModuleStatusResponse>> GetStatusAsync(CancellationToken cancellationToken);
}
