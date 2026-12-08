using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Modules.Practitioner.Features;

public static class PractitionerFeaturesExtensions
{
    public static IServiceCollection AddPractitionerFeatures(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(PractitionerFeaturesAssembly.Reference, includeInternalTypes: true);
        return services;
    }
}
