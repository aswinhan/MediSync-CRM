namespace Modules.Organization.Infrastructure.Abstractions;

public interface IOrganizationUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
