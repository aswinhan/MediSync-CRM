using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Primitives;
using Modules.ActivityAudit.Infrastructure.Persistence;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.ActivityAudit.PublicApi.Contracts;

namespace Modules.ActivityAudit.Infrastructure.Services;

internal sealed class ActivityAuditModuleApi(
    IDateTimeProvider dateTimeProvider) : IActivityAuditModuleApi
{
    public Task<Result<ActivityAuditModuleStatusResponse>> GetStatusAsync(CancellationToken cancellationToken)
    {
        var response = new ActivityAuditModuleStatusResponse(
            "ActivityAudit",
            ActivityAuditDbContext.SchemaName,
            true,
            dateTimeProvider.UtcNow);

        return Task.FromResult(Result.Success(response));
    }
}
