using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Modules.IdentityAccess.Domain.Constants;
using Modules.IdentityAccess.Domain.Entities;
using Modules.IdentityAccess.Features.Abstractions;
using Modules.IdentityAccess.Infrastructure.Authorization;
using Modules.IdentityAccess.Infrastructure.Persistence;
using Modules.IdentityAccess.PublicApi.Events;
using NSubstitute;
using Xunit;

namespace MediSync.UnitTests;

public sealed class PermissionCacheAndAuthorizationTests
{
    [Fact]
    public async Task GetUserPermissionsAsync_Should_Query_Database_Once_And_Cache_With_15Minute_Ttl()
    {
        var dbOptions = new DbContextOptionsBuilder<IdentityAccessDbContext>()
            .UseInMemoryDatabase($"identity-perm-cache-{Guid.NewGuid():N}")
            .Options;

        await using var dbContext = new IdentityAccessDbContext(dbOptions);

        var userId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var readPermissionId = Guid.NewGuid();
        var pushPermissionId = Guid.NewGuid();

        dbContext.Users.Add(new ApplicationUser
        {
            Id = userId,
            UserName = "specialist@medisync.local",
            Email = "specialist@medisync.local",
            FullName = "Marcus Vance",
            IsActive = true,
        });

        dbContext.Roles.Add(new ApplicationRole
        {
            Id = roleId,
            Name = DefaultRoleNames.CvoSpecialist,
            NormalizedName = DefaultRoleNames.CvoSpecialist.ToUpperInvariant(),
            Description = "CVO Specialist",
            IsSystemRole = true,
        });

        dbContext.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<Guid>
        {
            UserId = userId,
            RoleId = roleId,
        });

        dbContext.PermissionDefinitions.AddRange(
            new PermissionDefinition
            {
                Id = readPermissionId,
                Code = Permissions.PractitionerRead,
                ModuleName = "Practitioner",
                DisplayName = nameof(Permissions.PractitionerRead),
                Description = "Read practitioner",
            },
            new PermissionDefinition
            {
                Id = pushPermissionId,
                Code = Permissions.SalesforcePush,
                ModuleName = "SalesforceIntegration",
                DisplayName = nameof(Permissions.SalesforcePush),
                Description = "Push Salesforce",
            });

        dbContext.RolePermissions.AddRange(
            new RolePermission { RoleId = roleId, PermissionId = readPermissionId, GrantedAtUtc = DateTime.UtcNow },
            new RolePermission { RoleId = roleId, PermissionId = pushPermissionId, GrantedAtUtc = DateTime.UtcNow });

        await dbContext.SaveChangesAsync();

        var distributedCache = Substitute.For<IDistributedCache>();
        byte[]? storedBytes = null;
        DistributedCacheEntryOptions? capturedOptions = null;

        distributedCache
            .GetAsync(PermissionCacheService.BuildCacheKey(userId), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(storedBytes));

        distributedCache
            .SetAsync(
                PermissionCacheService.BuildCacheKey(userId),
                Arg.Any<byte[]>(),
                Arg.Any<DistributedCacheEntryOptions>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                storedBytes = callInfo.ArgAt<byte[]>(1);
                capturedOptions = callInfo.ArgAt<DistributedCacheEntryOptions>(2);
                return Task.CompletedTask;
            });

        var service = new PermissionCacheService(dbContext, distributedCache);

        var firstResult = await service.GetUserPermissionsAsync(userId, CancellationToken.None);

        firstResult.Should().BeEquivalentTo(Permissions.PractitionerRead, Permissions.SalesforcePush);
        capturedOptions.Should().NotBeNull();
        capturedOptions!.AbsoluteExpirationRelativeToNow.Should().Be(TimeSpan.FromMinutes(15));

        var cachedArray = JsonSerializer.Deserialize<string[]>(Encoding.UTF8.GetString(storedBytes!));
        cachedArray.Should().BeEquivalentTo(Permissions.PractitionerRead, Permissions.SalesforcePush);

        // Remove database links to verify the second read comes strictly from Redis cache.
        dbContext.RolePermissions.RemoveRange(dbContext.RolePermissions);
        await dbContext.SaveChangesAsync();

        var secondResult = await service.GetUserPermissionsAsync(userId, CancellationToken.None);
        secondResult.Should().BeEquivalentTo(Permissions.PractitionerRead, Permissions.SalesforcePush);
    }

    [Fact]
    public async Task RolePermissionsChangedEventHandler_Should_Evict_All_Affected_User_Cache_Keys()
    {
        var distributedCache = Substitute.For<IDistributedCache>();
        var dbOptions = new DbContextOptionsBuilder<IdentityAccessDbContext>()
            .UseInMemoryDatabase($"identity-perm-evict-{Guid.NewGuid():N}")
            .Options;

        await using var dbContext = new IdentityAccessDbContext(dbOptions);
        var permissionCacheService = new PermissionCacheService(dbContext, distributedCache);
        var eventHandler = new RolePermissionsChangedEventHandler(permissionCacheService);

        var firstUserId = Guid.NewGuid();
        var secondUserId = Guid.NewGuid();

        var changedEvent = new RolePermissionsChangedEvent(
            Guid.NewGuid(),
            DateTime.UtcNow,
            Guid.NewGuid(),
            DefaultRoleNames.CvoSpecialist,
            [firstUserId, secondUserId, firstUserId],
            [Permissions.PractitionerRead]);

        await eventHandler.Handle(changedEvent, CancellationToken.None);

        await distributedCache.Received(1).RemoveAsync(
            PermissionCacheService.BuildCacheKey(firstUserId),
            Arg.Any<CancellationToken>());
        await distributedCache.Received(1).RemoveAsync(
            PermissionCacheService.BuildCacheKey(secondUserId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PermissionAuthorizationHandler_Should_Succeed_Only_When_User_Has_Permission()
    {
        var userId = Guid.NewGuid();
        var cacheService = Substitute.For<IPermissionCacheService>();
        cacheService
            .GetUserPermissionsAsync(userId, Arg.Any<CancellationToken>())
            .Returns([Permissions.AuditView]);

        var serviceCollection = new ServiceCollection();
        serviceCollection.AddSingleton(cacheService);
        using var serviceProvider = serviceCollection.BuildServiceProvider();

        var handler = new PermissionAuthorizationHandler(
            serviceProvider.GetRequiredService<IServiceScopeFactory>());

        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId.ToString())],
                "TestAuth"));

        var allowedRequirement = new PermissionRequirement(Permissions.AuditView);
        var allowedContext = new AuthorizationHandlerContext([allowedRequirement], principal, resource: null);
        await handler.HandleAsync(allowedContext);
        allowedContext.HasSucceeded.Should().BeTrue();

        var deniedRequirement = new PermissionRequirement(Permissions.RbacManage);
        var deniedContext = new AuthorizationHandlerContext([deniedRequirement], principal, resource: null);
        await handler.HandleAsync(deniedContext);
        deniedContext.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task PermissionPolicyProvider_Should_Build_Dynamic_Policy_For_Registered_Permission()
    {
        var provider = new PermissionPolicyProvider(Options.Create(new AuthorizationOptions()));

        var policy = await provider.GetPolicyAsync(Permissions.PractitionerDelete);

        policy.Should().NotBeNull();
        policy!.Requirements
            .OfType<PermissionRequirement>()
            .Should()
            .ContainSingle(permissionRequirement =>
                permissionRequirement.PermissionCode == Permissions.PractitionerDelete);
    }
}
