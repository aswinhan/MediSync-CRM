using Modules.Common.Domain.Primitives;
using Modules.ActivityAudit.PublicApi.Contracts;

namespace Modules.ActivityAudit.PublicApi.Abstractions;

public interface IAuditModuleApi
{
    Task<Result<Guid>> RecordEventAsync(
        RecordAuditEventRequest request,
        CancellationToken cancellationToken);

    Task<Result<Guid>> RecordCoalescedDraftCheckpointAsync(
        RecordDraftCheckpointRequest request,
        CancellationToken cancellationToken);

    string GenerateMdHhsChangeLogSummary(
        string previousSnapshotJson,
        string currentSnapshotJson,
        IReadOnlyList<string> updatedDocumentTypes);
}
