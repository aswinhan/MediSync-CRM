namespace Modules.SalesforceIntegration.Infrastructure.Services;

public sealed record ResolvedSalesforceEnvironment(
    SalesforceEnvironmentCode Environment,
    string EnvironmentKey,
    string DisplayName,
    string BaseUrl,
    string TokenUrl,
    string ApiVersion,
    string ClientId,
    string ClientSecret,
    string IntegrationUsername,
    string IntegrationPassword,
    bool IsActiveEnvironment)
{
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(BaseUrl) &&
        !string.IsNullOrWhiteSpace(TokenUrl) &&
        !string.IsNullOrWhiteSpace(ClientId) &&
        !string.IsNullOrWhiteSpace(ClientSecret) &&
        (string.IsNullOrWhiteSpace(IntegrationUsername) == string.IsNullOrWhiteSpace(IntegrationPassword));
}

public sealed class SalesforceEnvironmentResolver(
    IServiceScopeFactory scopeFactory,
    IDistributedCache distributedCache,
    IOptionsMonitor<SalesforceOptions> optionsMonitor,
    SalesforceSecretProtector secretProtector)
{
    public const string ActiveEnvConfigCacheKey = "sf:active-env-config";
    public const string LegacyActiveEnvironmentCacheKey = "sf:active_environment";
    private static readonly TimeSpan ActiveEnvCacheTtl = TimeSpan.FromMinutes(10);

    public async Task<ResolvedSalesforceEnvironment> GetActiveEnvironmentAsync(
        CancellationToken cancellationToken)
    {
        var cachedJson = await distributedCache.GetStringAsync(ActiveEnvConfigCacheKey, cancellationToken);
        if (!string.IsNullOrWhiteSpace(cachedJson))
        {
            var cached = JsonSerializer.Deserialize<CachedEnvSnapshot>(cachedJson);
            if (cached is not null &&
                Enum.TryParse<SalesforceEnvironmentCode>(cached.EnvironmentKey, ignoreCase: true, out var parsedEnv))
            {
                var configured = optionsMonitor.CurrentValue.ResolveEnvironment(parsedEnv);
                var unencryptedSecret = !string.IsNullOrWhiteSpace(cached.ClientSecretEncrypted)
                    ? secretProtector.Unprotect(cached.ClientSecretEncrypted)
                    : configured.ClientSecret;
                var unencryptedPassword = !string.IsNullOrWhiteSpace(cached.IntegrationPasswordEncrypted)
                    ? secretProtector.Unprotect(cached.IntegrationPasswordEncrypted)
                    : configured.Password;

                return new ResolvedSalesforceEnvironment(
                    parsedEnv,
                    cached.EnvironmentKey,
                    cached.DisplayName,
                    cached.BaseUrl,
                    cached.TokenUrl,
                    cached.ApiVersion,
                    cached.ClientId,
                    unencryptedSecret,
                    cached.IntegrationUsername,
                    unencryptedPassword,
                    true);
            }
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SalesforceIntegrationDbContext>();
        var rows = await EnsureSeededAsync(dbContext, optionsMonitor.CurrentValue, cancellationToken);

        var activeRow = rows.FirstOrDefault(row => row.IsActiveEnvironment)
            ?? rows.FirstOrDefault(row =>
                string.Equals(row.EnvironmentKey, optionsMonitor.CurrentValue.ActiveEnvironment.ToString(), StringComparison.OrdinalIgnoreCase))
            ?? rows[0];

        var resolved = MergeWithConfiguration(activeRow, optionsMonitor.CurrentValue, secretProtector);

        await CacheActiveSnapshotAsync(activeRow, resolved, cancellationToken);
        return resolved;
    }

    public async Task<ResolvedSalesforceEnvironment> ResolveEnvironmentAsync(
        SalesforceEnvironmentCode environment,
        CancellationToken cancellationToken) =>
        await ResolveEnvironmentByKeyAsync(environment.ToString(), cancellationToken);

    public async Task<ResolvedSalesforceEnvironment> ResolveEnvironmentByKeyAsync(
        string environmentKey,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SalesforceIntegrationDbContext>();
        var rows = await EnsureSeededAsync(dbContext, optionsMonitor.CurrentValue, cancellationToken);

        var matched = rows.FirstOrDefault(row =>
            string.Equals(row.EnvironmentKey, environmentKey.Trim(), StringComparison.OrdinalIgnoreCase));

        if (matched is not null)
        {
            return MergeWithConfiguration(matched, optionsMonitor.CurrentValue, secretProtector);
        }

        if (Enum.TryParse<SalesforceEnvironmentCode>(environmentKey, ignoreCase: true, out var parsed))
        {
            var fallback = optionsMonitor.CurrentValue.ResolveEnvironment(parsed);
            return new ResolvedSalesforceEnvironment(
                parsed,
                parsed.ToString(),
                parsed.ToString(),
                fallback.BaseUrl,
                fallback.TokenUrl,
                string.IsNullOrWhiteSpace(fallback.ApiVersion)
                    ? optionsMonitor.CurrentValue.ApiVersion
                    : fallback.ApiVersion,
                fallback.ClientId,
                fallback.ClientSecret,
                fallback.Username,
                fallback.Password,
                false);
        }

        throw new InvalidOperationException($"Unknown Salesforce environment key '{environmentKey}'.");
    }

    public async Task EvictAllCachesAsync(CancellationToken cancellationToken)
    {
        await distributedCache.RemoveAsync(ActiveEnvConfigCacheKey, cancellationToken);
        await distributedCache.RemoveAsync(LegacyActiveEnvironmentCacheKey, cancellationToken);

        foreach (var env in Enum.GetValues<SalesforceEnvironmentCode>())
        {
            await distributedCache.RemoveAsync($"sf:token:{env.ToString().ToLowerInvariant()}", cancellationToken);
        }
    }

    public static async Task<IReadOnlyList<SalesforceEnvironmentConfigEntity>> EnsureSeededAsync(
        SalesforceIntegrationDbContext dbContext,
        SalesforceOptions options,
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.EnvironmentConfigurations
            .OrderBy(row => row.EnvironmentKey)
            .ToListAsync(cancellationToken);

        if (existing.Count == 0)
        {
            var seedRows = SalesforceIntegrationDbContext.BuildDefaultSeedRows(options.ActiveEnvironment.ToString());
            dbContext.EnvironmentConfigurations.AddRange(seedRows);
            await dbContext.SaveChangesAsync(cancellationToken);
            existing = seedRows.ToList();
        }

        return existing;
    }

    public static ResolvedSalesforceEnvironment MergeWithConfiguration(
        SalesforceEnvironmentConfigEntity entity,
        SalesforceOptions options,
        SalesforceSecretProtector secretProtector)
    {
        if (!Enum.TryParse<SalesforceEnvironmentCode>(entity.EnvironmentKey, ignoreCase: true, out var envCode))
        {
            envCode = SalesforceEnvironmentCode.Production;
        }

        var configOverride = options.ResolveEnvironment(envCode);
        var preferConfigForNonSecret = !entity.ModifiedOnUtc.HasValue;

        var baseUrl = preferConfigForNonSecret && !string.IsNullOrWhiteSpace(configOverride.BaseUrl)
            ? configOverride.BaseUrl.Trim().TrimEnd('/')
            : entity.BaseUrl.Trim().TrimEnd('/');

        var tokenUrl = preferConfigForNonSecret && !string.IsNullOrWhiteSpace(configOverride.TokenUrl)
            ? configOverride.TokenUrl.Trim()
            : entity.TokenUrl.Trim();

        var apiVersion = preferConfigForNonSecret && !string.IsNullOrWhiteSpace(configOverride.ApiVersion)
            ? configOverride.ApiVersion.Trim()
            : string.IsNullOrWhiteSpace(entity.ApiVersion)
                ? options.ApiVersion
                : entity.ApiVersion.Trim();

        var clientId = preferConfigForNonSecret && !string.IsNullOrWhiteSpace(configOverride.ClientId)
            ? configOverride.ClientId.Trim()
            : entity.ClientId.Trim();

        var clientSecret = !string.IsNullOrWhiteSpace(entity.ClientSecretEncrypted)
            ? secretProtector.Unprotect(entity.ClientSecretEncrypted)
            : configOverride.ClientSecret;
        var integrationPassword = !string.IsNullOrWhiteSpace(entity.IntegrationPasswordEncrypted)
            ? secretProtector.Unprotect(entity.IntegrationPasswordEncrypted)
            : configOverride.Password;

        return new ResolvedSalesforceEnvironment(
            envCode,
            entity.EnvironmentKey,
            entity.DisplayName,
            baseUrl,
            tokenUrl,
            string.IsNullOrWhiteSpace(apiVersion) ? SalesforceEnvironmentConfigEntity.DefaultApiVersion : apiVersion,
            clientId,
            clientSecret,
            string.IsNullOrWhiteSpace(entity.IntegrationUsername) ? configOverride.Username : entity.IntegrationUsername,
            integrationPassword,
            entity.IsActiveEnvironment);
    }

    private Task CacheActiveSnapshotAsync(
        SalesforceEnvironmentConfigEntity entity,
        ResolvedSalesforceEnvironment resolved,
        CancellationToken cancellationToken)
    {
        // Note: never cache plaintext secrets in Redis; only cache encrypted blob if DB holds one.
        var snapshot = new CachedEnvSnapshot(
            resolved.EnvironmentKey,
            resolved.DisplayName,
            resolved.BaseUrl,
            resolved.TokenUrl,
            resolved.ApiVersion,
            resolved.ClientId,
            entity.ClientSecretEncrypted,
            resolved.IntegrationUsername,
            entity.IntegrationPasswordEncrypted);

        return distributedCache.SetStringAsync(
            ActiveEnvConfigCacheKey,
            JsonSerializer.Serialize(snapshot),
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = ActiveEnvCacheTtl,
            },
            cancellationToken);
    }

    private sealed record CachedEnvSnapshot(
        string EnvironmentKey,
        string DisplayName,
        string BaseUrl,
        string TokenUrl,
        string ApiVersion,
        string ClientId,
        string? ClientSecretEncrypted,
        string IntegrationUsername,
        string? IntegrationPasswordEncrypted);
}
