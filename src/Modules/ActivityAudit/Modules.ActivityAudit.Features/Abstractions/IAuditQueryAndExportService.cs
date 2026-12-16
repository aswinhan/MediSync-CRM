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
    string? SortDir = null,
    Guid? EventId = null);

public sealed record AuditActorContext(
    Guid ActorUserId,
    string ActorEmail,
    string ActorRoleSnapshot,
    string ClientIp,
    string CorrelationId);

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

    Task<Result<PurgeAuditLogsResponse>> PurgeAuditLogsAsync(
        PurgeAuditLogsRequest request,
        AuditActorContext actorContext,
        CancellationToken cancellationToken);
}
