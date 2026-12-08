using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Modules.Common.API.Abstractions;
using Modules.Common.API.Extensions;
using Modules.Submissions.PublicApi.Abstractions;

namespace Modules.Submissions.Features.Features.GetStatus;

public sealed class GetSubmissionsStatusEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/submissions/status",
                async (
                    ISubmissionsModuleApi moduleApi,
                    CancellationToken cancellationToken) =>
                {
                    var statusResult = await moduleApi.GetStatusAsync(cancellationToken);
                    return statusResult.ToHttpResult();
                })
            .WithName(nameof(GetSubmissionsStatusEndpoint))
            .WithTags("Submissions");
    }
}
