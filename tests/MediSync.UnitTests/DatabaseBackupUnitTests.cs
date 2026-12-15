using Modules.ActivityAudit.Domain.Enums;
using Modules.ActivityAudit.Features.Abstractions;
using Modules.ActivityAudit.Infrastructure.Abstractions;

namespace MediSync.UnitTests;

[TestClass]
public sealed class DatabaseBackupUnitTests
{
    private string _tempRoot = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"medisync-bak-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [TestMethod]
    public void ResolveDatabaseName_And_QuoteSqlIdentifier_Should_Resolve_Dynamically_And_Escape_Brackets()
    {
        DatabaseBackupPathValidator.ResolveDatabaseName(null).Should().Be("MediSyncDb");
        DatabaseBackupPathValidator.ResolveDatabaseName("Server=(localdb)\\mssqllocaldb;Trusted_Connection=True;")
            .Should().Be("MediSyncDb");
        DatabaseBackupPathValidator.ResolveDatabaseName("Server=sql01;Database=MediSync_Prod_04;Trusted_Connection=True;")
            .Should().Be("MediSync_Prod_04");
        DatabaseBackupPathValidator.ResolveDatabaseName("Server=sql01;Initial Catalog=My]CustomDb;Trusted_Connection=True;")
            .Should().Be("My]CustomDb");

        DatabaseBackupPathValidator.QuoteSqlIdentifier("MediSyncDb").Should().Be("[MediSyncDb]");
        DatabaseBackupPathValidator.QuoteSqlIdentifier("My]CustomDb").Should().Be("[My]]CustomDb]");
        DatabaseBackupPathValidator.BuildConfirmationPhrase("MediSync_Prod_04").Should().Be("RESTORE MEDISYNC_PROD_04");
    }

    [TestMethod]
    public void DefaultFilename_And_PathValidation_Should_Reject_Traversal_And_NonBak_Extensions()
    {
        var fixedUtc = new DateTime(2026, 12, 15, 14, 30, 45, DateTimeKind.Utc);
        var defaultNameResult = DatabaseBackupPathValidator.ResolveBackupFileName(
            null,
            "MediSync_Prod",
            fixedUtc);

        defaultNameResult.IsSuccess.Should().BeTrue();
        defaultNameResult.Value.Should().Be("MediSync_Prod_20261215_143045.bak");

        var nonBakName = DatabaseBackupPathValidator.ResolveBackupFileName(
            "snapshot.zip",
            "MediSyncDb",
            fixedUtc);
        nonBakName.IsFailure.Should().BeTrue();
        nonBakName.Error.Code.Should().Be("DatabaseBackup.InvalidExtension");

        var traversalFileName = DatabaseBackupPathValidator.ValidateExplicitBackupFileName("../evil.bak");
        traversalFileName.IsFailure.Should().BeTrue();

        var traversalDir = DatabaseBackupPathValidator.ValidateDirectoryPath(
            Path.Combine(_tempRoot, "..", "escape"),
            [_tempRoot]);
        traversalDir.IsFailure.Should().BeTrue();
        traversalDir.Error.Code.Should().Be("DatabaseBackup.PathTraversalBlocked");

        var outsideRootDir = DatabaseBackupPathValidator.ValidateDirectoryPath(
            Path.Combine(Path.GetTempPath(), "outside-dir"),
            [_tempRoot]);
        outsideRootDir.IsFailure.Should().BeTrue();
        outsideRootDir.Error.Code.Should().Be("DatabaseBackup.PathOutsideAllowedRoots");

        var traversalExisting = DatabaseBackupPathValidator.ValidateExistingBackupFilePath(
            Path.Combine(_tempRoot, "..", "secret.bak"),
            [_tempRoot]);
        traversalExisting.IsFailure.Should().BeTrue();
        traversalExisting.Error.Code.Should().Be("DatabaseBackup.PathTraversalBlocked");

        var nonBakExisting = DatabaseBackupPathValidator.ValidateExistingBackupFilePath(
            Path.Combine(_tempRoot, "not-a-backup.sql"),
            [_tempRoot]);
        nonBakExisting.IsFailure.Should().BeTrue();
        nonBakExisting.Error.Code.Should().Be("DatabaseBackup.InvalidExtension");

        if (OperatingSystem.IsWindows())
        {
            var rootDirectoryResult = DatabaseBackupPathValidator.ValidateDirectoryPath(
                @"D:\",
                [@"D:\MediSyncBackups", _tempRoot]);
            rootDirectoryResult.IsFailure.Should().BeTrue();
            rootDirectoryResult.Error.Code.Should().Be("DatabaseBackup.DriveRootNotAllowed");

            var bareDriveResult = DatabaseBackupPathValidator.ValidateDirectoryPath(
                "D:",
                [@"D:\MediSyncBackups", _tempRoot]);
            bareDriveResult.IsFailure.Should().BeTrue();
            bareDriveResult.Error.Code.Should().Be("DatabaseBackup.DriveRootNotAllowed");

            var validSubdirResult = DatabaseBackupPathValidator.ValidateDirectoryPath(
                @"D:\MediSyncBackups\Subfolder",
                [@"D:\MediSyncBackups"]);
            validSubdirResult.IsSuccess.Should().BeTrue();
        }
    }

