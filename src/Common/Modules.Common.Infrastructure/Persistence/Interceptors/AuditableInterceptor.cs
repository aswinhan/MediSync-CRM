using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Abstractions;
using Modules.Common.Infrastructure.Abstractions;

namespace Modules.Common.Infrastructure.Persistence.Interceptors;

public sealed class AuditableInterceptor(
    IDateTimeProvider dateTimeProvider,
    ICurrentActorAccessor? currentActorAccessor = null) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyAuditMetadata(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ApplyAuditMetadata(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    private void ApplyAuditMetadata(DbContext? dbContext)
    {
        if (dbContext is null)
        {
            return;
        }

        var utcNow = dateTimeProvider.UtcNow;
        var actorIdentifier = currentActorAccessor?.ActorIdentifier ?? "system";

        foreach (var entityEntry in dbContext.ChangeTracker.Entries<IAuditableEntity>())
        {
            if (entityEntry.State == EntityState.Added)
            {
                entityEntry.Entity.SetCreatedAudit(utcNow, actorIdentifier);
            }
            else if (entityEntry.State == EntityState.Modified)
            {
                entityEntry.Entity.SetUpdatedAudit(utcNow, actorIdentifier);
            }
        }
    }
}
