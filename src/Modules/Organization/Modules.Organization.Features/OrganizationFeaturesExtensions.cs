using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Modules.Organization.Features;

public static class OrganizationFeaturesExtensions
{
    public static IServiceCollection AddOrganizationFeatures(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(OrganizationFeaturesAssembly.Reference, includeInternalTypes: true);
        return services;
    }
}
