using System.Text;
using Microsoft.AspNetCore.Http;

namespace Modules.Common.API.Middleware;

public sealed class OpenApi303RewriteMiddleware(RequestDelegate next)
{
    private const string OpenApiRoutePrefix = "/openapi";
    private const string SwaggerRoutePrefix = "/swagger";

    public async Task InvokeAsync(HttpContext httpContext)
    {
        var requestPath = httpContext.Request.Path.Value ?? string.Empty;
        var isOpenApiDocumentRequest =
            requestPath.StartsWith(OpenApiRoutePrefix, StringComparison.OrdinalIgnoreCase) ||
            requestPath.StartsWith(SwaggerRoutePrefix, StringComparison.OrdinalIgnoreCase);

        if (!isOpenApiDocumentRequest || !requestPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            await next(httpContext);
            return;
        }

        var originalResponseBody = httpContext.Response.Body;
        using var bufferedBody = new MemoryStream();
        httpContext.Response.Body = bufferedBody;

        try
        {
            await next(httpContext);

            bufferedBody.Position = 0;
            using var streamReader = new StreamReader(bufferedBody, Encoding.UTF8, leaveOpen: true);
            var jsonPayload = await streamReader.ReadToEndAsync();

            var rewrittenPayload = jsonPayload
                .Replace("\"openapi\": \"3.0.4\"", "\"openapi\": \"3.0.3\"", StringComparison.Ordinal)
                .Replace("\"openapi\":\"3.0.4\"", "\"openapi\":\"3.0.3\"", StringComparison.Ordinal);

            var rewrittenBytes = Encoding.UTF8.GetBytes(rewrittenPayload);
            httpContext.Response.Body = originalResponseBody;
            httpContext.Response.ContentLength = rewrittenBytes.Length;
            await originalResponseBody.WriteAsync(rewrittenBytes, httpContext.RequestAborted);
        }
        finally
        {
            httpContext.Response.Body = originalResponseBody;
        }
    }
}
