using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Modules.Submissions.Features;

public static class SubmissionsFeaturesExtensions
{
    public static IServiceCollection AddSubmissionsFeatures(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(SubmissionsFeaturesAssembly.Reference, includeInternalTypes: true);
        return services;
    }
}
