namespace Modules.IdentityAccess.PublicApi.Contracts;

public sealed record UserSummaryResponse(
    Guid UserId,
    string Email,
    string FullName,
    bool IsActive,
    bool MfaEnabled,
    DateTime? LastLoginUtc,
    IReadOnlyCollection<string> Roles,
    IReadOnlyCollection<string> Permissions);

public sealed record LoginRequest(
    string Email,
    string Password,
    bool RememberDevice = false);

public sealed record LoginResponse(
    bool Succeeded,
    bool MfaRequired,
    string? MfaChallengeToken,
    UserSummaryResponse? User,
    string? AntiforgeryToken);

public sealed record MfaVerifyRequest(
    string ChallengeToken,
    string Code);

public sealed record MfaSetupResponse(
    string SharedKey,
    string AuthenticatorUri);

public sealed record MfaConfirmRequest(
    string Code);

public sealed record PasskeyOptionsRequest(
    string? Email);

public sealed record PasskeyOptionsResponse(
    string OptionsJson);

public sealed record PasskeyVerifyRequest(
    string CredentialJson);

public sealed record CurrentSessionResponse(
    UserSummaryResponse User,
    string AntiforgeryToken);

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

public sealed record UpdateUserStatusRequest(
    bool IsActive);
