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
    Task<Result<LoginResponse>> LoginWithPasswordAsync(
        LoginRequest request,
        CancellationToken cancellationToken);

    Task<Result<LoginResponse>> VerifyMfaChallengeAsync(
        MfaVerifyRequest request,
        CancellationToken cancellationToken);

    Task<Result<MfaSetupResponse>> BeginMfaEnrollmentAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<Result> ConfirmMfaEnrollmentAsync(
        Guid userId,
        MfaConfirmRequest request,
        CancellationToken cancellationToken);

    Task<Result<PasskeyOptionsResponse>> CreatePasskeyRequestOptionsAsync(
        PasskeyOptionsRequest request,
        CancellationToken cancellationToken);

    Task<Result<LoginResponse>> VerifyPasskeyAssertionAsync(
        PasskeyVerifyRequest request,
        CancellationToken cancellationToken);

    Task<Result> LogoutAsync(
        CancellationToken cancellationToken);

    Task<Result<CurrentSessionResponse>> GetCurrentSessionAsync(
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

    Task<Result<IReadOnlyCollection<UserSummaryResponse>>> GetUsersAsync(
        CancellationToken cancellationToken);

    Task<Result<UserSummaryResponse>> CreateUserAsync(
        CreateRbacUserRequest request,
        CancellationToken cancellationToken);

    Task<Result<UserSummaryResponse>> UpdateUserStatusAsync(
        Guid userId,
        UpdateUserStatusRequest request,
        CancellationToken cancellationToken);
}
