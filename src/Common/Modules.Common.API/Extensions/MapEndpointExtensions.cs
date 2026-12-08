using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Modules.Common.API.Abstractions;

namespace Modules.Common.API.Extensions;

public static class MapEndpointExtensions
{
    public static IServiceCollection AddApiEndpointsFromAssemblies(
        this IServiceCollection services,
        params Assembly[] assemblies)
    {
        var endpointDescriptors = assemblies
            .Distinct()
            .SelectMany(assembly => assembly.GetTypes())
            .Where(candidateType =>
                candidateType is { IsAbstract: false, IsInterface: false } &&
                typeof(IApiEndpoint).IsAssignableFrom(candidateType))
            .Select(endpointType => ServiceDescriptor.Transient(typeof(IApiEndpoint), endpointType));

        services.TryAddEnumerable(endpointDescriptors);

        return services;
    }

    public static WebApplication MapRegisteredApiEndpoints(
        this WebApplication application,
        RouteGroupBuilder? routeGroupBuilder = null)
    {
        IEndpointRouteBuilder targetBuilder = routeGroupBuilder is null ? application : routeGroupBuilder;
        var endpoints = application.Services.GetRequiredService<IEnumerable<IApiEndpoint>>();

        foreach (var endpoint in endpoints)
        {
            endpoint.MapEndpoint(targetBuilder);
        }

        return application;
    }
}
