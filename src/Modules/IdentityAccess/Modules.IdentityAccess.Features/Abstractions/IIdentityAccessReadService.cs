namespace Modules.IdentityAccess.Features.Abstractions;

public interface IIdentityAccessReadService
{
    Task<Result<IdentityAccessModuleStatusResponse>> ReadModuleStatusAsync(CancellationToken cancellationToken);
}
