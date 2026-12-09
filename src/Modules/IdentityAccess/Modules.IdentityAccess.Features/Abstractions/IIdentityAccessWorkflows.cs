using Modules.Common.Domain.Primitives;
using Modules.IdentityAccess.PublicApi.Contracts;

namespace Modules.IdentityAccess.Features.Abstractions;

public interface IPermissionCacheService
{
    Task<IReadOnlyCollection<string>> GetUserPermissionsAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task InvalidateUsersAsync(
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken);
}

public interface IIdentityAuthWorkflowService
{
    Task<Result<AuthSessionResponse>> LoginWithPasswordAsync(
        LoginRequest request,
        CancellationToken cancellationToken);

    Task<Result<AuthSessionResponse>> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken);

    Task<Result> LogoutAsync(
        CancellationToken cancellationToken);

    Task<Result<AuthSessionResponse>> GetCurrentSessionAsync(
        Guid userId,
        CancellationToken cancellationToken);
}

public interface IRbacManagementService
{
    Task<Result<IReadOnlyCollection<RoleSummaryResponse>>> GetRolesAsync(
        CancellationToken cancellationToken);

    Task<Result<RoleSummaryResponse>> UpdateRolePermissionsAsync(
        Guid roleId,
        UpdateRolePermissionsRequest request,
        string actorEmail,
        CancellationToken cancellationToken);

    Task<Result<PagedResult<UserSummaryDto>>> GetUsersAsync(
        RbacUsersQuery query,
        CancellationToken cancellationToken);

    Task<Result<UserSummaryDto>> CreateUserAsync(
        CreateRbacUserRequest request,
        Guid actorUserId,
        string actorEmail,
        CancellationToken cancellationToken);

    Task<Result<UserSummaryDto>> UpdateUserRoleAsync(
        Guid userId,
        UpdateUserRoleRequest request,
        Guid actorUserId,
        string actorEmail,
        CancellationToken cancellationToken);

    Task<Result<UserSummaryDto>> UpdateUserStatusAsync(
        Guid userId,
        UpdateUserStatusRequest request,
        Guid actorUserId,
        string actorEmail,
        CancellationToken cancellationToken);
}
