namespace Modules.SalesforceIntegration.Infrastructure.Http;

public sealed record SalesforceRawHttpResult(
    int StatusCode,
    string ResponseBody,
    bool IsRateLimitExceeded);

public sealed class SalesforceApiClient(
    HttpClient httpClient,
    SalesforceTokenService tokenService,
    SalesforceEnvironmentResolver environmentResolver)
{
    public async Task<ResolvedSalesforceEnvironment> GetActiveEnvironmentAsync(CancellationToken cancellationToken) =>
        await environmentResolver.GetActiveEnvironmentAsync(cancellationToken);

    public async Task<Result<SalesforceRawHttpResult>> GetAsync(
        SalesforceEnvironmentCode environment,
        string relativePath,
        CancellationToken cancellationToken)
    {
        var resolvedEnv = await environmentResolver.ResolveEnvironmentAsync(environment, cancellationToken);
        return await SendWithTokenRefreshAsync(
            resolvedEnv,
            () => new HttpRequestMessage(HttpMethod.Get, BuildAbsoluteUri(resolvedEnv, relativePath)),
            cancellationToken);
    }

    public async Task<Result<SalesforceRawHttpResult>> PostJsonAsync<TRequest>(
        SalesforceEnvironmentCode environment,
        string relativePath,
        TRequest payload,
        CancellationToken cancellationToken)
    {
        var resolvedEnv = await environmentResolver.ResolveEnvironmentAsync(environment, cancellationToken);
        var jsonPayload = JsonSerializer.Serialize(payload);
        return await SendWithTokenRefreshAsync(
            resolvedEnv,
            () => new HttpRequestMessage(HttpMethod.Post, BuildAbsoluteUri(resolvedEnv, relativePath))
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
        var resolvedEnv = await environmentResolver.ResolveEnvironmentAsync(environment, cancellationToken);
        var jsonPayload = JsonSerializer.Serialize(payload);
        return await SendWithTokenRefreshAsync(
            resolvedEnv,
            () => new HttpRequestMessage(HttpMethod.Patch, BuildAbsoluteUri(resolvedEnv, relativePath))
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
        var resolvedEnv = await environmentResolver.ResolveEnvironmentAsync(environment, cancellationToken);
        return await SendWithTokenRefreshAsync(
            resolvedEnv,
            () =>
            {
                var multipartContent = new MultipartFormDataContent();

                var metadataContent = new StringContent(entityMetadataJson, Encoding.UTF8, "application/json");
                multipartContent.Add(metadataContent, "entity_content");

                var binaryContent = new ByteArrayContent(rawPdfBytes);
                binaryContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
                multipartContent.Add(binaryContent, "VersionData", fileName);

                var apiVersion = string.IsNullOrWhiteSpace(resolvedEnv.ApiVersion) ? "v59.0" : resolvedEnv.ApiVersion.Trim();
                return new HttpRequestMessage(
                    HttpMethod.Post,
                    BuildAbsoluteUri(resolvedEnv, $"/services/data/{apiVersion}/sobjects/ContentVersion"))
                {
                    Content = multipartContent,
                };
            },
            cancellationToken);
    }

    public async Task<SalesforceConnectionTestResultDto> TestConnectionAsync(
        ResolvedSalesforceEnvironment resolvedEnv,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var tokenResult = await tokenService.AcquireDirectTokenAsync(resolvedEnv, cancellationToken);
            if (tokenResult.IsFailure)
            {
                stopwatch.Stop();
                return new SalesforceConnectionTestResultDto(
                    false,
                    stopwatch.ElapsedMilliseconds,
                    tokenResult.Error.Description);
            }

            var apiVersion = string.IsNullOrWhiteSpace(resolvedEnv.ApiVersion) ? "v59.0" : resolvedEnv.ApiVersion.Trim();
            var limitsUri = BuildAbsoluteUri(resolvedEnv, $"/services/data/{apiVersion}/limits");
            using var request = new HttpRequestMessage(HttpMethod.Get, limitsUri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenResult.Value);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await httpClient.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            stopwatch.Stop();

            if (!response.IsSuccessStatusCode)
            {
                return new SalesforceConnectionTestResultDto(
                    false,
                    stopwatch.ElapsedMilliseconds,
                    $"Salesforce limits check failed ({(int)response.StatusCode}): {body}");
            }

            return new SalesforceConnectionTestResultDto(
                true,
                stopwatch.ElapsedMilliseconds,
                null);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or TaskCanceledException or TimeoutRejectedException)
        {
            stopwatch.Stop();
            return new SalesforceConnectionTestResultDto(
                false,
                stopwatch.ElapsedMilliseconds,
                ex.Message);
        }
    }

    private async Task<Result<SalesforceRawHttpResult>> SendWithTokenRefreshAsync(
        ResolvedSalesforceEnvironment resolvedEnv,
        Func<HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        var environment = resolvedEnv.Environment;
        var tokenResult = await tokenService.GetAccessTokenAsync(environment, forceRefresh: false, cancellationToken);
        if (tokenResult.IsFailure)
        {
            return tokenResult.Error;
        }

        var responseResult = await ExecuteAuthenticatedRequestAsync(requestFactory, tokenResult.Value, cancellationToken);
        if (responseResult.IsFailure)
        {
            return responseResult.Error;
        }

        var response = responseResult.Value;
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

            var retriedResponseResult = await ExecuteAuthenticatedRequestAsync(
                requestFactory,
                refreshedTokenResult.Value,
                cancellationToken);
            if (retriedResponseResult.IsFailure)
            {
                return retriedResponseResult.Error;
            }

            response = retriedResponseResult.Value;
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

    private async Task<Result<HttpResponseMessage>> ExecuteAuthenticatedRequestAsync(
        Func<HttpRequestMessage> requestFactory,
        string accessToken,
        CancellationToken cancellationToken)
    {
        using var requestMessage = requestFactory();
        requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        requestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            var response = await httpClient.SendAsync(requestMessage, cancellationToken);
            return Result.Success(response);
        }
        catch (TimeoutRejectedException ex)
        {
            return Result.Failure<HttpResponseMessage>(Error.Failure(
                "Salesforce.RequestTimeout",
                $"Salesforce request timed out ({requestMessage.Method} {requestMessage.RequestUri?.PathAndQuery}): {ex.Message}"));
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<HttpResponseMessage>(Error.Failure(
                "Salesforce.RequestTimeout",
                $"Salesforce request timed out before completing ({requestMessage.Method} {requestMessage.RequestUri?.PathAndQuery}): {ex.Message}"));
        }
    }

    private static Uri BuildAbsoluteUri(ResolvedSalesforceEnvironment resolvedEnv, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(resolvedEnv.BaseUrl))
        {
            throw new InvalidOperationException(
                $"Salesforce BaseUrl is not configured for environment '{resolvedEnv.EnvironmentKey}'.");
        }

        var normalizedBase = resolvedEnv.BaseUrl.TrimEnd('/');
        var normalizedPath = relativePath.StartsWith('/') ? relativePath : $"/{relativePath}";
        return new Uri($"{normalizedBase}{normalizedPath}", UriKind.Absolute);
    }
}
