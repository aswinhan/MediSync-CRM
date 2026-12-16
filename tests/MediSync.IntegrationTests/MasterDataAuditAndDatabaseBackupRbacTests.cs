using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Modules.ActivityAudit.Domain.Enums;
using Modules.ActivityAudit.Infrastructure.Abstractions;
using Modules.Common.API.Middleware;
using Modules.IdentityAccess.Domain.Constants;
using Modules.IdentityAccess.Domain.Entities;
using Modules.IdentityAccess.Infrastructure.Authorization;
using Modules.IdentityAccess.Infrastructure.Seeding;

namespace MediSync.IntegrationTests;

[TestClass]
public sealed class MasterDataAuditAndDatabaseBackupRbacTests
{
    [TestMethod]
    public async Task MasterDataService_Should_Emit_AuditEvents_With_Structured_Diffs_For_Crud_And_Toggle()
    {
        var tag = Guid.NewGuid().ToString("N");
        var sfOptions = new DbContextOptionsBuilder<SalesforceIntegrationDbContext>()
            .UseInMemoryDatabase($"md-audit-sf-{tag}")
            .Options;
        var auditOptions = new DbContextOptionsBuilder<ActivityAuditDbContext>()
            .UseInMemoryDatabase($"md-audit-aud-{tag}")
            .Options;

        await using var sfDb = new SalesforceIntegrationDbContext(sfOptions);
        await using var audDb = new ActivityAuditDbContext(auditOptions);
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var auditApi = new AuditModuleApi(audDb, cache, new JsonDiffEngine(), new SystemDateTimeProvider());

        var service = new MasterDataService(sfDb, cache, auditApi);
        var actor = new SalesforceActorContext(
            Guid.NewGuid(),
            "aswin@medisync.local",
            "SuperAdmin",
            "127.0.0.1",
            "corr-md-01");

        // 1. Create
        var createResult = await service.CreateAsync(
            new UpsertMasterPicklistItemRequest("Specialty", "Addiction Medicine", "ADM", "Practitioner", 15),
            CancellationToken.None,
            actor);
        createResult.IsSuccess.Should().BeTrue();
        var itemId = createResult.Value.Id;

        // 2. Update
        var updateResult = await service.UpdateAsync(
            itemId,
            new UpsertMasterPicklistItemRequest("Specialty", "Addiction & Recovery Medicine", "ADM-REC", "Practitioner", 20),
            CancellationToken.None,
            actor);
        updateResult.IsSuccess.Should().BeTrue();

        // 3. Deactivate
        var deactivateResult = await service.ToggleActiveAsync(itemId, CancellationToken.None, actor);
        deactivateResult.IsSuccess.Should().BeTrue();
        deactivateResult.Value.IsActive.Should().BeFalse();

        // 4. Activate
        var activateResult = await service.ToggleActiveAsync(itemId, CancellationToken.None, actor);
        activateResult.IsSuccess.Should().BeTrue();
        activateResult.Value.IsActive.Should().BeTrue();

        var events = await audDb.ActivityEvents
            .OrderBy(e => e.SequenceNumber)
            .ToListAsync();

        events.Should().HaveCount(4);
        events.Should().OnlyContain(e =>
            e.Category == AuditCategory.MasterData &&
            e.EntityId == itemId &&
            e.ActorEmail == "aswin@medisync.local");

        events.Select(e => e.Action).Should().Equal(
            AuditAction.Created,
            AuditAction.Updated,
            AuditAction.Deactivated,
            AuditAction.Activated);

        events[0].BeforeAfterDiff.Should().Contain(d => d.FieldPath == "Category" && d.AfterValue == "Specialty");
        events[0].BeforeAfterDiff.Should().Contain(d => d.FieldPath == "SubCategory" && d.AfterValue == "Practitioner");
        events[0].BeforeAfterDiff.Should().Contain(d => d.FieldPath == "Label" && d.AfterValue == "Addiction Medicine");
        events[0].BeforeAfterDiff.Should().Contain(d => d.FieldPath == "Value" && d.AfterValue == "ADM");
        events[0].BeforeAfterDiff.Should().Contain(d => d.FieldPath == "SortOrder" && d.AfterValue == "15");
        events[0].BeforeAfterDiff.Should().Contain(d => d.FieldPath == "IsActive" && d.AfterValue == "true");

        events[1].BeforeAfterDiff.Should().Contain(d =>
            d.FieldPath == "Label" &&
            d.BeforeValue == "Addiction Medicine" &&
            d.AfterValue == "Addiction & Recovery Medicine");
        events[1].BeforeAfterDiff.Should().Contain(d =>
            d.FieldPath == "SortOrder" &&
            d.BeforeValue == "15" &&
            d.AfterValue == "20");

        events[2].BeforeAfterDiff.Should().ContainSingle(d =>
            d.FieldPath == "IsActive" && d.BeforeValue == "true" && d.AfterValue == "false");
        events[3].BeforeAfterDiff.Should().ContainSingle(d =>
            d.FieldPath == "IsActive" && d.BeforeValue == "false" && d.AfterValue == "true");

        // Verify backend Audit query filters cleanly by MasterData category
        var masterDataAuditPage = await auditApi.GetPagedAuditEventsAsync(
            new AuditQueryParameters(null, AuditCategoryCode.MasterData, null, null, null, null, 1, 10),
            actor.ActorUserId,
            hasFullAuditAccess: true,
            CancellationToken.None);
        masterDataAuditPage.IsSuccess.Should().BeTrue();
        masterDataAuditPage.Value.TotalCount.Should().Be(4);
    }

