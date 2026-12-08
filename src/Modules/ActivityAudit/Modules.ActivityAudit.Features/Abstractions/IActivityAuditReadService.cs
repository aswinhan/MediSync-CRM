using Modules.Common.Domain.Primitives;
using Modules.ActivityAudit.PublicApi.Contracts;

namespace Modules.ActivityAudit.Features.Abstractions;

public interface IActivityAuditReadService
{
    Task<Result<ActivityAuditModuleStatusResponse>> ReadModuleStatusAsync(CancellationToken cancellationToken);
}
