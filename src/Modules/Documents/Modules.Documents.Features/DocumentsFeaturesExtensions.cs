using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Modules.Documents.Features;

public static class DocumentsFeaturesExtensions
{
    public static IServiceCollection AddDocumentsFeatures(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(DocumentsFeaturesAssembly.Reference, includeInternalTypes: true);
        return services;
    }
}
