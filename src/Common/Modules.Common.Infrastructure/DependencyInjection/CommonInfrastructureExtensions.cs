using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Infrastructure.Abstractions;
using Modules.Common.Infrastructure.Persistence.Interceptors;
using Modules.Common.Infrastructure.Time;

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
