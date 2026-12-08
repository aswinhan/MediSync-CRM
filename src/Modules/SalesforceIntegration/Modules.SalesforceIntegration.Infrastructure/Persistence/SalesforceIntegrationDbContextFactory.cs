using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Modules.Common.Infrastructure.Persistence;

namespace Modules.SalesforceIntegration.Infrastructure.Persistence;

internal sealed class SalesforceIntegrationDbContextFactory
    : IDesignTimeDbContextFactory<SalesforceIntegrationDbContext>
{
    public SalesforceIntegrationDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<SalesforceIntegrationDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__MediSyncDb")
            ?? "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;";

        optionsBuilder.UseMediSyncSqlServer(connectionString, SalesforceIntegrationDbContext.SchemaName);

        return new SalesforceIntegrationDbContext(optionsBuilder.Options);
    }
}
