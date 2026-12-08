using Modules.Common.Domain.Primitives;
using Modules.Organization.PublicApi.Contracts;

namespace Modules.Organization.Features.Abstractions;

public sealed record OrganizationQueryParameters(
    string? Search,
    OrganizationProfileStatusCode? ProfileStatus,
    OrganizationPsvStatusCode? PsvStatus,
    string? AccreditationBody,
    bool? LicensedFacilityOnly,
    int? ExpiryWindowDays,
    OrganizationSyncStatusCode? SyncStatus,
    string? SortBy,
    string? SortDir,
    int Page,
    int PageSize);

public sealed record OrganizationActorContext(
    Guid ActorUserId,
    string ActorEmail,
    string ActorRoleSnapshot,
    string ClientIp,
    string CorrelationId);

public interface IOrganizationReadService
{
    Task<Result<OrganizationModuleStatusResponse>> ReadModuleStatusAsync(CancellationToken cancellationToken);
}

public interface IOrganizationWorkflowService
{
    Task<Result<PagedOrganizationsResponse>> QueryPagedAsync(
        OrganizationQueryParameters query,
        CancellationToken cancellationToken);

    Task<Result<OrganizationDetailDto>> GetByIdAsync(
        Guid organizationId,
        CancellationToken cancellationToken);

    Task<Result<OrganizationDetailDto>> CreateDraftAsync(
        CreateOrganizationDraftRequest request,
        OrganizationActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<OrganizationDetailDto>> PatchDraftAsync(
        Guid organizationId,
        PatchOrganizationDraftRequest request,
        string? ifMatchRowVersion,
        int activeStepNumber,
        bool isWizardExit,
        OrganizationActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<OrganizationDetailDto>> PatchPsvAsync(
        Guid organizationId,
        PatchOrganizationPsvRequest request,
        string? ifMatchRowVersion,
        OrganizationActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<OrganizationDetailDto>> CompleteAsync(
        Guid organizationId,
        OrganizationActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<OrganizationDetailDto>> AmendAsync(
        Guid organizationId,
        OrganizationActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result> SoftDeleteAsync(
        Guid organizationId,
        DeleteOrganizationRequest request,
        OrganizationActorContext actorContext,
        CancellationToken cancellationToken);
}
