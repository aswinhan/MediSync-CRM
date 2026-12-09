using Modules.Common.Domain.Primitives;
using Modules.Submissions.PublicApi.Contracts;

namespace Modules.Submissions.Features.Abstractions;

public interface ISubmissionsReadService
{
    Task<Result<SubmissionsModuleStatusResponse>> ReadModuleStatusAsync(CancellationToken cancellationToken);

    Task<Result<PagedSubmissionJobsResponse>> QueryJobsAsync(
        SubmissionEntityTypeCode? entityType,
        Guid? entityId,
        SubmissionJobStatusCode? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}

public sealed record SyncQueueActorContext(
    Guid ActorUserId,
    string ActorEmail,
    string ActorRoleSnapshot,
    string ClientIp,
    string CorrelationId);

public interface ISyncQueueWorkflowService
{
    Task<Result<SyncQueueSummaryDto>> GetSummaryAsync(
        CancellationToken cancellationToken);

    Task<Result<PagedResult<SyncQueueItemDto>>> QuerySyncQueueAsync(
        string? tab,
        string? search,
        string? entityType,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<Result<BatchSyncResponseDto>> BatchPushAsync(
        BatchSyncRequest request,
        SyncQueueActorContext actorContext,
        CancellationToken cancellationToken);
}
