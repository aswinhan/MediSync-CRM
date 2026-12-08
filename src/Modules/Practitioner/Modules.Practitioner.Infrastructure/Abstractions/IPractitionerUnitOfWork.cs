namespace Modules.Practitioner.Infrastructure.Abstractions;

public interface IPractitionerUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
