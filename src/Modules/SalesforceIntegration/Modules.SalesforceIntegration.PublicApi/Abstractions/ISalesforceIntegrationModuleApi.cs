using Modules.Common.Domain.Primitives;
using Modules.SalesforceIntegration.PublicApi.Contracts;

namespace Modules.SalesforceIntegration.PublicApi.Abstractions;

public interface ISalesforceIntegrationModuleApi
{
    Task<Result<SalesforceIntegrationModuleStatusResponse>> GetStatusAsync(
        CancellationToken cancellationToken);

    Task<Result<SalesforceEnvironmentOverviewDto>> GetEnvironmentConfigurationAsync(
        CancellationToken cancellationToken);

    Task<Result<SalesforceEnvironmentOverviewDto>> SwitchEnvironmentAsync(
        SalesforceEnvironmentCode targetEnvironment,
        string actorEmail,
        CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<SalesforceServiceListingItemDto>>> GetServiceListingsAsync(
        bool forceRefresh,
        SalesforceEnvironmentCode? environment,
        CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<SalesforceAccountSiteItemDto>>> GetAccountSitesAsync(
        string salesforceProfileId,
        SalesforceEnvironmentCode? environment,
        CancellationToken cancellationToken);

    Task<Result<SalesforcePushPreflightResponse>> PreflightPushAsync(
        SalesforceSyncEntityType entityType,
        Guid entityId,
        SalesforceEnvironmentCode? environment,
        CancellationToken cancellationToken);

    Task<Result<SalesforcePushPreflightResponse>> EvaluatePreFlightAsync(
        SalesforceSyncEntityType entityType,
        Guid entityId,
        SalesforceEnvironmentCode? environment,
        CancellationToken cancellationToken);

    Task<Result<SalesforcePushResponse>> PushPractitionerAsync(
        Guid practitionerId,
        SalesforcePushRequest request,
        SalesforcePushActorDto actor,
        CancellationToken cancellationToken);

    Task<Result<SalesforcePushResponse>> PushOrganizationAsync(
        Guid organizationId,
        SalesforcePushRequest request,
        SalesforcePushActorDto actor,
        CancellationToken cancellationToken);

    Task<Result<SalesforcePullResponse>> PullCredentialingProfileAsync(
        SalesforceSyncEntityType entityType,
        string salesforceProfileId,
        SalesforceEnvironmentCode? environment,
        Guid actorUserId,
        string actorEmail,
        string actorRoleSnapshot,
        string clientIp,
        string correlationId,
        CancellationToken cancellationToken);
}
