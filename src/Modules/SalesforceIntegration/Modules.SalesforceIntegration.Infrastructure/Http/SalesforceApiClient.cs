using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Modules.Common.Domain.Primitives;
using Modules.SalesforceIntegration.Infrastructure.Configuration;
using Modules.SalesforceIntegration.PublicApi.Contracts;

namespace Modules.SalesforceIntegration.Infrastructure.Http;

public sealed record SalesforceRawHttpResult(
    int StatusCode,
    string ResponseBody,
    bool IsRateLimitExceeded);

public sealed class SalesforceApiClient(
    HttpClient httpClient,
    SalesforceTokenService tokenService,
    IOptionsMonitor<SalesforceOptions> optionsMonitor)
{
    public async Task<Result<SalesforceRawHttpResult>> GetAsync(
        SalesforceEnvironmentCode environment,
        string relativePath,
        CancellationToken cancellationToken) =>
        await SendWithTokenRefreshAsync(
            environment,
            () => new HttpRequestMessage(HttpMethod.Get, BuildAbsoluteUri(environment, relativePath)),
            cancellationToken);

    public async Task<Result<SalesforceRawHttpResult>> PostJsonAsync<TRequest>(
        SalesforceEnvironmentCode environment,
        string relativePath,
        TRequest payload,
        CancellationToken cancellationToken)
    {
        var jsonPayload = JsonSerializer.Serialize(payload);
        return await SendWithTokenRefreshAsync(
            environment,
            () => new HttpRequestMessage(HttpMethod.Post, BuildAbsoluteUri(environment, relativePath))
            {
                Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json"),
            },
            cancellationToken);
    }

    public async Task<Result<SalesforceRawHttpResult>> PatchJsonAsync<TRequest>(
        SalesforceEnvironmentCode environment,
        string relativePath,
        TRequest payload,
        CancellationToken cancellationToken)
    {
        var jsonPayload = JsonSerializer.Serialize(payload);
        return await SendWithTokenRefreshAsync(
            environment,
            () => new HttpRequestMessage(HttpMethod.Patch, BuildAbsoluteUri(environment, relativePath))
            {
                Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json"),
            },
            cancellationToken);
    }

    public async Task<Result<SalesforceRawHttpResult>> PostMultipartContentVersionAsync(
        SalesforceEnvironmentCode environment,
        string entityMetadataJson,
        string fileName,
        byte[] rawPdfBytes,
        CancellationToken cancellationToken)
    {
        return await SendWithTokenRefreshAsync(
            environment,
            () =>
            {
                var multipartContent = new MultipartFormDataContent();

                var metadataContent = new StringContent(entityMetadataJson, Encoding.UTF8, "application/json");
                multipartContent.Add(metadataContent, "entity_content");

                var binaryContent = new ByteArrayContent(rawPdfBytes);
                binaryContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
                multipartContent.Add(binaryContent, "VersionData", fileName);

                return new HttpRequestMessage(
                    HttpMethod.Post,
                    BuildAbsoluteUri(environment, "/services/data/v59.0/sobjects/ContentVersion"))
                {
                    Content = multipartContent,
                };
            },
            cancellationToken);
    }

    private async Task<Result<SalesforceRawHttpResult>> SendWithTokenRefreshAsync(
        SalesforceEnvironmentCode environment,
        Func<HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        var tokenResult = await tokenService.GetAccessTokenAsync(environment, forceRefresh: false, cancellationToken);
        if (tokenResult.IsFailure)
        {
            return tokenResult.Error;
        }

        var response = await ExecuteAuthenticatedRequestAsync(requestFactory, tokenResult.Value, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            await tokenService.InvalidateTokenAsync(environment, cancellationToken);

            var refreshedTokenResult = await tokenService.GetAccessTokenAsync(
                environment,
                forceRefresh: true,
                cancellationToken);

            if (refreshedTokenResult.IsFailure)
            {
                return refreshedTokenResult.Error;
            }

            response = await ExecuteAuthenticatedRequestAsync(
                requestFactory,
                refreshedTokenResult.Value,
                cancellationToken);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var isRateLimited = response.StatusCode == HttpStatusCode.TooManyRequests ||
                body.Contains("REQUEST_LIMIT_EXCEEDED", StringComparison.OrdinalIgnoreCase);

            return Result.Success(new SalesforceRawHttpResult(
                (int)response.StatusCode,
                body,
                isRateLimited));
        }
    }

    private async Task<HttpResponseMessage> ExecuteAuthenticatedRequestAsync(
        Func<HttpRequestMessage> requestFactory,
        string accessToken,
        CancellationToken cancellationToken)
    {
        using var requestMessage = requestFactory();
        requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        requestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        return await httpClient.SendAsync(requestMessage, cancellationToken);
    }

    private Uri BuildAbsoluteUri(SalesforceEnvironmentCode environment, string relativePath)
    {
        var endpointOptions = optionsMonitor.CurrentValue.ResolveEnvironment(environment);
        if (string.IsNullOrWhiteSpace(endpointOptions.BaseUrl))
        {
            throw new InvalidOperationException(
                $"Salesforce BaseUrl is not configured for environment '{environment}'.");
        }

        var normalizedBase = endpointOptions.BaseUrl.TrimEnd('/');
        var normalizedPath = relativePath.StartsWith('/') ? relativePath : $"/{relativePath}";
        return new Uri($"{normalizedBase}{normalizedPath}", UriKind.Absolute);
    }
}
