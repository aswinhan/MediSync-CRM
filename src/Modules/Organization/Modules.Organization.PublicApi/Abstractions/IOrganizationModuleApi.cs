using Modules.Common.Domain.Primitives;
using Modules.Organization.PublicApi.Contracts;

namespace Modules.Organization.PublicApi.Abstractions;

public interface IOrganizationModuleApi
{
    Task<Result<OrganizationModuleStatusResponse>> GetStatusAsync(CancellationToken cancellationToken);

    Task<Result<OrganizationSnapshotForSyncDto>> GetCanonicalSnapshotAsync(
        Guid organizationId,
        CancellationToken cancellationToken);

    Task<Result> UpdateSyncOutcomeAsync(
        Guid organizationId,
        ApplyOrganizationSyncResultRequest request,
        CancellationToken cancellationToken);

    Task<Result<OrganizationDetailDto>> ApplySalesforcePullAsync(
        ApplyOrganizationPullRequest request,
        CancellationToken cancellationToken);
}
