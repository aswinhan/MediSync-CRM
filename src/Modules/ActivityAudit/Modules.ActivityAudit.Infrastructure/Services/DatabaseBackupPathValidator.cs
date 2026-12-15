using Microsoft.Data.SqlClient;

namespace Modules.ActivityAudit.Infrastructure.Services;

public static class DatabaseBackupPathValidator
{
    public static string ResolveDatabaseName(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return "MediSyncDb";
        }

        try
        {
            var builder = new SqlConnectionStringBuilder(connectionString);
            return string.IsNullOrWhiteSpace(builder.InitialCatalog)
                ? "MediSyncDb"
                : builder.InitialCatalog.Trim();
        }
        catch (ArgumentException)
        {
            return "MediSyncDb";
        }
    }

    public static string QuoteSqlIdentifier(string identifier) =>
        $"[{identifier.Replace("]", "]]", StringComparison.Ordinal)}]";

    public static string BuildConfirmationPhrase(string databaseName) =>
        $"RESTORE {databaseName.Trim().ToUpperInvariant()}";

    public static Result<string> ResolveBackupFileName(
        string? requestedFileName,
        string databaseName,
        DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(requestedFileName))
        {
            var safePrefix = SanitizeDatabaseFilePrefix(databaseName);
            return Result.Success($"{safePrefix}_{utcNow:yyyyMMdd_HHmmss}.bak");
        }

        return ValidateExplicitBackupFileName(requestedFileName);
    }

    public static Result<string> ValidateExplicitBackupFileName(string? rawFileName)
    {
        if (string.IsNullOrWhiteSpace(rawFileName))
        {
            return Error.Validation("DatabaseBackup.InvalidFileName", "Backup file name is required.");
        }

        var trimmed = rawFileName.Trim();
        if (ContainsTraversalSegments(trimmed) ||
            trimmed.Contains('/', StringComparison.Ordinal) ||
            trimmed.Contains('\\', StringComparison.Ordinal))
        {
            return Error.Validation(
                "DatabaseBackup.InvalidFileName",
                "Backup file name must not contain directory separators or traversal segments.");
        }

        if (trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return Error.Validation(
                "DatabaseBackup.InvalidFileName",
                "Backup file name contains invalid characters.");
        }

        if (!trimmed.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) || trimmed.Length <= 4)
        {
            return Error.Validation(
                "DatabaseBackup.InvalidExtension",
                "Backup file name must use the .bak extension.");
        }

        return Result.Success(trimmed);
    }

    public static Result<string> ValidateDirectoryPath(
        string rawDirectoryPath,
        IReadOnlyList<string> allowedRoots)
    {
        if (string.IsNullOrWhiteSpace(rawDirectoryPath))
        {
            return Error.Validation("DatabaseBackup.InvalidPath", "Target backup directory cannot be empty.");
        }

        var trimmed = rawDirectoryPath.Trim();
        if (ContainsTraversalSegments(trimmed))
        {
            return Error.Validation(
                "DatabaseBackup.PathTraversalBlocked",
                "Directory path traversal segments ('..') are not allowed.");
        }

        if (IsDriveOrFilesystemRoot(trimmed))
        {
            return Error.Validation(
                "DatabaseBackup.DriveRootNotAllowed",
                "Drive or filesystem roots cannot be used directly as a backup directory; specify a subfolder under an allowed backup root.");
        }

        string canonicalPath;
        try
        {
            canonicalPath = Path.GetFullPath(trimmed);
        }
        catch (Exception)
        {
            return Error.Validation("DatabaseBackup.InvalidPath", "Target backup directory path is invalid.");
        }

        if (IsDriveOrFilesystemRoot(canonicalPath))
        {
            return Error.Validation(
                "DatabaseBackup.DriveRootNotAllowed",
                "Drive or filesystem roots cannot be used directly as a backup directory; specify a subfolder under an allowed backup root.");
        }

        if (!IsPathWithinAnyRoot(canonicalPath, allowedRoots))
        {
            return Error.Validation(
                "DatabaseBackup.PathOutsideAllowedRoots",
                "Target backup directory must reside within an allowed server backup root.");
        }

        return Result.Success(canonicalPath);
    }

    public static Result<string> ValidateExistingBackupFilePath(
        string rawFilePath,
        IReadOnlyList<string> allowedRoots)
    {
        if (string.IsNullOrWhiteSpace(rawFilePath))
        {
            return Error.Validation("DatabaseBackup.InvalidPath", "Backup file path is required.");
        }

        var trimmed = rawFilePath.Trim();
        if (ContainsTraversalSegments(trimmed))
        {
            return Error.Validation(
                "DatabaseBackup.PathTraversalBlocked",
                "File path traversal segments ('..') are not allowed.");
        }

        if (!trimmed.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Validation(
                "DatabaseBackup.InvalidExtension",
                "Backup file path must end with the .bak extension.");
        }

        string canonicalPath;
        try
        {
            canonicalPath = Path.GetFullPath(trimmed);
        }
        catch (Exception)
        {
            return Error.Validation("DatabaseBackup.InvalidPath", "Backup file path is invalid.");
        }

        if (!IsPathWithinAnyRoot(canonicalPath, allowedRoots))
        {
            return Error.Validation(
                "DatabaseBackup.PathOutsideAllowedRoots",
                "Backup file path must reside within an allowed server backup root.");
        }

        return Result.Success(canonicalPath);
    }

    public static bool IsDriveOrFilesystemRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return true;
        }

        var rawTrimmed = path.Trim();
        var rawWithoutTrailing = rawTrimmed.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (rawWithoutTrailing.Length == 0 ||
            (rawWithoutTrailing.Length == 2 && char.IsLetter(rawWithoutTrailing[0]) && rawWithoutTrailing[1] == ':'))
        {
            return true;
        }

        try
        {
            var fullPath = Path.GetFullPath(rawTrimmed);
            var trimmed = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (trimmed.Length == 0)
            {
                return true;
            }

            var root = Path.GetPathRoot(trimmed);
            if (string.IsNullOrEmpty(root))
            {
                return false;
            }

            var trimmedRoot = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return string.Equals(
                trimmed,
                trimmedRoot,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static bool ContainsTraversalSegments(string path) =>
        path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => string.Equals(segment.Trim(), "..", StringComparison.Ordinal));

    public static bool IsPathWithinAnyRoot(string candidatePath, IReadOnlyList<string> allowedRoots)
    {
        if (IsDriveOrFilesystemRoot(candidatePath))
        {
            return false;
        }

        var normalizedCandidate = Path.GetFullPath(candidatePath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        foreach (var root in allowedRoots)
        {
            if (string.IsNullOrWhiteSpace(root) || IsDriveOrFilesystemRoot(root))
            {
                continue;
            }

            var normalizedRoot = Path.GetFullPath(root)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            if (normalizedCandidate.StartsWith(normalizedRoot, comparison))
            {
                return true;
            }
        }

        return false;
    }

    public static Result<string> TranslateHostPathToContainerPath(
        string hostFilePath,
        string mappedHostRoot,
        string containerMountDirectory)
    {
        if (string.IsNullOrWhiteSpace(hostFilePath))
        {
            return Error.Validation("DatabaseBackup.InvalidPath", "Host backup file path is required.");
        }

        if (string.IsNullOrWhiteSpace(mappedHostRoot))
        {
            return Error.Validation("DatabaseBackup.InvalidPath", "Mapped host backup directory is required.");
        }

        if (string.IsNullOrWhiteSpace(containerMountDirectory))
        {
            return Error.Validation("DatabaseBackup.InvalidContainerPath", "SQL Server container backup mount path is required.");
        }

        var normalizedContainerRoot = containerMountDirectory.Trim().Replace('\\', '/');
        if (normalizedContainerRoot.Length > 1)
        {
            normalizedContainerRoot = normalizedContainerRoot.TrimEnd('/');
        }

        if (!normalizedContainerRoot.StartsWith('/'))
        {
            return Error.Validation(
                "DatabaseBackup.InvalidContainerPath",
                $"SQL Server container backup mount path '{containerMountDirectory}' must be an absolute Linux/container path starting with '/'.");
        }

        var canonicalHostFile = Path.GetFullPath(hostFilePath.Trim());
        var canonicalHostRoot = Path.GetFullPath(mappedHostRoot.Trim());

        if (!IsPathWithinAnyRoot(canonicalHostFile, [canonicalHostRoot]))
        {
            return Error.Validation(
                "DatabaseBackup.HostPathNotMountedInContainer",
                $"Host path '{canonicalHostFile}' is outside the SQL Server container-mounted backup directory '{canonicalHostRoot}' (mounted at '{normalizedContainerRoot}'). Select a path under '{canonicalHostRoot}'.");
        }

        var relativePath = Path.GetRelativePath(canonicalHostRoot, canonicalHostFile);
        var posixRelative = relativePath.Replace('\\', '/').TrimStart('/');
        if (string.IsNullOrWhiteSpace(posixRelative) ||
            string.Equals(posixRelative, ".", StringComparison.Ordinal) ||
            ContainsTraversalSegments(posixRelative))
        {
            return Error.Validation(
                "DatabaseBackup.InvalidPath",
                "Resolved backup file path cannot target the container backup root directory directly.");
        }

        var translatedPath = normalizedContainerRoot == "/"
            ? $"/{posixRelative}"
            : $"{normalizedContainerRoot}/{posixRelative}";

        return Result.Success(translatedPath);
    }

    private static string SanitizeDatabaseFilePrefix(string databaseName)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var cleaned = new string(databaseName
            .Trim()
            .Select(ch => invalidChars.Contains(ch) ? '_' : ch)
            .ToArray());

        return string.IsNullOrWhiteSpace(cleaned) ? "MediSyncDb" : cleaned;
    }
}
