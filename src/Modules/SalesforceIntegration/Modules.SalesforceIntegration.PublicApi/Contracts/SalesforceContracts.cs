namespace Modules.SalesforceIntegration.PublicApi.Contracts;

public enum SalesforceEnvironmentCode
{
    SIT = 0,
    UAT = 1,
    Training = 2,
    Prod = 3,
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
    IReadOnlyList<string> Warnings);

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
    IReadOnlyList<SalesforceCreatedRecordDto> CreatedRecords);

public sealed record SalesforcePullRequest(
    string SalesforceProfileId,
    SalesforceEnvironmentCode? TargetEnvironment);

public sealed record SalesforcePullResponse(
    SalesforceSyncEntityType EntityType,
    Guid LocalProfileId,
    string SalesforceProfileId,
    SalesforceEnvironmentCode Environment,
    string ApplicationStatus,
    bool IsEditLockedInCrm,
    string? ProviderName,
    string? ResponsibleCoordinator);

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

public sealed record SalesforceEnvironmentConfigDto(
    SalesforceEnvironmentCode ActiveEnvironment,
    string ApiVersion,
    IReadOnlyList<SalesforceEnvironmentItemDto> AvailableEnvironments);

public sealed record SwitchSalesforceEnvironmentRequest(
    SalesforceEnvironmentCode Environment);
