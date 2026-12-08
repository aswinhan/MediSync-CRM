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
