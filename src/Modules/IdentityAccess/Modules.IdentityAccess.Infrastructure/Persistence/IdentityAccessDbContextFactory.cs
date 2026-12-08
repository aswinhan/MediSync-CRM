using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Modules.Common.Infrastructure.Persistence;

namespace Modules.IdentityAccess.Infrastructure.Persistence;

internal sealed class IdentityAccessDbContextFactory : IDesignTimeDbContextFactory<IdentityAccessDbContext>
{
    public IdentityAccessDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<IdentityAccessDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__MediSyncDb")
            ?? "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;";

        optionsBuilder.UseMediSyncSqlServer(connectionString, IdentityAccessDbContext.SchemaName);

        return new IdentityAccessDbContext(optionsBuilder.Options);
    }
}
