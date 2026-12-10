namespace Modules.IdentityAccess.Features;

public static class IdentityAccessFeaturesExtensions
{
    public static IServiceCollection AddIdentityAccessFeatures(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(IdentityAccessFeaturesAssembly.Reference, includeInternalTypes: true);
        return services;
    }
}
