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
                    throw new InvalidOperationException(
                        $"Could not seed role '{roleSpec.Name}': {string.Join(", ", roleResult.Errors.Select(error => error.Description))}");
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
        const string email = "aswin@medisync.local";
        var userSpec = new SeedUserSpecification(email, "Aswin Admin", DefaultRoleNames.SuperAdmin);
        var user = await userManager.FindByEmailAsync(userSpec.Email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = userSpec.Email,
                Email = userSpec.Email,
                EmailConfirmed = true,
                FullName = userSpec.FullName,
                IsActive = true,
            };

            var createResult = await userManager.CreateAsync(user, "MediSync!Dev2026");
            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not seed the SuperAdmin account: {string.Join(", ", createResult.Errors.Select(error => error.Description))}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, userSpec.RoleName))
        {
            var roleResult = await userManager.AddToRoleAsync(user, userSpec.RoleName);
            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not assign the SuperAdmin role: {string.Join(", ", roleResult.Errors.Select(error => error.Description))}");
            }
        }
    }

    private sealed record SeedUserSpecification(string Email, string FullName, string RoleName);
}
