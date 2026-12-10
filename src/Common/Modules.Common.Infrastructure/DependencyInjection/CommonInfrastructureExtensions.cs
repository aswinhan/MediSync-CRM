namespace Modules.Common.Infrastructure.DependencyInjection;

public static class CommonInfrastructureExtensions
{
    public static IServiceCollection AddCommonInfrastructure(this IServiceCollection services)
    {
        services.TryAddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.TryAddSingleton<ICurrentActorAccessor, DefaultSystemActorAccessor>();
        services.TryAddScoped<AuditableInterceptor>();
        services.TryAddScoped<SoftDeleteInterceptor>();

        return services;
    }

    private sealed class DefaultSystemActorAccessor : ICurrentActorAccessor
    {
        public string ActorIdentifier => "system";
    }
}
