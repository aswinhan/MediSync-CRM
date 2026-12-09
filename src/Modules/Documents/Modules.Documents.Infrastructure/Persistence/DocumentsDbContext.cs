using Microsoft.EntityFrameworkCore;
using Modules.Documents.Domain.Entities;
using Modules.Documents.Infrastructure.Abstractions;

namespace Modules.Documents.Infrastructure.Persistence;

public sealed class DocumentsDbContext(
    DbContextOptions<DocumentsDbContext> options)
    : DbContext(options), IDocumentsUnitOfWork
{
    public const string SchemaName = "documents";

    public DbSet<CredentialingDocumentEntity> CredentialingDocuments =>
        Set<CredentialingDocumentEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);

        modelBuilder.Entity<CredentialingDocumentEntity>(entityBuilder =>
        {
            entityBuilder.ToTable("CredentialingDocuments");

            entityBuilder.HasKey(document => document.Id);

            entityBuilder.Property(document => document.OwnerEntityType)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            entityBuilder.Property(document => document.ChildItemKey)
                .HasMaxLength(128);

            entityBuilder.Property(document => document.UcDocumentType)
                .HasConversion<string>()
                .HasMaxLength(80)
                .IsRequired();

            entityBuilder.Property(document => document.DocumentCategory)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            entityBuilder.Property(document => document.FileName)
                .HasMaxLength(260)
                .IsRequired();

            entityBuilder.Property(document => document.Sha256Hash)
                .HasMaxLength(64)
                .IsFixedLength()
                .IsRequired();

            entityBuilder.Property(document => document.BlobPath)
                .HasMaxLength(512)
                .IsRequired();

            entityBuilder.Property(document => document.DocumentStatus)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();

            entityBuilder.Property(document => document.SyncStatus)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();

            entityBuilder.Property(document => document.SalesforceContentVersionId)
                .HasMaxLength(18)
                .IsUnicode(false);

            entityBuilder.Property(document => document.UploadedByUserId)
                .IsRequired();

            entityBuilder.Property(document => document.UploadedByEmail)
                .HasMaxLength(256)
                .IsRequired();

            entityBuilder.Property(document => document.CreatedBy)
                .HasMaxLength(256);

            entityBuilder.Property(document => document.UpdatedBy)
                .HasMaxLength(256);

            entityBuilder.Property(document => document.DeletedBy)
                .HasMaxLength(256);

            entityBuilder.Property(document => document.DeletionReason)
                .HasMaxLength(500);

            entityBuilder.HasIndex(document => new
            {
                document.OwnerEntityType,
                document.OwnerEntityId,
                document.IsSuperseded,
            }).HasDatabaseName("IX_CredentialingDocuments_Owner_Superseded");

            entityBuilder.HasIndex(document => new
            {
                document.ExpirationDate,
                document.DocumentStatus,
            }).HasDatabaseName("IX_CredentialingDocuments_Expiration_Status");

            entityBuilder.HasIndex(document => new
            {
                document.IsSuperseded,
                document.DocumentCategory,
                document.SyncStatus,
            }).HasDatabaseName("IX_CredentialingDocuments_Vault_Filters");

            entityBuilder.HasQueryFilter(document => !document.IsDeleted);
        });
    }
}
