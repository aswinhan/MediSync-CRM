using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.ActivityAudit.PublicApi.Contracts;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Primitives;
using Modules.IdentityAccess.Domain.Constants;
using Modules.IdentityAccess.Domain.Entities;
using Modules.IdentityAccess.Features.Abstractions;
using Modules.IdentityAccess.Infrastructure.Persistence;
using Modules.IdentityAccess.PublicApi.Contracts;
using Modules.IdentityAccess.PublicApi.Events;

namespace Modules.IdentityAccess.Infrastructure.Services;

public sealed class RbacManagementService(
    IdentityAccessDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    IPermissionCacheService permissionCacheService,
    IAuditModuleApi auditModuleApi,
    IPublisher publisher,
    IHttpContextAccessor httpContextAccessor,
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

        return Result.Success(new RoleSummaryResponse(
            role.Id,
            role.Name ?? string.Empty,
            role.Description,
            role.IsSystemRole,
            distinctCodes.OrderBy(code => code).ToArray(),
            affectedUserIds.Length));
    }

    public async Task<Result<PagedResult<UserSummaryDto>>> GetUsersAsync(
        RbacUsersQuery query,
        CancellationToken cancellationToken)
    {
        var users = await dbContext.Users
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var userRoleLinks = await (
            from userRole in dbContext.UserRoles.AsNoTracking()
            join role in dbContext.Roles.AsNoTracking()
                on userRole.RoleId equals role.Id
            select new { userRole.UserId, RoleName = role.Name ?? string.Empty })
            .ToListAsync(cancellationToken);

        var rolesByUser = userRoleLinks
            .GroupBy(link => link.UserId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(item => item.RoleName).OrderBy(name => name).ToArray());

        IEnumerable<UserRowProjection> projectedRows = users.Select(user =>
        {
            var assignedRoles = rolesByUser.GetValueOrDefault(user.Id) ?? [];
            return new UserRowProjection(user, assignedRoles, assignedRoles.FirstOrDefault() ?? string.Empty);
        });

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var searchTerm = query.Search.Trim();
            projectedRows = projectedRows.Where(row =>
                row.User.FullName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                (row.User.Email?.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ?? false) ||
                row.PrimaryRole.Contains(searchTerm, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query.Role) &&
            !string.Equals(query.Role.Trim(), "ALL", StringComparison.OrdinalIgnoreCase))
        {
            var roleFilter = query.Role.Trim();
            projectedRows = projectedRows.Where(row =>
                row.Roles.Any(assignedRole => string.Equals(assignedRole, roleFilter, StringComparison.OrdinalIgnoreCase)));
        }

        if (!string.IsNullOrWhiteSpace(query.Status) &&
            !string.Equals(query.Status.Trim(), "ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedStatus = query.Status.Trim();
            if (string.Equals(normalizedStatus, "Active", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalizedStatus, "true", StringComparison.OrdinalIgnoreCase))
            {
                projectedRows = projectedRows.Where(row => row.User.IsActive);
            }
            else if (string.Equals(normalizedStatus, "Suspended", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(normalizedStatus, "Inactive", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(normalizedStatus, "false", StringComparison.OrdinalIgnoreCase))
            {
                projectedRows = projectedRows.Where(row => !row.User.IsActive);
            }
        }

        var descending = string.Equals(query.SortDir?.Trim(), "desc", StringComparison.OrdinalIgnoreCase);
        var sortBy = query.SortBy?.Trim().ToLowerInvariant();

        projectedRows = (sortBy, descending) switch
        {
            ("email", false) => projectedRows.OrderBy(row => row.User.Email).ThenBy(row => row.User.FullName),
            ("email", true) => projectedRows.OrderByDescending(row => row.User.Email).ThenBy(row => row.User.FullName),
            ("role", false) => projectedRows.OrderBy(row => row.PrimaryRole).ThenBy(row => row.User.FullName),
            ("role", true) => projectedRows.OrderByDescending(row => row.PrimaryRole).ThenBy(row => row.User.FullName),
            ("status" or "isactive", false) => projectedRows.OrderBy(row => row.User.IsActive).ThenBy(row => row.User.FullName),
            ("status" or "isactive", true) => projectedRows.OrderByDescending(row => row.User.IsActive).ThenBy(row => row.User.FullName),
            ("lastlogin" or "lastloginutc", false) => projectedRows.OrderBy(row => row.User.LastLoginUtc).ThenBy(row => row.User.FullName),
            ("lastlogin" or "lastloginutc", true) => projectedRows.OrderByDescending(row => row.User.LastLoginUtc).ThenBy(row => row.User.FullName),
            ("fullname", true) => projectedRows.OrderByDescending(row => row.User.FullName).ThenBy(row => row.User.Email),
            _ when descending => projectedRows.OrderByDescending(row => row.User.FullName).ThenBy(row => row.User.Email),
            _ => projectedRows.OrderBy(row => row.User.FullName).ThenBy(row => row.User.Email),
        };

        var filteredList = projectedRows.ToList();
        var totalCount = filteredList.Count;

        var normalizedPage = Math.Max(1, query.Page);
        var normalizedPageSize = Math.Clamp(query.PageSize, 1, 200);

        var pagedSlice = filteredList
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToList();

        var summaries = new List<UserSummaryDto>(pagedSlice.Count);
        foreach (var item in pagedSlice)
        {
            var permissions = item.User.IsActive
                ? await permissionCacheService.GetUserPermissionsAsync(item.User.Id, cancellationToken)
                : [];

            summaries.Add(new UserSummaryDto(
                item.User.Id,
                item.User.Email ?? string.Empty,
                item.User.FullName,
                item.User.IsActive,
                item.User.LastLoginUtc,
                item.Roles,
                permissions));
        }

        return Result.Success(new PagedResult<UserSummaryDto>(
            summaries,
            normalizedPage,
            normalizedPageSize,
            totalCount));
    }

    public async Task<Result<UserSummaryDto>> CreateUserAsync(
        CreateRbacUserRequest request,
        Guid actorUserId,
        string actorEmail,
        CancellationToken cancellationToken)
    {
        var requestedRoleName = request.RoleName.Trim();
        var targetRole = await roleManager.FindByNameAsync(requestedRoleName);
        if (targetRole is null || string.IsNullOrWhiteSpace(targetRole.Name))
        {
            return Error.Validation("Rbac.RoleNotFound", $"Role '{requestedRoleName}' does not exist.");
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

        var roleAssignResult = await userManager.AddToRoleAsync(newUser, targetRole.Name);
        if (!roleAssignResult.Succeeded)
        {
            return Error.Failure("Rbac.RoleAssignmentFailed", "User created, but role assignment failed.");
        }

        var permissions = await permissionCacheService.GetUserPermissionsAsync(newUser.Id, cancellationToken);

        await RecordRbacAuditAsync(
            actorUserId,
            actorEmail,
            AuditActionCode.UserRegistered,
            newUser.Id,
            newUser.FullName,
            $"Provisioned user {normalizedEmail} with role {targetRole.Name}.",
            [new AuditFieldDiffDto("role", "Assigned Role", "None", targetRole.Name)],
            cancellationToken);

        return Result.Success(new UserSummaryDto(
            newUser.Id,
            newUser.Email ?? string.Empty,
            newUser.FullName,
            newUser.IsActive,
            newUser.LastLoginUtc,
            [targetRole.Name],
            permissions));
    }

    public async Task<Result<UserSummaryDto>> UpdateUserRoleAsync(
        Guid userId,
        UpdateUserRoleRequest request,
        Guid actorUserId,
        string actorEmail,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return Error.NotFound("Rbac.UserNotFound", $"User '{userId}' was not found.");
        }

        var requestedRoleName = request.RoleName.Trim();
        var targetRole = await roleManager.FindByNameAsync(requestedRoleName);
        if (targetRole is null || string.IsNullOrWhiteSpace(targetRole.Name))
        {
            return Error.Validation("Rbac.RoleNotFound", $"Role '{requestedRoleName}' does not exist.");
        }

        var currentRoles = (await userManager.GetRolesAsync(user)).ToArray();

        if (user.Id == actorUserId &&
            currentRoles.Contains(DefaultRoleNames.SuperAdmin, StringComparer.Ordinal) &&
            !string.Equals(targetRole.Name, DefaultRoleNames.SuperAdmin, StringComparison.Ordinal))
        {
            return Error.Validation(
                "Rbac.SelfDemotionPrevented",
                "Super Admin cannot remove their own SuperAdmin role assignment.");
        }

        if (currentRoles.Length > 0)
        {
            var removeResult = await userManager.RemoveFromRolesAsync(user, currentRoles);
            if (!removeResult.Succeeded)
            {
                return Error.Failure("Rbac.RoleUpdateFailed", "Failed to clear existing user role assignments.");
            }
        }

        var addResult = await userManager.AddToRoleAsync(user, targetRole.Name);
        if (!addResult.Succeeded)
        {
            return Error.Failure("Rbac.RoleUpdateFailed", $"Failed to assign role '{targetRole.Name}'.");
        }

        await permissionCacheService.InvalidateUsersAsync([user.Id], cancellationToken);

        var updatedPermissions = user.IsActive
            ? await permissionCacheService.GetUserPermissionsAsync(user.Id, cancellationToken)
            : [];

        var previousRolesText = currentRoles.Length > 0 ? string.Join(", ", currentRoles) : "None";
        await RecordRbacAuditAsync(
            actorUserId,
            actorEmail,
            AuditActionCode.UserRoleChanged,
            user.Id,
            user.FullName,
            $"Updated user role from '{previousRolesText}' to '{targetRole.Name}'.",
            [new AuditFieldDiffDto("role", "Assigned Role", previousRolesText, targetRole.Name)],
            cancellationToken);

        return Result.Success(new UserSummaryDto(
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            user.IsActive,
            user.LastLoginUtc,
            [targetRole.Name],
            updatedPermissions));
    }

    public async Task<Result<UserSummaryDto>> UpdateUserStatusAsync(
        Guid userId,
        UpdateUserStatusRequest request,
        Guid actorUserId,
        string actorEmail,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return Error.NotFound("Rbac.UserNotFound", $"User '{userId}' was not found.");
        }

        var previousActiveState = user.IsActive;
        user.IsActive = request.IsActive;
        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            return Error.Failure("Rbac.UserUpdateFailed", "Failed to update user active status.");
        }

        await permissionCacheService.InvalidateUsersAsync([user.Id], cancellationToken);

        var roles = (await userManager.GetRolesAsync(user)).OrderBy(name => name).ToArray();
        var permissions = request.IsActive
            ? await permissionCacheService.GetUserPermissionsAsync(user.Id, cancellationToken)
            : [];

        await RecordRbacAuditAsync(
            actorUserId,
            actorEmail,
            AuditActionCode.UserStatusChanged,
            user.Id,
            user.FullName,
            $"Changed account status from '{(previousActiveState ? "Active" : "Suspended")}' to '{(request.IsActive ? "Active" : "Suspended")}'.",
            [
                new AuditFieldDiffDto(
                    "isActive",
                    "Account Status",
                    previousActiveState ? "Active" : "Suspended",
                    request.IsActive ? "Active" : "Suspended"),
            ],
            cancellationToken);

        return Result.Success(new UserSummaryDto(
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            user.IsActive,
            user.LastLoginUtc,
            roles,
            permissions));
    }

    private Task RecordRbacAuditAsync(
        Guid actorUserId,
        string actorEmail,
        AuditActionCode action,
        Guid targetUserId,
        string targetDisplayName,
        string reason,
        IReadOnlyList<AuditFieldDiffDto> diffs,
        CancellationToken cancellationToken)
    {
        var httpContext = httpContextAccessor.HttpContext;
        var clientIp = httpContext?.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
        var correlationId = httpContext?.TraceIdentifier ?? Guid.NewGuid().ToString("D");

        return auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                ActorUserId: actorUserId,
                ActorEmail: string.IsNullOrWhiteSpace(actorEmail) ? "system@medisync.local" : actorEmail,
                ActorRoleSnapshot: DefaultRoleNames.SuperAdmin,
                ClientIp: clientIp,
                CorrelationId: correlationId,
                Category: AuditCategoryCode.SecurityRbac,
                Action: action,
                EntityType: "User",
                EntityId: targetUserId,
                EntityDisplayName: targetDisplayName,
                Reason: reason,
                ExplicitDiffs: diffs),
            cancellationToken);
    }

    private sealed record UserRowProjection(
        ApplicationUser User,
        IReadOnlyCollection<string> Roles,
        string PrimaryRole);
}
