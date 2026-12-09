namespace Modules.IdentityAccess.PublicApi.Contracts;

public sealed record UserSummaryDto(
    Guid UserId,
    string Email,
    string FullName,
    bool IsActive,
    DateTime? LastLoginUtc,
    IReadOnlyCollection<string> Roles,
    IReadOnlyCollection<string> Permissions);

public sealed record LoginRequest(
    string Email,
    string Password,
    bool RememberMe = false);

public sealed record RegisterRequest(
    string FullName,
    string Email,
    string Password,
    string ConfirmPassword);

public sealed record AuthSessionResponse(
    Guid UserId,
    string FullName,
    string Email,
    IReadOnlyCollection<string> Roles,
    IReadOnlyCollection<string> Permissions,
    string CsrfToken);

public sealed record RoleSummaryResponse(
    Guid RoleId,
    string Name,
    string Description,
    bool IsSystemRole,
    IReadOnlyCollection<string> Permissions,
    int AssignedUserCount);

public sealed record UpdateRolePermissionsRequest(
    IReadOnlyCollection<string> PermissionCodes);

public sealed record CreateRbacUserRequest(
    string Email,
    string FullName,
    string RoleName,
    string TemporaryPassword);

public sealed record UpdateUserRoleRequest(
    string RoleName);

public sealed record UpdateUserStatusRequest(
    bool IsActive);

public sealed record RbacUsersQuery(
    string? Search = null,
    string? Role = null,
    string? Status = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 25);
