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
