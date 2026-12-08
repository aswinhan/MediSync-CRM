using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Modules.IdentityAccess.Domain.Constants;
using Modules.IdentityAccess.Features.Abstractions;

namespace Modules.IdentityAccess.Infrastructure.Authorization;

public sealed class PermissionRequirement(string permissionCode) : IAuthorizationRequirement
{
    public string PermissionCode { get; } = permissionCode;
}

public sealed class PermissionPolicyProvider(
    IOptions<AuthorizationOptions> authorizationOptions) : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _fallbackPolicyProvider = new(authorizationOptions);

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() =>
        _fallbackPolicyProvider.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() =>
        _fallbackPolicyProvider.GetFallbackPolicyAsync();

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (Permissions.AllCodes.Contains(policyName))
        {
            var permissionPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(policyName))
                .Build();

            return Task.FromResult<AuthorizationPolicy?>(permissionPolicy);
        }

        return _fallbackPolicyProvider.GetPolicyAsync(policyName);
    }
}

public sealed class PermissionAuthorizationHandler(
    IServiceScopeFactory serviceScopeFactory) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        var userIdentifierClaim = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdentifierClaim, out var userId))
        {
            return;
        }

        using var scope = serviceScopeFactory.CreateScope();
        var permissionCacheService = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();
        var effectivePermissions = await permissionCacheService.GetUserPermissionsAsync(
            userId,
            CancellationToken.None);

        if (effectivePermissions.Contains(requirement.PermissionCode, StringComparer.Ordinal))
        {
            context.Succeed(requirement);
        }
    }
}
