using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.ActivityAudit.PublicApi.Contracts;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Primitives;
using Modules.Organization.PublicApi.Abstractions;
using Modules.Organization.PublicApi.Contracts;
using Modules.Practitioner.PublicApi.Abstractions;
using Modules.Practitioner.PublicApi.Contracts;
using Modules.SalesforceIntegration.Domain.Entities;
using Modules.SalesforceIntegration.Domain.Enums;
using Modules.SalesforceIntegration.Infrastructure.Configuration;
using Modules.SalesforceIntegration.Infrastructure.Http;
using Modules.SalesforceIntegration.Infrastructure.Persistence;
using Modules.SalesforceIntegration.PublicApi.Contracts;

namespace Modules.SalesforceIntegration.Infrastructure.Services;

public sealed class SalesforceMetadataService(
    SalesforceApiClient apiClient,
    SalesforceIntegrationDbContext dbContext,
    IDistributedCache distributedCache,
    IOptionsMonitor<SalesforceOptions> optionsMonitor,
    IPractitionerModuleApi practitionerModuleApi,
    IOrganizationModuleApi organizationModuleApi,
    IAuditModuleApi auditModuleApi,
    IDateTimeProvider dateTimeProvider)
{
    private const string ActiveEnvironmentCacheKey = "sf:active_environment";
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

        var cachedValue = await distributedCache.GetStringAsync(ActiveEnvironmentCacheKey, cancellationToken);
        if (!string.IsNullOrWhiteSpace(cachedValue) &&
            Enum.TryParse<SalesforceEnvironmentCode>(cachedValue, ignoreCase: true, out var parsedFromCache))
        {
            return parsedFromCache;
        }

        var dbState = await dbContext.EnvironmentStates
            .AsNoTracking()
            .SingleOrDefaultAsync(state => state.Id == DefaultStateRowId, cancellationToken);

        if (dbState is not null)
        {
            var resolved = (SalesforceEnvironmentCode)dbState.ActiveEnvironment;
            await distributedCache.SetStringAsync(
                ActiveEnvironmentCacheKey,
                resolved.ToString(),
                cancellationToken);
            return resolved;
        }

        return optionsMonitor.CurrentValue.ActiveEnvironment;
    }

    public async Task<Result<SalesforceEnvironmentConfigDto>> GetEnvironmentConfigurationAsync(
        CancellationToken cancellationToken)
    {
        var active = await ResolveActiveEnvironmentAsync(null, cancellationToken);
        var options = optionsMonitor.CurrentValue;

        var items = Enum.GetValues<SalesforceEnvironmentCode>()
            .Select(env =>
            {
                var endpoint = options.ResolveEnvironment(env);
                return new SalesforceEnvironmentItemDto(
                    env,
                    endpoint.BaseUrl,
                    endpoint.TokenUrl,
                    string.IsNullOrWhiteSpace(endpoint.ApiVersion) ? options.ApiVersion : endpoint.ApiVersion,
                    endpoint.IsConfigured);
            })
            .ToArray();

        return Result.Success(new SalesforceEnvironmentConfigDto(
            active,
            options.ApiVersion,
            items));
    }

    public async Task<Result<SalesforceEnvironmentConfigDto>> SwitchEnvironmentAsync(
        SalesforceEnvironmentCode targetEnvironment,
        string actorEmail,
        CancellationToken cancellationToken)
    {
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
        await distributedCache.SetStringAsync(
            ActiveEnvironmentCacheKey,
            targetEnvironment.ToString(),
            cancellationToken);

        return await GetEnvironmentConfigurationAsync(cancellationToken);
    }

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
        var path = $"/services/data/v59.0/sobjects/Credentialing_Profile__c/{Uri.EscapeDataString(trimmedSfId)}";

        var httpResult = await apiClient.GetAsync(environment, path, cancellationToken);
        if (httpResult.IsFailure)
        {
            return httpResult.Error;
        }

        if (httpResult.Value.StatusCode < 200 || httpResult.Value.StatusCode >= 300)
        {
            return Error.Failure(
                "Salesforce.PullProfileFailed",
                $"Salesforce GET Credentialing_Profile__c/{trimmedSfId} failed ({httpResult.Value.StatusCode}): {httpResult.Value.ResponseBody}");
        }

        var remoteProfile = JsonSerializer.Deserialize<SalesforceCredentialingProfilePullDto>(
            httpResult.Value.ResponseBody);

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
        var firstName = parts.Length > 0 ? parts[0] : "Imported";
        var lastName = parts.Length > 1 ? parts[1] : "Provider";

        return new PractitionerDocumentDto(
            new SubmissionDetailsDto(
                DateOnly.FromDateTime(DateTime.UtcNow),
                remoteProfile.ResponsibleCredentialingCoordinator,
                salesforceProfileId),
            new PractitionerIdentityDto(
                firstName,
                null,
                lastName,
                null,
                null,
                remoteProfile.TaxId ?? "000000000",
                remoteProfile.IndividualNpi,
                false,
                null,
                remoteProfile.CaqhId,
                remoteProfile.Email,
                remoteProfile.Phone),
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
            new ProfessionalBackgroundDto([], null, [], null, false, null, null, null, null, null, null, null, null, null),
            new WorkHistoryDto(false, null, null, null, null, null, null),
            new DisclosuresAndAttestationsDto(null, null, null, null, null, null, null, null, null, null, false, false, null, null),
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
                DateOnly.FromDateTime(DateTime.UtcNow),
                remoteProfile.ResponsibleCredentialingCoordinator,
                salesforceProfileId),
            new OrganizationDetailsSectionDto(
                remoteProfile.ProviderName ?? "Imported Organization",
                salesforceProfileId,
                remoteProfile.TaxId ?? "000000000",
                remoteProfile.OrganizationNpi,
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
                remoteProfile.Phone,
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
                false, null, null),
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

        [JsonPropertyName("Responsible_Credentialing_Coordinator__c")]
        public string? ResponsibleCredentialingCoordinator { get; set; }

        [JsonPropertyName("Tax_ID__c")]
        public string? TaxId { get; set; }

        [JsonPropertyName("Individual_NPI__c")]
        public string? IndividualNpi { get; set; }

        [JsonPropertyName("Organization_NPI__c")]
        public string? OrganizationNpi { get; set; }

        [JsonPropertyName("CAQH_ID__c")]
        public string? CaqhId { get; set; }

        [JsonPropertyName("Email__c")]
        public string? Email { get; set; }

        [JsonPropertyName("Phone__c")]
        public string? Phone { get; set; }

        [JsonPropertyName("Website__c")]
        public string? Website { get; set; }

        [JsonPropertyName("Office_Street_1__c")]
        public string? OfficeStreet1 { get; set; }

        [JsonPropertyName("Office_Street_2__c")]
        public string? OfficeStreet2 { get; set; }

        [JsonPropertyName("Office_City__c")]
        public string? OfficeCity { get; set; }

        [JsonPropertyName("Office_State__c")]
        public string? OfficeState { get; set; }

        [JsonPropertyName("Office_Zip__c")]
        public string? OfficeZip { get; set; }

        [JsonPropertyName("Office_County__c")]
        public string? OfficeCounty { get; set; }
    }
}
