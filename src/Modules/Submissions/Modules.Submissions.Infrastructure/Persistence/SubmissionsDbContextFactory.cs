using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Modules.Common.Infrastructure.Persistence;

namespace Modules.Submissions.Infrastructure.Persistence;

internal sealed class SubmissionsDbContextFactory : IDesignTimeDbContextFactory<SubmissionsDbContext>
{
    public SubmissionsDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<SubmissionsDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__MediSyncDb")
            ?? "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;";

        optionsBuilder.UseMediSyncSqlServer(connectionString, SubmissionsDbContext.SchemaName);

        return new SubmissionsDbContext(optionsBuilder.Options);
    }
}
