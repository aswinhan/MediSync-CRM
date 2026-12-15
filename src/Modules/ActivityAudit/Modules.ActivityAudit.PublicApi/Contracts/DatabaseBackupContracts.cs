namespace Modules.ActivityAudit.PublicApi.Contracts;

public enum DatabaseBackupOperationCode
{
    Backup = 0,
    Restore = 1,
}

public enum DatabaseBackupStatusCode
{
    Succeeded = 0,
    Failed = 1,
}

public sealed record DatabaseBackupHistoryDto(
    Guid Id,
    DateTime TimestampUtc,
    DatabaseBackupOperationCode Operation,
    string FileName,
    string FilePath,
    long FileSizeBytes,
    string InitiatedBy,
    string? Reason,
    DatabaseBackupStatusCode Status,
    string? ErrorMessage,
    Guid? AuditEventId);

public sealed record DatabaseBackupSummaryDto(
    DateTime? LastSuccessfulBackupUtc,
    long? LatestBackupSizeBytes,
    string? LatestBackupFileName,
    string TargetBackupPath,
    int TotalRecordedBackups,
    string DatabaseName,
    string ConfirmationPhrase);

public sealed record BackupFileItemDto(
    string FileName,
    string FullPath,
    long SizeBytes,
    DateTime LastModifiedUtc);

public sealed record BackupDirectoryFilesResponse(
    string DirectoryPath,
    string DatabaseName,
    string ConfirmationPhrase,
    IReadOnlyList<BackupFileItemDto> Files);

public sealed record CreateDatabaseBackupRequest(
    string? TargetDirectory,
    string? FileName,
    string? Notes,
    bool UseCompression = true);

public sealed record RestoreDatabaseBackupRequest(
    string? ExistingFilePath,
    string Reason);
