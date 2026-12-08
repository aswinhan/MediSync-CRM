using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Modules.Common.Infrastructure.Persistence;

namespace Modules.Practitioner.Infrastructure.Persistence;

internal sealed class PractitionerDbContextFactory : IDesignTimeDbContextFactory<PractitionerDbContext>
{
    public PractitionerDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<PractitionerDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__MediSyncDb")
            ?? "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;";

        optionsBuilder.UseMediSyncSqlServer(connectionString, PractitionerDbContext.SchemaName);

        return new PractitionerDbContext(optionsBuilder.Options);
    }
}
