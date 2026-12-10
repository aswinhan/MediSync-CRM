namespace Modules.IdentityAccess.PublicApi.Abstractions;

public interface IIdentityAccessApi
{
    Task<Result<IReadOnlyCollection<string>>> GetCurrentUserPermissionsAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<Result<UserSummaryDto>> GetUserSummaryAsync(
        Guid userId,
        CancellationToken cancellationToken);
}