    [TestMethod]
    public void RoleSeeding_Should_Grant_DatabaseBackupManage_Only_To_SuperAdmin_And_CredentialingAdmin()
    {
        var rolesWithBackup = DefaultRoleNames.DefaultRoles
            .Where(role => role.PermissionCodes.Contains(Permissions.DatabaseBackupManage))
            .Select(role => role.Name)
            .ToArray();

        rolesWithBackup.Should().BeEquivalentTo(
            DefaultRoleNames.SuperAdmin,
            DefaultRoleNames.CredentialingAdmin);

        Permissions.Definitions
            .Single(def => def.Code == Permissions.DatabaseBackupManage)
            .Description.Should()
            .NotContainEquivalentOf("Hospital")
            .And.NotContainEquivalentOf("Clinical");
    }

    [TestMethod]
    public async Task CreateBackup_Restore_ListFiles_And_Download_Should_Persist_History_And_Emit_Audit()
    {
        var (service, dbContext, sqlExecutor) = CreateServiceHarness("Server=localhost;Database=MediSync_TestDb;Trusted_Connection=True;");
        await using var _ = dbContext;

        var actor = new DatabaseBackupActorContext(
            Guid.NewGuid(),
            "aswin@medisync.local",
            "SuperAdmin",
            "127.0.0.1",
            "corr-bak-01");

        sqlExecutor
            .ExecuteBackupAsync(
                Arg.Any<string>(),
                "[MediSync_TestDb]",
                Arg.Any<string>(),
                true,
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var targetDiskPath = callInfo.ArgAt<string>(2);
                File.WriteAllBytes(targetDiskPath, [1, 2, 3, 4, 5, 6]);
                return Task.CompletedTask;
            });

        var createResult = await service.CreateBackupAsync(
            new CreateDatabaseBackupRequest(null, null, "Nightly pre-release backup", UseCompression: true),
            actor,
            CancellationToken.None);

        createResult.IsSuccess.Should().BeTrue();
        createResult.Value.FileName.Should().StartWith("MediSync_TestDb_").And.EndWith(".bak");
        createResult.Value.FileSizeBytes.Should().Be(6);
        createResult.Value.Operation.Should().Be(DatabaseBackupOperationCode.Backup);
        createResult.Value.Status.Should().Be(DatabaseBackupStatusCode.Succeeded);
        createResult.Value.AuditEventId.Should().NotBeNull();

        var filesResult = await service.ListBackupFilesAsync(null, CancellationToken.None);
        filesResult.IsSuccess.Should().BeTrue();
        filesResult.Value.DatabaseName.Should().Be("MediSync_TestDb");
        filesResult.Value.ConfirmationPhrase.Should().Be("RESTORE MEDISYNC_TESTDB");
        filesResult.Value.Files.Should().ContainSingle(f => f.FileName == createResult.Value.FileName);

