using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Modules.Common.API.Abstractions;
using Modules.Common.API.Extensions;
using Modules.ActivityAudit.PublicApi.Abstractions;

namespace Modules.ActivityAudit.Features.Features.GetStatus;

public sealed class GetActivityAuditStatusEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/audit/status",
                async (
                    IActivityAuditModuleApi moduleApi,
                    CancellationToken cancellationToken) =>
                {
                    var statusResult = await moduleApi.GetStatusAsync(cancellationToken);
                    return statusResult.ToHttpResult();
                })
            .WithName(nameof(GetActivityAuditStatusEndpoint))
            .WithTags("ActivityAudit");
    }
}
