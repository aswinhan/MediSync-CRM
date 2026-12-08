using Microsoft.EntityFrameworkCore;

namespace Modules.Common.Infrastructure.Persistence;

public static class SqlServerDbContextOptionsExtensions
{
    private const int SqlServer2025CompatibilityLevel = 170;
    private const string DefaultMigrationsHistoryTableName = "__EFMigrationsHistory";

    public static DbContextOptionsBuilder UseMediSyncSqlServer(
        this DbContextOptionsBuilder optionsBuilder,
        string connectionString,
        string schemaName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(schemaName);

        return optionsBuilder.UseSqlServer(connectionString, sqlOptions =>
        {
            // Required for SQL Server 2025 native binary JSON column support.
            sqlOptions.UseCompatibilityLevel(SqlServer2025CompatibilityLevel);
            sqlOptions.MigrationsHistoryTable(DefaultMigrationsHistoryTableName, schemaName);
            sqlOptions.EnableRetryOnFailure(maxRetryCount: 3);
        });
    }
}
