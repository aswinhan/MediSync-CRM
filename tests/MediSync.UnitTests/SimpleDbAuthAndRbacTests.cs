using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.ActivityAudit.PublicApi.Contracts;
using Modules.Common.Application.Abstractions.Time;
using Modules.Common.Domain.Primitives;
using Modules.Common.Infrastructure.Time;
using Modules.IdentityAccess.Domain.Constants;
using Modules.IdentityAccess.Domain.Entities;
using Modules.IdentityAccess.Features.Abstractions;
using Modules.IdentityAccess.Infrastructure.Authorization;
using Modules.IdentityAccess.Infrastructure.Persistence;
using Modules.IdentityAccess.Infrastructure.Security;
using Modules.IdentityAccess.Infrastructure.Seeding;
using Modules.IdentityAccess.Infrastructure.Services;
using Modules.IdentityAccess.PublicApi.Contracts;
using NSubstitute;
using Xunit;

namespace MediSync.UnitTests;

public sealed class SimpleDbAuthAndRbacTests
{
    private static async Task<(
        ServiceProvider Provider,
        IdentityAccessDbContext DbContext,
        IAuditModuleApi AuditApi,
        IDistributedCache DistributedCache)> BuildTestHarnessAsync()
    {
        var services = new ServiceCollection();
        var dbName = $"identity-simple-auth-{Guid.NewGuid():N}";

        services.AddLogging();
        services.AddDbContext<IdentityAccessDbContext>(options =>
            options.UseInMemoryDatabase(dbName));

        services.AddDataProtection();
        services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
        });

        services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = true;
            })
            .AddEntityFrameworkStores<IdentityAccessDbContext>()
            .AddDefaultTokenProviders();

        services.AddOptions<MemoryDistributedCacheOptions>();
        var memoryCache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var spiedCache = Substitute.For<IDistributedCache>();
        spiedCache
            .GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => memoryCache.GetAsync(call.ArgAt<string>(0), call.ArgAt<CancellationToken>(1)));
        spiedCache
            .SetAsync(
                Arg.Any<string>(),
                Arg.Any<byte[]>(),
                Arg.Any<DistributedCacheEntryOptions>(),
                Arg.Any<CancellationToken>())
            .Returns(call => memoryCache.SetAsync(
                call.ArgAt<string>(0),
                call.ArgAt<byte[]>(1),
                call.ArgAt<DistributedCacheEntryOptions>(2),
                call.ArgAt<CancellationToken>(3)));
        spiedCache
            .RemoveAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => memoryCache.RemoveAsync(call.ArgAt<string>(0), call.ArgAt<CancellationToken>(1)));

        services.AddSingleton<IDistributedCache>(spiedCache);
        services.AddSingleton<RedisAuthTicketStore>();
        services.AddSingleton<IPostConfigureOptions<CookieAuthenticationOptions>, TestCookieOptionsSetup>();

        var auditApi = Substitute.For<IAuditModuleApi>();
        auditApi
            .RecordEventAsync(Arg.Any<RecordAuditEventRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(Guid.NewGuid())));

        var publisher = Substitute.For<IPublisher>();
        services.AddSingleton(auditApi);
        services.AddSingleton(publisher);
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
        services.AddScoped<IPermissionCacheService, PermissionCacheService>();
        services.AddScoped<IIdentityAuthWorkflowService, IdentityAuthWorkflowService>();
        services.AddScoped<IRbacManagementService, RbacManagementService>();
        services.AddScoped<IdentityAccessSeeder>();

        var provider = services.BuildServiceProvider();

        var dbContext = provider.GetRequiredService<IdentityAccessDbContext>();
        var seeder = provider.GetRequiredService<IdentityAccessSeeder>();
        await seeder.SeedAsync(CancellationToken.None);

        return (provider, dbContext, auditApi, spiedCache);
    }

    private static void BindHttpContext(ServiceProvider provider)
    {
        var httpContext = new DefaultHttpContext
        {
            RequestServices = provider,
        };
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("localhost", 5001);
        provider.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;
    }

    [Fact]
    public async Task Seeder_Should_Create_All_Roles_And_SuperAdmin_Without_Hospital_Or_Clinical_Terms()
    {
        var (provider, dbContext, _, _) = await BuildTestHarnessAsync();
        await using var _ = provider;

        var roles = await dbContext.Roles.AsNoTracking().ToListAsync();
        roles.Select(r => r.Name).Should().BeEquivalentTo(
            DefaultRoleNames.SuperAdmin,
            DefaultRoleNames.CredentialingAdmin,
            DefaultRoleNames.CvoSpecialist,
            DefaultRoleNames.PsvVerifier,
            DefaultRoleNames.ComplianceAuditor,
            DefaultRoleNames.ReadOnlyViewer);

        foreach (var role in roles)
        {
            role.Description.Should().NotContainEquivalentOf("Hospital");
            role.Description.Should().NotContainEquivalentOf("Clinical");
        }

        var permissions = await dbContext.PermissionDefinitions.AsNoTracking().ToListAsync();
        foreach (var permission in permissions)
        {
            permission.Description.Should().NotContainEquivalentOf("Hospital");
            permission.Description.Should().NotContainEquivalentOf("Clinical");
        }

        var superAdmin = await dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(u => u.Email == "aswin@medisync.local");
        superAdmin.Should().NotBeNull();
        superAdmin!.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task RegisterAsync_Should_Assign_ReadOnlyViewer_SignIn_And_Record_Audit()
    {
        var (provider, dbContext, auditApi, _) = await BuildTestHarnessAsync();
        await using var _ = provider;
        BindHttpContext(provider);

        var authService = provider.GetRequiredService<IIdentityAuthWorkflowService>();

        var result = await authService.RegisterAsync(
            new RegisterRequest(
                "Jordan Tester",
                "jordan.tester@medisync.local",
                "MediSync!Reg2026",
                "MediSync!Reg2026"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Email.Should().Be("jordan.tester@medisync.local");
        result.Value.FullName.Should().Be("Jordan Tester");
        result.Value.Roles.Should().Equal(DefaultRoleNames.ReadOnlyViewer);
        result.Value.Permissions.Should().BeEquivalentTo(
            Permissions.PractitionerRead,
            Permissions.OrganizationRead);
        result.Value.CsrfToken.Should().NotBeNullOrWhiteSpace();

        var createdUser = await dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(u => u.Email == "jordan.tester@medisync.local");
        createdUser.Should().NotBeNull();
        createdUser!.LastLoginUtc.Should().NotBeNull();

        await auditApi.Received(1).RecordEventAsync(
            Arg.Is<RecordAuditEventRequest>(req =>
                req.Action == AuditActionCode.UserRegistered &&
                req.ActorEmail == "jordan.tester@medisync.local"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoginWithPasswordAsync_Should_Enforce_Lockout_After_Five_Failed_Attempts()
    {
        var (provider, _, auditApi, _) = await BuildTestHarnessAsync();
        await using var _ = provider;
        BindHttpContext(provider);

        var authService = provider.GetRequiredService<IIdentityAuthWorkflowService>();

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            var wrongAttempt = await authService.LoginWithPasswordAsync(
                new LoginRequest("aswin@medisync.local", "WrongPass!999", RememberMe: false),
                CancellationToken.None);
            wrongAttempt.IsFailure.Should().BeTrue();
            wrongAttempt.Error.Code.Should().Be("Auth.InvalidCredentials");
        }

        var fifthAttempt = await authService.LoginWithPasswordAsync(
            new LoginRequest("aswin@medisync.local", "WrongPass!999", RememberMe: false),
            CancellationToken.None);
        fifthAttempt.IsFailure.Should().BeTrue();
        fifthAttempt.Error.Code.Should().Be("Auth.AccountLocked");

        var blockedValidPassword = await authService.LoginWithPasswordAsync(
            new LoginRequest("aswin@medisync.local", "MediSync!Dev2026", RememberMe: true),
            CancellationToken.None);
        blockedValidPassword.IsFailure.Should().BeTrue();
        blockedValidPassword.Error.Code.Should().Be("Auth.AccountLocked");

        await auditApi.Received(6).RecordEventAsync(
            Arg.Is<RecordAuditEventRequest>(req => req.Action == AuditActionCode.LoginFailed),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoginWithPasswordAsync_Should_Succeed_With_Valid_Db_Credentials()
    {
        var (provider, _, auditApi, _) = await BuildTestHarnessAsync();
        await using var _ = provider;
        BindHttpContext(provider);

        var authService = provider.GetRequiredService<IIdentityAuthWorkflowService>();

        var loginResult = await authService.LoginWithPasswordAsync(
            new LoginRequest("aswin@medisync.local", "MediSync!Dev2026", RememberMe: true),
            CancellationToken.None);

        loginResult.IsSuccess.Should().BeTrue();
        loginResult.Value.Roles.Should().Equal(DefaultRoleNames.SuperAdmin);
        loginResult.Value.Permissions.Should().Contain(Permissions.RbacManage);
        loginResult.Value.CsrfToken.Should().NotBeNullOrWhiteSpace();

        await auditApi.Received(1).RecordEventAsync(
            Arg.Is<RecordAuditEventRequest>(req => req.Action == AuditActionCode.LoginSucceeded),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateUserRoleAsync_Should_Promote_User_Evict_Redis_Cache_And_Audit()
    {
        var (provider, dbContext, auditApi, distributedCache) = await BuildTestHarnessAsync();
        await using var _ = provider;
        BindHttpContext(provider);

        var authService = provider.GetRequiredService<IIdentityAuthWorkflowService>();
        var rbacService = provider.GetRequiredService<IRbacManagementService>();

        var regResult = await authService.RegisterAsync(
            new RegisterRequest("Devon Viewer", "devon@medisync.local", "MediSync!Pass123", "MediSync!Pass123"),
            CancellationToken.None);
        regResult.IsSuccess.Should().BeTrue();

        var targetUserId = regResult.Value.UserId;
        var superAdmin = await dbContext.Users.AsNoTracking()
            .SingleAsync(u => u.Email == "aswin@medisync.local");

        var promoteResult = await rbacService.UpdateUserRoleAsync(
            targetUserId,
            new UpdateUserRoleRequest(DefaultRoleNames.CvoSpecialist),
            superAdmin.Id,
            superAdmin.Email!,
            CancellationToken.None);

        promoteResult.IsSuccess.Should().BeTrue();
        promoteResult.Value.Roles.Should().Equal(DefaultRoleNames.CvoSpecialist);
        promoteResult.Value.Permissions.Should().Contain(Permissions.PractitionerEditCvo);
        promoteResult.Value.Permissions.Should().Contain(Permissions.SalesforcePull);

        await distributedCache.Received().RemoveAsync(
            PermissionCacheService.BuildCacheKey(targetUserId),
            Arg.Any<CancellationToken>());

        await auditApi.Received(1).RecordEventAsync(
            Arg.Is<RecordAuditEventRequest>(req =>
                req.Action == AuditActionCode.UserRoleChanged &&
                req.EntityId == targetUserId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetUsersAsync_Should_Support_DataTable_Filtering_Sorting_And_Pagination()
    {
        var (provider, _, _, _) = await BuildTestHarnessAsync();
        await using var _ = provider;

        var rbacService = provider.GetRequiredService<IRbacManagementService>();

        var searchResult = await rbacService.GetUsersAsync(
            new RbacUsersQuery(Search: "aswin", Page: 1, PageSize: 10),
            CancellationToken.None);
        searchResult.IsSuccess.Should().BeTrue();
        searchResult.Value.TotalCount.Should().Be(1);
        searchResult.Value.Items.Single().Email.Should().Be("aswin@medisync.local");

        var roleResult = await rbacService.GetUsersAsync(
            new RbacUsersQuery(Role: DefaultRoleNames.ReadOnlyViewer, Status: "Active", SortBy: "email", SortDir: "desc", Page: 1, PageSize: 2),
            CancellationToken.None);
        roleResult.IsSuccess.Should().BeTrue();
        roleResult.Value.Items.Should().HaveCount(1);
        roleResult.Value.Items.Single().Email.Should().Be("viewer@medisync.local");

        var pagedAll = await rbacService.GetUsersAsync(
            new RbacUsersQuery(SortBy: "fullName", SortDir: "asc", Page: 2, PageSize: 2),
            CancellationToken.None);
        pagedAll.IsSuccess.Should().BeTrue();
        pagedAll.Value.TotalCount.Should().Be(6);
        pagedAll.Value.Page.Should().Be(2);
        pagedAll.Value.PageSize.Should().Be(2);
        pagedAll.Value.Items.Should().HaveCount(2);
    }

    private sealed class TestCookieOptionsSetup(
        RedisAuthTicketStore ticketStore) : IPostConfigureOptions<CookieAuthenticationOptions>
    {
        public void PostConfigure(string? name, CookieAuthenticationOptions options)
        {
            if (name == IdentityConstants.ApplicationScheme)
            {
                options.SessionStore = ticketStore;
            }
        }
    }
}
