using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Modules.Practitioner.Domain.Entities;
using Modules.Practitioner.Domain.ValueObjects;
using Modules.Practitioner.Infrastructure.Abstractions;

namespace Modules.Practitioner.Infrastructure.Persistence;

public sealed class PractitionerDbContext(
    DbContextOptions<PractitionerDbContext> options)
    : DbContext(options), IPractitionerUnitOfWork
{
    public const string SchemaName = "practitioner";

    public DbSet<PractitionerProfileEntity> PractitionerProfiles =>
        Set<PractitionerProfileEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);

        modelBuilder.Entity<PractitionerProfileEntity>(entityBuilder =>
        {
            entityBuilder.ToTable("PractitionerProfiles");

            entityBuilder.HasKey(profile => profile.Id);

            entityBuilder.Property(profile => profile.SalesforceProfileId)
                .HasColumnType("varchar(18)")
                .HasMaxLength(18);

            entityBuilder.HasIndex(profile => profile.SalesforceProfileId)
                .IsUnique()
                .HasFilter("[SalesforceProfileId] IS NOT NULL AND [IsDeleted] = 0")
                .HasDatabaseName("UX_PractitionerProfiles_SalesforceProfileId");

            entityBuilder.Property(profile => profile.DisplayName)
                .HasMaxLength(220)
                .IsRequired();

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
                .HasDatabaseName("IX_PractitionerProfiles_TaxIdHash");

            entityBuilder.Property(profile => profile.NpiNumber)
                .HasColumnType("varchar(10)")
                .HasMaxLength(10);

            entityBuilder.HasIndex(profile => profile.NpiNumber)
                .HasDatabaseName("IX_PractitionerProfiles_NpiNumber");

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
                .HasDatabaseName("IX_PractitionerProfiles_NearestDocumentExpiryUtc");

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
                var documentComparer = new ValueComparer<PractitionerProfileDocument>(
                    (left, right) =>
                        JsonSerializer.Serialize(left, (JsonSerializerOptions?)null) ==
                        JsonSerializer.Serialize(right, (JsonSerializerOptions?)null),
                    document => JsonSerializer.Serialize(document, (JsonSerializerOptions?)null)
                        .GetHashCode(StringComparison.Ordinal),
                    document => JsonSerializer.Deserialize<PractitionerProfileDocument>(
                        JsonSerializer.Serialize(document, (JsonSerializerOptions?)null),
                        (JsonSerializerOptions?)null) ?? new());

                var snapshotComparer = new ValueComparer<PractitionerProfileDocument?>(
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
                        : JsonSerializer.Deserialize<PractitionerProfileDocument>(
                            JsonSerializer.Serialize(document, (JsonSerializerOptions?)null),
                            (JsonSerializerOptions?)null));

                entityBuilder.Property(profile => profile.ProfileDocument)
                    .HasConversion(
                        document => JsonSerializer.Serialize(document, (JsonSerializerOptions?)null),
                        json => JsonSerializer.Deserialize<PractitionerProfileDocument>(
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
                            : JsonSerializer.Deserialize<PractitionerProfileDocument>(
                                json,
                                (JsonSerializerOptions?)null),
                        snapshotComparer);
            }

            entityBuilder.HasQueryFilter(profile => !profile.IsDeleted);
        });
    }
}
