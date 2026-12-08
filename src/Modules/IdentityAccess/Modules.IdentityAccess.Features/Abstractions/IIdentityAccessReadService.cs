using Modules.Common.Domain.Primitives;
using Modules.IdentityAccess.PublicApi.Contracts;

namespace Modules.IdentityAccess.Features.Abstractions;

public interface IIdentityAccessReadService
{
    Task<Result<IdentityAccessModuleStatusResponse>> ReadModuleStatusAsync(CancellationToken cancellationToken);
}
