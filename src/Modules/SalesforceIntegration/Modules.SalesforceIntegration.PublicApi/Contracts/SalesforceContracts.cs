namespace Modules.SalesforceIntegration.PublicApi.Contracts;

public enum SalesforceEnvironmentCode
{
    Production = 0,
}

public enum SalesforceSyncEntityType
{
    Practitioner = 0,
    Organization = 1,
}

public enum SalesforceDispatchTierCode
{
    StandardComposite = 0,
    CompressedCollections = 1,
    CompositeGraphMultipart = 2,
}

public sealed record SalesforceCreatedRecordDto(
    string ReferenceId,
    string? SalesforceId,
    string ObjectApiName,
    int HttpStatusCode);

public sealed record SalesforcePreflightValidationErrorDto(
    string Code,
    string DocumentType,
    string FileName,
    Guid DocumentId,
    string Message);

public sealed record SalesforcePushPreflightResponse(
    SalesforceSyncEntityType EntityType,
    Guid EntityId,
    string EntityDisplayName,
    SalesforceEnvironmentCode Environment,
    SalesforceDispatchTierCode DispatchTier,
    int TotalSubrequests,
    int TotalAttachments,
    long TotalRawPdfBytes,
    int EstimatedCollectionsBatches,
    bool WillUseMultipartPdfUpload,
    bool IsPostPublishAmendment,
    string? GeneratedChangeLogSummary,
    IReadOnlyList<string> Warnings,
    string CompositeRequestPreviewJson = "[]",
    IReadOnlyList<SalesforcePreflightValidationErrorDto>? ValidationErrors = null);

public sealed record SalesforcePushRequest(
    string? IdempotencyKey,
    SalesforceEnvironmentCode? TargetEnvironment);

public sealed record SalesforcePushResponse(
    Guid SubmissionJobId,
    string Status,
    SalesforceDispatchTierCode DispatchTier,
    SalesforceEnvironmentCode Environment,
    string? SalesforceProfileId,
    int TotalSubrequests,
    bool AllOrNoneRolledBack,
    string? FailedSubrequestReferenceId,
    string? ErrorCode,
    string? ErrorMessage,
    IReadOnlyList<SalesforceCreatedRecordDto> CreatedRecords,
    IReadOnlyDictionary<Guid, string>? DocumentToContentVersionIdMap = null,
    IReadOnlyList<string>? FailedFields = null,
    string? RejectedValue = null);

public sealed record SalesforcePushActorDto(
    Guid ActorUserId,
    string ActorEmail,
    string ActorRoleSnapshot,
    string ClientIp,
    string CorrelationId);

public sealed record SalesforcePullRequest(
    string SalesforceProfileId,
    SalesforceEnvironmentCode? TargetEnvironment,
    Guid? LocalProfileId = null);

public sealed record SalesforcePullResponse(
    SalesforceSyncEntityType EntityType,
    Guid LocalProfileId,
    string SalesforceProfileId,
    SalesforceEnvironmentCode Environment,
    string ApplicationStatus,
    bool IsEditLockedInCrm,
    string? ProviderName,
    string? ResponsibleCoordinator,
    string? RecordTypeId = null);

public sealed record SalesforceServiceListingItemDto(
    string Id,
    string Name);

public sealed record SalesforceAccountSiteItemDto(
    string Id,
    string Name,
    string? AddressSummary);

public sealed record SalesforceRecordTypeItemDto(
    string Id,
    string DeveloperName,
    string SobjectType);

public sealed record SalesforceEnvironmentItemDto(
    SalesforceEnvironmentCode Environment,
    string BaseUrl,
    string TokenUrl,
    string ApiVersion,
    bool IsConfigured);

public sealed record SalesforceEnvironmentOverviewDto(
    SalesforceEnvironmentCode ActiveEnvironment,
    string ApiVersion,
    IReadOnlyList<SalesforceEnvironmentItemDto> AvailableEnvironments);

public sealed record SwitchSalesforceEnvironmentRequest(
    SalesforceEnvironmentCode Environment);

public sealed record SalesforceEnvironmentConfigDto(
    Guid Id,
    string EnvironmentKey,
    string DisplayName,
    string BaseUrl,
    string TokenUrl,
    string ApiVersion,
    string ClientId,
    string ClientSecretMasked,
    string IntegrationUsername,
    bool IsActiveEnvironment,
    DateTime? LastConnectionTestUtc,
    bool? LastConnectionTestSucceeded,
    DateTime? LastCatalogSyncUtc,
    int ActiveServiceListingCount,
    string? ModifiedBy,
    DateTime? ModifiedOnUtc,
    string IntegrationPasswordMasked = "");

public sealed record SalesforceSettingsResponse(
    string ActiveEnvironmentKey,
    IReadOnlyList<SalesforceEnvironmentConfigDto> Environments);

public sealed record UpdateSalesforceEnvironmentSettingsRequest(
    string BaseUrl,
    string TokenUrl,
    string ApiVersion,
    string ClientId,
    string IntegrationUsername,
    bool IsActiveEnvironment,
    string? NewClientSecret,
    string? NewIntegrationPassword = null);

public sealed record SalesforceConnectionTestResultDto(
    bool Succeeded,
    long LatencyMs,
    string? ErrorMessage);

public sealed record SalesforceCatalogSyncResultDto(
    DateTime SyncedAtUtc,
    int ActiveServiceListingCount,
    int RecordTypeCount);
