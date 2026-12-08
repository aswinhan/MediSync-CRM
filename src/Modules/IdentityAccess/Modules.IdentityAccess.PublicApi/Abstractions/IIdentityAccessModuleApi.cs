using Modules.Common.Domain.Primitives;
using Modules.IdentityAccess.PublicApi.Contracts;

namespace Modules.IdentityAccess.PublicApi.Abstractions;

public interface IIdentityAccessModuleApi
{
    Task<Result<IdentityAccessModuleStatusResponse>> GetStatusAsync(CancellationToken cancellationToken);
}
