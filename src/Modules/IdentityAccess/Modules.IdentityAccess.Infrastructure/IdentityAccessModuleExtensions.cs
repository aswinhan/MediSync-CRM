using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Modules.Common.Infrastructure.Persistence;
using Modules.Common.Infrastructure.Persistence.Interceptors;
using Modules.IdentityAccess.Domain.Entities;
using Modules.IdentityAccess.Features;
using Modules.IdentityAccess.Features.Abstractions;
using Modules.IdentityAccess.Infrastructure.Abstractions;
using Modules.IdentityAccess.Infrastructure.Authorization;
using Modules.IdentityAccess.Infrastructure.Persistence;
using Modules.IdentityAccess.Infrastructure.Security;
using Modules.IdentityAccess.Infrastructure.Seeding;
using Modules.IdentityAccess.Infrastructure.Services;
using Modules.IdentityAccess.PublicApi.Abstractions;

namespace Modules.IdentityAccess.Infrastructure;

public static class IdentityAccessModuleExtensions
{
    public const string SessionCookieName = "__Host-MediSync.Session";
    public const string AntiforgeryHeaderName = "X-CSRF-TOKEN";

    public static IServiceCollection AddIdentityAccessModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddIdentityAccessFeatures();
        services.AddHttpContextAccessor();

        var connectionString = configuration.GetConnectionString("MediSyncDb")
            ?? "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;";

        services.AddDbContext<IdentityAccessDbContext>((serviceProvider, optionsBuilder) =>
        {
            optionsBuilder
                .UseMediSyncSqlServer(connectionString, IdentityAccessDbContext.SchemaName)
                .AddInterceptors(
                    serviceProvider.GetRequiredService<AuditableInterceptor>(),
                    serviceProvider.GetRequiredService<SoftDeleteInterceptor>());
        });

        services.AddScoped<IIdentityAccessUnitOfWork>(serviceProvider =>
            serviceProvider.GetRequiredService<IdentityAccessDbContext>());

        services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
        {
            options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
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

        services.AddOpenIddict()
            .AddCore(options =>
            {
                options.UseEntityFrameworkCore()
                    .UseDbContext<IdentityAccessDbContext>()
                    .ReplaceDefaultEntities<Guid>();
            });

        services.AddOptions<MemoryDistributedCacheOptions>();
        services.TryAddSingleton<IDistributedCache, MemoryDistributedCache>();
        services.AddSingleton<RedisAuthTicketStore>();
        services.AddSingleton<IPostConfigureOptions<CookieAuthenticationOptions>, ConfigureBffSessionCookieOptions>();

        services.AddAntiforgery(options =>
        {
            options.HeaderName = AntiforgeryHeaderName;
            options.Cookie.Name = "__Host-MediSync.Antiforgery";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });

        services.AddAuthorization();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();

        services.TryAddScoped<IPermissionCacheService, PermissionCacheService>();
        services.TryAddScoped<IIdentityAuthWorkflowService, IdentityAuthWorkflowService>();
        services.TryAddScoped<IRbacManagementService, RbacManagementService>();
        services.TryAddScoped<IIdentityAccessModuleApi, IdentityAccessModuleApi>();
        services.TryAddScoped<IIdentityAccessApi, IdentityAccessApi>();
        services.TryAddScoped<IdentityAccessSeeder>();

        return services;
    }

    public static async Task SeedIdentityAccessDevelopmentAsync(
        this WebApplication application,
        CancellationToken cancellationToken = default)
    {
        using var scope = application.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IdentityAccessDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);

        var seeder = scope.ServiceProvider.GetRequiredService<IdentityAccessSeeder>();
        await seeder.SeedAsync(cancellationToken);
    }

    private sealed class ConfigureBffSessionCookieOptions(
        RedisAuthTicketStore ticketStore) : IPostConfigureOptions<CookieAuthenticationOptions>
    {
        public void PostConfigure(string? name, CookieAuthenticationOptions options)
        {
            if (name != IdentityConstants.ApplicationScheme)
            {
                return;
            }

            options.Cookie.Name = SessionCookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.Path = "/";
            options.SlidingExpiration = true;
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SessionStore = ticketStore;

            options.Events.OnRedirectToLogin = redirectContext =>
            {
                redirectContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };

            options.Events.OnRedirectToAccessDenied = redirectContext =>
            {
                redirectContext.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        }
    }
}
