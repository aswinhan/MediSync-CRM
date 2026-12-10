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
