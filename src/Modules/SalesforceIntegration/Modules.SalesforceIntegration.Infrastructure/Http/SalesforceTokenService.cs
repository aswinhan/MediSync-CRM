using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Primitives;
using Modules.SalesforceIntegration.Infrastructure.Configuration;
using Modules.SalesforceIntegration.Infrastructure.Services;
using Modules.SalesforceIntegration.PublicApi.Contracts;

namespace Modules.SalesforceIntegration.Infrastructure.Http;

public sealed class SalesforceTokenService(
    HttpClient httpClient,
    IDistributedCache distributedCache,
    IOptionsMonitor<SalesforceOptions> optionsMonitor,
    SalesforceEnvironmentResolver environmentResolver,
    IDateTimeProvider dateTimeProvider)
{
    private const int DefaultTokenLifetimeSeconds = 3600;
    private const int MinimumCacheDurationSeconds = 30;

    public static string BuildCacheKey(SalesforceEnvironmentCode environment) =>
        $"sf:token:{environment.ToString().ToLowerInvariant()}";

    public async Task<Result<string>> GetAccessTokenAsync(
        SalesforceEnvironmentCode environment,
        bool forceRefresh,
        CancellationToken cancellationToken)
    {
        var options = optionsMonitor.CurrentValue;
        var cacheKey = BuildCacheKey(environment);
        var refreshBuffer = TimeSpan.FromSeconds(Math.Max(30, options.TokenRefreshBufferSeconds));

        if (!forceRefresh)
        {
            var cachedJson = await distributedCache.GetStringAsync(cacheKey, cancellationToken);
            if (!string.IsNullOrWhiteSpace(cachedJson))
            {
                var cachedToken = JsonSerializer.Deserialize<CachedSalesforceToken>(cachedJson);
                if (cachedToken is not null &&
                    !string.IsNullOrWhiteSpace(cachedToken.AccessToken) &&
                    cachedToken.ExpiresAtUtc - refreshBuffer > dateTimeProvider.UtcNow)
                {
                    return Result.Success(cachedToken.AccessToken);
                }
            }
        }
        else
        {
            await distributedCache.RemoveAsync(cacheKey, cancellationToken);
        }

        var resolvedEnv = await environmentResolver.ResolveEnvironmentAsync(environment, cancellationToken);
        if (!resolvedEnv.IsConfigured)
        {
            return Error.Validation(
                "Salesforce.EnvironmentNotConfigured",
                $"Salesforce environment '{environment}' is missing BaseUrl, TokenUrl, ClientId, or ClientSecret.");
        }

        var tokenResult = await RequestClientCredentialsTokenAsync(resolvedEnv, cancellationToken);
        if (tokenResult.IsFailure)
        {
            return tokenResult.Error;
        }

        var parsed = tokenResult.Value;
        var expiresInSeconds = parsed.ExpiresInSeconds > 0
            ? parsed.ExpiresInSeconds
            : DefaultTokenLifetimeSeconds;

        var utcNow = dateTimeProvider.UtcNow;
        var expiresAtUtc = utcNow.AddSeconds(expiresInSeconds);
        var effectiveCacheSeconds = Math.Max(
            MinimumCacheDurationSeconds,
            expiresInSeconds - Math.Max(30, options.TokenRefreshBufferSeconds));

        var serializedToken = JsonSerializer.Serialize(new CachedSalesforceToken(
            parsed.AccessToken!,
            expiresAtUtc));

        await distributedCache.SetStringAsync(
            cacheKey,
            serializedToken,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(effectiveCacheSeconds),
            },
            cancellationToken);

        return Result.Success(parsed.AccessToken!);
    }

    public async Task<Result<string>> AcquireDirectTokenAsync(
        ResolvedSalesforceEnvironment resolvedEnv,
        CancellationToken cancellationToken)
    {
        if (!resolvedEnv.IsConfigured)
        {
            return Error.Validation(
                "Salesforce.EnvironmentNotConfigured",
                $"Salesforce environment '{resolvedEnv.EnvironmentKey}' is missing BaseUrl, TokenUrl, ClientId, or ClientSecret.");
        }

        var tokenResult = await RequestClientCredentialsTokenAsync(resolvedEnv, cancellationToken);
        return tokenResult.IsFailure
            ? tokenResult.Error
            : Result.Success(tokenResult.Value.AccessToken!);
    }

    private async Task<Result<SalesforceOAuthTokenResponse>> RequestClientCredentialsTokenAsync(
        ResolvedSalesforceEnvironment resolvedEnv,
        CancellationToken cancellationToken)
    {
        using var formPayload = new FormUrlEncodedContent(
        [
            new KeyValuePair<string, string>("grant_type", "client_credentials"),
            new KeyValuePair<string, string>("client_id", resolvedEnv.ClientId),
            new KeyValuePair<string, string>("client_secret", resolvedEnv.ClientSecret),
        ]);

        using var tokenResponse = await httpClient.PostAsync(
            resolvedEnv.TokenUrl,
            formPayload,
            cancellationToken);

        var responseBody = await tokenResponse.Content.ReadAsStringAsync(cancellationToken);
        if (!tokenResponse.IsSuccessStatusCode)
        {
            return Error.Failure(
                "Salesforce.TokenRequestFailed",
                $"OAuth 2.0 client_credentials authentication failed ({(int)tokenResponse.StatusCode}): {responseBody}");
        }

        var parsed = JsonSerializer.Deserialize<SalesforceOAuthTokenResponse>(responseBody);
        if (parsed is null || string.IsNullOrWhiteSpace(parsed.AccessToken))
        {
            return Error.Failure(
                "Salesforce.TokenResponseInvalid",
                "Salesforce OAuth token endpoint did not return an access_token.");
        }

        return Result.Success(parsed);
    }

    public Task InvalidateTokenAsync(
        SalesforceEnvironmentCode environment,
        CancellationToken cancellationToken) =>
        distributedCache.RemoveAsync(BuildCacheKey(environment), cancellationToken);

    private sealed record CachedSalesforceToken(string AccessToken, DateTime ExpiresAtUtc);

    private sealed class SalesforceOAuthTokenResponse
    {
        [JsonPropertyName("access_token")]
        public string? AccessToken { get; set; }

        [JsonPropertyName("expires_in")]
        public int ExpiresInSeconds { get; set; }

        [JsonPropertyName("token_type")]
        public string? TokenType { get; set; }
    }
}
