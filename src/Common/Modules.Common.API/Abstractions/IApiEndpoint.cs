namespace Modules.Common.API.Abstractions;

public interface IApiEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder routeBuilder);
}
