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

        // Best-effort refresh of ContentVersion.UC_Document_Type__c active picklist values.
        await GetContentVersionDocumentTypePicklistAsync(
            forceRefresh: true,
            activeEnv.Environment,
            cancellationToken);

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
            "SELECT Id, DeveloperName, SobjectType FROM RecordType WHERE IsActive = true AND SobjectType IN ('Practitioner_Licenses_Certifications__c', 'Credentialing_Profile__c')";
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

    public async Task<Result<IReadOnlyList<string>>> GetContentVersionDocumentTypePicklistAsync(
        bool forceRefresh,
        SalesforceEnvironmentCode? environmentOverride,
        CancellationToken cancellationToken)
    {
        var environment = await ResolveActiveEnvironmentAsync(environmentOverride, cancellationToken);
        var cacheKey = $"sf:contentversion:uc_document_type:{environment.ToString().ToLowerInvariant()}";

        if (!forceRefresh)
        {
            var cachedJson = await distributedCache.GetStringAsync(cacheKey, cancellationToken);
            if (!string.IsNullOrWhiteSpace(cachedJson))
            {
                var cachedList = JsonSerializer.Deserialize<string[]>(cachedJson);
                if (cachedList is not null)
                {
                    return Result.Success<IReadOnlyList<string>>(cachedList);
                }
            }
        }

        var path = $"/services/data/{SalesforceConstants.ApiVersion59}/sobjects/{SalesforceConstants.ContentVersion}/describe";
        var httpResult = await apiClient.GetAsync(environment, path, cancellationToken);
        if (httpResult.IsFailure)
        {
            return httpResult.Error;
        }

        if (httpResult.Value.StatusCode < 200 || httpResult.Value.StatusCode >= 300)
        {
            return Error.Failure(
                "Salesforce.ContentVersionDescribeFailed",
                $"Salesforce ContentVersion describe failed ({httpResult.Value.StatusCode}): {httpResult.Value.ResponseBody}");
        }

        var activeValues = ParseContentVersionDocumentTypePicklist(httpResult.Value.ResponseBody);

        await distributedCache.SetStringAsync(
            cacheKey,
            JsonSerializer.Serialize(activeValues),
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = MetadataCacheTtl,
            },
            cancellationToken);

        return Result.Success<IReadOnlyList<string>>(activeValues);
    }

    private static string[] ParseContentVersionDocumentTypePicklist(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return [];
        }

        using var document = JsonDocument.Parse(responseBody);
        if (!document.RootElement.TryGetProperty("fields", out var fields) ||
            fields.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        foreach (var field in fields.EnumerateArray())
        {
            if (!field.TryGetProperty("name", out var nameElement) ||
                !string.Equals(nameElement.GetString(), "UC_Document_Type__c", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!field.TryGetProperty("picklistValues", out var picklistValues) ||
                picklistValues.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var results = new List<string>();
            foreach (var entry in picklistValues.EnumerateArray())
            {
                var isActive = entry.TryGetProperty("active", out var activeElement) &&
                    activeElement.ValueKind == JsonValueKind.True;
                if (!isActive)
                {
                    continue;
                }

                var value = entry.TryGetProperty("value", out var valueElement)
                    ? valueElement.GetString()?.Trim()
                    : null;
                if (!string.IsNullOrWhiteSpace(value) && seen.Add(value))
                {
                    results.Add(value);
                }
            }

            return [.. results];
        }

        return [];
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
        CancellationToken cancellationToken,
        Guid? localProfileIdOverride = null)
    {
        if (string.IsNullOrWhiteSpace(salesforceProfileId))
        {
            return Error.Validation(
                "Salesforce.ProfileIdRequired",
                "Salesforce Credentialing_Profile__c Id is required for pull.");
        }

        var trimmedSfId = salesforceProfileId.Trim();
        var environment = await ResolveActiveEnvironmentAsync(environmentOverride, cancellationToken);
        var escapedSfId = trimmedSfId.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal);
        var psvSoql =
            "SELECT Id, Name, PSV_Status__c, Creation_Date__c, Completion_Date__c, Primary_Source_Verifier__c, " +
            "Verifier_s_Credentialing_Organization__c, Other_Accred__c, LARA_License__c, MDHHS_Sanctioned_Provider_Check__c, " +
            "Office_of_Inspector_General_Check__c, SAM_gov_Check__c, Ichat_Background_Check__c, Workforce_Background_Check__c, " +
            "LARA_Uploaded__c, Medicare_Base_Enrollment__c, Medicare_Opt_Out__c, Official_Transcript_from_Accredited_Scho__c, " +
            "Degree_Verification__c, ECFMG__c, AMA_Verification__c, AOA_Verification__c, MCBAP_Verification__c, " +
            "MI_Public_Sex_Offender_Registry_Check__c, National_Sex_Offender_Registry_Check__c, Proof_of_Accreditation__c, " +
            "Disciplinary_status_with_regulatory_boar__c, At_least_five_year_history_of_organizati__c, " +
            $"On_Site_Quality_Assessment_Recredential__c FROM Primary_Source_Verification__c WHERE Credentialing_Profile__c = '{escapedSfId}' ORDER BY CreatedDate DESC LIMIT 1";

        var compositePayload = new
        {
            allOrNone = false,
            compositeRequest = new[]
            {
                new
                {
                    method = "GET",
                    url = $"/services/data/{SalesforceConstants.ApiVersion59}/sobjects/{SalesforceConstants.CredentialingProfile}/{Uri.EscapeDataString(trimmedSfId)}",
                    referenceId = "thisCredentialingProfile",
                },
                new
                {
                    method = "GET",
                    url = $"/services/data/{SalesforceConstants.ApiVersion59}/query/?q={Uri.EscapeDataString(psvSoql)}",
                    referenceId = "thisPsvRecords",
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

        SalesforcePrimarySourceVerificationPullDto? remotePsv = null;
        if (subresponses.GetArrayLength() > 1)
        {
            var psvResponse = subresponses[1];
            if (psvResponse.TryGetProperty("httpStatusCode", out var psvStatusEl) &&
                psvStatusEl.TryGetInt32(out var psvStatus) &&
                psvStatus >= 200 && psvStatus < 300 &&
                psvResponse.TryGetProperty("body", out var psvBody) &&
                psvBody.ValueKind == JsonValueKind.Object)
            {
                var psvQuery = psvBody.Deserialize<SalesforceQueryResponse<SalesforcePrimarySourceVerificationPullDto>>();
                remotePsv = psvQuery?.Records.FirstOrDefault();
            }
        }

        var applicationStatus = remoteProfile.ApplicationStatus?.Trim() ?? string.Empty;
        var isEditLocked = string.Equals(applicationStatus, "Pending Provider Edits", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(applicationStatus, "Edits Pending Approval", StringComparison.OrdinalIgnoreCase);

        Guid localProfileId;

        if (entityType == SalesforceSyncEntityType.Practitioner)
        {
            var (pulledDocument, populatedFields) = MapPulledPractitionerDocument(trimmedSfId, remoteProfile, remotePsv);
            var pullApplyResult = await practitionerModuleApi.ApplySalesforcePullAsync(
                new ApplySalesforcePullRequest(trimmedSfId, pulledDocument, localProfileIdOverride, populatedFields),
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
            var (pulledDocument, populatedFields) = MapPulledOrganizationDocument(trimmedSfId, remoteProfile, remotePsv);
            var pullApplyResult = await organizationModuleApi.ApplySalesforcePullAsync(
                new ApplyOrganizationPullRequest(trimmedSfId, pulledDocument, localProfileIdOverride, populatedFields),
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
            remoteProfile.ResponsibleCredentialingCoordinator,
            TrimOrNull(remoteProfile.RecordTypeId)));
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

    private static (PractitionerDocumentDto Document, IReadOnlyCollection<string> PopulatedFields) MapPulledPractitionerDocument(
        string salesforceProfileId,
        SalesforceCredentialingProfilePullDto remoteProfile,
        SalesforcePrimarySourceVerificationPullDto? remotePsv)
    {
        var populated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string? TrackString(string key, string? raw)
        {
            var trimmed = TrimOrNull(raw);
            if (trimmed is not null)
            {
                populated.Add(key);
            }

            return trimmed;
        }

        DateOnly? TrackDate(string key, string? raw)
        {
            var parsed = ParseDateOnly(raw);
            if (parsed.HasValue)
            {
                populated.Add(key);
            }

            return parsed;
        }

        bool TrackBool(string key, JsonElement? raw, bool defaultValue = false)
        {
            var parsed = ReadBool(raw);
            if (parsed.HasValue)
            {
                populated.Add(key);
                return parsed.Value;
            }

            return defaultValue;
        }

        string? TrackYesNo(string key, JsonElement? raw)
        {
            var parsed = ReadYesNo(raw);
            if (parsed is not null)
            {
                populated.Add(key);
            }

            return parsed;
        }

        IReadOnlyList<string> TrackPicklist(string key, string? raw)
        {
            var values = SplitMultiPicklist(raw);
            if (values.Length > 0)
            {
                populated.Add(key);
            }

            return values;
        }

        var recordTypeId = TrackString("SubmissionDetails.SalesforceRecordTypeId", remoteProfile.RecordTypeId);
        var submissionDate = TrackDate("SubmissionDetails.SubmissionDate", remoteProfile.SubmissionDate);
        var submittedByEmail = TrackString("SubmissionDetails.SubmittedByEmail", remoteProfile.ResponsibleCredentialingCoordinator);

        var explicitFirstName = TrackString("PractitionerIdentity.FirstName", remoteProfile.FirstName);
        var explicitLastName = TrackString("PractitionerIdentity.LastName", remoteProfile.LastName);
        var fullNameParts = (remoteProfile.ProviderName?.Trim() ?? string.Empty)
            .Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var firstName = explicitFirstName ?? (fullNameParts.Length > 0 ? fullNameParts[0] : string.Empty);
        var lastName = explicitLastName ?? (fullNameParts.Length > 1 ? fullNameParts[1] : string.Empty);
        var middleName = TrackString("PractitionerIdentity.MiddleName", remoteProfile.MiddleInitial);
        var formerLastName = TrackString("PractitionerIdentity.FormerLastName", remoteProfile.FormerLastName);
        var dateOfBirth = TrackDate("PractitionerIdentity.DateOfBirth", remoteProfile.DateOfBirth);
        var taxIdRaw = TrackString("PractitionerIdentity.TaxIdRaw", remoteProfile.ReadTaxIdString());
        var individualNpi = TrackString("PractitionerIdentity.IndividualNpi", remoteProfile.ReadPractitionerNpiString());
        var medicareNumber = TrackString("PractitionerIdentity.MedicareNumber", remoteProfile.ReadMedicareNumberString());
        var isMedicareProvider = TrackBool("PractitionerIdentity.IsMedicareProvider", remoteProfile.MedicareProviderRaw, !string.IsNullOrWhiteSpace(medicareNumber));
        if (medicareNumber is not null)
        {
            populated.Add("PractitionerIdentity.IsMedicareProvider");
        }

        var officeStreet1 = TrackString("OfficeAddress.Street1", remoteProfile.OfficeStreet1);
        var officeStreet2 = TrackString("OfficeAddress.Street2", remoteProfile.OfficeStreet2);
        var officeCity = TrackString("OfficeAddress.City", remoteProfile.OfficeCity);
        var officeState = TrackString("OfficeAddress.State", UsStateNormalizer.Normalize(remoteProfile.OfficeState));
        var officeZip = TrackString("OfficeAddress.ZipCode", remoteProfile.ReadOfficeZipString());
        var officeCounty = TrackString("OfficeAddress.County", remoteProfile.OfficeCounty);

        var homeStreet1 = TrackString("HomeAddress.Street1", remoteProfile.HomeStreet1);
        var homeStreet2 = TrackString("HomeAddress.Street2", remoteProfile.HomeStreet2);
        var homeCity = TrackString("HomeAddress.City", remoteProfile.HomeCity);
        var homeState = TrackString("HomeAddress.State", UsStateNormalizer.Normalize(remoteProfile.HomeState));
        var homeZip = TrackString("HomeAddress.ZipCode", remoteProfile.ReadHomeZipString());
        var homeCounty = TrackString("HomeAddress.County", remoteProfile.HomeCounty);

        var hasAnyHomeAddress = homeStreet1 is not null || homeStreet2 is not null ||
            homeCity is not null || homeState is not null || homeZip is not null || homeCounty is not null;
        if (hasAnyHomeAddress)
        {
            populated.Add("SameAsOfficeAddress");
        }

        var specialties = TrackPicklist("ProfessionalBackground.Specialties", remoteProfile.Specialties ?? remoteProfile.Specialty);
        var otherSpecialty = TrackString("ProfessionalBackground.OtherSpecialty", remoteProfile.OtherSpecialty ?? remoteProfile.SpecialtyOther);
        var languages = TrackPicklist("ProfessionalBackground.LanguagesSpoken", remoteProfile.LanguagesSpoken);
        var culturalPicklist = TrackYesNo("ProfessionalBackground.CulturalCompetencyTrained", remoteProfile.CulturalCompetenciesPicklistRaw);
        var culturalDetails = TrackString("ProfessionalBackground.CulturalCompetencyDetails", remoteProfile.CulturalCompetences);
        var certLiability = TrackBool("ProfessionalBackground.CertificateOfLiability", remoteProfile.CertificateOfLiabilityRaw);
        var certLiabilityExp = TrackDate("ProfessionalBackground.CertificateOfLiabilityExpirationDate", remoteProfile.CertificateOfLiabilityExpirationDate);
        var currentMalpractice = TrackYesNo("ProfessionalBackground.CurrentMalpracticeInsuranceCoverage", remoteProfile.CurrentMalpracticeInsuranceCoverageRaw);
        var malpracticeExp = TrackDate("ProfessionalBackground.MalpracticeExpirationDate", remoteProfile.MalpracticeInsuranceCoverageExpiration);
        var malpracticeExpText = TrackString("ProfessionalBackground.MalpracticeExplanation", remoteProfile.ExplanationCurrentMalpractice);

        var fiveYearWorkHistory = TrackBool("WorkHistory.FiveYearWorkHistory", remoteProfile.FiveYearWorkHistoryRaw);
        var sixMonthGap = TrackYesNo("WorkHistory.SixMonthEmploymentGap", remoteProfile.SixMonthEmploymentGapRaw);
        var gapStartDate = TrackDate("WorkHistory.GapStartDate", remoteProfile.GapStartDate);
        var gapEndDate = TrackDate("WorkHistory.GapEndDate", remoteProfile.GapEndDate);
        var gapActivity = TrackString("WorkHistory.GapActivity", remoteProfile.GapActivity);
        var gapReason = TrackString("WorkHistory.GapReason", remoteProfile.GapReason);

        var canPerformDuties = TrackYesNo("DisclosuresAndAttestations.CanPerformEssentialDuties", remoteProfile.CanPerformEssentialDutiesRaw);
        var canPerformDutiesReason = TrackString("DisclosuresAndAttestations.CanPerformEssentialDutiesReason", remoteProfile.CanPerformEssentialDutiesReason);
        var lackIllegalDrug = TrackYesNo("DisclosuresAndAttestations.LackOfPresentIllegalDrugUse", remoteProfile.LackOfPresentIllegalDrugUseRaw);
        var lackIllegalDrugExp = TrackString("DisclosuresAndAttestations.LackOfPresentIllegalDrugUseExplanation", remoteProfile.ExplanationLackOfPresentIllegalDrug);
        var lossOfLicense = TrackYesNo("DisclosuresAndAttestations.HistoryOfLossOfLicense", remoteProfile.HistoryOfLossOfLicenseRaw);
        var lossOfLicenseExp = TrackString("DisclosuresAndAttestations.HistoryOfLossOfLicenseExplanation", remoteProfile.ExplanationHistoryOfLossOfLicense);
        var felonyConvictions = TrackYesNo("DisclosuresAndAttestations.HistoryOfFelonyConvictions", remoteProfile.HistoryOfFelonyConvictionsRaw);
        var felonyConvictionsExp = TrackString("DisclosuresAndAttestations.HistoryOfFelonyConvictionsExplanation", remoteProfile.ExplanationHistoryOfFelonyConvictions);
        var lossOfPrivileges = TrackYesNo("DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivileges", remoteProfile.HistoryOfLossOrLimitationsOfPrivilegesRaw);
        var lossOfPrivilegesExp = TrackString("DisclosuresAndAttestations.HistoryOfLossOrLimitationsOfPrivilegesExplanation", remoteProfile.ExplanationHistoryOfLoss);
        var appealNotice = TrackBool("DisclosuresAndAttestations.AppealNoticeAcknowledged", remoteProfile.AppealNoticeAcknowledgedRaw);
        var attestationSignature = TrackString("DisclosuresAndAttestations.AttestationSignature", remoteProfile.AttestationSignature);

        var psvStatus = PractitionerPsvStatusCode.NotStarted;
        if (remotePsv is not null && !string.IsNullOrWhiteSpace(remotePsv.PsvStatus))
        {
            psvStatus = ParsePractitionerPsvStatus(remotePsv.PsvStatus);
            populated.Add("PsvDetails.PsvRecordStatus");
        }

        var psvDetails = new PsvDetailsDto(
            remotePsv is not null ? TrackString("PsvDetails.PsvId", remotePsv.Name ?? remotePsv.Id) : null,
            null,
            psvStatus,
            remotePsv is not null ? TrackDate("PsvDetails.PsvCreationDate", remotePsv.CreationDate) : null,
            remotePsv is not null ? TrackDate("PsvDetails.PsvCompletionDate", remotePsv.CompletionDate) : null,
            null,
            (remotePsv is not null ? TrackString("PsvDetails.PrimarySourceVerifier", remotePsv.PrimarySourceVerifier) : null)
                ?? submittedByEmail,
            null,
            remotePsv is not null ? TrackString("PsvDetails.VerifierAccreditingOrganization", remotePsv.VerifiersCredentialingOrganization) : null,
            remotePsv is not null ? TrackString("PsvDetails.OtherAccreditingOrganization", remotePsv.OtherAccreditingOrganization) : null,
            remotePsv is not null && TrackBool("PsvDetails.IchatBackgroundCheck", remotePsv.IChatBackgroundCheckRaw), null,
            remotePsv is not null && TrackBool("PsvDetails.WorkforceBackgroundCheck", remotePsv.WorkforceBackgroundCheckRaw), null,
            remotePsv is not null && TrackBool("PsvDetails.MedicareOptOut", remotePsv.MedicareOptOutRaw),
            remotePsv is not null && TrackBool("PsvDetails.LaraUploaded", remotePsv.LaraUploadedRaw),
            remotePsv is not null ? TrackString("PsvDetails.LaraLicenseType", remotePsv.LaraLicenseType) : null, null,
            remotePsv is not null && TrackBool("PsvDetails.OfficialTranscript", remotePsv.OfficialTranscriptRaw), null,
            remotePsv is not null && TrackBool("PsvDetails.DegreeVerification", remotePsv.DegreeVerificationRaw), null,
            remotePsv is not null && TrackBool("PsvDetails.Ecfmg", remotePsv.EcfmgRaw), null,
            remotePsv is not null && TrackBool("PsvDetails.AmaVerification", remotePsv.AmaVerificationRaw), null,
            remotePsv is not null && TrackBool("PsvDetails.AoaVerification", remotePsv.AoaVerificationRaw), null,
            remotePsv is not null && TrackBool("PsvDetails.MdhhsSanctionedProviderCheck", remotePsv.MdhhsSanctionedProviderCheckRaw), null,
            remotePsv is not null && TrackBool("PsvDetails.OfficeOfInspectorGeneralCheck", remotePsv.OigCheckRaw), null,
            remotePsv is not null && TrackBool("PsvDetails.SamGovCheck", remotePsv.SamGovCheckRaw), null,
            remotePsv is not null && TrackBool("PsvDetails.MiPublicSexOffenderRegistryCheck", remotePsv.MiPublicSexOffenderRegistryCheckRaw), null,
            remotePsv is not null && TrackBool("PsvDetails.NationalSexOffenderRegistryCheck", remotePsv.NationalSexOffenderRegistryCheckRaw), null,
            remotePsv is not null && TrackBool("PsvDetails.McbapVerification", remotePsv.McbapVerificationRaw), null,
            remotePsv is not null && TrackBool("PsvDetails.MedicareBaseEnrollment", remotePsv.MedicareBaseEnrollmentRaw));

        var document = new PractitionerDocumentDto(
            new SubmissionDetailsDto(
                submissionDate,
                submittedByEmail,
                salesforceProfileId,
                recordTypeId),
            new PractitionerIdentityDto(
                firstName,
                middleName,
                lastName,
                formerLastName,
                dateOfBirth,
                taxIdRaw,
                individualNpi,
                isMedicareProvider,
                medicareNumber),
            new AddressDetailsDto(
                officeStreet1,
                officeStreet2,
                officeCity,
                officeState,
                officeZip,
                officeCounty),
            new AddressDetailsDto(
                homeStreet1,
                homeStreet2,
                homeCity,
                homeState,
                homeZip,
                homeCounty),
            !hasAnyHomeAddress,
            [],
            [],
            [],
            [],
            new ProfessionalBackgroundDto(
                specialties,
                otherSpecialty,
                languages,
                culturalPicklist,
                certLiability,
                certLiabilityExp,
                null,
                currentMalpractice,
                malpracticeExp,
                null,
                malpracticeExpText,
                culturalDetails),
            new WorkHistoryDto(
                fiveYearWorkHistory,
                null,
                sixMonthGap,
                gapStartDate,
                gapEndDate,
                gapActivity,
                gapReason),
            new DisclosuresAndAttestationsDto(
                canPerformDuties,
                canPerformDutiesReason,
                lackIllegalDrug,
                lackIllegalDrugExp,
                lossOfLicense,
                lossOfLicenseExp,
                felonyConvictions,
                felonyConvictionsExp,
                lossOfPrivileges,
                lossOfPrivilegesExp,
                appealNotice,
                attestationSignature,
                null),
            psvDetails);

        return (document, populated);
    }

    private static (OrganizationDocumentDto Document, IReadOnlyCollection<string> PopulatedFields) MapPulledOrganizationDocument(
        string salesforceProfileId,
        SalesforceCredentialingProfilePullDto remoteProfile,
        SalesforcePrimarySourceVerificationPullDto? remotePsv)
    {
        var populated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string? TrackString(string key, string? raw)
        {
            var trimmed = TrimOrNull(raw);
            if (trimmed is not null)
            {
                populated.Add(key);
            }

            return trimmed;
        }

        DateOnly? TrackDate(string key, string? raw)
        {
            var parsed = ParseDateOnly(raw);
            if (parsed.HasValue)
            {
                populated.Add(key);
            }

            return parsed;
        }

        bool TrackBool(string key, JsonElement? raw, bool defaultValue = false)
        {
            var parsed = ReadBool(raw);
            if (parsed.HasValue)
            {
                populated.Add(key);
                return parsed.Value;
            }

            return defaultValue;
        }

        IReadOnlyList<string> TrackPicklist(string key, string? raw)
        {
            var values = SplitMultiPicklist(raw);
            if (values.Length > 0)
            {
                populated.Add(key);
            }

            return values;
        }

        ThreeOptionDisclosureChoice TrackThreeOption(string key, JsonElement? raw)
        {
            var str = ReadYesNo(raw);
            if (str is null)
            {
                return ThreeOptionDisclosureChoice.No;
            }

            populated.Add(key);
            return ParseThreeOption(str);
        }

        YesNoDisclosureChoice TrackYesNoChoice(string key, JsonElement? raw)
        {
            var str = ReadYesNo(raw);
            if (str is null)
            {
                return YesNoDisclosureChoice.No;
            }

            populated.Add(key);
            return string.Equals(str, "Yes", StringComparison.OrdinalIgnoreCase)
                ? YesNoDisclosureChoice.Yes
                : YesNoDisclosureChoice.No;
        }

        var recordTypeId = TrackString("SubmissionDetails.SalesforceRecordTypeId", remoteProfile.RecordTypeId);
        var submittedByEmail = TrackString("SubmissionDetails.SubmittedByEmail", remoteProfile.ResponsibleCredentialingCoordinator);
        var legalOrgName = TrackString("OrganizationDetails.LegalOrganizationName", remoteProfile.ProviderName);
        var taxIdRaw = TrackString("OrganizationDetails.TaxIdRaw", remoteProfile.ReadTaxIdString());
        var orgNpi = TrackString("OrganizationDetails.OrganizationNpi", remoteProfile.ReadOrganizationNpiString());
        var groupAffiliation = TrackString("OrganizationDetails.GroupAffiliation", remoteProfile.GroupAffiliation);
        var website = TrackString("OrganizationDetails.Website", remoteProfile.Website);
        var primaryEmail = TrackString("OrganizationDetails.PrimaryEmail", remoteProfile.Email);
        var culturalTrained = TrackBool("OrganizationDetails.CulturalCompetencyTrained", remoteProfile.CulturalCompetenciesPicklistRaw);
        if (!populated.Contains("OrganizationDetails.CulturalCompetencyTrained") &&
            ReadBool(remoteProfile.CulturalCompetencesRaw) is { } ccBool)
        {
            populated.Add("OrganizationDetails.CulturalCompetencyTrained");
            culturalTrained = ccBool;
        }

        var languages = TrackPicklist("OrganizationDetails.LanguagesSpoken", remoteProfile.LanguagesSpoken);
        var medicaidEnrolled = TrackBool("OrganizationDetails.MedicaidEnrolled", remoteProfile.EnrollmentInMedicaidRaw);
        var medicareEnrolled = TrackBool("OrganizationDetails.MedicareEnrolled", remoteProfile.EnrollmentInMedicareRaw);
        var interpretationOffered = TrackBool("OrganizationDetails.InterpretationServicesOffered", remoteProfile.InterpretationServicesRaw);
        var isAccredited = TrackBool("OrganizationDetails.IsOrganizationAccredited", remoteProfile.IsOrganizationAccreditedRaw);
        if (populated.Contains("OrganizationDetails.IsOrganizationAccredited"))
        {
            populated.Add("AccreditationInfo.IsOrganizationAccredited");
        }

        var hasSpecialty = TrackBool("OrganizationDetails.HasSpecialtyKnownFor", remoteProfile.HasSpecialtyKnownForRaw);
        var specialties = TrackPicklist("OrganizationDetails.Specialties", remoteProfile.Specialty ?? remoteProfile.Specialties);
        var specialtyOther = TrackString("OrganizationDetails.SpecialtyOther", remoteProfile.SpecialtyOther ?? remoteProfile.OtherSpecialty);
        var officePhone = TrackString("OrganizationDetails.OfficePhone", remoteProfile.OfficePhoneNumber);
        var officeSecondaryPhone = TrackString("OrganizationDetails.OfficeSecondaryPhone", remoteProfile.OfficeSecondaryPhoneNumber);
        var officeFax = TrackString("OrganizationDetails.OfficeFax", remoteProfile.OfficeFaxNumber);

        var officeStreet1 = TrackString("OfficeAddress.Street1", remoteProfile.OfficeStreet1);
        var officeStreet2 = TrackString("OfficeAddress.Street2", remoteProfile.OfficeStreet2);
        var officeCity = TrackString("OfficeAddress.City", remoteProfile.OfficeCity);
        var officeState = TrackString("OfficeAddress.State", UsStateNormalizer.Normalize(remoteProfile.OfficeState));
        var officeZip = TrackString("OfficeAddress.ZipCode", remoteProfile.ReadOfficeZipString());
        var officeCounty = TrackString("OfficeAddress.County", remoteProfile.OfficeCounty);

        var accreditingBody = TrackString("AccreditationInfo.AccreditingBody", remoteProfile.AccreditingBody);
        var accreditingBodyOther = TrackString("AccreditationInfo.AccreditingBodyOther", remoteProfile.AccreditingBodyOther);
        var lastSurveyDate = TrackDate("AccreditationInfo.LastAccreditationSurveyDate", remoteProfile.LastAccreditationSurveyDate);
        var accreditationStartDate = TrackDate("AccreditationInfo.AccreditationStartDate", remoteProfile.AccreditationStartDate);
        var accreditationEndDate = TrackDate("AccreditationInfo.AccreditationEndDate", remoteProfile.AccreditationEndDate);
        var proofOfAccreditation = TrackBool("AccreditationInfo.ProofOfAccreditation", remoteProfile.ProofOfAccreditationRaw);
        var proofOfAccreditationExpiration = TrackDate("AccreditationInfo.ProofOfAccreditationExpiration", remoteProfile.ProofOfAccreditationExpiration);
        var proofOfAccreditationStatus = TrackString("AccreditationInfo.ProofOfAccreditationStatus", remoteProfile.ProofOfAccreditationStatus);

        var w9Exp = TrackDate("OrganizationDocuments.W9.ExpirationDate", remoteProfile.W9Expiration);
        var w9Status = TrackString("OrganizationDocuments.W9.Status", remoteProfile.W9Status);
        var disclosureExp = TrackDate("OrganizationDocuments.DisclosureForm.ExpirationDate", remoteProfile.DisclosureFormExpiration);
        var disclosureStatus = TrackString("OrganizationDocuments.DisclosureForm.Status", remoteProfile.DisclosureFormStatus);
        var profLiabExp = TrackDate("OrganizationDocuments.ProfessionalLiability.ExpirationDate", remoteProfile.ProfessionalLiabilityExpiration);
        var profLiabStatus = TrackString("OrganizationDocuments.ProfessionalLiability.Status", remoteProfile.ProfessionalLiabilityStatus);
        var commLiabExp = TrackDate("OrganizationDocuments.CommercialLiability.ExpirationDate", remoteProfile.CommercialLiabilityExpiration);
        var commLiabStatus = TrackString("OrganizationDocuments.CommercialLiability.Status", remoteProfile.CommercialLiabilityStatus);
        var workersCompExp = TrackDate("OrganizationDocuments.WorkersCompensation.ExpirationDate", remoteProfile.WorkersCompensationExpiration);
        var workersCompStatus = TrackString("OrganizationDocuments.WorkersCompensation.Status", remoteProfile.WorkersCompensationStatus);
        var cyberApplicable = TrackBool("OrganizationDocuments.CyberLiabilityApplicable", remoteProfile.CyberLiabilityApplicableRaw);
        var cyberExp = TrackDate("OrganizationDocuments.CyberLiability.ExpirationDate", remoteProfile.CyberLiabilityExpiration);
        var cyberStatus = TrackString("OrganizationDocuments.CyberLiability.Status", remoteProfile.CyberLiabilityStatus);

        var psvStatus = OrganizationPsvStatusCode.NotStarted;
        if (remotePsv is not null && !string.IsNullOrWhiteSpace(remotePsv.PsvStatus))
        {
            psvStatus = ParseOrganizationPsvStatus(remotePsv.PsvStatus);
            populated.Add("OrganizationPsvDetails.PsvRecordStatus");
        }

        var document = new OrganizationDocumentDto(
            new OrganizationSubmissionDetailsDto(
                submittedByEmail,
                salesforceProfileId,
                recordTypeId),
            new OrganizationDetailsSectionDto(
                legalOrgName,
                taxIdRaw,
                orgNpi,
                groupAffiliation,
                website,
                primaryEmail,
                culturalTrained,
                languages,
                medicaidEnrolled,
                medicareEnrolled,
                interpretationOffered,
                isAccredited,
                hasSpecialty,
                specialties,
                specialtyOther,
                officeSecondaryPhone,
                officePhone,
                officeFax),
            new OrganizationAddressDetailsDto(
                officeStreet1,
                officeStreet2,
                officeCity,
                officeState,
                officeZip,
                officeCounty),
            [],
            [],
            new OrganizationAccreditationSectionDto(
                isAccredited,
                accreditingBody,
                accreditingBodyOther,
                lastSurveyDate,
                accreditationStartDate,
                accreditationEndDate,
                proofOfAccreditation,
                proofOfAccreditationExpiration,
                proofOfAccreditationStatus,
                null),
            new OrganizationDocumentsSectionDto(
                new OrganizationDocumentSlotDto(null, w9Exp, w9Status),
                new OrganizationDocumentSlotDto(null, disclosureExp, disclosureStatus),
                new OrganizationDocumentSlotDto(null, profLiabExp, profLiabStatus),
                new OrganizationDocumentSlotDto(null, commLiabExp, commLiabStatus),
                new OrganizationDocumentSlotDto(null, workersCompExp, workersCompStatus),
                cyberApplicable,
                new OrganizationDocumentSlotDto(null, cyberExp, cyberStatus)),
            new OrganizationDisclosuresSectionDto(
                TrackBool("OrganizationDisclosuresAndAttestation.AppealNoticeAcknowledged", remoteProfile.AppealNoticeAcknowledgedRaw),
                TrackThreeOption("OrganizationDisclosuresAndAttestation.FiveYearOrgLiabilityClaims", remoteProfile.FiveYearOrgLiabilityRaw),
                TrackString("OrganizationDisclosuresAndAttestation.FiveYearOrgLiabilityClaimsExplanation", remoteProfile.ExplanationFiveYearHistory),
                TrackThreeOption("OrganizationDisclosuresAndAttestation.OrgAccreditationRevokedOrLimited", remoteProfile.OrgAccreditationLimitedRaw),
                TrackString("OrganizationDisclosuresAndAttestation.OrgAccreditationRevokedOrLimitedExplanation", remoteProfile.ExplanationOrgAccreditationLimited),
                TrackThreeOption("OrganizationDisclosuresAndAttestation.ActionPendingCurrentAccreditation", remoteProfile.ActionPendingCurrentAccreditationRaw),
                TrackString("OrganizationDisclosuresAndAttestation.ActionPendingCurrentAccreditationExplanation", remoteProfile.ExplanationCurrentAccreditation),
                TrackYesNoChoice("OrganizationDisclosuresAndAttestation.ActionPendingOrgLicense", remoteProfile.ActionPendingOrgLicenseRaw),
                TrackString("OrganizationDisclosuresAndAttestation.ActionPendingOrgLicenseExplanation", remoteProfile.ExplanationOrgLicense),
                TrackYesNoChoice("OrganizationDisclosuresAndAttestation.OrgMedicaidSanctions", remoteProfile.OrgMedicaidSanctionsRaw),
                TrackString("OrganizationDisclosuresAndAttestation.OrgMedicaidSanctionsExplanation", remoteProfile.ExplanationOrgMedicaidSanctions),
                TrackYesNoChoice("OrganizationDisclosuresAndAttestation.OrgMedicareSanctions", remoteProfile.OrgMedicareSanctionsRaw),
                TrackString("OrganizationDisclosuresAndAttestation.OrgMedicareSanctionsExplanation", remoteProfile.ExplanationOrgMedicareSanctions),
                TrackYesNoChoice("OrganizationDisclosuresAndAttestation.OrgInsuranceInitiallyRefused", remoteProfile.OrgInsuranceInitiallyRefusedRaw),
                TrackString("OrganizationDisclosuresAndAttestation.OrgInsuranceInitiallyRefusedExplanation", remoteProfile.ExplanationOrgInsuranceInitiallyRefused),
                TrackYesNoChoice("OrganizationDisclosuresAndAttestation.OrgDefendantSudPayment50k", remoteProfile.OrgDefendantSudPaymentRaw),
                TrackString("OrganizationDisclosuresAndAttestation.OrgDefendantSudPayment50kExplanation", remoteProfile.ExplanationOrgDefendantSudPayment),
                TrackYesNoChoice("OrganizationDisclosuresAndAttestation.OrgMalpracticeClaimsSud", remoteProfile.OrgMalpracticeClaimsSudRaw),
                TrackString("OrganizationDisclosuresAndAttestation.OrgMalpracticeClaimsSudExplanation", remoteProfile.ExplanationOrgMalpracticeClaimsSud),
                TrackString("OrganizationDisclosuresAndAttestation.AttestationSignature", remoteProfile.AttestationSignature),
                null),
            new OrganizationPsvSectionDto(
                remotePsv is not null ? TrackString("OrganizationPsvDetails.PsvId", remotePsv.Name ?? remotePsv.Id) : null,
                null, null, false, null, null,
                psvStatus,
                remotePsv is not null ? TrackDate("OrganizationPsvDetails.PsvCreationDate", remotePsv.CreationDate) : null,
                remotePsv is not null ? TrackDate("OrganizationPsvDetails.PsvCompletionDate", remotePsv.CompletionDate) : null,
                (remotePsv is not null ? TrackString("OrganizationPsvDetails.PrimarySourceVerifier", remotePsv.PrimarySourceVerifier) : null)
                    ?? submittedByEmail,
                null,
                remotePsv is not null ? TrackString("OrganizationPsvDetails.VerifierAccreditingOrganization", remotePsv.VerifiersCredentialingOrganization) : null,
                remotePsv is not null ? TrackString("OrganizationPsvDetails.OtherAccreditingOrganization", remotePsv.OtherAccreditingOrganization) : null,
                remotePsv is not null && TrackBool("OrganizationPsvDetails.MdhhsSanctionedProviderCheck", remotePsv.MdhhsSanctionedProviderCheckRaw), null,
                remotePsv is not null && TrackBool("OrganizationPsvDetails.OfficeOfInspectorGeneralCheck", remotePsv.OigCheckRaw), null,
                remotePsv is not null && TrackBool("OrganizationPsvDetails.SamGovCheck", remotePsv.SamGovCheckRaw), null,
                remotePsv is not null && TrackBool("OrganizationPsvDetails.LaraUploaded", remotePsv.LaraUploadedRaw),
                remotePsv is not null ? TrackString("OrganizationPsvDetails.LaraLicenseType", remotePsv.LaraLicenseType) : null, null,
                remotePsv is not null && TrackBool("OrganizationPsvDetails.ProofOfAccreditationVerified", remotePsv.ProofOfAccreditationRaw),
                remotePsv is not null && TrackBool("OrganizationPsvDetails.DisciplinaryStatusChecked", remotePsv.DisciplinaryStatusWithRegulatoryBoardRaw),
                remotePsv is not null && TrackBool("OrganizationPsvDetails.OrgLiabilityClaimsVerified", remotePsv.AtLeastFiveYearHistoryOfOrganizationalLiabilityRaw),
                remotePsv is not null && TrackBool("OrganizationPsvDetails.OnSiteQualityAssessmentCompleted", remotePsv.OnSiteQualityAssessmentRecredentialingRaw)));

        return (document, populated);
    }

    private static string? TrimOrNull(string? raw) =>
        string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();

    private static DateOnly? ParseDateOnly(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        if (trimmed.Length >= 10 && DateOnly.TryParseExact(trimmed[..10], "yyyy-MM-dd", out var isoDate))
        {
            return isoDate;
        }

        return DateOnly.TryParse(trimmed, out var parsed) ? parsed : null;
    }

    private static string[] SplitMultiPicklist(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        return raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static bool? ReadBool(JsonElement? element)
    {
        if (!element.HasValue)
        {
            return null;
        }

        return element.Value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String => ParseBoolString(element.Value.GetString()),
            _ => null,
        };
    }

    private static bool? ParseBoolString(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        if (string.Equals(trimmed, "true", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "yes", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(trimmed, "false", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "no", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return null;
    }

    private static string? ReadYesNo(JsonElement? element)
    {
        if (!element.HasValue)
        {
            return null;
        }

        return element.Value.ValueKind switch
        {
            JsonValueKind.True => "Yes",
            JsonValueKind.False => "No",
            JsonValueKind.String => TrimOrNull(element.Value.GetString()),
            _ => null,
        };
    }

    private static ThreeOptionDisclosureChoice ParseThreeOption(string value)
    {
        var trimmed = value.Trim();
        if (string.Equals(trimmed, "Yes", StringComparison.OrdinalIgnoreCase))
        {
            return ThreeOptionDisclosureChoice.Yes;
        }

        if (string.Equals(trimmed, "N/A", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "NA", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "NotApplicable", StringComparison.OrdinalIgnoreCase))
        {
            return ThreeOptionDisclosureChoice.NotApplicable;
        }

        return ThreeOptionDisclosureChoice.No;
    }

    private static PractitionerPsvStatusCode ParsePractitionerPsvStatus(string raw) =>
        raw.Trim().ToLowerInvariant() switch
        {
            "complete" => PractitionerPsvStatusCode.Complete,
            "expired licensure/certification" or "expiredlicensure" => PractitionerPsvStatusCode.ExpiredLicensure,
            "expired" => PractitionerPsvStatusCode.Expired,
            "in-progress" or "inprogress" => PractitionerPsvStatusCode.InProgress,
            _ => PractitionerPsvStatusCode.InProgress,
        };

    private static OrganizationPsvStatusCode ParseOrganizationPsvStatus(string raw) =>
        raw.Trim().ToLowerInvariant() switch
        {
            "complete" => OrganizationPsvStatusCode.Complete,
            "expired licensure/certification" or "expiredlicensure" => OrganizationPsvStatusCode.ExpiredLicensure,
            "expired" => OrganizationPsvStatusCode.Expired,
            "in-progress" or "inprogress" => OrganizationPsvStatusCode.InProgress,
            _ => OrganizationPsvStatusCode.InProgress,
        };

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

        [JsonPropertyName("RecordTypeId")]
        public string? RecordTypeId { get; set; }

        [JsonPropertyName("Application_Status__c")]
        public string? ApplicationStatus { get; set; }

        [JsonPropertyName("Submission_Date__c")]
        public string? SubmissionDate { get; set; }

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

        [JsonPropertyName("Date_of_Birth__c")]
        public string? DateOfBirth { get; set; }

        [JsonPropertyName("Medicare_Provider__c")]
        public JsonElement? MedicareProviderRaw { get; set; }

        [JsonPropertyName("Medicare_Number__c")]
        public JsonElement? MedicareNumberRaw { get; set; }

        [JsonPropertyName("Responsible_Credentialing_Coordinator__c")]
        public string? ResponsibleCredentialingCoordinator { get; set; }

        [JsonPropertyName("Tax_ID__c")]
        public JsonElement? TaxIdRaw { get; set; }

        [JsonPropertyName("Practitioner_NPI__c")]
        public JsonElement? PractitionerNpiRaw { get; set; }

        [JsonPropertyName("NPI__c")]
        public JsonElement? OrganizationNpiRaw { get; set; }

        [JsonPropertyName("Email__c")]
        public string? Email { get; set; }

        [JsonPropertyName("Group_Affiliation__c")]
        public string? GroupAffiliation { get; set; }

        [JsonPropertyName("Office_Phone_Number__c")]
        public string? OfficePhoneNumber { get; set; }

        [JsonPropertyName("Office_Secondary_Phone_Number__c")]
        public string? OfficeSecondaryPhoneNumber { get; set; }

        [JsonPropertyName("Office_Fax_Number__c")]
        public string? OfficeFaxNumber { get; set; }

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
        public JsonElement? OfficeZipRaw { get; set; }

        [JsonPropertyName("Office_Address_County__c")]
        public string? OfficeCounty { get; set; }

        [JsonPropertyName("Home_Address_Street_1__c")]
        public string? HomeStreet1 { get; set; }

        [JsonPropertyName("Home_Address_Street_2__c")]
        public string? HomeStreet2 { get; set; }

        [JsonPropertyName("Home_Address_City__c")]
        public string? HomeCity { get; set; }

        [JsonPropertyName("Home_Address_State__c")]
        public string? HomeState { get; set; }

        [JsonPropertyName("Home_Address_Zipcode__c")]
        public JsonElement? HomeZipRaw { get; set; }

        [JsonPropertyName("Home_Address_County__c")]
        public string? HomeCounty { get; set; }

        [JsonPropertyName("Specialties__c")]
        public string? Specialties { get; set; }

        [JsonPropertyName("Other_Specialty__c")]
        public string? OtherSpecialty { get; set; }

        [JsonPropertyName("Please_indicate_if_you_have_a_speciality__c")]
        public JsonElement? HasSpecialtyKnownForRaw { get; set; }

        [JsonPropertyName("Specialty__c")]
        public string? Specialty { get; set; }

        [JsonPropertyName("Specialty_Other__c")]
        public string? SpecialtyOther { get; set; }

        [JsonPropertyName("Languages_Spoken__c")]
        public string? LanguagesSpoken { get; set; }

        [JsonPropertyName("Cultural_Competences__c")]
        public JsonElement? CulturalCompetencesRaw { get; set; }

        [JsonIgnore]
        public string? CulturalCompetences => ReadYesNo(CulturalCompetencesRaw);

        [JsonPropertyName("Cultural_Competencies_Picklist__c")]
        public JsonElement? CulturalCompetenciesPicklistRaw { get; set; }

        [JsonPropertyName("Enrollment_in_Medicaid__c")]
        public JsonElement? EnrollmentInMedicaidRaw { get; set; }

        [JsonPropertyName("Enrollment_in_Medicare__c")]
        public JsonElement? EnrollmentInMedicareRaw { get; set; }

        [JsonPropertyName("Please_indicate_whether_interpretation_s__c")]
        public JsonElement? InterpretationServicesRaw { get; set; }

        [JsonPropertyName("Certificate_of_Liability__c")]
        public JsonElement? CertificateOfLiabilityRaw { get; set; }

        [JsonPropertyName("Certificate_of_Liability_Expiration_Date__c")]
        public string? CertificateOfLiabilityExpirationDate { get; set; }

        [JsonPropertyName("Current_Malpractice_Insurance_Coverage__c")]
        public JsonElement? CurrentMalpracticeInsuranceCoverageRaw { get; set; }

        [JsonPropertyName("MalpracticeInsurance_Coverage_Expiration__c")]
        public string? MalpracticeInsuranceCoverageExpiration { get; set; }

        [JsonPropertyName("Explanation_Current_Malpractice__c")]
        public string? ExplanationCurrentMalpractice { get; set; }

        [JsonPropertyName("Five_year_work_history__c")]
        public JsonElement? FiveYearWorkHistoryRaw { get; set; }

        [JsonPropertyName("X6_month_gap_in_employment_since_profess__c")]
        public JsonElement? SixMonthEmploymentGapRaw { get; set; }

        [JsonPropertyName("X6_Month_Gap_Start_Date__c")]
        public string? GapStartDate { get; set; }

        [JsonPropertyName("X6_Month_Gap_End_Date__c")]
        public string? GapEndDate { get; set; }

        [JsonPropertyName("X6_Month_Gap_Activity__c")]
        public string? GapActivity { get; set; }

        [JsonPropertyName("X6_Month_Gap_Reason__c")]
        public string? GapReason { get; set; }

        [JsonPropertyName("Please_acknowledge_If_denied_credential__c")]
        public JsonElement? AppealNoticeAcknowledgedRaw { get; set; }

        [JsonPropertyName("Can_you_perform_the_essential_duties_of__c")]
        public JsonElement? CanPerformEssentialDutiesRaw { get; set; }

        [JsonPropertyName("Reason_for_inability_to_perform_essentia__c")]
        public string? CanPerformEssentialDutiesReason { get; set; }

        [JsonPropertyName("Lack_of_present_illegal_drug_use__c")]
        public JsonElement? LackOfPresentIllegalDrugUseRaw { get; set; }

        [JsonPropertyName("Explanation_Lackofpresentillegaldrug__c")]
        public string? ExplanationLackOfPresentIllegalDrug { get; set; }

        [JsonPropertyName("History_of_loss_of_license__c")]
        public JsonElement? HistoryOfLossOfLicenseRaw { get; set; }

        [JsonPropertyName("ExplanationHistoryoflossoflicense__c")]
        public string? ExplanationHistoryOfLossOfLicense { get; set; }

        [JsonPropertyName("History_of_felony_convictions__c")]
        public JsonElement? HistoryOfFelonyConvictionsRaw { get; set; }

        [JsonPropertyName("ExplanationHistory_of_felony_convictions__c")]
        public string? ExplanationHistoryOfFelonyConvictions { get; set; }

        [JsonPropertyName("History_of_loss_or_limitations_of_privil__c")]
        public JsonElement? HistoryOfLossOrLimitationsOfPrivilegesRaw { get; set; }

        [JsonPropertyName("ExplanationHistory_of_loss__c")]
        public string? ExplanationHistoryOfLoss { get; set; }

        [JsonPropertyName("Is_the_organization_accredited__c")]
        public JsonElement? IsOrganizationAccreditedRaw { get; set; }

        [JsonPropertyName("Accrediting_Body__c")]
        public string? AccreditingBody { get; set; }

        [JsonPropertyName("Accrediting_Body_Other__c")]
        public string? AccreditingBodyOther { get; set; }

        [JsonPropertyName("Accreditation_Start__c")]
        public string? AccreditationStartDate { get; set; }

        [JsonPropertyName("Accreditation_End__c")]
        public string? AccreditationEndDate { get; set; }

        [JsonPropertyName("When_was_the_last_accreditation_survey__c")]
        public string? LastAccreditationSurveyDate { get; set; }

        [JsonPropertyName("Proof_of_Accreditation__c")]
        public JsonElement? ProofOfAccreditationRaw { get; set; }

        [JsonPropertyName("Proof_of_Accreditation_Expiration__c")]
        public string? ProofOfAccreditationExpiration { get; set; }

        [JsonPropertyName("Proof_of_Accreditation_Status__c")]
        public string? ProofOfAccreditationStatus { get; set; }

        [JsonPropertyName("W9_Expiration__c")]
        public string? W9Expiration { get; set; }

        [JsonPropertyName("W9_Status__c")]
        public string? W9Status { get; set; }

        [JsonPropertyName("Disclosure_Form_Expiration__c")]
        public string? DisclosureFormExpiration { get; set; }

        [JsonPropertyName("Disclosure_Form_Status__c")]
        public string? DisclosureFormStatus { get; set; }

        [JsonPropertyName("Professional_Liability_Expiration__c")]
        public string? ProfessionalLiabilityExpiration { get; set; }

        [JsonPropertyName("Professional_Liability_Status__c")]
        public string? ProfessionalLiabilityStatus { get; set; }

        [JsonPropertyName("Commercial_Liability_Expiration__c")]
        public string? CommercialLiabilityExpiration { get; set; }

        [JsonPropertyName("Commercial_Liability_Status__c")]
        public string? CommercialLiabilityStatus { get; set; }

        [JsonPropertyName("Workers_Compensation_Expiration__c")]
        public string? WorkersCompensationExpiration { get; set; }

        [JsonPropertyName("Workers_Compensation_Status__c")]
        public string? WorkersCompensationStatus { get; set; }

        [JsonPropertyName("Cyber_Liability_if_applicable__c")]
        public JsonElement? CyberLiabilityApplicableRaw { get; set; }

        [JsonPropertyName("Cyber_Liability_Expiration_if_applicabl__c")]
        public string? CyberLiabilityExpiration { get; set; }

        [JsonPropertyName("Cyber_Liability_Status_if_applicable__c")]
        public string? CyberLiabilityStatus { get; set; }

        [JsonPropertyName("Five_year_history_org_liability__c")]
        public JsonElement? FiveYearOrgLiabilityRaw { get; set; }

        [JsonPropertyName("Explanation_five_year_history__c")]
        public string? ExplanationFiveYearHistory { get; set; }

        [JsonPropertyName("Action_pending_org_license__c")]
        public JsonElement? ActionPendingOrgLicenseRaw { get; set; }

        [JsonPropertyName("Explanation_org_license__c")]
        public string? ExplanationOrgLicense { get; set; }

        [JsonPropertyName("Org_accreditation_limited__c")]
        public JsonElement? OrgAccreditationLimitedRaw { get; set; }

        [JsonPropertyName("Explanation_org_accreditation_limited__c")]
        public string? ExplanationOrgAccreditationLimited { get; set; }

        [JsonPropertyName("Action_pending_current_accreditation__c")]
        public JsonElement? ActionPendingCurrentAccreditationRaw { get; set; }

        [JsonPropertyName("Explanation_current_accreditation__c")]
        public string? ExplanationCurrentAccreditation { get; set; }

        [JsonPropertyName("Org_medicaid_sanctions__c")]
        public JsonElement? OrgMedicaidSanctionsRaw { get; set; }

        [JsonPropertyName("Explanation_org_medicaid_sanctions__c")]
        public string? ExplanationOrgMedicaidSanctions { get; set; }

        [JsonPropertyName("Org_medicare_sanctions__c")]
        public JsonElement? OrgMedicareSanctionsRaw { get; set; }

        [JsonPropertyName("Explanation_org_medicare_sanctions__c")]
        public string? ExplanationOrgMedicareSanctions { get; set; }

        [JsonPropertyName("Org_insurance_initially_refused__c")]
        public JsonElement? OrgInsuranceInitiallyRefusedRaw { get; set; }

        [JsonPropertyName("Explanation_org_insurance_initially_refu__c")]
        public string? ExplanationOrgInsuranceInitiallyRefused { get; set; }

        [JsonPropertyName("Org_defendant_SUD_payment__c")]
        public JsonElement? OrgDefendantSudPaymentRaw { get; set; }

        [JsonPropertyName("Explanation_org_defendant_SUD_payment__c")]
        public string? ExplanationOrgDefendantSudPayment { get; set; }

        [JsonPropertyName("Org_malpractice_claims_SUD__c")]
        public JsonElement? OrgMalpracticeClaimsSudRaw { get; set; }

        [JsonPropertyName("Explanation_org_malpractice_claims_SUD__c")]
        public string? ExplanationOrgMalpracticeClaimsSud { get; set; }

        [JsonPropertyName("Attestation_by_the_applicant_of_the_corr__c")]
        public string? AttestationSignature { get; set; }

        public string? ReadTaxIdString() => ReadScalar(TaxIdRaw);

        public string? ReadPractitionerNpiString() => ReadScalar(PractitionerNpiRaw);

        public string? ReadOrganizationNpiString() => ReadScalar(OrganizationNpiRaw);

        public string? ReadMedicareNumberString() => ReadScalar(MedicareNumberRaw);

        public string? ReadOfficeZipString() => ReadScalar(OfficeZipRaw);

        public string? ReadHomeZipString() => ReadScalar(HomeZipRaw);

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

    private sealed class SalesforcePrimarySourceVerificationPullDto
    {
        [JsonPropertyName("Id")]
        public string? Id { get; set; }

        [JsonPropertyName("Name")]
        public string? Name { get; set; }

        [JsonPropertyName("PSV_Status__c")]
        public string? PsvStatus { get; set; }

        [JsonPropertyName("Creation_Date__c")]
        public string? CreationDate { get; set; }

        [JsonPropertyName("Completion_Date__c")]
        public string? CompletionDate { get; set; }

        [JsonPropertyName("Primary_Source_Verifier__c")]
        public string? PrimarySourceVerifier { get; set; }

        [JsonPropertyName("Verifier_s_Credentialing_Organization__c")]
        public string? VerifiersCredentialingOrganization { get; set; }

        [JsonPropertyName("Other_Accred__c")]
        public string? OtherAccreditingOrganization { get; set; }

        [JsonPropertyName("LARA_License__c")]
        public string? LaraLicenseType { get; set; }

        [JsonPropertyName("MDHHS_Sanctioned_Provider_Check__c")]
        public JsonElement? MdhhsSanctionedProviderCheckRaw { get; set; }

        [JsonPropertyName("Office_of_Inspector_General_Check__c")]
        public JsonElement? OigCheckRaw { get; set; }

        [JsonPropertyName("SAM_gov_Check__c")]
        public JsonElement? SamGovCheckRaw { get; set; }

        [JsonPropertyName("Ichat_Background_Check__c")]
        public JsonElement? IChatBackgroundCheckRaw { get; set; }

        [JsonPropertyName("Workforce_Background_Check__c")]
        public JsonElement? WorkforceBackgroundCheckRaw { get; set; }

        [JsonPropertyName("LARA_Uploaded__c")]
        public JsonElement? LaraUploadedRaw { get; set; }

        [JsonPropertyName("Medicare_Base_Enrollment__c")]
        public JsonElement? MedicareBaseEnrollmentRaw { get; set; }

        [JsonPropertyName("Medicare_Opt_Out__c")]
        public JsonElement? MedicareOptOutRaw { get; set; }

        [JsonPropertyName("Official_Transcript_from_Accredited_Scho__c")]
        public JsonElement? OfficialTranscriptRaw { get; set; }

        [JsonPropertyName("Degree_Verification__c")]
        public JsonElement? DegreeVerificationRaw { get; set; }

        [JsonPropertyName("ECFMG__c")]
        public JsonElement? EcfmgRaw { get; set; }

        [JsonPropertyName("AMA_Verification__c")]
        public JsonElement? AmaVerificationRaw { get; set; }

        [JsonPropertyName("AOA_Verification__c")]
        public JsonElement? AoaVerificationRaw { get; set; }

        [JsonPropertyName("MCBAP_Verification__c")]
        public JsonElement? McbapVerificationRaw { get; set; }

        [JsonPropertyName("MI_Public_Sex_Offender_Registry_Check__c")]
        public JsonElement? MiPublicSexOffenderRegistryCheckRaw { get; set; }

        [JsonPropertyName("National_Sex_Offender_Registry_Check__c")]
        public JsonElement? NationalSexOffenderRegistryCheckRaw { get; set; }

        [JsonPropertyName("Proof_of_Accreditation__c")]
        public JsonElement? ProofOfAccreditationRaw { get; set; }

        [JsonPropertyName("Disciplinary_status_with_regulatory_boar__c")]
        public JsonElement? DisciplinaryStatusWithRegulatoryBoardRaw { get; set; }

        [JsonPropertyName("At_least_five_year_history_of_organizati__c")]
        public JsonElement? AtLeastFiveYearHistoryOfOrganizationalLiabilityRaw { get; set; }

        [JsonPropertyName("On_Site_Quality_Assessment_Recredential__c")]
        public JsonElement? OnSiteQualityAssessmentRecredentialingRaw { get; set; }
    }
}
