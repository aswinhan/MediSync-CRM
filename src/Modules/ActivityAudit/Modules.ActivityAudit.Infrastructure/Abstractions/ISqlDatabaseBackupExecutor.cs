namespace Modules.ActivityAudit.Infrastructure.Abstractions;

public interface ISqlDatabaseBackupExecutor
{
    Task<string?> TryGetInstanceDefaultBackupPathAsync(
        string connectionString,
        CancellationToken cancellationToken);

    Task ExecuteBackupAsync(
        string connectionString,
        string quotedDatabaseName,
        string diskPath,
        bool useCompression,
        CancellationToken cancellationToken);

    Task ExecuteRestoreAsync(
        string masterConnectionString,
        string quotedDatabaseName,
        string diskPath,
        CancellationToken cancellationToken);
}
