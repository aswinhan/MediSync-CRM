namespace Modules.IdentityAccess.PublicApi.Abstractions;

public interface IIdentityAccessModuleApi
{
    Task<Result<IdentityAccessModuleStatusResponse>> GetStatusAsync(CancellationToken cancellationToken);
}
