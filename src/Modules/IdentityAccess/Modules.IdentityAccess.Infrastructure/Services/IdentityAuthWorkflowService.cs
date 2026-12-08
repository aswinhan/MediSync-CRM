using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Distributed;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Primitives;
using Modules.IdentityAccess.Domain.Entities;
using Modules.IdentityAccess.Features.Abstractions;
using Modules.IdentityAccess.PublicApi.Contracts;

namespace Modules.IdentityAccess.Infrastructure.Services;

internal sealed class IdentityAuthWorkflowService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IPermissionCacheService permissionCacheService,
    IDistributedCache distributedCache,
    IAntiforgery antiforgery,
    IHttpContextAccessor httpContextAccessor,
    IDateTimeProvider dateTimeProvider) : IIdentityAuthWorkflowService
{
    private const string MfaChallengeKeyPrefix = "auth:mfa-challenge:";
    private static readonly TimeSpan MfaChallengeLifetime = TimeSpan.FromMinutes(5);

    public async Task<Result<LoginResponse>> LoginWithPasswordAsync(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim();
        var user = await userManager.FindByEmailAsync(normalizedEmail);
        if (user is null || !user.IsActive)
        {
            return Error.Unauthorized("Auth.InvalidCredentials", "Invalid work email or password.");
        }

        var passwordCheckResult = await signInManager.CheckPasswordSignInAsync(
            user,
            request.Password,
            lockoutOnFailure: true);

        if (passwordCheckResult.IsLockedOut)
        {
            return Error.Forbidden(
                "Auth.AccountLocked",
                "Account temporarily locked after repeated failed login attempts.");
        }

        if (!passwordCheckResult.Succeeded)
        {
            return Error.Unauthorized("Auth.InvalidCredentials", "Invalid work email or password.");
        }

        var requiresMfa = user.MfaEnabled || await userManager.GetTwoFactorEnabledAsync(user);
        if (requiresMfa)
        {
            var challengeToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            var challengePayload = JsonSerializer.Serialize(new MfaChallengeState(user.Id, request.RememberDevice));
            await distributedCache.SetStringAsync(
                $"{MfaChallengeKeyPrefix}{challengeToken}",
                challengePayload,
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = MfaChallengeLifetime },
                cancellationToken);

            return Result.Success(new LoginResponse(
                Succeeded: false,
                MfaRequired: true,
                MfaChallengeToken: challengeToken,
                User: null,
                AntiforgeryToken: null));
        }

        return await CompleteSignInAsync(user, request.RememberDevice, cancellationToken);
    }

    public async Task<Result<LoginResponse>> VerifyMfaChallengeAsync(
        MfaVerifyRequest request,
        CancellationToken cancellationToken)
    {
        var challengeKey = $"{MfaChallengeKeyPrefix}{request.ChallengeToken.Trim()}";
        var serializedChallenge = await distributedCache.GetStringAsync(challengeKey, cancellationToken);
        if (string.IsNullOrWhiteSpace(serializedChallenge))
        {
            return Error.Unauthorized(
                "Auth.MfaChallengeExpired",
                "The MFA challenge token is invalid or has expired.");
        }

        var challengeState = JsonSerializer.Deserialize<MfaChallengeState>(serializedChallenge);
        if (challengeState is null)
        {
            return Error.Unauthorized("Auth.MfaChallengeInvalid", "Unable to decode MFA challenge state.");
        }

        var user = await userManager.FindByIdAsync(challengeState.UserId.ToString());
        if (user is null || !user.IsActive)
        {
            return Error.Unauthorized("Auth.UserUnavailable", "User account is unavailable.");
        }

        var sanitizedCode = request.Code.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal);

        var tokenValid = await userManager.VerifyTwoFactorTokenAsync(
            user,
            userManager.Options.Tokens.AuthenticatorTokenProvider,
            sanitizedCode);

        if (!tokenValid)
        {
            return Error.Unauthorized("Auth.InvalidMfaCode", "The 6-digit verification code is invalid.");
        }

        await distributedCache.RemoveAsync(challengeKey, cancellationToken);

        return await CompleteSignInAsync(user, challengeState.RememberDevice, cancellationToken);
    }

    public async Task<Result<MfaSetupResponse>> BeginMfaEnrollmentAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive)
        {
            return Result.Failure<MfaSetupResponse>(
                Error.NotFound("Auth.UserNotFound", "Authenticated user record was not found."));
        }

        var unformattedKey = await userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrWhiteSpace(unformattedKey))
        {
            await userManager.ResetAuthenticatorKeyAsync(user);
            unformattedKey = await userManager.GetAuthenticatorKeyAsync(user);
        }

        var sharedKey = unformattedKey ?? string.Empty;
        var encodedIssuer = UrlEncoder.Default.Encode("MediSync CRM");
        var encodedAccount = UrlEncoder.Default.Encode(user.Email ?? user.UserName ?? "medisync-user");
        var authenticatorUri =
            $"otpauth://totp/{encodedIssuer}:{encodedAccount}?secret={sharedKey}&issuer={encodedIssuer}&digits=6";

        return Result.Success(new MfaSetupResponse(sharedKey, authenticatorUri));
    }

    public async Task<Result> ConfirmMfaEnrollmentAsync(
        Guid userId,
        MfaConfirmRequest request,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive)
        {
            return Result.Failure(Error.NotFound("Auth.UserNotFound", "Authenticated user record was not found."));
        }

        var sanitizedCode = request.Code.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal);

        var isCodeValid = await userManager.VerifyTwoFactorTokenAsync(
            user,
            userManager.Options.Tokens.AuthenticatorTokenProvider,
            sanitizedCode);

        if (!isCodeValid)
        {
            return Result.Failure(Error.Validation("Auth.InvalidTotpCode", "Provided authenticator verification code is invalid."));
        }

        await userManager.SetTwoFactorEnabledAsync(user, true);
        user.MfaEnabled = true;
        await userManager.UpdateAsync(user);

        return Result.Success();
    }

    public async Task<Result<PasskeyOptionsResponse>> CreatePasskeyRequestOptionsAsync(
        PasskeyOptionsRequest request,
        CancellationToken cancellationToken)
    {
        ApplicationUser? targetUser = null;
        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            targetUser = await userManager.FindByEmailAsync(request.Email.Trim());
        }

        var optionsJson = await signInManager.MakePasskeyRequestOptionsAsync(targetUser);
        return Result.Success(new PasskeyOptionsResponse(optionsJson));
    }

    public async Task<Result<LoginResponse>> VerifyPasskeyAssertionAsync(
        PasskeyVerifyRequest request,
        CancellationToken cancellationToken)
    {
        var passkeyResult = await signInManager.PasskeySignInAsync(request.CredentialJson);
        if (passkeyResult.IsLockedOut)
        {
            return Error.Forbidden("Auth.AccountLocked", "Account is currently locked out.");
        }

        if (!passkeyResult.Succeeded)
        {
            return Error.Unauthorized("Auth.InvalidPasskey", "Passkey assertion could not be verified.");
        }

        var principal = httpContextAccessor.HttpContext?.User;
        var userIdClaim = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdClaim, out var authenticatedUserId))
        {
            return Error.Unauthorized("Auth.SessionMissing", "Passkey verified, but session user claim was missing.");
        }

        var user = await userManager.FindByIdAsync(authenticatedUserId.ToString());
        if (user is null || !user.IsActive)
        {
            await signInManager.SignOutAsync();
            return Error.Forbidden("Auth.UserInactive", "User account is inactive.");
        }

        user.LastLoginUtc = dateTimeProvider.UtcNow;
        await userManager.UpdateAsync(user);

        var summary = await BuildUserSummaryAsync(user, cancellationToken);
        var antiforgeryToken = IssueAntiforgeryToken();

        return Result.Success(new LoginResponse(
            Succeeded: true,
            MfaRequired: false,
            MfaChallengeToken: null,
            User: summary,
            AntiforgeryToken: antiforgeryToken));
    }

    public async Task<Result> LogoutAsync(CancellationToken cancellationToken)
    {
        await signInManager.SignOutAsync();
        return Result.Success();
    }

    public async Task<Result<CurrentSessionResponse>> GetCurrentSessionAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive)
        {
            return Error.Unauthorized("Auth.SessionInvalid", "Active user session is invalid or disabled.");
        }

        var summary = await BuildUserSummaryAsync(user, cancellationToken);
        var antiforgeryToken = IssueAntiforgeryToken();

        return Result.Success(new CurrentSessionResponse(summary, antiforgeryToken));
    }

    private async Task<Result<LoginResponse>> CompleteSignInAsync(
        ApplicationUser user,
        bool rememberDevice,
        CancellationToken cancellationToken)
    {
        await signInManager.SignInAsync(user, isPersistent: rememberDevice);
        user.LastLoginUtc = dateTimeProvider.UtcNow;
        await userManager.UpdateAsync(user);

        var summary = await BuildUserSummaryAsync(user, cancellationToken);
        var antiforgeryToken = IssueAntiforgeryToken();

        return Result.Success(new LoginResponse(
            Succeeded: true,
            MfaRequired: false,
            MfaChallengeToken: null,
            User: summary,
            AntiforgeryToken: antiforgeryToken));
    }

    private async Task<UserSummaryResponse> BuildUserSummaryAsync(
        ApplicationUser user,
        CancellationToken cancellationToken)
    {
        var roles = await userManager.GetRolesAsync(user);
        var permissions = await permissionCacheService.GetUserPermissionsAsync(user.Id, cancellationToken);

        return new UserSummaryResponse(
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            user.IsActive,
            user.MfaEnabled,
            user.LastLoginUtc,
            roles.ToArray(),
            permissions);
    }

    private string IssueAntiforgeryToken()
    {
        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext is null)
        {
            return string.Empty;
        }

        var tokenSet = antiforgery.GetAndStoreTokens(httpContext);
        return tokenSet.RequestToken ?? string.Empty;
    }

    private sealed record MfaChallengeState(Guid UserId, bool RememberDevice);
}
