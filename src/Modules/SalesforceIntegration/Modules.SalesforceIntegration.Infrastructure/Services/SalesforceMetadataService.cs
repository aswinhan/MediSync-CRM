namespace Modules.SalesforceIntegration.Infrastructure.Services;

public sealed class SalesforceMetadataService(
    SalesforceApiClient apiClient,
    SalesforceEnvironmentResolver environmentResolver,
    SalesforceSecretProtector secretProtector,
    SalesforceIntegrationDbContext dbContext,
    IDistributedCache distributedCache,
    IOptionsMonitor<SalesforceOptions> optionsMonitor,
    IPractitionerModuleApi practitionerModuleApi,
    IOrganizationModuleApi organizationModuleApi,
    IAuditModuleApi auditModuleApi,
    IDateTimeProvider dateTimeProvider)
{
    private static readonly TimeSpan MetadataCacheTtl = TimeSpan.FromHours(24);
    private static readonly Guid DefaultStateRowId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public async Task<SalesforceEnvironmentCode> ResolveActiveEnvironmentAsync(
        SalesforceEnvironmentCode? requestedOverride,
        CancellationToken cancellationToken)
    {
        if (requestedOverride.HasValue)
        {
            return requestedOverride.Value;
        }

        var active = await environmentResolver.GetActiveEnvironmentAsync(cancellationToken);
        return active.Environment;
    }

    public async Task<Result<SalesforceEnvironmentOverviewDto>> GetEnvironmentConfigurationAsync(
        CancellationToken cancellationToken)
    {
        var active = await environmentResolver.GetActiveEnvironmentAsync(cancellationToken);
        var rows = await SalesforceEnvironmentResolver.EnsureSeededAsync(
            dbContext,
            optionsMonitor.CurrentValue,
            cancellationToken);

        var items = rows
            .Select(row => SalesforceEnvironmentResolver.MergeWithConfiguration(
                row,
                optionsMonitor.CurrentValue,
                secretProtector))
            .Select(resolved => new SalesforceEnvironmentItemDto(
                resolved.Environment,
                resolved.BaseUrl,
                resolved.TokenUrl,
                resolved.ApiVersion,
                resolved.IsConfigured))
            .ToArray();

        return Result.Success(new SalesforceEnvironmentOverviewDto(
            active.Environment,
            active.ApiVersion,
            items));
    }

    public async Task<Result<SalesforceEnvironmentOverviewDto>> SwitchEnvironmentAsync(
        SalesforceEnvironmentCode targetEnvironment,
        string actorEmail,
        CancellationToken cancellationToken)
    {
        var utcNow = dateTimeProvider.UtcNow;
        var rows = await SalesforceEnvironmentResolver.EnsureSeededAsync(
            dbContext,
            optionsMonitor.CurrentValue,
            cancellationToken);

        var targetKey = targetEnvironment.ToString();
        foreach (var row in rows)
        {
            row.SetActive(
                string.Equals(row.EnvironmentKey, targetKey, StringComparison.OrdinalIgnoreCase),
                actorEmail,
                utcNow);
        }

        var dbState = await dbContext.EnvironmentStates
            .SingleOrDefaultAsync(state => state.Id == DefaultStateRowId, cancellationToken);

        var domainEnv = (SalesforceEnvironmentKey)targetEnvironment;
        if (dbState is null)
        {
            dbState = SalesforceEnvironmentStateEntity.CreateDefault(
                DefaultStateRowId,
                domainEnv,
                optionsMonitor.CurrentValue.ApiVersion);
            dbContext.EnvironmentStates.Add(dbState);
        }
        else
        {
            dbState.SwitchEnvironment(domainEnv, actorEmail);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await environmentResolver.EvictAllCachesAsync(cancellationToken);

        return await GetEnvironmentConfigurationAsync(cancellationToken);
    }

    public async Task<Result<SalesforceSettingsResponse>> GetSettingsAsync(
        CancellationToken cancellationToken)
    {
        var rows = await SalesforceEnvironmentResolver.EnsureSeededAsync(
            dbContext,
            optionsMonitor.CurrentValue,
            cancellationToken);

        var orderedRows = rows
            .OrderBy(row => GetEnvironmentSortOrder(row.EnvironmentKey))
            .ToArray();

        var activeRow = orderedRows.FirstOrDefault(row => row.IsActiveEnvironment) ?? orderedRows[0];

        var dtos = orderedRows
            .Select(row =>
            {
                var resolved = SalesforceEnvironmentResolver.MergeWithConfiguration(
                    row,
                    optionsMonitor.CurrentValue,
                    secretProtector);

                return new SalesforceEnvironmentConfigDto(
                    row.Id,
                    row.EnvironmentKey,
                    row.DisplayName,
                    resolved.BaseUrl,
                    resolved.TokenUrl,
                    resolved.ApiVersion,
                    resolved.ClientId,
                    SalesforceSecretProtector.Mask(resolved.ClientSecret),
                    resolved.IntegrationUsername,
                    row.IsActiveEnvironment,
                    row.LastConnectionTestUtc,
                    row.LastConnectionTestSucceeded,
                    row.LastCatalogSyncUtc,
                    row.ActiveServiceListingCount,
                    row.ModifiedBy,
                    row.ModifiedOnUtc,
                    SalesforceSecretProtector.Mask(resolved.IntegrationPassword));
            })
            .ToArray();

        return Result.Success(new SalesforceSettingsResponse(activeRow.EnvironmentKey, dtos));
    }

    public async Task<Result<SalesforceSettingsResponse>> UpdateSettingsAsync(
        string environmentKey,
        UpdateSalesforceEnvironmentSettingsRequest request,
        Guid actorUserId,
        string actorEmail,
        string actorRoleSnapshot,
        string clientIp,
        string correlationId,
        CancellationToken cancellationToken)
    {
        var rows = await SalesforceEnvironmentResolver.EnsureSeededAsync(
            dbContext,
            optionsMonitor.CurrentValue,
            cancellationToken);

        var targetEntity = rows.FirstOrDefault(row =>
            string.Equals(row.EnvironmentKey, environmentKey.Trim(), StringComparison.OrdinalIgnoreCase));

        if (targetEntity is null)
        {
            return Error.NotFound(
                "Salesforce.EnvironmentNotFound",
                $"Salesforce environment '{environmentKey}' was not found.");
        }

        if (!Uri.TryCreate(request.BaseUrl?.Trim(), UriKind.Absolute, out _) ||
            !Uri.TryCreate(request.TokenUrl?.Trim(), UriKind.Absolute, out _))
        {
            return Error.Validation(
                "Salesforce.InvalidEndpointUrls",
                "Valid absolute BaseUrl and TokenUrl values are required.");
        }

        var utcNow = dateTimeProvider.UtcNow;
        var encryptedSecret = SalesforceSecretProtector.IsMaskedOrEmpty(request.NewClientSecret)
            ? null
            : secretProtector.Protect(request.NewClientSecret!);
        var encryptedPassword = SalesforceSecretProtector.IsMaskedOrEmpty(request.NewIntegrationPassword)
            ? null
            : secretProtector.Protect(request.NewIntegrationPassword!);

        var willActivate = request.IsActiveEnvironment;
        if (willActivate)
        {
            foreach (var row in rows.Where(candidate => candidate.Id != targetEntity.Id))
            {
                if (row.IsActiveEnvironment)
                {
                    row.SetActive(false, actorEmail, utcNow);
                }
            }
        }

        var effectiveActiveFlag = willActivate ||
            (targetEntity.IsActiveEnvironment && rows.All(candidate => candidate.Id == targetEntity.Id || !candidate.IsActiveEnvironment));

        var previousBaseUrl = targetEntity.BaseUrl;
        var previousClientId = targetEntity.ClientId;
        var previousWasActive = targetEntity.IsActiveEnvironment;

        targetEntity.UpdateSettings(
            request.BaseUrl!,
            request.TokenUrl!,
            request.ApiVersion,
            request.ClientId ?? string.Empty,
            request.IntegrationUsername ?? string.Empty,
            effectiveActiveFlag,
            encryptedSecret,
            encryptedPassword,
            actorEmail,
            utcNow);

        await dbContext.SaveChangesAsync(cancellationToken);
        await environmentResolver.EvictAllCachesAsync(cancellationToken);

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorUserId,
                actorEmail,
                actorRoleSnapshot,
                clientIp,
                correlationId,
                AuditCategoryCode.SalesforceIntegration,
                AuditActionCode.SalesforceSettingsUpdated,
                "SalesforceEnvironment",
                targetEntity.Id,
                targetEntity.DisplayName,
                $"Updated Salesforce settings for '{targetEntity.EnvironmentKey}'" +
                (encryptedSecret is not null ? " (ClientSecret rotated)" : string.Empty) +
                (encryptedPassword is not null ? " (integration password rotated)" : string.Empty),
                ExplicitDiffs:
                [
                    new AuditFieldDiffDto("BaseUrl", "Base URL", previousBaseUrl, targetEntity.BaseUrl),
                    new AuditFieldDiffDto("ClientId", "Client ID", previousClientId, targetEntity.ClientId),
                    new AuditFieldDiffDto("IsActiveEnvironment", "Active Environment", previousWasActive.ToString(), targetEntity.IsActiveEnvironment.ToString()),
                    new AuditFieldDiffDto("ClientSecret", "Client Secret", "••••••••", encryptedSecret is not null ? "Rotated" : "Unchanged"),
                ]),
            cancellationToken);

        return await GetSettingsAsync(cancellationToken);
    }

    public async Task<Result<SalesforceConnectionTestResultDto>> TestConnectionAsync(
        string environmentKey,
        CancellationToken cancellationToken)
    {
        var rows = await SalesforceEnvironmentResolver.EnsureSeededAsync(
            dbContext,
            optionsMonitor.CurrentValue,
            cancellationToken);

        var targetEntity = rows.FirstOrDefault(row =>
            string.Equals(row.EnvironmentKey, environmentKey.Trim(), StringComparison.OrdinalIgnoreCase));

        if (targetEntity is null)
        {
            return Error.NotFound(
                "Salesforce.EnvironmentNotFound",
                $"Salesforce environment '{environmentKey}' was not found.");
        }

        var resolvedEnv = SalesforceEnvironmentResolver.MergeWithConfiguration(
            targetEntity,
            optionsMonitor.CurrentValue,
            secretProtector);

        var testResult = await apiClient.TestConnectionAsync(resolvedEnv, cancellationToken);
        targetEntity.RecordConnectionTest(testResult.Succeeded, dateTimeProvider.UtcNow);

        await dbContext.SaveChangesAsync(cancellationToken);
        await distributedCache.RemoveAsync(SalesforceEnvironmentResolver.ActiveEnvConfigCacheKey, cancellationToken);

        return Result.Success(testResult);
    }

    public async Task<Result<SalesforceCatalogSyncResultDto>> SyncCatalogAsync(
        Guid actorUserId,
        string actorEmail,
        string actorRoleSnapshot,
        string clientIp,
        string correlationId,
        CancellationToken cancellationToken)
    {
        var activeEnv = await environmentResolver.GetActiveEnvironmentAsync(cancellationToken);

        var listingsResult = await GetServiceListingsAsync(
            forceRefresh: true,
            activeEnv.Environment,
            cancellationToken);

        if (listingsResult.IsFailure)
        {
            return listingsResult.Error;
        }

        var recordTypesResult = await GetRecordTypesAsync(
            forceRefresh: true,
            activeEnv.Environment,
            cancellationToken);

        if (recordTypesResult.IsFailure)
        {
            return recordTypesResult.Error;
        }

        var category = SalesforceConstants.PicklistCategories.ServiceListing;
        var existingListings = await dbContext.MasterPicklistItems
            .Where(item => item.Category == category)
            .ToListAsync(cancellationToken);
        var existingByCode = existingListings.ToDictionary(item => item.Code, StringComparer.OrdinalIgnoreCase);
        var activeCodes = listingsResult.Value.Select(item => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < listingsResult.Value.Count; index++)
        {
            var listing = listingsResult.Value[index];
            if (existingByCode.TryGetValue(listing.Id, out var existingListing))
            {
                existingListing.Update(category, listing.Id, listing.Name, null, index);
                if (!existingListing.IsActive)
                {
                    existingListing.ToggleActive();
                }
            }
            else
            {
                dbContext.MasterPicklistItems.Add(MasterPicklistItemEntity.Create(
                    Guid.NewGuid(), category, listing.Id, listing.Name, null, index));
            }
        }

        foreach (var staleListing in existingListings.Where(item => item.IsActive && !activeCodes.Contains(item.Code)))
        {
            staleListing.ToggleActive();
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await distributedCache.RemoveAsync(SalesforceConstants.MasterDataCacheKey, cancellationToken);

        var syncedAtUtc = dateTimeProvider.UtcNow;
        var rows = await SalesforceEnvironmentResolver.EnsureSeededAsync(
            dbContext,
            optionsMonitor.CurrentValue,
            cancellationToken);

        var activeRow = rows.FirstOrDefault(row =>
            string.Equals(row.EnvironmentKey, activeEnv.EnvironmentKey, StringComparison.OrdinalIgnoreCase));

        if (activeRow is not null)
        {
            activeRow.RecordCatalogSync(listingsResult.Value.Count, syncedAtUtc);
            await dbContext.SaveChangesAsync(cancellationToken);
            await distributedCache.RemoveAsync(SalesforceEnvironmentResolver.ActiveEnvConfigCacheKey, cancellationToken);
        }

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorUserId,
                actorEmail,
                actorRoleSnapshot,
                clientIp,
                correlationId,
                AuditCategoryCode.SalesforceIntegration,
                AuditActionCode.ServiceCatalogSynced,
                "SalesforceEnvironment",
                activeRow?.Id ?? Guid.Empty,
                activeEnv.DisplayName,
                $"Synchronized {listingsResult.Value.Count} active Service_Listing__c and {recordTypesResult.Value.Count} RecordType records from '{activeEnv.EnvironmentKey}'."),
            cancellationToken);

        return Result.Success(new SalesforceCatalogSyncResultDto(
            syncedAtUtc,
            listingsResult.Value.Count,
            recordTypesResult.Value.Count));
    }

    private static int GetEnvironmentSortOrder(string key) =>
        string.Equals(key, "Production", StringComparison.OrdinalIgnoreCase) ? 1 : 99;

    public async Task<Result<IReadOnlyList<SalesforceServiceListingItemDto>>> GetServiceListingsAsync(
        bool forceRefresh,
        SalesforceEnvironmentCode? environmentOverride,
        CancellationToken cancellationToken)
    {
        var environment = await ResolveActiveEnvironmentAsync(environmentOverride, cancellationToken);
        var cacheKey = $"sf:servicelistings:{environment.ToString().ToLowerInvariant()}";

        if (!forceRefresh)
        {
            var cachedJson = await distributedCache.GetStringAsync(cacheKey, cancellationToken);
            if (!string.IsNullOrWhiteSpace(cachedJson))
            {
                var cachedList = JsonSerializer.Deserialize<SalesforceServiceListingItemDto[]>(cachedJson);
                if (cachedList is not null)
                {
                    return Result.Success<IReadOnlyList<SalesforceServiceListingItemDto>>(cachedList);
                }
            }
        }

        var soql = "SELECT Id, Name FROM Service_Listing__c WHERE is_Certification__c = true AND Active__c = true";
        var encodedSoql = Uri.EscapeDataString(soql);
        var path = $"/services/data/v59.0/query/?q={encodedSoql}";

        var httpResult = await apiClient.GetAsync(environment, path, cancellationToken);
        if (httpResult.IsFailure)
        {
            return httpResult.Error;
        }

        if (httpResult.Value.StatusCode < 200 || httpResult.Value.StatusCode >= 300)
        {
            return Error.Failure(
                "Salesforce.ServiceListingsQueryFailed",
                $"Salesforce SOQL query for Service_Listing__c failed ({httpResult.Value.StatusCode}): {httpResult.Value.ResponseBody}");
        }

        var parsed = JsonSerializer.Deserialize<SalesforceQueryResponse<SalesforceServiceListingRecord>>(
            httpResult.Value.ResponseBody);

        var listings = (parsed?.Records ?? [])
            .Where(record => !string.IsNullOrWhiteSpace(record.Id) && !string.IsNullOrWhiteSpace(record.Name))
            .Select(record => new SalesforceServiceListingItemDto(record.Id!, record.Name!))
            .ToArray();

        await distributedCache.SetStringAsync(
            cacheKey,
            JsonSerializer.Serialize(listings),
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = MetadataCacheTtl,
            },
            cancellationToken);

        var dbState = await dbContext.EnvironmentStates
            .SingleOrDefaultAsync(state => state.Id == DefaultStateRowId, cancellationToken);
        if (dbState is not null)
        {
            dbState.RecordServiceListingCacheRefresh(listings.Length, dateTimeProvider.UtcNow);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return Result.Success<IReadOnlyList<SalesforceServiceListingItemDto>>(listings);
    }

    public async Task<Result<IReadOnlyList<SalesforceAccountSiteItemDto>>> GetAccountSitesAsync(
        string salesforceProfileId,
        SalesforceEnvironmentCode? environmentOverride,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(salesforceProfileId))
        {
            return Error.Validation(
                "Salesforce.ProfileIdRequired",
                "A Salesforce CredentialingProfileId is required to look up Account_Site__c records.");
        }

        var environment = await ResolveActiveEnvironmentAsync(environmentOverride, cancellationToken);
        var path = $"/services/apexrest/api/Account/{Uri.EscapeDataString(salesforceProfileId.Trim())}";

        var httpResult = await apiClient.GetAsync(environment, path, cancellationToken);
        if (httpResult.IsFailure)
        {
            return httpResult.Error;
        }

        if (httpResult.Value.StatusCode < 200 || httpResult.Value.StatusCode >= 300)
        {
            return Error.Failure(
                "Salesforce.AccountSitesLookupFailed",
                $"Salesforce Apex REST Account lookup failed ({httpResult.Value.StatusCode}): {httpResult.Value.ResponseBody}");
        }

        var sites = ParseAccountSitesResponse(httpResult.Value.ResponseBody);
        return Result.Success<IReadOnlyList<SalesforceAccountSiteItemDto>>(sites);
    }

    public async Task<Result<IReadOnlyList<SalesforceRecordTypeItemDto>>> GetRecordTypesAsync(
        bool forceRefresh,
        SalesforceEnvironmentCode? environmentOverride,
        CancellationToken cancellationToken)
    {
        var environment = await ResolveActiveEnvironmentAsync(environmentOverride, cancellationToken);
        var cacheKey = $"sf:recordtypes:{environment.ToString().ToLowerInvariant()}";

        if (!forceRefresh)
        {
            var cachedJson = await distributedCache.GetStringAsync(cacheKey, cancellationToken);
            if (!string.IsNullOrWhiteSpace(cachedJson))
            {
                var cachedList = JsonSerializer.Deserialize<SalesforceRecordTypeItemDto[]>(cachedJson);
                if (cachedList is not null)
                {
                    return Result.Success<IReadOnlyList<SalesforceRecordTypeItemDto>>(cachedList);
                }
            }
        }

        const string soql =
            "SELECT Id, DeveloperName, SobjectType FROM RecordType WHERE SobjectType IN ('Practitioner_Licenses_Certifications__c', 'Credentialing_Profile__c')";
        var path = $"/services/data/v59.0/query/?q={Uri.EscapeDataString(soql)}";

        var httpResult = await apiClient.GetAsync(environment, path, cancellationToken);
        if (httpResult.IsFailure)
        {
            return httpResult.Error;
        }

        if (httpResult.Value.StatusCode < 200 || httpResult.Value.StatusCode >= 300)
        {
            return Error.Failure(
                "Salesforce.RecordTypeQueryFailed",
                $"Salesforce RecordType lookup failed ({httpResult.Value.StatusCode}): {httpResult.Value.ResponseBody}");
        }

        var parsed = JsonSerializer.Deserialize<SalesforceQueryResponse<SalesforceRecordTypeRecord>>(
            httpResult.Value.ResponseBody);

        var items = (parsed?.Records ?? [])
            .Where(record =>
                !string.IsNullOrWhiteSpace(record.Id) &&
                !string.IsNullOrWhiteSpace(record.DeveloperName) &&
                !string.IsNullOrWhiteSpace(record.SobjectType))
            .Select(record => new SalesforceRecordTypeItemDto(
                record.Id!,
                record.DeveloperName!,
                record.SobjectType!))
            .ToArray();

        await distributedCache.SetStringAsync(
            cacheKey,
            JsonSerializer.Serialize(items),
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = MetadataCacheTtl,
            },
            cancellationToken);

        return Result.Success<IReadOnlyList<SalesforceRecordTypeItemDto>>(items);
    }

    public async Task<Result<SalesforcePullResponse>> PullCredentialingProfileAsync(
        SalesforceSyncEntityType entityType,
        string salesforceProfileId,
        SalesforceEnvironmentCode? environmentOverride,
        Guid actorUserId,
        string actorEmail,
        string actorRoleSnapshot,
        string clientIp,
        string correlationId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(salesforceProfileId))
        {
            return Error.Validation(
                "Salesforce.ProfileIdRequired",
                "Salesforce Credentialing_Profile__c Id is required for pull.");
        }

        var trimmedSfId = salesforceProfileId.Trim();
        var environment = await ResolveActiveEnvironmentAsync(environmentOverride, cancellationToken);
        var compositePayload = new
        {
            allOrNone = true,
            compositeRequest = new[]
            {
                new
                {
                    method = "GET",
                    url = $"/services/data/{SalesforceConstants.ApiVersion59}/sobjects/{SalesforceConstants.CredentialingProfile}/{Uri.EscapeDataString(trimmedSfId)}",
                    referenceId = "thisCredentialingProfile",
                },
            },
        };

        var httpResult = await apiClient.PostJsonAsync(
            environment,
            $"/services/data/{SalesforceConstants.ApiVersion59}/composite/",
            compositePayload,
            cancellationToken);
        if (httpResult.IsFailure)
        {
            return httpResult.Error;
        }

        if (httpResult.Value.StatusCode < 200 || httpResult.Value.StatusCode >= 300)
        {
            return Error.Failure(
                "Salesforce.PullProfileFailed",
                $"Salesforce Composite pull for Credentialing_Profile__c/{trimmedSfId} failed ({httpResult.Value.StatusCode}): {httpResult.Value.ResponseBody}");
        }

        using var compositeResponse = JsonDocument.Parse(httpResult.Value.ResponseBody);
        if (!compositeResponse.RootElement.TryGetProperty("compositeResponse", out var subresponses) ||
            subresponses.ValueKind != JsonValueKind.Array ||
            subresponses.GetArrayLength() == 0)
        {
            return Error.Failure(
                "Salesforce.PullParseFailed",
                "Salesforce Composite pull response did not contain a Credentialing_Profile__c result.");
        }

        var profileResponse = subresponses[0];
        if (!profileResponse.TryGetProperty("httpStatusCode", out var statusCodeElement) ||
            !statusCodeElement.TryGetInt32(out var subrequestStatus) ||
            subrequestStatus < 200 || subrequestStatus >= 300 ||
            !profileResponse.TryGetProperty("body", out var profileBody))
        {
            return Error.Failure(
                "Salesforce.PullProfileFailed",
                $"Salesforce Composite GET Credentialing_Profile__c/{trimmedSfId} failed: {profileResponse}");
        }

        var remoteProfile = profileBody.Deserialize<SalesforceCredentialingProfilePullDto>();

        if (remoteProfile is null)
        {
            return Error.Failure(
                "Salesforce.PullParseFailed",
                "Unable to deserialize Credentialing_Profile__c payload from Salesforce.");
        }

        var applicationStatus = remoteProfile.ApplicationStatus?.Trim() ?? string.Empty;
        var isEditLocked = string.Equals(applicationStatus, "Pending Provider Edits", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(applicationStatus, "Edits Pending Approval", StringComparison.OrdinalIgnoreCase);

        Guid localProfileId;

        if (entityType == SalesforceSyncEntityType.Practitioner)
        {
            var pulledDocument = MapPulledPractitionerDocument(trimmedSfId, remoteProfile);
            var pullApplyResult = await practitionerModuleApi.ApplySalesforcePullAsync(
                new ApplySalesforcePullRequest(trimmedSfId, pulledDocument),
                cancellationToken);

            if (pullApplyResult.IsFailure)
            {
                return pullApplyResult.Error;
            }

            localProfileId = pullApplyResult.Value.Id;

            if (isEditLocked)
            {
                await practitionerModuleApi.UpdateSyncOutcomeAsync(
                    localProfileId,
                    new ApplySalesforceSyncResultRequest(
                        PractitionerSyncStatusCode.EditLockedInCrm,
                        trimmedSfId,
                        false),
                    cancellationToken);
            }
        }
        else
        {
            var pulledDocument = MapPulledOrganizationDocument(trimmedSfId, remoteProfile);
            var pullApplyResult = await organizationModuleApi.ApplySalesforcePullAsync(
                new ApplyOrganizationPullRequest(trimmedSfId, pulledDocument),
                cancellationToken);

            if (pullApplyResult.IsFailure)
            {
                return pullApplyResult.Error;
            }

            localProfileId = pullApplyResult.Value.Id;

            if (isEditLocked)
            {
                await organizationModuleApi.UpdateSyncOutcomeAsync(
                    localProfileId,
                    new ApplyOrganizationSyncResultRequest(
                        OrganizationSyncStatusCode.EditLockedInCrm,
                        trimmedSfId,
                        false),
                    cancellationToken);
            }
        }

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorUserId,
                actorEmail,
                actorRoleSnapshot,
                clientIp,
                correlationId,
                AuditCategoryCode.SalesforceIntegration,
                AuditActionCode.PullExecuted,
                entityType.ToString(),
                localProfileId,
                remoteProfile.ProviderName ?? trimmedSfId,
                $"Pulled Credentialing_Profile__c '{trimmedSfId}' from Salesforce '{environment}' (Application_Status__c='{applicationStatus}', EditLocked={isEditLocked})"),
            cancellationToken);

        return Result.Success(new SalesforcePullResponse(
            entityType,
            localProfileId,
            trimmedSfId,
            environment,
            applicationStatus,
            isEditLocked,
            remoteProfile.ProviderName,
            remoteProfile.ResponsibleCredentialingCoordinator));
    }

    private static IReadOnlyList<SalesforceAccountSiteItemDto> ParseAccountSitesResponse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        if (root.ValueKind == JsonValueKind.Array)
        {
            return ExtractAccountSitesFromArray(root);
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            if (root.TryGetProperty("sites", out var sitesElement) && sitesElement.ValueKind == JsonValueKind.Array)
            {
                return ExtractAccountSitesFromArray(sitesElement);
            }

            if (root.TryGetProperty("records", out var recordsElement) && recordsElement.ValueKind == JsonValueKind.Array)
            {
                return ExtractAccountSitesFromArray(recordsElement);
            }

            if (root.TryGetProperty("Id", out _) || root.TryGetProperty("id", out _))
            {
                return ExtractAccountSitesFromSingleObject(root);
            }
        }

        return [];
    }

    private static IReadOnlyList<SalesforceAccountSiteItemDto> ExtractAccountSitesFromArray(JsonElement arrayElement)
    {
        var results = new List<SalesforceAccountSiteItemDto>();
        foreach (var item in arrayElement.EnumerateArray())
        {
            results.AddRange(ExtractAccountSitesFromSingleObject(item));
        }

        return results;
    }

    private static IReadOnlyList<SalesforceAccountSiteItemDto> ExtractAccountSitesFromSingleObject(JsonElement item)
    {
        var id = GetStringProperty(item, "Id") ?? GetStringProperty(item, "id");
        var name = GetStringProperty(item, "Name") ?? GetStringProperty(item, "name") ?? id;
        var address = GetStringProperty(item, "AddressSummary")
            ?? GetStringProperty(item, "ShippingStreet")
            ?? GetStringProperty(item, "Address__c");

        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name))
        {
            return [];
        }

        return [new SalesforceAccountSiteItemDto(id, name, address)];
    }

    private static string? GetStringProperty(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(propertyName, out var propertyValue) &&
            propertyValue.ValueKind == JsonValueKind.String)
        {
            return propertyValue.GetString();
        }

        return null;
    }

    private static PractitionerDocumentDto MapPulledPractitionerDocument(
        string salesforceProfileId,
        SalesforceCredentialingProfilePullDto remoteProfile)
    {
        var fullName = remoteProfile.ProviderName?.Trim() ?? "Imported Provider";
        var parts = fullName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var firstName = !string.IsNullOrWhiteSpace(remoteProfile.FirstName)
            ? remoteProfile.FirstName.Trim()
            : parts.Length > 0 ? parts[0] : "Imported";
        var lastName = !string.IsNullOrWhiteSpace(remoteProfile.LastName)
            ? remoteProfile.LastName.Trim()
            : parts.Length > 1 ? parts[1] : "Provider";

        return new PractitionerDocumentDto(
            new SubmissionDetailsDto(
                DateOnly.FromDateTime(DateTime.UtcNow),
                remoteProfile.ResponsibleCredentialingCoordinator,
                salesforceProfileId),
            new PractitionerIdentityDto(
                firstName,
                remoteProfile.MiddleInitial,
                lastName,
                remoteProfile.FormerLastName,
                null,
                remoteProfile.ReadTaxIdString() ?? "000000000",
                remoteProfile.PractitionerNpi,
                false,
                null),
            new AddressDetailsDto(
                remoteProfile.OfficeStreet1,
                remoteProfile.OfficeStreet2,
                remoteProfile.OfficeCity,
                remoteProfile.OfficeState,
                remoteProfile.OfficeZip,
                remoteProfile.OfficeCounty),
            new AddressDetailsDto(null, null, null, null, null, null),
            true,
            [],
            [],
            [],
            [],
            new ProfessionalBackgroundDto([], null, [], null, false, null, null, null, null, null, null),
            new WorkHistoryDto(false, null, null, null, null, null, null),
            new DisclosuresAndAttestationsDto(null, null, null, null, null, null, null, null, null, null, false, null, null),
            new PsvDetailsDto(
                null, null,
                PractitionerPsvStatusCode.NotStarted,
                null, null, null,
                remoteProfile.ResponsibleCredentialingCoordinator,
                null, null, null,
                false, null, false, null, false, null, false, null, null,
                false, null, false, null, false, null, false, null, false, null,
                false, null, false, null, false, null, false, null, false, null));
    }

    private static OrganizationDocumentDto MapPulledOrganizationDocument(
        string salesforceProfileId,
        SalesforceCredentialingProfilePullDto remoteProfile)
    {
        return new OrganizationDocumentDto(
            new OrganizationSubmissionDetailsDto(
                remoteProfile.ResponsibleCredentialingCoordinator,
                salesforceProfileId),
            new OrganizationDetailsSectionDto(
                remoteProfile.ProviderName ?? "Imported Organization",
                remoteProfile.ReadTaxIdString() ?? "000000000",
                remoteProfile.ReadOrganizationNpiString(),
                null,
                remoteProfile.Website,
                remoteProfile.Email,
                false,
                [],
                false,
                false,
                false,
                false,
                false,
                [],
                null,
                null,
                remoteProfile.OfficePhoneNumber,
                null),
            new OrganizationAddressDetailsDto(
                remoteProfile.OfficeStreet1,
                remoteProfile.OfficeStreet2,
                remoteProfile.OfficeCity,
                remoteProfile.OfficeState,
                remoteProfile.OfficeZip,
                remoteProfile.OfficeCounty),
            [],
            [],
            new OrganizationAccreditationSectionDto(false, null, null, null, null, null, false, null, null, null),
            new OrganizationDocumentsSectionDto(
                new OrganizationDocumentSlotDto(null, null, null),
                new OrganizationDocumentSlotDto(null, null, null),
                new OrganizationDocumentSlotDto(null, null, null),
                new OrganizationDocumentSlotDto(null, null, null),
                new OrganizationDocumentSlotDto(null, null, null),
                false,
                new OrganizationDocumentSlotDto(null, null, null)),
            new OrganizationDisclosuresSectionDto(
                false,
                ThreeOptionDisclosureChoice.No, null,
                ThreeOptionDisclosureChoice.No, null,
                ThreeOptionDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                YesNoDisclosureChoice.No, null,
                null),
            new OrganizationPsvSectionDto(
                null, null, null, false, null, null,
                OrganizationPsvStatusCode.NotStarted,
                null, null, remoteProfile.ResponsibleCredentialingCoordinator,
                null, null, null, false, null, false, null, false, null,
                false, null, null, false, false, false, false));
    }

    private sealed class SalesforceQueryResponse<TRecord>
    {
        [JsonPropertyName("totalSize")]
        public int TotalSize { get; set; }

        [JsonPropertyName("done")]
        public bool Done { get; set; }

        [JsonPropertyName("records")]
        public List<TRecord> Records { get; set; } = [];
    }

    private sealed class SalesforceServiceListingRecord
    {
        [JsonPropertyName("Id")]
        public string? Id { get; set; }

        [JsonPropertyName("Name")]
        public string? Name { get; set; }
    }

    private sealed class SalesforceRecordTypeRecord
    {
        [JsonPropertyName("Id")]
        public string? Id { get; set; }

        [JsonPropertyName("DeveloperName")]
        public string? DeveloperName { get; set; }

        [JsonPropertyName("SobjectType")]
        public string? SobjectType { get; set; }
    }

    private sealed class SalesforceCredentialingProfilePullDto
    {
        [JsonPropertyName("Id")]
        public string? Id { get; set; }

        [JsonPropertyName("Application_Status__c")]
        public string? ApplicationStatus { get; set; }

        [JsonPropertyName("Provider_Name__c")]
        public string? ProviderName { get; set; }

        [JsonPropertyName("First_Name__c")]
        public string? FirstName { get; set; }

        [JsonPropertyName("Middle_Initial__c")]
        public string? MiddleInitial { get; set; }

        [JsonPropertyName("Last_Name__c")]
        public string? LastName { get; set; }

        [JsonPropertyName("Former_Last_Name__c")]
        public string? FormerLastName { get; set; }

        [JsonPropertyName("Responsible_Credentialing_Coordinator__c")]
        public string? ResponsibleCredentialingCoordinator { get; set; }

        [JsonPropertyName("Tax_ID__c")]
        public JsonElement? TaxIdRaw { get; set; }

        [JsonPropertyName("Practitioner_NPI__c")]
        public string? PractitionerNpi { get; set; }

        [JsonPropertyName("NPI__c")]
        public JsonElement? OrganizationNpiRaw { get; set; }

        [JsonPropertyName("Email__c")]
        public string? Email { get; set; }

        [JsonPropertyName("Office_Phone_Number__c")]
        public string? OfficePhoneNumber { get; set; }

        [JsonPropertyName("Website__c")]
        public string? Website { get; set; }

        [JsonPropertyName("Office_Address_Street_1__c")]
        public string? OfficeStreet1 { get; set; }

        [JsonPropertyName("Office_Address_Street_2__c")]
        public string? OfficeStreet2 { get; set; }

        [JsonPropertyName("Office_Address_City__c")]
        public string? OfficeCity { get; set; }

        [JsonPropertyName("Office_Address_State__c")]
        public string? OfficeState { get; set; }

        [JsonPropertyName("Office_Address_Zipcode__c")]
        public string? OfficeZip { get; set; }

        [JsonPropertyName("Office_Address_County__c")]
        public string? OfficeCounty { get; set; }

        public string? ReadTaxIdString() => ReadScalar(TaxIdRaw);

        public string? ReadOrganizationNpiString() => ReadScalar(OrganizationNpiRaw);

        private static string? ReadScalar(JsonElement? element)
        {
            if (!element.HasValue)
            {
                return null;
            }

            return element.Value.ValueKind switch
            {
                JsonValueKind.String => element.Value.GetString(),
                JsonValueKind.Number => element.Value.GetRawText(),
                _ => null,
            };
        }
    }
}
