using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.ActivityAudit.PublicApi.Contracts;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Primitives;
using Modules.IdentityAccess.Domain.Constants;
using Modules.IdentityAccess.Domain.Entities;
using Modules.IdentityAccess.Features.Abstractions;
using Modules.IdentityAccess.PublicApi.Contracts;

namespace Modules.IdentityAccess.Infrastructure.Services;

public sealed class IdentityAuthWorkflowService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    RoleManager<ApplicationRole> roleManager,
    IPermissionCacheService permissionCacheService,
    IAuditModuleApi auditModuleApi,
    IAntiforgery antiforgery,
    IHttpContextAccessor httpContextAccessor,
    IDateTimeProvider dateTimeProvider) : IIdentityAuthWorkflowService
{
    public async Task<Result<AuthSessionResponse>> LoginWithPasswordAsync(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim();
        var user = await userManager.FindByEmailAsync(normalizedEmail);
        if (user is null || !user.IsActive)
        {
            await RecordAuthAuditAsync(
                actorUserId: user?.Id ?? Guid.Empty,
                actorEmail: normalizedEmail,
                actorRoleSnapshot: "Anonymous",
                action: AuditActionCode.LoginFailed,
                entityId: user?.Id ?? Guid.Empty,
                entityDisplayName: normalizedEmail,
                reason: user is null ? "Account not found." : "Account is inactive.",
                cancellationToken);

            return Error.Unauthorized("Auth.InvalidCredentials", "Invalid work email or password.");
        }

        var passwordCheckResult = await signInManager.CheckPasswordSignInAsync(
            user,
            request.Password,
            lockoutOnFailure: true);

        if (passwordCheckResult.IsLockedOut)
        {
            await RecordAuthAuditAsync(
                actorUserId: user.Id,
                actorEmail: user.Email ?? normalizedEmail,
                actorRoleSnapshot: "LockedAccount",
                action: AuditActionCode.LoginFailed,
                entityId: user.Id,
                entityDisplayName: user.FullName,
                reason: "Account locked after 5 consecutive failed sign-in attempts.",
                cancellationToken);

            return Error.Forbidden(
                "Auth.AccountLocked",
                "Account temporarily locked after repeated failed login attempts.");
        }

        if (!passwordCheckResult.Succeeded)
        {
            await RecordAuthAuditAsync(
                actorUserId: user.Id,
                actorEmail: user.Email ?? normalizedEmail,
                actorRoleSnapshot: "Unauthenticated",
                action: AuditActionCode.LoginFailed,
                entityId: user.Id,
                entityDisplayName: user.FullName,
                reason: "Invalid password credential.",
                cancellationToken);

            return Error.Unauthorized("Auth.InvalidCredentials", "Invalid work email or password.");
        }

        return await CompleteSignInAsync(
            user,
            request.RememberMe,
            AuditActionCode.LoginSucceeded,
            "Database credential sign-in succeeded.",
            cancellationToken);
    }

    public async Task<Result<AuthSessionResponse>> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim();
        var existingUser = await userManager.FindByEmailAsync(normalizedEmail);
        if (existingUser is not null)
        {
            return Error.Conflict(
                "Auth.DuplicateEmail",
                $"An account with work email '{normalizedEmail}' already exists.");
        }

        if (!await roleManager.RoleExistsAsync(DefaultRoleNames.ReadOnlyViewer))
        {
            return Error.Failure(
                "Auth.DefaultRoleUnavailable",
                $"Default registration role '{DefaultRoleNames.ReadOnlyViewer}' is not configured.");
        }

        var newUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = normalizedEmail,
            Email = normalizedEmail,
            EmailConfirmed = true,
            FullName = request.FullName.Trim(),
            IsActive = true,
        };

        var createResult = await userManager.CreateAsync(newUser, request.Password);
        if (!createResult.Succeeded)
        {
            var identityErrors = createResult.Errors
                .Select(identityError => Error.Validation(identityError.Code, identityError.Description))
                .ToArray();

            return Error.Validation(
                "Auth.RegistrationFailed",
                "Unable to register user account due to password or email validation rules.",
                identityErrors);
        }

        var roleAssignResult = await userManager.AddToRoleAsync(newUser, DefaultRoleNames.ReadOnlyViewer);
        if (!roleAssignResult.Succeeded)
        {
            return Error.Failure(
                "Auth.RoleAssignmentFailed",
                "Account created, but ReadOnlyViewer role assignment failed.");
        }

        await permissionCacheService.InvalidateUsersAsync([newUser.Id], cancellationToken);

        return await CompleteSignInAsync(
            newUser,
            rememberMe: false,
            auditAction: AuditActionCode.UserRegistered,
            auditReason: $"Self-registered account assigned default {DefaultRoleNames.ReadOnlyViewer} role.",
            cancellationToken);
    }

    public async Task<Result> LogoutAsync(CancellationToken cancellationToken)
    {
        await signInManager.SignOutAsync();
        return Result.Success();
    }

    public async Task<Result<AuthSessionResponse>> GetCurrentSessionAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive)
        {
            return Error.Unauthorized("Auth.SessionInvalid", "Active user session is invalid or disabled.");
        }

        return Result.Success(await BuildAuthSessionResponseAsync(user, cancellationToken));
    }

    private async Task<Result<AuthSessionResponse>> CompleteSignInAsync(
        ApplicationUser user,
        bool rememberMe,
        AuditActionCode auditAction,
        string auditReason,
        CancellationToken cancellationToken)
    {
        await signInManager.SignInAsync(user, isPersistent: rememberMe);
        user.LastLoginUtc = dateTimeProvider.UtcNow;
        await userManager.UpdateAsync(user);

        var sessionResponse = await BuildAuthSessionResponseAsync(user, cancellationToken);

        await RecordAuthAuditAsync(
            actorUserId: user.Id,
            actorEmail: sessionResponse.Email,
            actorRoleSnapshot: string.Join(", ", sessionResponse.Roles),
            action: auditAction,
            entityId: user.Id,
            entityDisplayName: sessionResponse.FullName,
            reason: auditReason,
            cancellationToken);

        return Result.Success(sessionResponse);
    }

    private async Task<AuthSessionResponse> BuildAuthSessionResponseAsync(
        ApplicationUser user,
        CancellationToken cancellationToken)
    {
        var roles = await userManager.GetRolesAsync(user);
        var permissions = await permissionCacheService.GetUserPermissionsAsync(user.Id, cancellationToken);
        var csrfToken = IssueAntiforgeryToken();

        return new AuthSessionResponse(
            user.Id,
            user.FullName,
            user.Email ?? string.Empty,
            roles.OrderBy(role => role).ToArray(),
            permissions,
            csrfToken);
    }

    private Task RecordAuthAuditAsync(
        Guid actorUserId,
        string actorEmail,
        string actorRoleSnapshot,
        AuditActionCode action,
        Guid entityId,
        string entityDisplayName,
        string reason,
        CancellationToken cancellationToken)
    {
        var httpContext = httpContextAccessor.HttpContext;
        var clientIp = httpContext?.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
        var correlationId = httpContext?.TraceIdentifier ?? Guid.NewGuid().ToString("D");

        return auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                ActorUserId: actorUserId,
                ActorEmail: actorEmail,
                ActorRoleSnapshot: actorRoleSnapshot,
                ClientIp: clientIp,
                CorrelationId: correlationId,
                Category: AuditCategoryCode.SecurityRbac,
                Action: action,
                EntityType: "User",
                EntityId: entityId,
                EntityDisplayName: entityDisplayName,
                Reason: reason),
            cancellationToken);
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
}
