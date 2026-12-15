using System.Data;
using Microsoft.Data.SqlClient;

namespace Modules.ActivityAudit.Infrastructure.Services;

public sealed class SqlDatabaseBackupExecutor : ISqlDatabaseBackupExecutor
{
    public async Task<string?> TryGetInstanceDefaultBackupPathAsync(
        string connectionString,
        CancellationToken cancellationToken)
    {
        try
        {
            var builder = new SqlConnectionStringBuilder(connectionString)
            {
                ConnectTimeout = 5,
            };

            await using var connection = new SqlConnection(builder.ConnectionString);
            await connection.OpenAsync(cancellationToken);

            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(512));";
            command.CommandTimeout = 5;

            var scalar = await command.ExecuteScalarAsync(cancellationToken);
            var rawPath = scalar as string;
            return string.IsNullOrWhiteSpace(rawPath) ? null : rawPath.Trim();
        }
        catch
        {
            return null;
        }
    }

    public async Task ExecuteBackupAsync(
        string connectionString,
        string quotedDatabaseName,
        string diskPath,
        bool useCompression,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = useCompression
            ? $"BACKUP DATABASE {quotedDatabaseName} TO DISK = @diskPath WITH FORMAT, INIT, COMPRESSION;"
            : $"BACKUP DATABASE {quotedDatabaseName} TO DISK = @diskPath WITH FORMAT, INIT;";
        command.CommandTimeout = 0;
        command.Parameters.Add(new SqlParameter("@diskPath", SqlDbType.NVarChar, 1024)
        {
            Value = diskPath,
        });

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task ExecuteRestoreAsync(
        string masterConnectionString,
        string quotedDatabaseName,
        string diskPath,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(masterConnectionString);
        await connection.OpenAsync(cancellationToken);

        try
        {
            await using (var singleUserCommand = connection.CreateCommand())
            {
                singleUserCommand.CommandText =
                    $"ALTER DATABASE {quotedDatabaseName} SET SINGLE_USER WITH ROLLBACK IMMEDIATE;";
                singleUserCommand.CommandTimeout = 120;
                await singleUserCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            await using (var restoreCommand = connection.CreateCommand())
            {
                restoreCommand.CommandText =
                    $"RESTORE DATABASE {quotedDatabaseName} FROM DISK = @diskPath WITH REPLACE;";
                restoreCommand.CommandTimeout = 0;
                restoreCommand.Parameters.Add(new SqlParameter("@diskPath", SqlDbType.NVarChar, 1024)
                {
                    Value = diskPath,
                });

                await restoreCommand.ExecuteNonQueryAsync(cancellationToken);
            }
        }
        finally
        {
            await EnsureMultiUserAsync(connection, masterConnectionString, quotedDatabaseName);
            SqlConnection.ClearAllPools();
        }
    }

    private static async Task EnsureMultiUserAsync(
        SqlConnection existingConnection,
        string masterConnectionString,
        string quotedDatabaseName)
    {
        if (existingConnection.State == ConnectionState.Open)
        {
            try
            {
                await using var multiUserCommand = existingConnection.CreateCommand();
                multiUserCommand.CommandText = $"ALTER DATABASE {quotedDatabaseName} SET MULTI_USER;";
                multiUserCommand.CommandTimeout = 120;
                await multiUserCommand.ExecuteNonQueryAsync(CancellationToken.None);
                return;
            }
            catch
            {
                // Fall back to opening a clean master connection if the previous connection was broken.
            }
        }

        await using var fallbackConnection = new SqlConnection(masterConnectionString);
        await fallbackConnection.OpenAsync(CancellationToken.None);
        await using var fallbackCommand = fallbackConnection.CreateCommand();
        fallbackCommand.CommandText = $"ALTER DATABASE {quotedDatabaseName} SET MULTI_USER;";
        fallbackCommand.CommandTimeout = 120;
        await fallbackCommand.ExecuteNonQueryAsync(CancellationToken.None);
    }
}
