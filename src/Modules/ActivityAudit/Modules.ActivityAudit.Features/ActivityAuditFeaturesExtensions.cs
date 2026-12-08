using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Modules.ActivityAudit.Features;

public static class ActivityAuditFeaturesExtensions
{
    public static IServiceCollection AddActivityAuditFeatures(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(ActivityAuditFeaturesAssembly.Reference, includeInternalTypes: true);
        return services;
    }
}
