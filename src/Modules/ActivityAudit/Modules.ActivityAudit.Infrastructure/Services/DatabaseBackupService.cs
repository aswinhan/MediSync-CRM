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

        var translationResult = ResolveSqlExecutionPath(fullFilePath, allowedRoots);
        if (translationResult.IsFailure)
        {
            return Result.Failure<DatabaseBackupHistoryDto>(translationResult.Error);
        }

        var (sqlExecutionPath, isContainerMapped) = translationResult.Value;
        var historyId = Guid.NewGuid();
        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        var connectionString = ResolveConnectionString();
        var sqlExecutionStarted = false;

        try
        {
            Directory.CreateDirectory(targetDirectory);

            sqlExecutionStarted = true;
            await sqlExecutor.ExecuteBackupAsync(
                connectionString,
                quotedDbName,
                sqlExecutionPath,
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
                SqlExecutionPath = sqlExecutionPath,
                IsContainerMapped = isContainerMapped,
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
            var formattedError = FormatBackupOrRestoreFailureMessage(
                ex,
                "backup",
                fullFilePath,
                sqlExecutionPath,
                isContainerMapped,
                sqlExecutionStarted);
            var errorMessage = Truncate(formattedError, 2000);
            var failureSnapshot = JsonSerializer.Serialize(new
            {
                Database = dbName,
                Operation = "Backup",
                FileName = fileName,
                FilePath = fullFilePath,
                SqlExecutionPath = sqlExecutionPath,
                IsContainerMapped = isContainerMapped,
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

            return Error.Failure("DatabaseBackup.CreateFailed", $"Database backup failed: {formattedError}");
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
            allowedRoots,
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
        var safeFileName = fileNameValidation.Value;
        var stagedFileName = $"{dateTimeProvider.UtcNow:yyyyMMdd_HHmmss}_{safeFileName}";
        var stagedFilePath = Path.GetFullPath(Path.Combine(stagingDirectory, stagedFileName));

        if (!DatabaseBackupPathValidator.IsPathWithinAnyRoot(stagedFilePath, allowedRoots))
        {
            return Error.Validation(
                "DatabaseBackup.InvalidPath",
                "Staged restore file path is outside the allowed backup directory.");
        }

        var translationPreview = ResolveSqlExecutionPath(stagedFilePath, allowedRoots);
        if (translationPreview.IsFailure)
        {
            return Result.Failure<DatabaseBackupHistoryDto>(translationPreview.Error);
        }

        try
        {
            Directory.CreateDirectory(stagingDirectory);

            await using var destinationStream = new FileStream(
                stagedFilePath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true);
            await fileStream.CopyToAsync(destinationStream, cancellationToken);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return Error.Failure(
                "DatabaseBackup.RestoreFailed",
                $"Database restore failed on host staging path '{stagedFilePath}': {ex.Message}");
        }

        return await ExecuteRestoreCoreAsync(
            stagedFilePath,
            safeFileName,
            reason.Trim(),
            allowedRoots,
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

    public async Task<Result<DeleteDatabaseBackupResponse>> DeleteBackupAsync(
        Guid id,
        DeleteDatabaseBackupRequest request,
        DatabaseBackupActorContext actorContext,
        CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Reason))
        {
            return Error.Validation(
                "DatabaseBackup.ReasonRequired",
                "A mandatory deletion reason is required for audit compliance.");
        }

        var trimmedReason = request.Reason.Trim();
        var entity = await dbContext.DatabaseBackupHistory
            .SingleOrDefaultAsync(entry => entry.Id == id, cancellationToken);

        if (entity is null)
        {
            return Error.NotFound(
                "DatabaseBackup.HistoryNotFound",
                $"Backup history entry '{id}' was not found.");
        }

        var allowedRoots = await GetAllowedBackupRootsAsync(cancellationToken);
        var fileDeleted = false;
        var filePathToDelete = entity.FilePath;
        var fileName = entity.FileName;

        dbContext.DatabaseBackupHistory.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        if (request.DeleteFile && !string.IsNullOrWhiteSpace(filePathToDelete))
        {
            fileDeleted = await TryDeleteUnreferencedBackupFileAsync(
                filePathToDelete,
                allowedRoots,
                cancellationToken);
        }

        var auditSnapshot = JsonSerializer.Serialize(new
        {
            DeletedId = id,
            FileName = fileName,
            FilePath = filePathToDelete,
            FileDeleted = fileDeleted,
            Operation = entity.Operation.ToString(),
            Status = entity.Status.ToString(),
        });

        var auditEventId = await RecordBackupAuditAsync(
            actorContext,
            AuditActionCode.BackupDeleted,
            id,
            fileName,
            trimmedReason,
            auditSnapshot,
            cancellationToken);

        return Result.Success(new DeleteDatabaseBackupResponse(
            id,
            fileName,
            fileDeleted,
            auditEventId));
    }

    public async Task<Result<BulkDeleteDatabaseBackupsResponse>> BulkDeleteBackupsAsync(
        BulkDeleteDatabaseBackupsRequest request,
        DatabaseBackupActorContext actorContext,
        CancellationToken cancellationToken)
    {
        if (request is null || request.Ids is null || request.Ids.Count == 0)
        {
            return Error.Validation(
                "DatabaseBackup.IdsRequired",
                "Select at least one backup history record to delete.");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return Error.Validation(
                "DatabaseBackup.ReasonRequired",
                "A mandatory deletion reason is required for audit compliance.");
        }

        var trimmedReason = request.Reason.Trim();
        var distinctIds = request.Ids.Distinct().ToArray();
        var entities = await dbContext.DatabaseBackupHistory
            .Where(entry => distinctIds.Contains(entry.Id))
            .ToListAsync(cancellationToken);

        if (entities.Count == 0)
        {
            return Error.NotFound(
                "DatabaseBackup.HistoryNotFound",
                "None of the selected backup history entries were found.");
        }

        var allowedRoots = await GetAllowedBackupRootsAsync(cancellationToken);
        var candidateFilePaths = entities
            .Select(e => e.FilePath)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            .ToArray();

        var deletedFileNames = entities.Select(e => e.FileName).ToArray();
        dbContext.DatabaseBackupHistory.RemoveRange(entities);
        await dbContext.SaveChangesAsync(cancellationToken);

        var filesDeletedCount = 0;
        if (request.DeleteFiles)
        {
            foreach (var filePath in candidateFilePaths)
            {
                if (await TryDeleteUnreferencedBackupFileAsync(filePath, allowedRoots, cancellationToken))
                {
                    filesDeletedCount++;
                }
            }
        }

        var auditSnapshot = JsonSerializer.Serialize(new
        {
            DeletedIds = entities.Select(e => e.Id).ToArray(),
            DeletedCount = entities.Count,
            FilesDeletedCount = filesDeletedCount,
            FileNames = deletedFileNames,
        });

        var auditEventId = await RecordBackupAuditAsync(
            actorContext,
            AuditActionCode.BackupDeleted,
            entities[0].Id,
            $"{entities.Count} backup record(s)",
            trimmedReason,
            auditSnapshot,
            cancellationToken);

        return Result.Success(new BulkDeleteDatabaseBackupsResponse(
            entities.Count,
            filesDeletedCount,
            auditEventId));
    }

    private async Task<bool> TryDeleteUnreferencedBackupFileAsync(
        string rawFilePath,
        IReadOnlyList<string> allowedRoots,
        CancellationToken cancellationToken)
    {
        var pathValidation = DatabaseBackupPathValidator.ValidateExistingBackupFilePath(rawFilePath, allowedRoots);
        if (pathValidation.IsFailure)
        {
            return false;
        }

        var canonicalPath = pathValidation.Value;
        var pathComparer = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        var remainingPaths = await dbContext.DatabaseBackupHistory
            .AsNoTracking()
            .Select(entry => entry.FilePath)
            .ToListAsync(cancellationToken);

        if (remainingPaths.Any(path => string.Equals(Path.GetFullPath(path), canonicalPath, pathComparer)))
        {
            return false;
        }

        if (!File.Exists(canonicalPath))
        {
            return false;
        }

        File.Delete(canonicalPath);
        return true;
    }

    private async Task<Result<DatabaseBackupHistoryDto>> ExecuteRestoreCoreAsync(
        string canonicalBackupPath,
        string displayFileName,
        string trimmedReason,
        IReadOnlyList<string> allowedRoots,
        DatabaseBackupActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var translationResult = ResolveSqlExecutionPath(canonicalBackupPath, allowedRoots);
        if (translationResult.IsFailure)
        {
            return Result.Failure<DatabaseBackupHistoryDto>(translationResult.Error);
        }

        var (sqlExecutionPath, isContainerMapped) = translationResult.Value;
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
                sqlExecutionPath,
                cancellationToken);

            var timestampUtc = dateTimeProvider.UtcNow;
            var snapshotJson = JsonSerializer.Serialize(new
            {
                Database = dbName,
                Operation = "Restore",
                FileName = displayFileName,
                FilePath = canonicalBackupPath,
                SqlExecutionPath = sqlExecutionPath,
                IsContainerMapped = isContainerMapped,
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
            var formattedError = FormatBackupOrRestoreFailureMessage(
                ex,
                "restore",
                canonicalBackupPath,
                sqlExecutionPath,
                isContainerMapped,
                sqlExecutionStarted: true);
            var errorMessage = Truncate(formattedError, 2000);
            var failureSnapshot = JsonSerializer.Serialize(new
            {
                Database = dbName,
                Operation = "Restore",
                FileName = displayFileName,
                FilePath = canonicalBackupPath,
                SqlExecutionPath = sqlExecutionPath,
                IsContainerMapped = isContainerMapped,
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
                $"Database restore failed: {formattedError}");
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
            if (!string.IsNullOrWhiteSpace(instanceDefaultPath) &&
                !(OperatingSystem.IsWindows() && instanceDefaultPath.TrimStart().StartsWith('/')))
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

    private Result<(string SqlExecutionPath, bool IsContainerMapped)> ResolveSqlExecutionPath(
        string hostFilePath,
        IReadOnlyList<string> allowedRoots)
    {
        var containerBackupDirectory = configuration["DatabaseBackup:ContainerBackupDirectory"]
            ?? configuration["DatabaseBackup:ContainerBackupPath"];

        if (string.IsNullOrWhiteSpace(containerBackupDirectory))
        {
            return Result.Success((hostFilePath, false));
        }

        var configuredHostRoot = configuration["DatabaseBackup:HostBackupDirectory"]
            ?? configuration["DatabaseBackup:BackupDirectory"]
            ?? configuration["DatabaseBackup:DefaultDirectory"];

        var mappedHostRoot = !string.IsNullOrWhiteSpace(configuredHostRoot)
            ? Path.GetFullPath(configuredHostRoot.Trim())
            : allowedRoots[0];

        var translated = DatabaseBackupPathValidator.TranslateHostPathToContainerPath(
            hostFilePath,
            mappedHostRoot,
            containerBackupDirectory);

        return translated.IsFailure
            ? Result.Failure<(string, bool)>(translated.Error)
            : Result.Success((translated.Value, true));
    }

    private static string FormatBackupOrRestoreFailureMessage(
        Exception exception,
        string operationName,
        string hostFilePath,
        string sqlExecutionPath,
        bool isContainerMapped,
        bool sqlExecutionStarted)
    {
        if (!sqlExecutionStarted)
        {
            return $"Host backup path failure at '{hostFilePath}': {exception.Message}";
        }

        var isPermissionOrDeviceError = IsPermissionOrDeviceError(exception);
        if (isContainerMapped)
        {
            return isPermissionOrDeviceError
                ? $"SQL Server container path permission/device failure at '{sqlExecutionPath}' (mapped from host path '{hostFilePath}'): {exception.Message}"
                : $"SQL Server {operationName} failed at container path '{sqlExecutionPath}' (mapped from host path '{hostFilePath}'): {exception.Message}";
        }

        return isPermissionOrDeviceError
            ? $"SQL Server host path permission/device failure at '{hostFilePath}': {exception.Message}"
            : exception.Message;
    }

    private static bool IsPermissionOrDeviceError(Exception exception)
    {
        if (exception is UnauthorizedAccessException)
        {
            return true;
        }

        if (exception is SqlException sqlException &&
            sqlException.Errors.Cast<SqlError>().Any(err => err.Number is 3201 or 3202 or 3013 or 5120))
        {
            return true;
        }

        var message = exception.Message;
        return message.Contains("Operating system error", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("Access is denied", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("Cannot open backup device", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("permission", StringComparison.OrdinalIgnoreCase);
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
