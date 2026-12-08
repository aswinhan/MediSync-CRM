namespace Modules.Submissions.Infrastructure.Abstractions;

public interface ISubmissionsUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
