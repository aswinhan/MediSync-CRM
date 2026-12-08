namespace Modules.IdentityAccess.Infrastructure.Abstractions;

public interface IIdentityAccessUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
