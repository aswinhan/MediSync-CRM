namespace Modules.SalesforceIntegration.Features.Features.GetStatus;

public sealed class GetSalesforceIntegrationStatusEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/salesforce/status",
                async (
                    ISalesforceIntegrationModuleApi moduleApi,
                    CancellationToken cancellationToken) =>
                {
                    var statusResult = await moduleApi.GetStatusAsync(cancellationToken);
                    return statusResult.ToHttpResult();
                })
            .WithName(nameof(GetSalesforceIntegrationStatusEndpoint))
            .WithTags("SalesforceIntegration");
    }
}
