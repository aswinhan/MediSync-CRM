using Modules.Common.Domain.Primitives;
using Modules.Submissions.PublicApi.Contracts;

namespace Modules.Submissions.PublicApi.Abstractions;

public interface ISubmissionsModuleApi
{
    Task<Result<SubmissionsModuleStatusResponse>> GetStatusAsync(CancellationToken cancellationToken);

    Task<Result<SubmissionJobDto>> EnqueueOrGetByIdempotencyKeyAsync(
        CreateSubmissionJobRequest request,
        CancellationToken cancellationToken);

    Task<Result<SubmissionJobDto>> MarkInProgressAsync(
        Guid jobId,
        CancellationToken cancellationToken);

    Task<Result<SubmissionJobDto>> RecordOutcomeAsync(
        Guid jobId,
        RecordSubmissionOutcomeRequest request,
        CancellationToken cancellationToken);

    Task<Result<SubmissionJobDto>> GetJobByIdAsync(
        Guid jobId,
        CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<SubmissionJobDto>>> GetJobsForEntityAsync(
        SubmissionEntityTypeCode entityType,
        Guid entityId,
        CancellationToken cancellationToken);
}
