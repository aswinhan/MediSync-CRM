namespace Modules.Documents.Infrastructure.Abstractions;

public interface IDocumentsUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
