using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Primitives;
using Modules.IdentityAccess.Domain.Constants;
using Modules.IdentityAccess.Domain.Entities;
using Modules.IdentityAccess.Features.Abstractions;
using Modules.IdentityAccess.Infrastructure.Persistence;
using Modules.IdentityAccess.PublicApi.Contracts;
using Modules.IdentityAccess.PublicApi.Events;

namespace Modules.IdentityAccess.Infrastructure.Services;

internal sealed class RbacManagementService(
    IdentityAccessDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    IPermissionCacheService permissionCacheService,
    IPublisher publisher,
    IDateTimeProvider dateTimeProvider) : IRbacManagementService
{
    public async Task<Result<IReadOnlyCollection<RoleSummaryResponse>>> GetRolesAsync(
        CancellationToken cancellationToken)
    {
        var roles = await dbContext.Roles
            .AsNoTracking()
            .OrderBy(role => role.Name)
            .ToListAsync(cancellationToken);

        var rolePermissions = await (
            from rolePermission in dbContext.RolePermissions.AsNoTracking()
            join permission in dbContext.PermissionDefinitions.AsNoTracking()
                on rolePermission.PermissionId equals permission.Id
            select new { rolePermission.RoleId, permission.Code })
            .ToListAsync(cancellationToken);

        var userCountsByRole = await dbContext.UserRoles
            .AsNoTracking()
            .GroupBy(userRole => userRole.RoleId)
            .Select(roleGroup => new { RoleId = roleGroup.Key, Count = roleGroup.Count() })
            .ToDictionaryAsync(item => item.RoleId, item => item.Count, cancellationToken);

        var summaries = roles.Select(role =>
        {
            var permissionsForRole = rolePermissions
                .Where(item => item.RoleId == role.Id)
                .Select(item => item.Code)
                .OrderBy(code => code)
                .ToArray();

            var userCount = userCountsByRole.GetValueOrDefault(role.Id, 0);

            return new RoleSummaryResponse(
                role.Id,
                role.Name ?? string.Empty,
                role.Description,
                role.IsSystemRole,
                permissionsForRole,
                userCount);
        }).ToArray();

        return Result.Success<IReadOnlyCollection<RoleSummaryResponse>>(summaries);
    }

    public async Task<Result<RoleSummaryResponse>> UpdateRolePermissionsAsync(
        Guid roleId,
        UpdateRolePermissionsRequest request,
        string actorEmail,
        CancellationToken cancellationToken)
    {
        var role = await roleManager.FindByIdAsync(roleId.ToString());
        if (role is null)
        {
            return Error.NotFound("Rbac.RoleNotFound", $"Role '{roleId}' was not found.");
        }

        var distinctCodes = request.PermissionCodes
            .Select(code => code.Trim())
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var unknownCodes = distinctCodes
            .Where(code => !Permissions.AllCodes.Contains(code))
            .ToArray();

        if (unknownCodes.Length > 0)
        {
            return Error.Validation(
                "Rbac.UnknownPermissions",
                $"Unrecognized permission code(s): {string.Join(", ", unknownCodes)}");
        }

        if (string.Equals(role.Name, DefaultRoleNames.SuperAdmin, StringComparison.Ordinal) &&
            !distinctCodes.Contains(Permissions.RbacManage, StringComparer.Ordinal))
        {
            return Error.Validation(
                "Rbac.ProtectedSuperAdminPermission",
                $"The {DefaultRoleNames.SuperAdmin} role must retain '{Permissions.RbacManage}'.");
        }

        var matchingDefinitions = await dbContext.PermissionDefinitions
            .Where(definition => distinctCodes.Contains(definition.Code))
            .ToListAsync(cancellationToken);

        var existingGrants = await dbContext.RolePermissions
            .Where(grant => grant.RoleId == roleId)
            .ToListAsync(cancellationToken);

        dbContext.RolePermissions.RemoveRange(existingGrants);

        var utcNow = dateTimeProvider.UtcNow;
        var grantedBy = string.IsNullOrWhiteSpace(actorEmail) ? "system" : actorEmail;

        foreach (var definition in matchingDefinitions)
        {
            dbContext.RolePermissions.Add(new RolePermission
            {
                RoleId = roleId,
                PermissionId = definition.Id,
                GrantedAtUtc = utcNow,
                GrantedBy = grantedBy,
            });
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var affectedUserIds = await dbContext.UserRoles
            .AsNoTracking()
            .Where(userRole => userRole.RoleId == roleId)
            .Select(userRole => userRole.UserId)
            .ToArrayAsync(cancellationToken);

        var roleChangedEvent = new RolePermissionsChangedEvent(
            Guid.NewGuid(),
            utcNow,
            role.Id,
            role.Name ?? string.Empty,
            affectedUserIds,
            distinctCodes);

        await publisher.Publish(roleChangedEvent, cancellationToken);

        var assignedCount = affectedUserIds.Length;
        return Result.Success(new RoleSummaryResponse(
            role.Id,
            role.Name ?? string.Empty,
            role.Description,
            role.IsSystemRole,
            distinctCodes.OrderBy(code => code).ToArray(),
            assignedCount));
    }

    public async Task<Result<IReadOnlyCollection<UserSummaryResponse>>> GetUsersAsync(
        CancellationToken cancellationToken)
    {
        var users = await dbContext.Users
            .AsNoTracking()
            .OrderBy(user => user.FullName)
            .ToListAsync(cancellationToken);

        var userRoleLinks = await (
            from userRole in dbContext.UserRoles.AsNoTracking()
            join role in dbContext.Roles.AsNoTracking()
                on userRole.RoleId equals role.Id
            select new { userRole.UserId, RoleName = role.Name ?? string.Empty })
            .ToListAsync(cancellationToken);

        var summaries = new List<UserSummaryResponse>(users.Count);
        foreach (var user in users)
        {
            var rolesForUser = userRoleLinks
                .Where(link => link.UserId == user.Id)
                .Select(link => link.RoleName)
                .OrderBy(name => name)
                .ToArray();

            var permissions = await permissionCacheService.GetUserPermissionsAsync(user.Id, cancellationToken);

            summaries.Add(new UserSummaryResponse(
                user.Id,
                user.Email ?? string.Empty,
                user.FullName,
                user.IsActive,
                user.MfaEnabled,
                user.LastLoginUtc,
                rolesForUser,
                permissions));
        }

        return Result.Success<IReadOnlyCollection<UserSummaryResponse>>(summaries);
    }

    public async Task<Result<UserSummaryResponse>> CreateUserAsync(
        CreateRbacUserRequest request,
        CancellationToken cancellationToken)
    {
        var roleName = request.RoleName.Trim();
        var roleExists = await roleManager.RoleExistsAsync(roleName);
        if (!roleExists)
        {
            return Error.Validation("Rbac.RoleNotFound", $"Role '{roleName}' does not exist.");
        }

        var normalizedEmail = request.Email.Trim();
        var existingUser = await userManager.FindByEmailAsync(normalizedEmail);
        if (existingUser is not null)
        {
            return Error.Conflict("Rbac.DuplicateEmail", $"A user with email '{normalizedEmail}' already exists.");
        }

        var newUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = normalizedEmail,
            Email = normalizedEmail,
            EmailConfirmed = true,
            FullName = request.FullName.Trim(),
            IsActive = true,
            MfaEnabled = false,
        };

        var createResult = await userManager.CreateAsync(newUser, request.TemporaryPassword);
        if (!createResult.Succeeded)
        {
            var identityErrors = createResult.Errors
                .Select(identityError => Error.Validation(identityError.Code, identityError.Description))
                .ToArray();

            return Error.Validation(
                "Rbac.UserCreationFailed",
                "Unable to create user account due to password or profile validation rules.",
                identityErrors);
        }

        var roleAssignResult = await userManager.AddToRoleAsync(newUser, roleName);
        if (!roleAssignResult.Succeeded)
        {
            return Error.Failure("Rbac.RoleAssignmentFailed", "User created, but role assignment failed.");
        }

        var permissions = await permissionCacheService.GetUserPermissionsAsync(newUser.Id, cancellationToken);

        return Result.Success(new UserSummaryResponse(
            newUser.Id,
            newUser.Email ?? string.Empty,
            newUser.FullName,
            newUser.IsActive,
            newUser.MfaEnabled,
            newUser.LastLoginUtc,
            [roleName],
            permissions));
    }

    public async Task<Result<UserSummaryResponse>> UpdateUserStatusAsync(
        Guid userId,
        UpdateUserStatusRequest request,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return Error.NotFound("Rbac.UserNotFound", $"User '{userId}' was not found.");
        }

        user.IsActive = request.IsActive;
        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            return Error.Failure("Rbac.UserUpdateFailed", "Failed to update user active status.");
        }

        await permissionCacheService.InvalidateUsersAsync([user.Id], cancellationToken);

        var roles = await userManager.GetRolesAsync(user);
        var permissions = request.IsActive
            ? await permissionCacheService.GetUserPermissionsAsync(user.Id, cancellationToken)
            : [];

        return Result.Success(new UserSummaryResponse(
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            user.IsActive,
            user.MfaEnabled,
            user.LastLoginUtc,
            roles.ToArray(),
            permissions));
    }
}
