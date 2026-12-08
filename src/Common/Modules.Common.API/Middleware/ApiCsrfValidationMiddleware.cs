using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Modules.Common.API.Middleware;

public sealed class ApiCsrfValidationMiddleware(
    RequestDelegate next,
    IAntiforgery antiforgery)
{
    private const string ApiRoutePrefix = "/api/v1";

    public async Task InvokeAsync(HttpContext httpContext)
    {
        var requestPath = httpContext.Request.Path.Value ?? string.Empty;
        var isApiRoute = requestPath.StartsWith(ApiRoutePrefix, StringComparison.OrdinalIgnoreCase);

        if (!isApiRoute || !IsMutatingHttpMethod(httpContext.Request.Method))
        {
            await next(httpContext);
            return;
        }

        var endpoint = httpContext.GetEndpoint();
        if (endpoint?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            await next(httpContext);
            return;
        }

        try
        {
            await antiforgery.ValidateRequestAsync(httpContext);
        }
        catch (AntiforgeryValidationException)
        {
            var problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid or missing CSRF token.",
                Detail = "Mutating API requests require a valid X-CSRF-TOKEN header paired with the antiforgery cookie.",
                Type = "https://tools.ietf.org/html/rfc7807",
                Instance = httpContext.Request.Path,
            };

            httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            await httpContext.Response.WriteAsJsonAsync(problemDetails, httpContext.RequestAborted);
            return;
        }

        await next(httpContext);
    }

    private static bool IsMutatingHttpMethod(string httpMethod) =>
        HttpMethods.IsPost(httpMethod) ||
        HttpMethods.IsPut(httpMethod) ||
        HttpMethods.IsPatch(httpMethod) ||
        HttpMethods.IsDelete(httpMethod);
}
