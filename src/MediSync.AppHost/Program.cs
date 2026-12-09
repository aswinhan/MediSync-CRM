var builder = DistributedApplication.CreateBuilder(args);

var sqlPassword = builder.AddParameter("sql-password", secret: true);

var sqlServer = builder.AddSqlServer("medisync-sql", password: sqlPassword, port: 14333)
    .WithImageTag("2025-latest")
    .WithDataVolume("medisync-sql-data")
    .WithLifetime(ContainerLifetime.Persistent);

var mediSyncDatabase = sqlServer.AddDatabase("MediSyncDb");

var redisCache = builder.AddRedis("medisync-redis");

var storageAccount = builder.AddAzureStorage("medisync-storage")
    .RunAsEmulator();

var documentsContainer = storageAccount.AddBlobContainer("credentialing-documents");

var apiService = builder.AddDotnetProject("medisync-api", "../MediSync.Host/MediSync.Host.csproj")
    .WithReference(mediSyncDatabase)
    .WithReference(redisCache)
    .WithReference(documentsContainer)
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
