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

    Task<Result<IReadOnlyDictionary<Guid, string>>> GetDisplayNamesByIdsAsync(
        IEnumerable<Guid> organizationIds,
        CancellationToken cancellationToken);

    Task<Result<string?>> GetSalesforceProfileIdAsync(
        Guid organizationId,
        CancellationToken cancellationToken);

    Task<Result> SyncReplacedDocumentAsync(
        Guid organizationId,
        Guid priorDocumentId,
        Guid newDocumentId,
        string newFileName,
        DateOnly? newExpirationDate,
        string newStatus,
        DateOnly? nearestExpirationDate,
        CancellationToken cancellationToken,
        long? newSizeBytes = null);

    Task<Result<IReadOnlyList<OrganizationSyncQueueCandidateDto>>> GetSyncQueueCandidatesAsync(
        CancellationToken cancellationToken);
}
