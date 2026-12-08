using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Modules.Organization.Domain.Entities;
using Modules.Organization.Domain.ValueObjects;
using Modules.Organization.Infrastructure.Abstractions;

namespace Modules.Organization.Infrastructure.Persistence;

public sealed class OrganizationDbContext(
    DbContextOptions<OrganizationDbContext> options)
    : DbContext(options), IOrganizationUnitOfWork
{
    public const string SchemaName = "organization";

    public DbSet<OrganizationProfileEntity> OrganizationProfiles =>
        Set<OrganizationProfileEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);

        modelBuilder.Entity<OrganizationProfileEntity>(entityBuilder =>
        {
            entityBuilder.ToTable("OrganizationProfiles");

            entityBuilder.HasKey(profile => profile.Id);

            entityBuilder.Property(profile => profile.SalesforceProfileId)
                .HasColumnType("varchar(18)")
                .HasMaxLength(18);

            entityBuilder.HasIndex(profile => profile.SalesforceProfileId)
                .IsUnique()
                .HasFilter("[SalesforceProfileId] IS NOT NULL AND [IsDeleted] = 0")
                .HasDatabaseName("UX_OrganizationProfiles_SalesforceProfileId");

            entityBuilder.Property(profile => profile.LegalOrganizationName)
                .HasMaxLength(200)
                .IsRequired();

            entityBuilder.HasIndex(profile => profile.LegalOrganizationName)
                .HasDatabaseName("IX_OrganizationProfiles_LegalOrganizationName");

            entityBuilder.Property(profile => profile.TaxIdEncrypted)
                .HasMaxLength(512)
                .IsRequired();

            entityBuilder.Property(profile => profile.TaxIdLast4)
                .HasMaxLength(4)
                .IsRequired();

            entityBuilder.Property(profile => profile.TaxIdHash)
                .HasColumnType("varchar(64)")
                .HasMaxLength(64)
                .IsRequired();

            entityBuilder.HasIndex(profile => profile.TaxIdHash)
                .HasDatabaseName("IX_OrganizationProfiles_TaxIdHash");

            entityBuilder.Property(profile => profile.OrganizationNpi)
                .HasColumnType("varchar(10)")
                .HasMaxLength(10);

            entityBuilder.HasIndex(profile => profile.OrganizationNpi)
                .HasDatabaseName("IX_OrganizationProfiles_OrganizationNpi");

            entityBuilder.Property(profile => profile.PrimaryContactName)
                .HasMaxLength(200)
                .IsRequired();

            entityBuilder.Property(profile => profile.AccreditingBodySummary)
                .HasMaxLength(150)
                .IsRequired();

            entityBuilder.Property(profile => profile.ProfileStatus)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            entityBuilder.Property(profile => profile.PsvStatus)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            entityBuilder.Property(profile => profile.SyncStatus)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            entityBuilder.HasIndex(profile => profile.NearestDocumentExpiryUtc)
                .HasDatabaseName("IX_OrganizationProfiles_NearestDocumentExpiryUtc");

            entityBuilder.Property(profile => profile.RowVersion)
                .IsRowVersion();

            entityBuilder.Property(profile => profile.CreatedBy).HasMaxLength(256);
            entityBuilder.Property(profile => profile.UpdatedBy).HasMaxLength(256);
            entityBuilder.Property(profile => profile.DeletedBy).HasMaxLength(256);
            entityBuilder.Property(profile => profile.DeletionReason).HasMaxLength(500);

            if (Database.IsRelational())
            {
                entityBuilder.ComplexProperty(
                    profile => profile.ProfileDocument,
                    documentBuilder => documentBuilder.ToJson());

                entityBuilder.ComplexProperty(
                    profile => profile.LastPublishedSnapshot,
                    snapshotBuilder => snapshotBuilder.ToJson());
            }
            else
            {
                var documentComparer = new ValueComparer<OrganizationProfileDocument>(
                    (left, right) =>
                        JsonSerializer.Serialize(left, (JsonSerializerOptions?)null) ==
                        JsonSerializer.Serialize(right, (JsonSerializerOptions?)null),
                    document => JsonSerializer.Serialize(document, (JsonSerializerOptions?)null)
                        .GetHashCode(StringComparison.Ordinal),
                    document => JsonSerializer.Deserialize<OrganizationProfileDocument>(
                        JsonSerializer.Serialize(document, (JsonSerializerOptions?)null),
                        (JsonSerializerOptions?)null) ?? new());

                var snapshotComparer = new ValueComparer<OrganizationProfileDocument?>(
                    (left, right) =>
                        (left == null && right == null) ||
                        (left != null && right != null &&
                         JsonSerializer.Serialize(left, (JsonSerializerOptions?)null) ==
                         JsonSerializer.Serialize(right, (JsonSerializerOptions?)null)),
                    document => document == null
                        ? 0
                        : JsonSerializer.Serialize(document, (JsonSerializerOptions?)null)
                            .GetHashCode(StringComparison.Ordinal),
                    document => document == null
                        ? null
                        : JsonSerializer.Deserialize<OrganizationProfileDocument>(
                            JsonSerializer.Serialize(document, (JsonSerializerOptions?)null),
                            (JsonSerializerOptions?)null));

                entityBuilder.Property(profile => profile.ProfileDocument)
                    .HasConversion(
                        document => JsonSerializer.Serialize(document, (JsonSerializerOptions?)null),
                        json => JsonSerializer.Deserialize<OrganizationProfileDocument>(
                            json,
                            (JsonSerializerOptions?)null) ?? new(),
                        documentComparer);

                entityBuilder.Property(profile => profile.LastPublishedSnapshot)
                    .HasConversion(
                        document => document == null
                            ? null
                            : JsonSerializer.Serialize(document, (JsonSerializerOptions?)null),
                        json => string.IsNullOrEmpty(json)
                            ? null
                            : JsonSerializer.Deserialize<OrganizationProfileDocument>(
                                json,
                                (JsonSerializerOptions?)null),
                        snapshotComparer);
            }

            entityBuilder.HasQueryFilter(profile => !profile.IsDeleted);
        });
    }
}