        var downloadResult = await service.GetDownloadDescriptorAsync(createResult.Value.Id, CancellationToken.None);
        downloadResult.IsSuccess.Should().BeTrue();
        downloadResult.Value.FileName.Should().Be(createResult.Value.FileName);

        var missingReasonRestore = await service.RestoreFromExistingFileAsync(
            createResult.Value.FilePath,
            "   ",
            actor,
            CancellationToken.None);
        missingReasonRestore.IsFailure.Should().BeTrue();
        missingReasonRestore.Error.Code.Should().Be("DatabaseBackup.ReasonRequired");

        var restoreResult = await service.RestoreFromExistingFileAsync(
            createResult.Value.FilePath,
            "Rollback after failed schema test",
            actor,
            CancellationToken.None);

        restoreResult.IsSuccess.Should().BeTrue();
        restoreResult.Value.Operation.Should().Be(DatabaseBackupOperationCode.Restore);
        restoreResult.Value.Status.Should().Be(DatabaseBackupStatusCode.Succeeded);
        restoreResult.Value.AuditEventId.Should().NotBeNull();

        await sqlExecutor.Received(1).ExecuteRestoreAsync(
            Arg.Is<string>(cs => cs.Contains("Initial Catalog=master", StringComparison.OrdinalIgnoreCase)),
            "[MediSync_TestDb]",
            createResult.Value.FilePath,
            Arg.Any<CancellationToken>());

