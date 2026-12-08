using Microsoft.Extensions.DependencyInjection;
using Modules.Common.Application.Behaviors;

namespace Modules.Common.Application.DependencyInjection;

public static class CommonApplicationExtensions
{
    public static IServiceCollection AddCommonApplication(this IServiceCollection services)
    {
        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssembly(typeof(CommonApplicationExtensions).Assembly);
            configuration.AddOpenBehavior(typeof(LoggingBehavior<,>));
            configuration.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        return services;
    }
}
