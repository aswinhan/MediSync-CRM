using Modules.Common.Domain.Primitives;
using Modules.Practitioner.PublicApi.Contracts;

namespace Modules.Practitioner.PublicApi.Abstractions;

public interface IPractitionerModuleApi
{
    Task<Result<PractitionerSnapshotForSyncDto>> GetCanonicalSnapshotAsync(
        Guid practitionerId,
        CancellationToken cancellationToken);

    Task<Result> UpdateSyncOutcomeAsync(
        Guid practitionerId,
        ApplySalesforceSyncResultRequest request,
        CancellationToken cancellationToken);

    Task<Result<PractitionerDetailDto>> ApplySalesforcePullAsync(
        ApplySalesforcePullRequest request,
        CancellationToken cancellationToken);

    Task<Result<IReadOnlyDictionary<Guid, string>>> GetDisplayNamesByIdsAsync(
        IEnumerable<Guid> practitionerIds,
        CancellationToken cancellationToken);

    Task<Result> SyncReplacedDocumentAsync(
        Guid practitionerId,
        Guid priorDocumentId,
        Guid newDocumentId,
        string newFileName,
        DateOnly? newExpirationDate,
        string newStatus,
        DateOnly? nearestExpirationDate,
        CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<PractitionerSyncQueueCandidateDto>>> GetSyncQueueCandidatesAsync(
        CancellationToken cancellationToken);
}
