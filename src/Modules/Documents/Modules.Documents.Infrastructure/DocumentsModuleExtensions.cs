using Azure.Storage.Blobs;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Modules.Common.Infrastructure.Persistence;
using Modules.Common.Infrastructure.Persistence.Interceptors;
using Modules.Documents.Features;
using Modules.Documents.Features.Abstractions;
using Modules.Documents.Infrastructure.Abstractions;
using Modules.Documents.Infrastructure.Persistence;
using Modules.Documents.Infrastructure.Services;
using Modules.Documents.Infrastructure.Storage;
using Modules.Documents.PublicApi.Abstractions;

namespace Modules.Documents.Infrastructure;

public static class DocumentsModuleExtensions
{
    public static IServiceCollection AddDocumentsModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDocumentsFeatures();
        services.AddDataProtection();

        var connectionString = configuration.GetConnectionString("MediSyncDb")
            ?? "Server=(localdb)\\mssqllocaldb;Database=MediSyncDb;Trusted_Connection=True;TrustServerCertificate=True;";

        services.AddDbContext<DocumentsDbContext>((serviceProvider, optionsBuilder) =>
        {
            optionsBuilder
                .UseMediSyncSqlServer(connectionString, DocumentsDbContext.SchemaName)
                .AddInterceptors(
                    serviceProvider.GetRequiredService<AuditableInterceptor>(),
                    serviceProvider.GetRequiredService<SoftDeleteInterceptor>());
        });

        services.AddScoped<IDocumentsUnitOfWork>(serviceProvider =>
            serviceProvider.GetRequiredService<DocumentsDbContext>());

        services.TryAddSingleton<IDocumentBinaryStore>(serviceProvider =>
        {
            var dataProtectionProvider = serviceProvider.GetRequiredService<IDataProtectionProvider>();
            var blobContainerClient = serviceProvider.GetService<BlobContainerClient>();
            if (blobContainerClient is not null)
            {
                return new AzureBlobDocumentBinaryStore(blobContainerClient, dataProtectionProvider);
            }

            var blobServiceClient = serviceProvider.GetService<BlobServiceClient>();
            if (blobServiceClient is not null)
            {
                return new AzureBlobDocumentBinaryStore(blobServiceClient, dataProtectionProvider);
            }

            return new InMemoryEncryptedDocumentBinaryStore(dataProtectionProvider);
        });

        services.TryAddScoped<DocumentsModuleApi>();
        services.TryAddScoped<DocumentsWorkflowAndApiService>();
        services.TryAddScoped<IDocumentsModuleApi>(serviceProvider =>
            serviceProvider.GetRequiredService<DocumentsModuleApi>());
        services.TryAddScoped<IDocumentWorkflowService>(serviceProvider =>
            serviceProvider.GetRequiredService<DocumentsWorkflowAndApiService>());
        services.TryAddScoped<IDocumentsReadService>(serviceProvider =>
            serviceProvider.GetRequiredService<DocumentsWorkflowAndApiService>());

        return services;
    }
}
