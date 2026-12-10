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
