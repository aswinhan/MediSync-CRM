using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Modules.Common.Application.Abstractions.Time;
using Modules.IdentityAccess.Domain.Constants;
using Modules.IdentityAccess.Domain.Entities;
using Modules.IdentityAccess.Infrastructure.Persistence;

namespace Modules.IdentityAccess.Infrastructure.Seeding;

public sealed class IdentityAccessSeeder(
    IdentityAccessDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    IDateTimeProvider dateTimeProvider)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var utcNow = dateTimeProvider.UtcNow;

        await SeedPermissionsAsync(cancellationToken);
        await SeedRolesAsync(utcNow, cancellationToken);
        await SeedDevelopmentUsersAsync();
    }

    private async Task SeedPermissionsAsync(CancellationToken cancellationToken)
    {
        var existingByCode = await dbContext.PermissionDefinitions
            .ToDictionaryAsync(definition => definition.Code, StringComparer.Ordinal, cancellationToken);

        foreach (var permissionMetadata in Permissions.Definitions)
        {
            if (existingByCode.ContainsKey(permissionMetadata.Code))
            {
                continue;
            }

            dbContext.PermissionDefinitions.Add(new PermissionDefinition
            {
                Id = Guid.NewGuid(),
                Code = permissionMetadata.Code,
                ModuleName = permissionMetadata.ModuleName,
                DisplayName = permissionMetadata.ConstantName,
                Description = permissionMetadata.Description,
            });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedRolesAsync(DateTime utcNow, CancellationToken cancellationToken)
    {
        var permissionIdsByCode = await dbContext.PermissionDefinitions
            .AsNoTracking()
            .ToDictionaryAsync(definition => definition.Code, definition => definition.Id, StringComparer.Ordinal, cancellationToken);

        foreach (var roleSpec in DefaultRoleNames.DefaultRoles)
        {
            var role = await roleManager.FindByNameAsync(roleSpec.Name);
            if (role is null)
            {
                role = new ApplicationRole
                {
                    Id = Guid.NewGuid(),
                    Name = roleSpec.Name,
                    NormalizedName = roleSpec.Name.ToUpperInvariant(),
                    Description = roleSpec.Description,
                    IsSystemRole = roleSpec.IsSystemRole,
                };

                var roleResult = await roleManager.CreateAsync(role);
                if (!roleResult.Succeeded)
                {
                    continue;
                }
            }

            var existingPermissionIds = await dbContext.RolePermissions
                .AsNoTracking()
                .Where(grant => grant.RoleId == role.Id)
                .Select(grant => grant.PermissionId)
                .ToHashSetAsync(cancellationToken);

            foreach (var permissionCode in roleSpec.PermissionCodes)
            {
                if (!permissionIdsByCode.TryGetValue(permissionCode, out var permissionId) ||
                    existingPermissionIds.Contains(permissionId))
                {
                    continue;
                }

                dbContext.RolePermissions.Add(new RolePermission
                {
                    RoleId = role.Id,
                    PermissionId = permissionId,
                    GrantedAtUtc = utcNow,
                    GrantedBy = "IdentityAccessSeeder",
                });
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedDevelopmentUsersAsync()
    {
        SeedUserSpecification[] developmentUsers =
        [
            new("aswin@medisync.local", "Aswin Admin", DefaultRoleNames.SuperAdmin),
            new("admin@medisync.local", "Hannah Kowalski", DefaultRoleNames.CredentialingAdmin),
            new("specialist@medisync.local", "Marcus Vance", DefaultRoleNames.CvoSpecialist),
            new("verifier@medisync.local", "Priya Patel", DefaultRoleNames.PsvVerifier),
            new("auditor@medisync.local", "Elena Rostova", DefaultRoleNames.ComplianceAuditor),
            new("viewer@medisync.local", "Samantha Reed", DefaultRoleNames.ReadOnlyViewer),
        ];

        foreach (var userSpec in developmentUsers)
        {
            var existingUser = await userManager.FindByEmailAsync(userSpec.Email);
            if (existingUser is not null)
            {
                continue;
            }

            var newUser = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = userSpec.Email,
                Email = userSpec.Email,
                EmailConfirmed = true,
                FullName = userSpec.FullName,
                IsActive = true,
            };

            var createResult = await userManager.CreateAsync(newUser, "MediSync!Dev2026");
            if (createResult.Succeeded)
            {
                await userManager.AddToRoleAsync(newUser, userSpec.RoleName);
            }
        }
    }

    private sealed record SeedUserSpecification(string Email, string FullName, string RoleName);
}