    [TestMethod]
    public async Task DatabaseBackupEndpoints_Should_Enforce_Rbac_Csrf_And_Audit_Category_Filtering()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"medisync-it-bak-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            await using var app = await BuildTestApiAppAsync(tempDir);
            var client = app.GetTestClient();
            client.BaseAddress = new Uri("https://localhost");

            Dictionary<string, Guid> roleUserIds;
            using (var scope = app.Services.CreateScope())
            {
                var identityDb = scope.ServiceProvider.GetRequiredService<IdentityAccessDbContext>();
                var seeder = scope.ServiceProvider.GetRequiredService<IdentityAccessSeeder>();
                await seeder.SeedAsync(CancellationToken.None);

                roleUserIds = await SeedUsersPerRoleAsync(identityDb);
            }

            string[] forbiddenRoles =
            [
                DefaultRoleNames.CvoSpecialist,
                DefaultRoleNames.PsvVerifier,
                DefaultRoleNames.ComplianceAuditor,
                DefaultRoleNames.ReadOnlyViewer,
            ];

            foreach (var roleName in forbiddenRoles)
            {
                var userId = roleUserIds[roleName];
                var csrf = await GetCsrfPairAsync(client, userId, roleName);

                var summaryResp = await SendWithIdentityAsync(client, HttpMethod.Get, "/api/v1/admin/database-backup/summary", userId, roleName);
                summaryResp.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"{roleName} must not access /summary");

