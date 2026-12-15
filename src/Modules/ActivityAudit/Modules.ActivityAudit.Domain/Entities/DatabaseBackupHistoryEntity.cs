namespace Modules.ActivityAudit.Domain.Entities;

public sealed class DatabaseBackupHistoryEntity : IActivityAuditDomainEntity
{
    public Guid Id { get; init; }

    public DateTime TimestampUtc { get; init; }

    public DatabaseBackupOperation Operation { get; init; }

    public string FileName { get; init; } = string.Empty;

    public string FilePath { get; init; } = string.Empty;

    public long FileSizeBytes { get; init; }

    public string InitiatedBy { get; init; } = string.Empty;

    public string? Reason { get; init; }

    public DatabaseBackupStatus Status { get; init; }

    public string? ErrorMessage { get; init; }

    public Guid? AuditEventId { get; init; }

    private DatabaseBackupHistoryEntity()
    {
    }

    public static DatabaseBackupHistoryEntity Create(
        Guid id,
        DateTime timestampUtc,
        DatabaseBackupOperation operation,
        string fileName,
        string filePath,
        long fileSizeBytes,
        string initiatedBy,
        string? reason,
        DatabaseBackupStatus status,
        string? errorMessage,
        Guid? auditEventId) => new()
    {
        Id = id,
        TimestampUtc = timestampUtc,
        Operation = operation,
        FileName = fileName,
        FilePath = filePath,
        FileSizeBytes = fileSizeBytes,
        InitiatedBy = initiatedBy,
        Reason = reason,
        Status = status,
        ErrorMessage = errorMessage,
        AuditEventId = auditEventId,
    };
}
