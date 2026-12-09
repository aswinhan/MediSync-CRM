using MediSync.Host.Seeding;
using Microsoft.EntityFrameworkCore;
using Modules.ActivityAudit.Infrastructure.Persistence;
using Modules.Documents.Infrastructure.Persistence;
using Modules.IdentityAccess.Infrastructure.Persistence;
using Modules.IdentityAccess.Infrastructure.Seeding;
using Modules.Organization.Infrastructure.Persistence;
using Modules.Practitioner.Infrastructure.Persistence;
using Modules.SalesforceIntegration.Infrastructure.Persistence;
using Modules.Submissions.Infrastructure.Persistence;

namespace MediSync.Host.Extensions;

public static class DatabaseInitializationExtensions
{
    public static async Task InitializeDatabasesAsync(
        this WebApplication app,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(app);

        await using var scope = app.Services.CreateAsyncScope();
        var serviceProvider = scope.ServiceProvider;

        DbContext[] contextsInDependencyOrder =
        [
            serviceProvider.GetRequiredService<IdentityAccessDbContext>(),
            serviceProvider.GetRequiredService<ActivityAuditDbContext>(),
            serviceProvider.GetRequiredService<DocumentsDbContext>(),
            serviceProvider.GetRequiredService<PractitionerDbContext>(),
            serviceProvider.GetRequiredService<OrganizationDbContext>(),
            serviceProvider.GetRequiredService<SalesforceIntegrationDbContext>(),
            serviceProvider.GetRequiredService<SubmissionsDbContext>(),
        ];

        foreach (var dbContext in contextsInDependencyOrder)
        {
            if (!dbContext.Database.IsRelational())
            {
                continue;
            }

            app.Logger.LogInformation(
                "Applying EF Core migrations for {DbContextName}...",
                dbContext.GetType().Name);

            await dbContext.Database.MigrateAsync(cancellationToken);
        }

        var identitySeeder = serviceProvider.GetRequiredService<IdentityAccessSeeder>();
        await identitySeeder.SeedAsync(cancellationToken);

        if (app.Environment.IsDevelopment())
        {
            await DevelopmentDataSeeder.SeedAsync(serviceProvider, app.Logger, cancellationToken);
        }
    }
}
