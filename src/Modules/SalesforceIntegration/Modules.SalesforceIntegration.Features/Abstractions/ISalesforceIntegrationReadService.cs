using Modules.Common.Domain.Primitives;
using Modules.SalesforceIntegration.PublicApi.Contracts;

namespace Modules.SalesforceIntegration.Features.Abstractions;

public sealed record SalesforceActorContext(
    Guid ActorUserId,
    string ActorEmail,
    string ActorRoleSnapshot,
    string ClientIp,
    string CorrelationId);

public interface ISalesforceIntegrationReadService
{
    Task<Result<SalesforceIntegrationModuleStatusResponse>> ReadModuleStatusAsync(
        CancellationToken cancellationToken);
}

public interface ISalesforceSyncWorkflowService
{
    Task<Result<SalesforcePushPreflightResponse>> PreflightPushAsync(
        SalesforceSyncEntityType entityType,
        Guid entityId,
        SalesforceEnvironmentCode? environment,
        CancellationToken cancellationToken);

    Task<Result<SalesforcePushResponse>> PushAsync(
        SalesforceSyncEntityType entityType,
        Guid entityId,
        SalesforcePushRequest request,
        SalesforceActorContext actorContext,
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

public interface ISalesforceSettingsWorkflowService
{
    Task<Result<SalesforceSettingsResponse>> GetSettingsAsync(
        CancellationToken cancellationToken);

    Task<Result<SalesforceSettingsResponse>> UpdateSettingsAsync(
        string environmentKey,
        UpdateSalesforceEnvironmentSettingsRequest request,
        SalesforceActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<SalesforceConnectionTestResultDto>> TestConnectionAsync(
        string environmentKey,
        CancellationToken cancellationToken);

    Task<Result<SalesforceCatalogSyncResultDto>> SyncCatalogAsync(
        SalesforceActorContext actorContext,
        CancellationToken cancellationToken);
}
