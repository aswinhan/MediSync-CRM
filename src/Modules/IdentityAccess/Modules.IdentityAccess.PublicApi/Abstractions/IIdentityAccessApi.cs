using Modules.Common.Domain.Primitives;
using Modules.IdentityAccess.PublicApi.Contracts;

namespace Modules.IdentityAccess.PublicApi.Abstractions;

public interface IIdentityAccessApi
{
    Task<Result<IReadOnlyCollection<string>>> GetCurrentUserPermissionsAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<Result<UserSummaryResponse>> GetUserSummaryAsync(
        Guid userId,
        CancellationToken cancellationToken);
}
