using Microsoft.AspNetCore.Identity;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Primitives;
using Modules.IdentityAccess.Domain.Entities;
using Modules.IdentityAccess.Features.Abstractions;
using Modules.IdentityAccess.Infrastructure.Persistence;
using Modules.IdentityAccess.PublicApi.Abstractions;
using Modules.IdentityAccess.PublicApi.Contracts;

namespace Modules.IdentityAccess.Infrastructure.Services;

internal sealed class IdentityAccessModuleApi(
    IDateTimeProvider dateTimeProvider) : IIdentityAccessModuleApi
{
    public Task<Result<IdentityAccessModuleStatusResponse>> GetStatusAsync(CancellationToken cancellationToken)
    {
        var response = new IdentityAccessModuleStatusResponse(
            "IdentityAccess",
            IdentityAccessDbContext.SchemaName,
            true,
            dateTimeProvider.UtcNow);

        return Task.FromResult(Result.Success(response));
    }
}

internal sealed class IdentityAccessApi(
    UserManager<ApplicationUser> userManager,
    IPermissionCacheService permissionCacheService) : IIdentityAccessApi
{
    public async Task<Result<IReadOnlyCollection<string>>> GetCurrentUserPermissionsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive)
        {
            return Error.NotFound("IdentityAccess.UserNotFound", "User account was not found or is inactive.");
        }

        var permissions = await permissionCacheService.GetUserPermissionsAsync(userId, cancellationToken);
        return Result.Success(permissions);
    }

    public async Task<Result<UserSummaryResponse>> GetUserSummaryAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return Error.NotFound("IdentityAccess.UserNotFound", "User account was not found.");
        }

        var roles = await userManager.GetRolesAsync(user);
        var permissions = await permissionCacheService.GetUserPermissionsAsync(userId, cancellationToken);

        var summary = new UserSummaryResponse(
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            user.IsActive,
            user.MfaEnabled,
            user.LastLoginUtc,
            roles.ToArray(),
            permissions);

        return Result.Success(summary);
    }
}
