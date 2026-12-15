using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Hosting;

namespace Modules.ActivityAudit.Infrastructure.Services;

public sealed class DatabaseBackupService(
    ActivityAuditDbContext dbContext,
    IAuditModuleApi auditModuleApi,
    ISqlDatabaseBackupExecutor sqlExecutor,
    IConfiguration configuration,
    IDateTimeProvider dateTimeProvider,
    IHostEnvironment? hostEnvironment = null) : IDatabaseBackupService
{
    private const string DefaultFallbackConnectionString =
        "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;";

    public async Task<Result<DatabaseBackupSummaryDto>> GetSummaryAsync(
        CancellationToken cancellationToken)
    {
        var dbName = ResolveDatabaseName();
        var defaultDirectory = await ResolveDefaultBackupDirectoryAsync(cancellationToken);

        var latestBackup = await BuildHistoryReadQuery()
            .Where(entry =>
                entry.Operation == DatabaseBackupOperation.Backup &&
                entry.Status == DatabaseBackupStatus.Succeeded)
            .OrderByDescending(entry => entry.TimestampUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var totalRecordedBackups = await BuildHistoryReadQuery()
            .CountAsync(entry => entry.Operation == DatabaseBackupOperation.Backup, cancellationToken);

        return Result.Success(new DatabaseBackupSummaryDto(
            LastSuccessfulBackupUtc: latestBackup?.TimestampUtc,
            LatestBackupSizeBytes: latestBackup?.FileSizeBytes,
            LatestBackupFileName: latestBackup?.FileName,
            TargetBackupPath: defaultDirectory,
            TotalRecordedBackups: totalRecordedBackups,
            DatabaseName: dbName,
            ConfirmationPhrase: DatabaseBackupPathValidator.BuildConfirmationPhrase(dbName)));
    }

    public async Task<Result<PagedResult<DatabaseBackupHistoryDto>>> GetHistoryAsync(
        DatabaseBackupHistoryQuery query,
        CancellationToken cancellationToken)
    {
        var normalizedPage = Math.Max(1, query.Page);
        var normalizedPageSize = Math.Clamp(query.PageSize, 1, 100);

        var queryable = BuildHistoryReadQuery();

        if (query.Operation.HasValue)
        {
            var op = (DatabaseBackupOperation)query.Operation.Value;
            queryable = queryable.Where(entry => entry.Operation == op);
        }

        if (query.Status.HasValue)
        {
            var status = (DatabaseBackupStatus)query.Status.Value;
            queryable = queryable.Where(entry => entry.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            queryable = queryable.Where(entry =>
                entry.FileName.Contains(search) ||
                entry.InitiatedBy.Contains(search) ||
                (entry.Reason != null && entry.Reason.Contains(search)));
        }

        var sortedQuery = ApplyHistorySort(queryable, query.SortBy, query.SortDir);
        var totalCount = await sortedQuery.CountAsync(cancellationToken);

        var rows = await sortedQuery
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(ToDto).ToArray();
        return Result.Success(new PagedResult<DatabaseBackupHistoryDto>(
            items,
            normalizedPage,
            normalizedPageSize,
            totalCount));
    }

    public async Task<Result<BackupDirectoryFilesResponse>> ListBackupFilesAsync(
        string? directory,
        CancellationToken cancellationToken)
    {
        var dbName = ResolveDatabaseName();
        var allowedRoots = await GetAllowedBackupRootsAsync(cancellationToken);
        var defaultDirectory = allowedRoots[0];

        string resolvedDirectory;
        if (string.IsNullOrWhiteSpace(directory))
        {
            resolvedDirectory = defaultDirectory;
        }
        else
        {
            var dirResult = DatabaseBackupPathValidator.ValidateDirectoryPath(directory, allowedRoots);
            if (dirResult.IsFailure)
            {
                return Result.Failure<BackupDirectoryFilesResponse>(dirResult.Error);
            }

            resolvedDirectory = dirResult.Value;
        }

        Directory.CreateDirectory(resolvedDirectory);

        var files = new List<BackupFileItemDto>();
        foreach (var filePath in Directory.EnumerateFiles(resolvedDirectory, "*.bak", SearchOption.TopDirectoryOnly))
        {
            var info = new FileInfo(filePath);
            files.Add(new BackupFileItemDto(
                info.Name,
                info.FullName,
                info.Length,
                info.LastWriteTimeUtc));
        }

        var orderedFiles = files
            .OrderByDescending(file => file.LastModifiedUtc)
            .ThenBy(file => file.FileName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return Result.Success(new BackupDirectoryFilesResponse(
            resolvedDirectory,
            dbName,
            DatabaseBackupPathValidator.BuildConfirmationPhrase(dbName),
            orderedFiles));
    }

    public async Task<Result<DatabaseBackupHistoryDto>> CreateBackupAsync(
        CreateDatabaseBackupRequest request,
        DatabaseBackupActorContext actorContext,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return Error.Validation("DatabaseBackup.InvalidRequest", "Backup request payload is required.");
        }

        var dbName = ResolveDatabaseName();
        var quotedDbName = DatabaseBackupPathValidator.QuoteSqlIdentifier(dbName);
        var allowedRoots = await GetAllowedBackupRootsAsync(cancellationToken);
        var defaultDirectory = allowedRoots[0];

        string targetDirectory;
        if (string.IsNullOrWhiteSpace(request.TargetDirectory))
        {
            targetDirectory = defaultDirectory;
        }
        else
        {
            var dirValidation = DatabaseBackupPathValidator.ValidateDirectoryPath(request.TargetDirectory, allowedRoots);
            if (dirValidation.IsFailure)
            {
                return Result.Failure<DatabaseBackupHistoryDto>(dirValidation.Error);
            }

            targetDirectory = dirValidation.Value;
        }

        var fileNameResult = DatabaseBackupPathValidator.ResolveBackupFileName(
            request.FileName,
            dbName,
            dateTimeProvider.UtcNow);
        if (fileNameResult.IsFailure)
        {
            return Result.Failure<DatabaseBackupHistoryDto>(fileNameResult.Error);
        }

        var fileName = fileNameResult.Value;
        var fullFilePath = Path.GetFullPath(Path.Combine(targetDirectory, fileName));
        if (!DatabaseBackupPathValidator.IsPathWithinAnyRoot(fullFilePath, allowedRoots))
        {
            return Error.Validation(
                "DatabaseBackup.InvalidPath",
                "Resolved backup file path must stay within an allowed backup directory.");
        }

        Directory.CreateDirectory(targetDirectory);

        var historyId = Guid.NewGuid();
        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        var connectionString = ResolveConnectionString();

        try
        {
            await sqlExecutor.ExecuteBackupAsync(
                connectionString,
                quotedDbName,
                fullFilePath,
                request.UseCompression,
                cancellationToken);

            var fileSizeBytes = File.Exists(fullFilePath) ? new FileInfo(fullFilePath).Length : 0L;
            var timestampUtc = dateTimeProvider.UtcNow;
            var snapshotJson = JsonSerializer.Serialize(new
            {
                Database = dbName,
                Operation = "Backup",
                FileName = fileName,
                FilePath = fullFilePath,
                FileSizeBytes = fileSizeBytes,
                Compression = request.UseCompression,
                Status = "Succeeded",
            });

            var auditEventId = await RecordBackupAuditAsync(
                actorContext,
                AuditActionCode.BackupCreated,
                historyId,
                fileName,
                notes ?? $"Created SQL Server backup for {dbName}.",
                snapshotJson,
                cancellationToken);

            var historyEntity = DatabaseBackupHistoryEntity.Create(
                historyId,
                timestampUtc,
                DatabaseBackupOperation.Backup,
                fileName,
                fullFilePath,
                fileSizeBytes,
                actorContext.ActorEmail,
                notes,
                DatabaseBackupStatus.Succeeded,
                errorMessage: null,
                auditEventId: auditEventId);

            dbContext.DatabaseBackupHistory.Add(historyEntity);
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success(ToDto(historyEntity));
        }
        catch (Exception ex)
        {
            var timestampUtc = dateTimeProvider.UtcNow;
            var errorMessage = Truncate(ex.Message, 2000);
            var failureSnapshot = JsonSerializer.Serialize(new
            {
                Database = dbName,
                Operation = "Backup",
                FileName = fileName,
                FilePath = fullFilePath,
                Compression = request.UseCompression,
                Status = "Failed",
                Error = errorMessage,
            });

            var auditEventId = await RecordBackupAuditAsync(
                actorContext,
                AuditActionCode.BackupFailed,
                historyId,
                fileName,
                notes ?? $"Backup failed for {dbName}: {errorMessage}",
                failureSnapshot,
                CancellationToken.None);

            var failedEntity = DatabaseBackupHistoryEntity.Create(
                historyId,
                timestampUtc,
                DatabaseBackupOperation.Backup,
                fileName,
                fullFilePath,
                0L,
                actorContext.ActorEmail,
                notes,
                DatabaseBackupStatus.Failed,
                errorMessage,
                auditEventId);

            dbContext.DatabaseBackupHistory.Add(failedEntity);
            await dbContext.SaveChangesAsync(CancellationToken.None);

            return Error.Failure("DatabaseBackup.CreateFailed", $"Database backup failed: {ex.Message}");
        }
    }

    public async Task<Result<DatabaseBackupHistoryDto>> RestoreFromExistingFileAsync(
        string existingFilePath,
        string reason,
        DatabaseBackupActorContext actorContext,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Error.Validation(
                "DatabaseBackup.ReasonRequired",
                "A mandatory restore reason is required for audit compliance.");
        }

        var allowedRoots = await GetAllowedBackupRootsAsync(cancellationToken);
        var pathValidation = DatabaseBackupPathValidator.ValidateExistingBackupFilePath(existingFilePath, allowedRoots);
        if (pathValidation.IsFailure)
        {
            return Result.Failure<DatabaseBackupHistoryDto>(pathValidation.Error);
        }

        var canonicalPath = pathValidation.Value;
        if (!File.Exists(canonicalPath))
        {
            return Error.NotFound(
                "DatabaseBackup.FileNotFound",
                $"Backup file '{Path.GetFileName(canonicalPath)}' was not found on disk.");
        }

        return await ExecuteRestoreCoreAsync(
            canonicalPath,
            Path.GetFileName(canonicalPath),
            reason.Trim(),
            actorContext,
            cancellationToken);
    }

    public async Task<Result<DatabaseBackupHistoryDto>> RestoreFromUploadedStreamAsync(
        string uploadedFileName,
        Stream fileStream,
        string reason,
        DatabaseBackupActorContext actorContext,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Error.Validation(
                "DatabaseBackup.ReasonRequired",
                "A mandatory restore reason is required for audit compliance.");
        }

        if (fileStream is null)
        {
            return Error.Validation("DatabaseBackup.FileRequired", "A .bak file upload is required.");
        }

        var fileNameValidation = DatabaseBackupPathValidator.ValidateExplicitBackupFileName(uploadedFileName);
        if (fileNameValidation.IsFailure)
        {
            return Result.Failure<DatabaseBackupHistoryDto>(fileNameValidation.Error);
        }

        var allowedRoots = await GetAllowedBackupRootsAsync(cancellationToken);
        var stagingDirectory = Path.Combine(allowedRoots[0], "_staging");
        Directory.CreateDirectory(stagingDirectory);

        var safeFileName = fileNameValidation.Value;
        var stagedFileName = $"{dateTimeProvider.UtcNow:yyyyMMdd_HHmmss}_{safeFileName}";
        var stagedFilePath = Path.GetFullPath(Path.Combine(stagingDirectory, stagedFileName));

        if (!DatabaseBackupPathValidator.IsPathWithinAnyRoot(stagedFilePath, allowedRoots))
        {
            return Error.Validation(
                "DatabaseBackup.InvalidPath",
                "Staged restore file path is outside the allowed backup directory.");
        }

        await using (var destinationStream = new FileStream(
            stagedFilePath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true))
        {
            await fileStream.CopyToAsync(destinationStream, cancellationToken);
        }

        return await ExecuteRestoreCoreAsync(
            stagedFilePath,
            safeFileName,
            reason.Trim(),
            actorContext,
            cancellationToken);
    }

    public async Task<Result<DatabaseBackupDownloadDescriptor>> GetDownloadDescriptorAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var historyEntry = await BuildHistoryReadQuery()
            .SingleOrDefaultAsync(entry => entry.Id == id, cancellationToken);

        if (historyEntry is null)
        {
            return Error.NotFound(
                "DatabaseBackup.HistoryNotFound",
                $"Backup history entry '{id}' was not found.");
        }

        var allowedRoots = await GetAllowedBackupRootsAsync(cancellationToken);
        var pathValidation = DatabaseBackupPathValidator.ValidateExistingBackupFilePath(historyEntry.FilePath, allowedRoots);
        if (pathValidation.IsFailure)
        {
            if (string.Equals(pathValidation.Error.Code, "DatabaseBackup.PathOutsideAllowedRoots", StringComparison.Ordinal) &&
                !DatabaseBackupPathValidator.ContainsTraversalSegments(historyEntry.FilePath) &&
                !File.Exists(historyEntry.FilePath))
            {
                return Error.NotFound(
                    "DatabaseBackup.FileNotFound",
                    $"Backup file '{historyEntry.FileName}' was not found on disk at '{historyEntry.FilePath}'.");
            }

            return Result.Failure<DatabaseBackupDownloadDescriptor>(pathValidation.Error);
        }

        var canonicalPath = pathValidation.Value;
        if (!File.Exists(canonicalPath))
        {
            return Error.NotFound(
                "DatabaseBackup.FileNotFound",
                $"Backup file '{historyEntry.FileName}' was not found on disk at '{canonicalPath}'.");
        }

        return Result.Success(new DatabaseBackupDownloadDescriptor(
            canonicalPath,
            historyEntry.FileName));
    }

    private async Task<Result<DatabaseBackupHistoryDto>> ExecuteRestoreCoreAsync(
        string canonicalBackupPath,
        string displayFileName,
        string trimmedReason,
        DatabaseBackupActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var dbName = ResolveDatabaseName();
        var quotedDbName = DatabaseBackupPathValidator.QuoteSqlIdentifier(dbName);
        var masterConnectionString = BuildMasterConnectionString(ResolveConnectionString());
        var historyId = Guid.NewGuid();
        var fileSizeBytes = File.Exists(canonicalBackupPath) ? new FileInfo(canonicalBackupPath).Length : 0L;

        try
        {
            await sqlExecutor.ExecuteRestoreAsync(
                masterConnectionString,
                quotedDbName,
                canonicalBackupPath,
                cancellationToken);

            var timestampUtc = dateTimeProvider.UtcNow;
            var snapshotJson = JsonSerializer.Serialize(new
            {
                Database = dbName,
                Operation = "Restore",
                FileName = displayFileName,
                FilePath = canonicalBackupPath,
                FileSizeBytes = fileSizeBytes,
                Status = "Succeeded",
            });

            var auditEventId = await RecordBackupAuditAsync(
                actorContext,
                AuditActionCode.DatabaseRestored,
                historyId,
                displayFileName,
                trimmedReason,
                snapshotJson,
                cancellationToken);

            var entity = DatabaseBackupHistoryEntity.Create(
                historyId,
                timestampUtc,
                DatabaseBackupOperation.Restore,
                displayFileName,
                canonicalBackupPath,
                fileSizeBytes,
                actorContext.ActorEmail,
                trimmedReason,
                DatabaseBackupStatus.Succeeded,
                errorMessage: null,
                auditEventId: auditEventId);

            dbContext.DatabaseBackupHistory.Add(entity);
            await dbContext.SaveChangesAsync(cancellationToken);

            return Result.Success(ToDto(entity));
        }
        catch (Exception ex)
        {
            var timestampUtc = dateTimeProvider.UtcNow;
            var errorMessage = Truncate(ex.Message, 2000);
            var failureSnapshot = JsonSerializer.Serialize(new
            {
                Database = dbName,
                Operation = "Restore",
                FileName = displayFileName,
                FilePath = canonicalBackupPath,
                Status = "Failed",
                Error = errorMessage,
            });

            var auditEventId = await RecordBackupAuditAsync(
                actorContext,
                AuditActionCode.RestoreFailed,
                historyId,
                displayFileName,
                trimmedReason,
                failureSnapshot,
                CancellationToken.None);

            var failedEntity = DatabaseBackupHistoryEntity.Create(
                historyId,
                timestampUtc,
                DatabaseBackupOperation.Restore,
                displayFileName,
                canonicalBackupPath,
                fileSizeBytes,
                actorContext.ActorEmail,
                trimmedReason,
                DatabaseBackupStatus.Failed,
                errorMessage,
                auditEventId);

            dbContext.DatabaseBackupHistory.Add(failedEntity);
            await dbContext.SaveChangesAsync(CancellationToken.None);

            return Error.Failure(
                "DatabaseBackup.RestoreFailed",
                $"Database restore failed: {ex.Message}");
        }
    }

    private async Task<Guid?> RecordBackupAuditAsync(
        DatabaseBackupActorContext actorContext,
        AuditActionCode action,
        Guid historyId,
        string displayFileName,
        string reason,
        string snapshotJson,
        CancellationToken cancellationToken)
    {
        var auditResult = await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                ActorUserId: actorContext.ActorUserId,
                ActorEmail: actorContext.ActorEmail,
                ActorRoleSnapshot: actorContext.ActorRoleSnapshot,
                ClientIp: actorContext.ClientIp,
                CorrelationId: actorContext.CorrelationId,
                Category: AuditCategoryCode.DatabaseMaintenance,
                Action: action,
                EntityType: "DatabaseBackup",
                EntityId: historyId,
                EntityDisplayName: displayFileName,
                Reason: reason,
                PreviousSnapshotJson: null,
                CurrentSnapshotJson: snapshotJson),
            cancellationToken);

        return auditResult.IsSuccess ? auditResult.Value : null;
    }

    private string ResolveConnectionString() =>
        configuration.GetConnectionString("MediSyncDb") ?? DefaultFallbackConnectionString;

    private string ResolveDatabaseName() =>
        DatabaseBackupPathValidator.ResolveDatabaseName(ResolveConnectionString());

    private static string BuildMasterConnectionString(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = "master",
        };
        return builder.ConnectionString;
    }

    private async Task<string> ResolveDefaultBackupDirectoryAsync(CancellationToken cancellationToken)
    {
        var roots = await GetAllowedBackupRootsAsync(cancellationToken);
        return roots[0];
    }

    private async Task<IReadOnlyList<string>> GetAllowedBackupRootsAsync(CancellationToken cancellationToken)
    {
        var roots = new List<string>();

        var configuredDirectory = configuration["DatabaseBackup:BackupDirectory"]
            ?? configuration["DatabaseBackup:DefaultDirectory"];
        if (!string.IsNullOrWhiteSpace(configuredDirectory))
        {
            roots.Add(Path.GetFullPath(configuredDirectory.Trim()));
        }

        var configuredRoots = configuration.GetSection("DatabaseBackup:AllowedRoots").Get<string[]>() ?? [];
        foreach (var root in configuredRoots)
        {
            if (!string.IsNullOrWhiteSpace(root))
            {
                roots.Add(Path.GetFullPath(root.Trim()));
            }
        }

        var flatAllowedRoots = configuration["DatabaseBackup:AllowedRoots"];
        if (!string.IsNullOrWhiteSpace(flatAllowedRoots))
        {
            foreach (var segment in flatAllowedRoots.Split([';', ','], StringSplitOptions.RemoveEmptyEntries))
            {
                if (!string.IsNullOrWhiteSpace(segment))
                {
                    roots.Add(Path.GetFullPath(segment.Trim()));
                }
            }
        }

        if (dbContext.Database.IsRelational())
        {
            var instanceDefaultPath = await sqlExecutor.TryGetInstanceDefaultBackupPathAsync(
                ResolveConnectionString(),
                cancellationToken);
            if (!string.IsNullOrWhiteSpace(instanceDefaultPath))
            {
                roots.Add(Path.GetFullPath(instanceDefaultPath));
            }
        }

        var contentRoot = hostEnvironment?.ContentRootPath;
        var baseDir = string.IsNullOrWhiteSpace(contentRoot) ? AppContext.BaseDirectory : contentRoot;
        roots.Add(Path.GetFullPath(Path.Combine(baseDir, "App_Data", "DatabaseBackups")));

        return roots
            .Where(root => !DatabaseBackupPathValidator.IsDriveOrFilesystemRoot(root))
            .Distinct(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            .ToArray();
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private IQueryable<DatabaseBackupHistoryEntity> BuildHistoryReadQuery() =>
        dbContext.Database.IsRelational()
            ? dbContext.DatabaseBackupHistory.AsNoTracking()
            : dbContext.DatabaseBackupHistory;

    private static IQueryable<DatabaseBackupHistoryEntity> ApplyHistorySort(
        IQueryable<DatabaseBackupHistoryEntity> queryable,
        string? sortBy,
        string? sortDir)
    {
        var isAscending = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);
        return (sortBy?.ToLowerInvariant()) switch
        {
            "operation" => isAscending
                ? queryable.OrderBy(entry => entry.Operation)
                : queryable.OrderByDescending(entry => entry.Operation),
            "filename" => isAscending
                ? queryable.OrderBy(entry => entry.FileName)
                : queryable.OrderByDescending(entry => entry.FileName),
            "filesizebytes" => isAscending
                ? queryable.OrderBy(entry => entry.FileSizeBytes)
                : queryable.OrderByDescending(entry => entry.FileSizeBytes),
            "initiatedby" => isAscending
                ? queryable.OrderBy(entry => entry.InitiatedBy)
                : queryable.OrderByDescending(entry => entry.InitiatedBy),
            "status" => isAscending
                ? queryable.OrderBy(entry => entry.Status)
                : queryable.OrderByDescending(entry => entry.Status),
            _ => isAscending
                ? queryable.OrderBy(entry => entry.TimestampUtc)
                : queryable.OrderByDescending(entry => entry.TimestampUtc),
        };
    }

    private static DatabaseBackupHistoryDto ToDto(DatabaseBackupHistoryEntity entity) => new(
        entity.Id,
        entity.TimestampUtc,
        (DatabaseBackupOperationCode)entity.Operation,
        entity.FileName,
        entity.FilePath,
        entity.FileSizeBytes,
        entity.InitiatedBy,
        entity.Reason,
        (DatabaseBackupStatusCode)entity.Status,
        entity.ErrorMessage,
        entity.AuditEventId);
}
