var builder = DistributedApplication.CreateBuilder(args);

var defaultHostBackupDirectory = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "..", "backups"));
var configuredHostBackupDirectory = builder.Configuration["DatabaseBackup:BackupDirectory"];
var hostBackupDirectory = Path.GetFullPath(
    string.IsNullOrWhiteSpace(configuredHostBackupDirectory)
        ? defaultHostBackupDirectory
        : configuredHostBackupDirectory.Trim());
var configuredContainerBackupDirectory = builder.Configuration["DatabaseBackup:ContainerBackupDirectory"];
var containerBackupDirectory = string.IsNullOrWhiteSpace(configuredContainerBackupDirectory)
    ? "/var/opt/mssql/backups"
    : configuredContainerBackupDirectory.Trim();

Directory.CreateDirectory(hostBackupDirectory);

var sqlPassword = builder.AddParameter("sql-password", secret: true);

var sqlServer = builder.AddSqlServer("medisync-sql", password: sqlPassword, port: 14333)
    .WithImageTag("2025-latest")
    .WithDataVolume("medisync-sql-data")
    .WithBindMount(hostBackupDirectory, containerBackupDirectory, isReadOnly: false)
    .WithLifetime(ContainerLifetime.Persistent);

var mediSyncDatabase = sqlServer.AddDatabase("MediSyncDb");

var redisCache = builder.AddRedis("medisync-redis")
    .WithDataVolume("medisync-redis-data")
    .WithLifetime(ContainerLifetime.Persistent);

var storageAccount = builder.AddAzureStorage("medisync-storage")
    .RunAsEmulator(azurite => azurite
        .WithDataVolume("medisync-azurite-data")
        .WithLifetime(ContainerLifetime.Persistent));

var documentsContainer = storageAccount.AddBlobContainer("credentialing-documents");

var apiService = builder.AddDotnetProject("medisync-api", "../MediSync.Host/MediSync.Host.csproj")
    .WithReference(mediSyncDatabase)
    .WithReference(redisCache)
    .WithReference(documentsContainer)
    .WithEnvironment("DatabaseBackup__BackupDirectory", hostBackupDirectory)
    .WithEnvironment("DatabaseBackup__HostBackupDirectory", hostBackupDirectory)
    .WithEnvironment("DatabaseBackup__ContainerBackupDirectory", containerBackupDirectory)
    .WaitFor(mediSyncDatabase)
    .WaitFor(redisCache)
    .WaitFor(documentsContainer);

// Path is relative to src/MediSync.AppHost -> repository root ui/ Vite frontend.
builder.AddViteApp("medisync-ui", "../../ui")
    .WithReference(apiService)
    .WithEndpoint("http", endpoint =>
    {
        endpoint.Port = 5173;
    })
    .WithExternalHttpEndpoints()
    .WaitFor(apiService);

builder.Build().Run();
