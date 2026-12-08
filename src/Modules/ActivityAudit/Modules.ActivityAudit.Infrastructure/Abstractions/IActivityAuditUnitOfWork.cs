namespace Modules.ActivityAudit.Infrastructure.Abstractions;

public interface IActivityAuditUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
