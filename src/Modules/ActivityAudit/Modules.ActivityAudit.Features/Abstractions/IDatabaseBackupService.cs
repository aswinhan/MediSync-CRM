namespace Modules.ActivityAudit.Features.Abstractions;

public sealed record DatabaseBackupActorContext(
    Guid ActorUserId,
    string ActorEmail,
    string ActorRoleSnapshot,
    string ClientIp,
    string CorrelationId);

public sealed record DatabaseBackupHistoryQuery(
    string? Search,
    DatabaseBackupOperationCode? Operation,
    DatabaseBackupStatusCode? Status,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 10);

public sealed record DatabaseBackupDownloadDescriptor(
    string FilePath,
    string FileName);

public interface IDatabaseBackupService
{
    Task<Result<DatabaseBackupSummaryDto>> GetSummaryAsync(
        CancellationToken cancellationToken);

    Task<Result<PagedResult<DatabaseBackupHistoryDto>>> GetHistoryAsync(
        DatabaseBackupHistoryQuery query,
        CancellationToken cancellationToken);

    Task<Result<BackupDirectoryFilesResponse>> ListBackupFilesAsync(
        string? directory,
        CancellationToken cancellationToken);

    Task<Result<DatabaseBackupHistoryDto>> CreateBackupAsync(
        CreateDatabaseBackupRequest request,
        DatabaseBackupActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<DatabaseBackupHistoryDto>> RestoreFromExistingFileAsync(
        string existingFilePath,
        string reason,
        DatabaseBackupActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<DatabaseBackupHistoryDto>> RestoreFromUploadedStreamAsync(
        string uploadedFileName,
        Stream fileStream,
        string reason,
        DatabaseBackupActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<DatabaseBackupDownloadDescriptor>> GetDownloadDescriptorAsync(
        Guid id,
        CancellationToken cancellationToken);

    Task<Result<DeleteDatabaseBackupResponse>> DeleteBackupAsync(
        Guid id,
        DeleteDatabaseBackupRequest request,
        DatabaseBackupActorContext actorContext,
        CancellationToken cancellationToken);

    Task<Result<BulkDeleteDatabaseBackupsResponse>> BulkDeleteBackupsAsync(
        BulkDeleteDatabaseBackupsRequest request,
        DatabaseBackupActorContext actorContext,
        CancellationToken cancellationToken);
}
