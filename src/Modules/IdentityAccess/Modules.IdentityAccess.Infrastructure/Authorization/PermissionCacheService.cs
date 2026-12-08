using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Modules.IdentityAccess.Features.Abstractions;
using Modules.IdentityAccess.Infrastructure.Persistence;

namespace Modules.IdentityAccess.Infrastructure.Authorization;

public sealed class PermissionCacheService(
    IdentityAccessDbContext dbContext,
    IDistributedCache distributedCache) : IPermissionCacheService
{
    public const string KeyPrefix = "rbac:perms:";
    public static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(15);

    public async Task<IReadOnlyCollection<string>> GetUserPermissionsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var cacheKey = BuildCacheKey(userId);
        var cachedJson = await distributedCache.GetStringAsync(cacheKey, cancellationToken);
        if (!string.IsNullOrWhiteSpace(cachedJson))
        {
            var cachedPermissions = JsonSerializer.Deserialize<string[]>(cachedJson);
            if (cachedPermissions is not null)
            {
                return cachedPermissions;
            }
        }

        var permissionCodes = await (
            from userRole in dbContext.UserRoles.AsNoTracking()
            join rolePermission in dbContext.RolePermissions.AsNoTracking()
                on userRole.RoleId equals rolePermission.RoleId
            join permissionDefinition in dbContext.PermissionDefinitions.AsNoTracking()
                on rolePermission.PermissionId equals permissionDefinition.Id
            where userRole.UserId == userId
            select permissionDefinition.Code)
            .Distinct()
            .OrderBy(code => code)
            .ToArrayAsync(cancellationToken);

        var serializedPermissions = JsonSerializer.Serialize(permissionCodes);
        var cacheOptions = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = CacheTtl,
        };

        await distributedCache.SetStringAsync(
            cacheKey,
            serializedPermissions,
            cacheOptions,
            cancellationToken);

        return permissionCodes;
    }

    public async Task InvalidateUsersAsync(
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken)
    {
        foreach (var userId in userIds.Distinct())
        {
            await distributedCache.RemoveAsync(BuildCacheKey(userId), cancellationToken);
        }
    }

    public static string BuildCacheKey(Guid userId) => $"{KeyPrefix}{userId:D}";
}
