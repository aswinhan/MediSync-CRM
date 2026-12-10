using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Modules.Common.API.Abstractions;
using Modules.Common.API.Extensions;
using Modules.IdentityAccess.PublicApi.Contracts;
using Modules.Submissions.Features.Abstractions;
using Modules.Submissions.PublicApi.Abstractions;
using Modules.Submissions.PublicApi.Contracts;

namespace Modules.Submissions.Features.Features.Submissions;

public sealed class QuerySubmissionsEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/submissions",
                async (
                    [FromQuery] SubmissionEntityTypeCode? entityType,
                    [FromQuery] Guid? entityId,
                    [FromQuery] SubmissionJobStatusCode? status,
                    [FromQuery] int? page,
                    [FromQuery] int? pageSize,
                    ISubmissionsReadService readService,
                    CancellationToken cancellationToken) =>
                {
                    var result = await readService.QueryJobsAsync(
                        entityType,
                        entityId,
                        status,
                        page ?? 1,
                        pageSize ?? 25,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.AuditView)
            .WithName(nameof(QuerySubmissionsEndpoint))
            .WithTags("Submissions");
    }
}

public sealed class GetSubmissionByIdEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/submissions/{id:guid}",
                async (
                    Guid id,
                    ISubmissionsModuleApi moduleApi,
                    CancellationToken cancellationToken) =>
                {
                    var result = await moduleApi.GetJobByIdAsync(id, cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.AuditView)
            .WithName(nameof(GetSubmissionByIdEndpoint))
            .WithTags("Submissions");
    }
}

public sealed class GetSyncQueueSummaryEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/sync-queue/summary",
                async (
                    ISyncQueueWorkflowService syncQueueService,
                    CancellationToken cancellationToken) =>
                {
                    var result = await syncQueueService.GetSummaryAsync(cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.SalesforcePush)
            .WithName(nameof(GetSyncQueueSummaryEndpoint))
            .WithTags("SyncQueue");
    }
}

public sealed class GetSyncQueueEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/sync-queue",
                async (
                    [FromQuery] string? tab,
                    [FromQuery] string? search,
                    [FromQuery] string? entityType,
                    [FromQuery] string? readinessStatus,
                    [FromQuery] string? payloadTier,
                    [FromQuery] string? sortBy,
                    [FromQuery] string? sortDir,
                    [FromQuery] int? page,
                    [FromQuery] int? pageSize,
                    ISyncQueueWorkflowService syncQueueService,
                    CancellationToken cancellationToken) =>
                {
                    var result = await syncQueueService.QuerySyncQueueAsync(
                        tab,
                        search,
                        entityType,
                        page ?? 1,
                        pageSize ?? 25,
                        cancellationToken,
                        readinessStatus,
                        payloadTier,
                        sortBy,
                        sortDir);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.SalesforcePush)
            .WithName(nameof(GetSyncQueueEndpoint))
            .WithTags("SyncQueue");
    }
}

public sealed class BatchPushSyncQueueEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/sync-queue/batch-push",
                async (
                    [FromBody] BatchSyncRequest request,
                    HttpContext httpContext,
                    ISyncQueueWorkflowService syncQueueService,
                    CancellationToken cancellationToken) =>
                {
                    var actor = ResolveActor(httpContext);
                    var result = await syncQueueService.BatchPushAsync(
                        request,
                        actor,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.SalesforcePush)
            .WithName(nameof(BatchPushSyncQueueEndpoint))
            .WithTags("SyncQueue");
    }

    private static SyncQueueActorContext ResolveActor(HttpContext httpContext)
    {
        var user = httpContext.User;
        var rawUserId = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        var userId = Guid.TryParse(rawUserId, out var parsed) ? parsed : Guid.Empty;
        var email = user.FindFirstValue(ClaimTypes.Email) ?? user.Identity?.Name ?? "system@medisync.local";
        var roles = string.Join(",", user.FindAll(ClaimTypes.Role).Select(claim => claim.Value));
        if (string.IsNullOrWhiteSpace(roles))
        {
            roles = "System";
        }

        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var correlationId = httpContext.TraceIdentifier;

        return new SyncQueueActorContext(userId, email, roles, ip, correlationId);
    }
}
