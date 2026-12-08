using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Modules.SalesforceIntegration.Features;

public static class SalesforceIntegrationFeaturesExtensions
{
    public static IServiceCollection AddSalesforceIntegrationFeatures(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(SalesforceIntegrationFeaturesAssembly.Reference, includeInternalTypes: true);
        return services;
    }
}
