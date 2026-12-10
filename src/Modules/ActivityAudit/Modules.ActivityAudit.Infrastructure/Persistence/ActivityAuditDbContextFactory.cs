using Microsoft.EntityFrameworkCore.Design;

namespace Modules.ActivityAudit.Infrastructure.Persistence;

internal sealed class ActivityAuditDbContextFactory : IDesignTimeDbContextFactory<ActivityAuditDbContext>
{
    public ActivityAuditDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<ActivityAuditDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__MediSyncDb")
            ?? "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;";

        optionsBuilder.UseMediSyncSqlServer(connectionString, ActivityAuditDbContext.SchemaName);

        return new ActivityAuditDbContext(optionsBuilder.Options);
    }
}
