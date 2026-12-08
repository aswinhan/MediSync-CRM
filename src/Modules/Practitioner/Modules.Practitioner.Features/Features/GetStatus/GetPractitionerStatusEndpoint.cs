using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Modules.Common.API.Abstractions;
using Modules.Common.API.Extensions;
using Modules.Practitioner.Features.Abstractions;

namespace Modules.Practitioner.Features.Features.GetStatus;

public sealed class GetPractitionerStatusEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/practitioners/status",
                async (
                    IPractitionerReadService readService,
                    CancellationToken cancellationToken) =>
                {
                    var statusResult = await readService.ReadModuleStatusAsync(cancellationToken);
                    return statusResult.ToHttpResult();
                })
            .WithName(nameof(GetPractitionerStatusEndpoint))
            .WithTags("Practitioner");
    }
}
