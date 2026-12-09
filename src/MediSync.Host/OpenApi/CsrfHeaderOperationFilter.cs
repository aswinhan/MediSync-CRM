using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace MediSync.Host.OpenApi;

/// <summary>
/// Exposes an optional X-CSRF-TOKEN header parameter in Swagger / OpenAPI on mutating
/// /api/v1/* endpoints protected by ApiCsrfValidationMiddleware.
/// </summary>
public sealed class CsrfHeaderOperationFilter : IOperationFilter
{
    public const string CsrfHeaderName = "X-CSRF-TOKEN";

    private static readonly HashSet<string> MutatingMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete,
    };

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(context);

        var httpMethod = context.ApiDescription.HttpMethod;
        if (string.IsNullOrWhiteSpace(httpMethod) || !MutatingMethods.Contains(httpMethod))
        {
            return;
        }

        var relativePath = (context.ApiDescription.RelativePath ?? string.Empty).TrimStart('/');
        if (!relativePath.StartsWith("api/v1/", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var endpointMetadata = context.ApiDescription.ActionDescriptor?.EndpointMetadata;
        if (endpointMetadata is not null && endpointMetadata.OfType<IAllowAnonymous>().Any())
        {
            return;
        }

        operation.Parameters ??= [];

        if (operation.Parameters.Any(param =>
                string.Equals(param.Name, CsrfHeaderName, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        operation.Parameters.Add(new OpenApiParameter
        {
            Name = CsrfHeaderName,
            In = ParameterLocation.Header,
            Required = false,
            Description = "Antiforgery token returned in the CsrfToken field from /api/v1/auth/login or /api/v1/auth/me (paired with the __Host-MediSync.Antiforgery cookie).",
            Schema = new OpenApiSchema
            {
                Type = JsonSchemaType.String,
            },
        });
    }
}
