using Modules.Common.Domain.Primitives;
using Modules.Practitioner.PublicApi.Contracts;

namespace Modules.Practitioner.Features.Abstractions;

public interface IPractitionerReadService
{
    Task<Result<PractitionerModuleStatusResponse>> ReadModuleStatusAsync(
        CancellationToken cancellationToken);
}

public sealed record PractitionerQueryParameters(
    string? Search,
    PractitionerProfileStatusCode? ProfileStatus,
    PractitionerPsvStatusCode? PsvStatus,
    string? Specialty,
    int? ExpiryWindowDays,
    PractitionerSyncStatusCode? SyncStatus,
    string? SortBy,
    string? SortDir,
    int Page = 1,
    int PageSize = 25);

public sealed record PractitionerActorContext(
    Guid ActorUserId,
    string ActorEmail,
    string ActorRoleSnapshot,
    string ClientIp,
    string CorrelationId);

public interface IPractitionerWorkflowService
{
    Task<Result<PagedPractitionersResponse>> QueryPagedAsync(
        PractitionerQueryParameters query,
        CancellationToken cancellationToken);

    Task<Result<PractitionerDetailDto>> GetByIdAsync(
        Guid practitionerId,
        CancellationToken cancellationToken);

    Task<Result<PractitionerDetailDto>> CreateDraftAsync(
        CreatePractitionerDraftRequest request,
        PractitionerActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<PractitionerDetailDto>> PatchDraftAsync(
        Guid practitionerId,
        PatchPractitionerDraftRequest request,
        string? ifMatchRowVersion,
        int activeStepNumber,
        bool isWizardExit,
        PractitionerActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<PractitionerDetailDto>> PatchPsvAsync(
        Guid practitionerId,
        PatchPractitionerPsvRequest request,
        string? ifMatchRowVersion,
        PractitionerActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<PractitionerDetailDto>> CompleteAsync(
        Guid practitionerId,
        PractitionerActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<PractitionerDetailDto>> AmendAsync(
        Guid practitionerId,
        PractitionerActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result> SoftDeleteAsync(
        Guid practitionerId,
        DeletePractitionerRequest request,
        PractitionerActorContext actorContext,
        CancellationToken cancellationToken);
}
