namespace Modules.Organization.Features.Features.GetStatus;

public sealed class GetOrganizationStatusEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/organizations/status",
                async (
                    IOrganizationModuleApi moduleApi,
                    CancellationToken cancellationToken) =>
                {
                    var statusResult = await moduleApi.GetStatusAsync(cancellationToken);
                    return statusResult.ToHttpResult();
                })
            .WithName(nameof(GetOrganizationStatusEndpoint))
            .WithTags("Organization");
    }
}
