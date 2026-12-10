namespace Modules.Documents.Features.Features.GetStatus;

public sealed class GetDocumentsStatusEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/documents/status",
                async (
                    IDocumentsReadService readService,
                    CancellationToken cancellationToken) =>
                {
                    var statusResult = await readService.ReadModuleStatusAsync(cancellationToken);
                    return statusResult.ToHttpResult();
                })
            .WithName(nameof(GetDocumentsStatusEndpoint))
            .WithTags("Documents");
    }
}