        // Upload restore failure records Failed history + RestoreFailed audit
        sqlExecutor
            .ExecuteRestoreAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("Simulated SQL restore error")));

        await using var uploadStream = new MemoryStream([9, 8, 7]);
        var failedUploadRestore = await service.RestoreFromUploadedStreamAsync(
            "manual_upload.bak",
            uploadStream,
            "Manual recovery attempt",
            actor,
            CancellationToken.None);

        failedUploadRestore.IsFailure.Should().BeTrue();
        failedUploadRestore.Error.Code.Should().Be("DatabaseBackup.RestoreFailed");

        var historyPaged = await service.GetHistoryAsync(
            new DatabaseBackupHistoryQuery(null, null, null, Page: 1, PageSize: 10),
            CancellationToken.None);
        historyPaged.IsSuccess.Should().BeTrue();
        historyPaged.Value.TotalCount.Should().Be(3);

        var failedOnly = await service.GetHistoryAsync(
            new DatabaseBackupHistoryQuery(null, DatabaseBackupOperationCode.Restore, DatabaseBackupStatusCode.Failed),
            CancellationToken.None);
        failedOnly.Value.Items.Should().ContainSingle(i =>
            i.FileName == "manual_upload.bak" &&
            i.ErrorMessage!.Contains("Simulated SQL restore error", StringComparison.Ordinal));

        var detailResult = await dbContext.DatabaseBackupHistory.CountAsync();
        detailResult.Should().Be(3);

        var auditEvents = await dbContext.ActivityEvents.OrderBy(e => e.SequenceNumber).ToListAsync();
        auditEvents.Should().HaveCount(3);
        auditEvents.Should().OnlyContain(e => e.Category == AuditCategory.DatabaseMaintenance);
        auditEvents.Select(e => e.Action).Should().Equal(
            AuditAction.BackupCreated,
            AuditAction.DatabaseRestored,
            AuditAction.RestoreFailed);
    }

    [TestMethod]
    public async Task ListBackupFiles_Should_AutoCreate_Directory_And_Missing_Bak_Should_Return_NotFound_On_Download_And_Restore()
    {
        var freshSubdir = Path.Combine(_tempRoot, "auto-created-backups");
        var dbOptions = new DbContextOptionsBuilder<ActivityAuditDbContext>()
            .UseInMemoryDatabase($"bak-missing-{Guid.NewGuid():N}")
            .Options;
        await using var dbContext = new ActivityAuditDbContext(dbOptions);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:MediSyncDb"] = "Server=(localdb)\\mssqllocaldb;Database=MediSync_TestDb;Trusted_Connection=True;",
                ["DatabaseBackup:BackupDirectory"] = freshSubdir,
                ["DatabaseBackup:AllowedRoots"] = freshSubdir,
            })
            .Build();

        var memoryCache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var dateTimeProvider = Substitute.For<IDateTimeProvider>();
        dateTimeProvider.UtcNow.Returns(new DateTime(2026, 12, 15, 14, 0, 0, DateTimeKind.Utc));

        var auditModuleApi = new AuditModuleApi(
            dbContext,
            memoryCache,
            new JsonDiffEngine(),
            dateTimeProvider);

        var sqlExecutor = Substitute.For<ISqlDatabaseBackupExecutor>();
        var service = new DatabaseBackupService(
            dbContext,
            auditModuleApi,
            sqlExecutor,
            config,
            dateTimeProvider);

        Directory.Exists(freshSubdir).Should().BeFalse();
        var listResult = await service.ListBackupFilesAsync(null, CancellationToken.None);
        listResult.IsSuccess.Should().BeTrue();
        Directory.Exists(freshSubdir).Should().BeTrue();

        var missingPath = Path.Combine(freshSubdir, "deleted_snapshot.bak");
        var missingRestore = await service.RestoreFromExistingFileAsync(
            missingPath,
            "Verify 404 on missing bak",
            new DatabaseBackupActorContext(Guid.NewGuid(), "admin@medisync.local", "SuperAdmin", "127.0.0.1", "corr-missing"),
            CancellationToken.None);

        missingRestore.IsFailure.Should().BeTrue();
        missingRestore.Error.Type.Should().Be(ErrorType.NotFound);
        missingRestore.Error.Code.Should().Be("DatabaseBackup.FileNotFound");

        var missingHistoryId = Guid.NewGuid();
        dbContext.DatabaseBackupHistory.Add(
            Modules.ActivityAudit.Domain.Entities.DatabaseBackupHistoryEntity.Create(
                missingHistoryId,
                new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc),
                DatabaseBackupOperation.Backup,
                "deleted_snapshot.bak",
                missingPath,
                1024,
                "admin@medisync.local",
                null,
                DatabaseBackupStatus.Succeeded,
                null,
                null));
        await dbContext.SaveChangesAsync();

        var missingDownload = await service.GetDownloadDescriptorAsync(missingHistoryId, CancellationToken.None);
        missingDownload.IsFailure.Should().BeTrue();
        missingDownload.Error.Type.Should().Be(ErrorType.NotFound);
        missingDownload.Error.Code.Should().Be("DatabaseBackup.FileNotFound");
    }

    private (DatabaseBackupService Service, ActivityAuditDbContext DbContext, ISqlDatabaseBackupExecutor Executor)
        CreateServiceHarness(string connectionString)
    {
        var dbOptions = new DbContextOptionsBuilder<ActivityAuditDbContext>()
            .UseInMemoryDatabase($"bak-unit-{Guid.NewGuid():N}")
            .Options;
        var dbContext = new ActivityAuditDbContext(dbOptions);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:MediSyncDb"] = connectionString,
                ["DatabaseBackup:BackupDirectory"] = _tempRoot,
            })
            .Build();

        var memoryCache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var dateTimeProvider = Substitute.For<IDateTimeProvider>();
        dateTimeProvider.UtcNow.Returns(new DateTime(2026, 12, 15, 14, 0, 0, DateTimeKind.Utc));

        var auditModuleApi = new AuditModuleApi(
            dbContext,
            memoryCache,
            new JsonDiffEngine(),
            dateTimeProvider);

        var sqlExecutor = Substitute.For<ISqlDatabaseBackupExecutor>();
        var service = new DatabaseBackupService(
            dbContext,
            auditModuleApi,
            sqlExecutor,
            config,
            dateTimeProvider);

        return (service, dbContext, sqlExecutor);
    }
}
