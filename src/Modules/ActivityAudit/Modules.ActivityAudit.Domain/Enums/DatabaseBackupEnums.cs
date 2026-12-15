namespace Modules.ActivityAudit.Domain.Enums;

public enum DatabaseBackupOperation
{
    Backup = 0,
    Restore = 1,
}

public enum DatabaseBackupStatus
{
    Succeeded = 0,
    Failed = 1,
}
