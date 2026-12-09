using Modules.ActivityAudit.PublicApi.Contracts;
using Modules.Common.Domain.Primitives;

namespace Modules.ActivityAudit.Features.Abstractions;

public sealed record AuditQueryParameters(
    string? Search,
    AuditCategoryCode? Category,
    string? EntityType,
    Guid? EntityId,
    DateTime? FromUtc,
    DateTime? ToUtc,
    int Page = 1,
    int PageSize = 25,
    AuditActionCode? Action = null,
    string? SortBy = null,
    string? SortDir = null);

public interface IAuditQueryAndExportService
{
    Task<Result<AuditSummaryDto>> GetSummaryAsync(
        Guid currentUserId,
        bool hasFullAuditAccess,
        CancellationToken cancellationToken);

    Task<Result<PagedResult<AuditEventSummaryDto>>> GetPagedAuditEventsAsync(
        AuditQueryParameters query,
        Guid currentUserId,
        bool hasFullAuditAccess,
        CancellationToken cancellationToken);

    Task<Result<AuditEventDetailResponse>> GetAuditEventByIdAsync(
        Guid eventId,
        Guid currentUserId,
        bool hasFullAuditAccess,
        CancellationToken cancellationToken);

    Task<Result<AuditChainVerificationResponse>> VerifyHashChainAsync(
        CancellationToken cancellationToken);

    Task<Result<byte[]>> ExportFilteredCsvAsync(
        AuditQueryParameters query,
        Guid currentUserId,
        bool hasFullAuditAccess,
        CancellationToken cancellationToken);
}
