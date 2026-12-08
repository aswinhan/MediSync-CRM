namespace Modules.SalesforceIntegration.Infrastructure.Abstractions;

public interface ISalesforceIntegrationUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