                var historyResp = await SendWithIdentityAsync(client, HttpMethod.Get, "/api/v1/admin/database-backup/history", userId, roleName);
                historyResp.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"{roleName} must not access /history");

                var filesResp = await SendWithIdentityAsync(client, HttpMethod.Get, "/api/v1/admin/database-backup/files", userId, roleName);
                filesResp.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"{roleName} must not access /files");

                var createResp = await SendWithIdentityAsync(
                    client,
                    HttpMethod.Post,
                    "/api/v1/admin/database-backup/create",
                    userId,
                    roleName,
                    csrf,
                    JsonContent.Create(new CreateDatabaseBackupRequest(null, null, null, true)));
                createResp.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"{roleName} must not POST /create");

                var restoreResp = await SendWithIdentityAsync(
                    client,
                    HttpMethod.Post,
                    "/api/v1/admin/database-backup/restore",
                    userId,
                    roleName,
                    csrf,
                    JsonContent.Create(new RestoreDatabaseBackupRequest(Path.Combine(tempDir, "test.bak"), "Testing")));
                restoreResp.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"{roleName} must not POST /restore");

                var downloadResp = await SendWithIdentityAsync(
                    client,
                    HttpMethod.Get,
                    $"/api/v1/admin/database-backup/{Guid.NewGuid()}/download",
                    userId,
                    roleName);
                downloadResp.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"{roleName} must not download");
            }

            foreach (var adminRole in new[] { DefaultRoleNames.SuperAdmin, DefaultRoleNames.CredentialingAdmin })
            {
                var adminUserId = roleUserIds[adminRole];
                var csrf = await GetCsrfPairAsync(client, adminUserId, adminRole);

                var summaryResp = await SendWithIdentityAsync(client, HttpMethod.Get, "/api/v1/admin/database-backup/summary", adminUserId, adminRole);
                summaryResp.StatusCode.Should().Be(HttpStatusCode.OK);

                var filesResp = await SendWithIdentityAsync(client, HttpMethod.Get, "/api/v1/admin/database-backup/files", adminUserId, adminRole);
                filesResp.StatusCode.Should().Be(HttpStatusCode.OK);

                var historyResp = await SendWithIdentityAsync(client, HttpMethod.Get, "/api/v1/admin/database-backup/history", adminUserId, adminRole);
                historyResp.StatusCode.Should().Be(HttpStatusCode.OK);

                // Missing CSRF token must be rejected with 400
                var noCsrfCreate = await SendWithIdentityAsync(
                    client,
                    HttpMethod.Post,
                    "/api/v1/admin/database-backup/create",
                    adminUserId,
                    adminRole,
                    csrfPair: null,
                    content: JsonContent.Create(new CreateDatabaseBackupRequest(null, null, null, true)));
                noCsrfCreate.StatusCode.Should().Be(HttpStatusCode.BadRequest);

                var noCsrfRestore = await SendWithIdentityAsync(
                    client,
                    HttpMethod.Post,
                    "/api/v1/admin/database-backup/restore",
                    adminUserId,
                    adminRole,
                    csrfPair: null,
                    content: JsonContent.Create(new RestoreDatabaseBackupRequest(Path.Combine(tempDir, "a.bak"), "Valid reason")));
                noCsrfRestore.StatusCode.Should().Be(HttpStatusCode.BadRequest);

                // Valid CSRF + valid payload -> 200 OK
                var validCreate = await SendWithIdentityAsync(
                    client,
                    HttpMethod.Post,
                    "/api/v1/admin/database-backup/create",
                    adminUserId,
                    adminRole,
                    csrf,
                    JsonContent.Create(new CreateDatabaseBackupRequest(null, $"{adminRole}_snap.bak", "RBAC test", true)));
                validCreate.StatusCode.Should().Be(HttpStatusCode.OK);

                // Valid CSRF + invalid non-.bak extension -> 400 BadRequest (not 403)
                var invalidExtCreate = await SendWithIdentityAsync(
                    client,
                    HttpMethod.Post,
                    "/api/v1/admin/database-backup/create",
                    adminUserId,
                    adminRole,
                    csrf,
                    JsonContent.Create(new CreateDatabaseBackupRequest(null, "invalid.txt", null, true)));
                invalidExtCreate.StatusCode.Should().Be(HttpStatusCode.BadRequest);

                // Verify /api/v1/audit category filters accept Master Data & Database Maintenance
                var masterDataAuditResp = await SendWithIdentityAsync(
                    client,
                    HttpMethod.Get,
                    "/api/v1/audit?category=Master%20Data",
                    adminUserId,
                    adminRole);
                masterDataAuditResp.StatusCode.Should().Be(HttpStatusCode.OK);

                var dbMaintAuditResp = await SendWithIdentityAsync(
                    client,
                    HttpMethod.Get,
                    "/api/v1/audit?category=Database%20Maintenance",
                    adminUserId,
                    adminRole);
                dbMaintAuditResp.StatusCode.Should().Be(HttpStatusCode.OK);
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [TestMethod]
    public async Task BackupDelete_And_AuditPurge_Should_Require_SuperAdmin_And_Preserve_HashChain()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"medisync-it-del-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            await using var app = await BuildTestApiAppAsync(tempDir);
            var client = app.GetTestClient();
            client.BaseAddress = new Uri("https://localhost");

            Dictionary<string, Guid> roleUserIds;
            using (var scope = app.Services.CreateScope())
            {
                var identityDb = scope.ServiceProvider.GetRequiredService<IdentityAccessDbContext>();
                var seeder = scope.ServiceProvider.GetRequiredService<IdentityAccessSeeder>();
                await seeder.SeedAsync(CancellationToken.None);
                roleUserIds = await SeedUsersPerRoleAsync(identityDb);
            }

            var superAdminId = roleUserIds[DefaultRoleNames.SuperAdmin];
            var superCsrf = await GetCsrfPairAsync(client, superAdminId, DefaultRoleNames.SuperAdmin);

            // Create two backups (older + newer)
            var oldCreateResp = await SendWithIdentityAsync(
                client,
                HttpMethod.Post,
                "/api/v1/admin/database-backup/create",
                superAdminId,
                DefaultRoleNames.SuperAdmin,
                superCsrf,
                JsonContent.Create(new CreateDatabaseBackupRequest(null, "old_snapshot.bak", "Older snapshot", true)));
            oldCreateResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var oldBackup = (await oldCreateResp.Content.ReadFromJsonAsync<DatabaseBackupHistoryDto>())!;

            var newCreateResp = await SendWithIdentityAsync(
                client,
                HttpMethod.Post,
                "/api/v1/admin/database-backup/create",
                superAdminId,
                DefaultRoleNames.SuperAdmin,
                superCsrf,
                JsonContent.Create(new CreateDatabaseBackupRequest(null, "new_snapshot.bak", "Newer snapshot", true)));
            newCreateResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var newBackup = (await newCreateResp.Content.ReadFromJsonAsync<DatabaseBackupHistoryDto>())!;

            File.Exists(oldBackup.FilePath).Should().BeTrue();
            File.Exists(newBackup.FilePath).Should().BeTrue();

            // Non-SuperAdmin roles (including CredentialingAdmin & ComplianceAuditor) must get 403 Forbidden
            string[] nonSuperAdminRoles =
            [
                DefaultRoleNames.CredentialingAdmin,
                DefaultRoleNames.ComplianceAuditor,
                DefaultRoleNames.CvoSpecialist,
                DefaultRoleNames.PsvVerifier,
                DefaultRoleNames.ReadOnlyViewer,
            ];

            foreach (var roleName in nonSuperAdminRoles)
            {
                var userId = roleUserIds[roleName];
                var csrf = await GetCsrfPairAsync(client, userId, roleName);

                var delBakResp = await SendWithIdentityAsync(
                    client,
                    HttpMethod.Delete,
                    $"/api/v1/admin/database-backup/{oldBackup.Id}",
                    userId,
                    roleName,
                    csrf,
                    JsonContent.Create(new DeleteDatabaseBackupRequest("Unauthorized cleanup attempt", true)));
                delBakResp.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"{roleName} must not delete backups");

                var bulkDelBakResp = await SendWithIdentityAsync(
                    client,
                    HttpMethod.Delete,
                    "/api/v1/admin/database-backup/bulk",
                    userId,
                    roleName,
                    csrf,
                    JsonContent.Create(new BulkDeleteDatabaseBackupsRequest([oldBackup.Id], "Unauthorized bulk cleanup", true)));
                bulkDelBakResp.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"{roleName} must not bulk-delete backups");

                var purgeAuditResp = await SendWithIdentityAsync(
                    client,
                    HttpMethod.Delete,
                    "/api/v1/audit",
                    userId,
                    roleName,
                    csrf,
                    JsonContent.Create(new PurgeAuditLogsRequest(DateTime.UtcNow.AddDays(1), null, "Unauthorized audit purge")));
                purgeAuditResp.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"{roleName} must not purge audit logs");
            }

            // SuperAdmin deletes old backup & its .bak file while keeping newer snapshot
            var superDeleteBakResp = await SendWithIdentityAsync(
                client,
                HttpMethod.Delete,
                $"/api/v1/admin/database-backup/{oldBackup.Id}",
                superAdminId,
                DefaultRoleNames.SuperAdmin,
                superCsrf,
                JsonContent.Create(new DeleteDatabaseBackupRequest("Removing obsolete snapshot while retaining latest", true)));
            superDeleteBakResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var delPayload = (await superDeleteBakResp.Content.ReadFromJsonAsync<DeleteDatabaseBackupResponse>())!;
            delPayload.DeletedId.Should().Be(oldBackup.Id);
            delPayload.FileDeleted.Should().BeTrue();
            delPayload.AuditEventId.Should().NotBeNull();
            File.Exists(oldBackup.FilePath).Should().BeFalse();
            File.Exists(newBackup.FilePath).Should().BeTrue();

            // SuperAdmin purges the older audit event(s) and verifies immutable purge entry + intact hash chain
            var auditBeforePurgeResp = await SendWithIdentityAsync(
                client,
                HttpMethod.Get,
                "/api/v1/audit?page=1&pageSize=50",
                superAdminId,
                DefaultRoleNames.SuperAdmin);
            auditBeforePurgeResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var auditBeforePage = (await auditBeforePurgeResp.Content.ReadFromJsonAsync<PagedResult<AuditEventSummaryDto>>())!;
            auditBeforePage.Items.Should().HaveCountGreaterThanOrEqualTo(3);

            var oldestEventId = auditBeforePage.Items.OrderBy(e => e.SequenceNumber).First().EventId;
            var purgeResp = await SendWithIdentityAsync(
                client,
                HttpMethod.Delete,
                "/api/v1/audit",
                superAdminId,
                DefaultRoleNames.SuperAdmin,
                superCsrf,
                JsonContent.Create(new PurgeAuditLogsRequest(null, [oldestEventId], "Prune oldest audit entry to keep DB lightweight")));
            purgeResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var purgePayload = (await purgeResp.Content.ReadFromJsonAsync<PurgeAuditLogsResponse>())!;
            purgePayload.DeletedCount.Should().Be(1);
            purgePayload.PurgeAuditEventId.Should().NotBeEmpty();

            var verifyResp = await SendWithIdentityAsync(
                client,
                HttpMethod.Get,
                "/api/v1/audit/verify-chain",
                superAdminId,
                DefaultRoleNames.SuperAdmin);
            verifyResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var verifyPayload = (await verifyResp.Content.ReadFromJsonAsync<AuditChainVerificationResponse>())!;
            verifyPayload.IsValid.Should().BeTrue($"BrokenAt={verifyPayload.BrokenAtSequenceNumber}, Verified={verifyPayload.VerifiedCount}");
            verifyPayload.BrokenAtSequenceNumber.Should().BeNull();
            verifyPayload.VerifiedCount.Should().BeGreaterThanOrEqualTo(3);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [TestMethod]
    public async Task DatabaseBackupEndpoints_With_ContainerMapping_Should_Translate_SqlPaths_And_Download_From_Host()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"medisync-it-dockerbak-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var recordedSqlPaths = new List<string>();
            await using var app = await BuildTestApiAppAsync(
                tempDir,
                new Dictionary<string, string?>
                {
                    ["DatabaseBackup:HostBackupDirectory"] = tempDir,
                    ["DatabaseBackup:ContainerBackupDirectory"] = "/var/opt/mssql/backups",
                },
                onBackup: sqlPath =>
                {
                    recordedSqlPaths.Add(sqlPath);
                    var relative = sqlPath["/var/opt/mssql/backups/".Length..].Replace('/', Path.DirectorySeparatorChar);
                    File.WriteAllBytes(Path.Combine(tempDir, relative), [42, 43, 44, 45]);
                },
                onRestore: sqlPath => recordedSqlPaths.Add(sqlPath));

            var client = app.GetTestClient();
            client.BaseAddress = new Uri("https://localhost");

            Guid superAdminId;
            using (var scope = app.Services.CreateScope())
            {
                var identityDb = scope.ServiceProvider.GetRequiredService<IdentityAccessDbContext>();
                var seeder = scope.ServiceProvider.GetRequiredService<IdentityAccessSeeder>();
                await seeder.SeedAsync(CancellationToken.None);
                var users = await SeedUsersPerRoleAsync(identityDb);
                superAdminId = users[DefaultRoleNames.SuperAdmin];
            }

            var csrf = await GetCsrfPairAsync(client, superAdminId, DefaultRoleNames.SuperAdmin);

            var createResp = await SendWithIdentityAsync(
                client,
                HttpMethod.Post,
                "/api/v1/admin/database-backup/create",
                superAdminId,
                DefaultRoleNames.SuperAdmin,
                csrf,
                JsonContent.Create(new CreateDatabaseBackupRequest(null, "container_snap.bak", "Docker mount integration test", true)));
            createResp.StatusCode.Should().Be(HttpStatusCode.OK);

            var createdDto = await createResp.Content.ReadFromJsonAsync<DatabaseBackupHistoryDto>();
            createdDto.Should().NotBeNull();
            createdDto!.FilePath.Should().Be(Path.Combine(tempDir, "container_snap.bak"));
            createdDto.FileSizeBytes.Should().Be(4);
            recordedSqlPaths.Should().Contain("/var/opt/mssql/backups/container_snap.bak");

            var downloadResp = await SendWithIdentityAsync(
                client,
                HttpMethod.Get,
                $"/api/v1/admin/database-backup/{createdDto.Id}/download",
                superAdminId,
                DefaultRoleNames.SuperAdmin);
            downloadResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var downloadedBytes = await downloadResp.Content.ReadAsByteArrayAsync();
            downloadedBytes.Should().Equal(42, 43, 44, 45);

            var restoreResp = await SendWithIdentityAsync(
                client,
                HttpMethod.Post,
                "/api/v1/admin/database-backup/restore",
                superAdminId,
                DefaultRoleNames.SuperAdmin,
                csrf,
                JsonContent.Create(new RestoreDatabaseBackupRequest(createdDto.FilePath, "Verify container restore translation")));
            restoreResp.StatusCode.Should().Be(HttpStatusCode.OK);
            recordedSqlPaths.Count(p => p == "/var/opt/mssql/backups/container_snap.bak").Should().Be(2);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static async Task<WebApplication> BuildTestApiAppAsync(string backupTempDir) =>
        await BuildTestApiAppAsync(backupTempDir, null, null, null);

    private static async Task<WebApplication> BuildTestApiAppAsync(
        string backupTempDir,
        IReadOnlyDictionary<string, string?>? extraConfig,
        Action<string>? onBackup,
        Action<string>? onRestore)
    {
        var tag = Guid.NewGuid().ToString("N");
        var configValues = new Dictionary<string, string?>
        {
            ["ConnectionStrings:MediSyncDb"] = "Server=localhost;Database=MediSync_Test;Trusted_Connection=True;",
            ["DatabaseBackup:BackupDirectory"] = backupTempDir,
        };
        if (extraConfig is not null)
        {
            foreach (var pair in extraConfig)
            {
                configValues[pair.Key] = pair.Value;
            }
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configValues)
            .Build();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddConfiguration(configuration);

        builder.Services.AddCommonApplication();
        builder.Services.AddCommonInfrastructure();

        builder.Services.AddIdentityAccessModule(builder.Configuration);
        builder.Services.AddActivityAuditModule(builder.Configuration);

        builder.Services.RemoveAll<IDbContextOptionsConfiguration<IdentityAccessDbContext>>();
        builder.Services.RemoveAll<DbContextOptions<IdentityAccessDbContext>>();
        builder.Services.RemoveAll<IDbContextOptionsConfiguration<ActivityAuditDbContext>>();
        builder.Services.RemoveAll<DbContextOptions<ActivityAuditDbContext>>();

        builder.Services.AddDbContext<IdentityAccessDbContext>(options =>
            options.UseInMemoryDatabase($"it-rbac-id-{tag}"));
        builder.Services.AddDbContext<ActivityAuditDbContext>(options =>
            options.UseInMemoryDatabase($"it-rbac-aud-{tag}"));

        var sqlExecutor = Substitute.For<ISqlDatabaseBackupExecutor>();
        sqlExecutor
            .ExecuteBackupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var targetPath = call.ArgAt<string>(2);
                if (onBackup is not null)
                {
                    onBackup(targetPath);
                }
                else
                {
                    File.WriteAllBytes(targetPath, [1, 2, 3, 4]);
                }

                return Task.CompletedTask;
            });
        sqlExecutor
            .ExecuteRestoreAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                onRestore?.Invoke(call.ArgAt<string>(2));
                return Task.CompletedTask;
            });
        builder.Services.AddSingleton(sqlExecutor);

        builder.Services.AddAuthentication("TestScheme")
            .AddScheme<AuthenticationSchemeOptions, TestHeaderAuthHandler>("TestScheme", _ => { });
        builder.Services.PostConfigure<AuthenticationOptions>(options =>
        {
            options.DefaultAuthenticateScheme = "TestScheme";
            options.DefaultChallengeScheme = "TestScheme";
            options.DefaultForbidScheme = "TestScheme";
            options.DefaultScheme = "TestScheme";
        });

        builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblies(
            IdentityAccessFeaturesAssembly.Reference,
            ActivityAuditFeaturesAssembly.Reference,
            typeof(IdentityAccessModuleExtensions).Assembly));

        builder.Services.AddApiEndpointsFromAssemblies(
            IdentityAccessFeaturesAssembly.Reference,
            ActivityAuditFeaturesAssembly.Reference);

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMiddleware<ApiCsrfValidationMiddleware>();

        app.MapGet("/test/csrf", (IAntiforgery antiforgery, HttpContext httpContext) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(httpContext);
            return Results.Ok(new { token = tokens.RequestToken });
        }).AllowAnonymous();

        var apiGroup = app.MapGroup("/api/v1");
        app.MapRegisteredApiEndpoints(apiGroup);

        await app.StartAsync();
        return app;
    }

    private static async Task<Dictionary<string, Guid>> SeedUsersPerRoleAsync(IdentityAccessDbContext dbContext)
    {
        var result = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var rolesByName = await dbContext.Roles.ToDictionaryAsync(r => r.Name!, StringComparer.Ordinal);

        var seededSuperAdmin = await dbContext.Users.SingleAsync(u => u.Email == "aswin@medisync.local");
        result[DefaultRoleNames.SuperAdmin] = seededSuperAdmin.Id;

        string[] otherRoles =
        [
            DefaultRoleNames.CredentialingAdmin,
            DefaultRoleNames.CvoSpecialist,
            DefaultRoleNames.PsvVerifier,
            DefaultRoleNames.ComplianceAuditor,
            DefaultRoleNames.ReadOnlyViewer,
        ];

        foreach (var roleName in otherRoles)
        {
            var userId = Guid.NewGuid();
            var email = $"{roleName.ToLowerInvariant()}@medisync.local";
            dbContext.Users.Add(new ApplicationUser
            {
                Id = userId,
                UserName = email,
                NormalizedUserName = email.ToUpperInvariant(),
                Email = email,
                NormalizedEmail = email.ToUpperInvariant(),
                FullName = $"{roleName} User",
                IsActive = true,
                EmailConfirmed = true,
            });
            dbContext.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<Guid>
            {
                UserId = userId,
                RoleId = rolesByName[roleName].Id,
            });
            result[roleName] = userId;
        }

        await dbContext.SaveChangesAsync();
        return result;
    }

    private static async Task<(string CookieHeader, string Token)> GetCsrfPairAsync(
        HttpClient client,
        Guid userId,
        string roleName)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/test/csrf");
        request.Headers.Add("X-Test-UserId", userId.ToString("D"));
        request.Headers.Add("X-Test-Role", roleName);
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var cookieHeader = string.Join("; ", response.Headers.GetValues("Set-Cookie")
            .Select(raw => raw.Split(';', 2)[0]));
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        var token = json.GetProperty("token").GetString()!;
        return (cookieHeader, token);
    }

    private static async Task<HttpResponseMessage> SendWithIdentityAsync(
        HttpClient client,
        HttpMethod method,
        string url,
        Guid userId,
        string roleName,
        (string CookieHeader, string Token)? csrfPair = null,
        HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Add("X-Test-UserId", userId.ToString("D"));
        request.Headers.Add("X-Test-Role", roleName);
        if (csrfPair is not null)
        {
            request.Headers.Add("Cookie", csrfPair.Value.CookieHeader);
            request.Headers.Add("X-CSRF-TOKEN", csrfPair.Value.Token);
        }
        request.Content = content;
        return await client.SendAsync(request);
    }

    [TestMethod]
    public void UtcDateTimeJsonConverters_And_DbContexts_Should_Normalize_And_Serialize_Utc_With_Z_Suffix()
    {
        var jsonOptions = new System.Text.Json.JsonSerializerOptions();
        jsonOptions.Converters.Add(new Modules.Common.API.Serialization.UtcDateTimeJsonConverter());
        jsonOptions.Converters.Add(new Modules.Common.API.Serialization.UtcDateTimeOffsetJsonConverter());

        var unspecified = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Unspecified);
        var serializedDateTime = System.Text.Json.JsonSerializer.Serialize(unspecified, jsonOptions);
        serializedDateTime.Should().Be("\"2026-12-15T12:00:00.0000000Z\"");

        var nonZeroOffset = new DateTimeOffset(2026, 12, 15, 17, 30, 0, TimeSpan.FromHours(5.5));
        var serializedOffset = System.Text.Json.JsonSerializer.Serialize(nonZeroOffset, jsonOptions);
        serializedOffset.Should().Be("\"2026-12-15T12:00:00.0000000Z\"");

        var roundTripped = System.Text.Json.JsonSerializer.Deserialize<DateTime>("\"2026-12-15T12:00:00\"", jsonOptions);
        roundTripped.Kind.Should().Be(DateTimeKind.Utc);

        var dbOptions = new DbContextOptionsBuilder<Modules.ActivityAudit.Infrastructure.Persistence.ActivityAuditDbContext>()
            .UseInMemoryDatabase($"utc-conv-{Guid.NewGuid():N}")
            .Options;
        using var auditDb = new Modules.ActivityAudit.Infrastructure.Persistence.ActivityAuditDbContext(dbOptions);
        var timestampProp = auditDb.Model
            .FindEntityType(typeof(Modules.ActivityAudit.Domain.Entities.ActivityEventEntity))!
            .FindProperty(nameof(Modules.ActivityAudit.Domain.Entities.ActivityEventEntity.TimestampUtc))!;
        timestampProp.GetValueConverter().Should().BeOfType<Modules.Common.Infrastructure.Persistence.UtcDateTimeConverter>();
    }

    private sealed class TestHeaderAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-UserId", out var userIdValues) ||
                !Request.Headers.TryGetValue("X-Test-Role", out var roleValues))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var userId = userIdValues.ToString();
            var roleName = roleValues.ToString();
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Email, $"{roleName.ToLowerInvariant()}@medisync.local"),
                new Claim(ClaimTypes.Name, $"{roleName.ToLowerInvariant()}@medisync.local"),
                new Claim(ClaimTypes.Role, roleName),
            };
            var identity = new ClaimsIdentity(claims, Scheme.Name);
            var principal = new ClaimsPrincipal(identity);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }
}
