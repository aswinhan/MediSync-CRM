using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Modules.ActivityAudit.Infrastructure.Persistence;

public sealed class ActivityAuditDbContext(
    DbContextOptions<ActivityAuditDbContext> options)
    : DbContext(options), IActivityAuditUnitOfWork
{
    public const string SchemaName = "audit";

    public DbSet<ActivityEventEntity> ActivityEvents => Set<ActivityEventEntity>();

    public DbSet<DatabaseBackupHistoryEntity> DatabaseBackupHistory => Set<DatabaseBackupHistoryEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);

        modelBuilder.Entity<ActivityEventEntity>(entityBuilder =>
        {
            entityBuilder.ToTable("ActivityEvents");

            entityBuilder.HasKey(activityEvent => activityEvent.SequenceNumber);

            entityBuilder.Property(activityEvent => activityEvent.SequenceNumber)
                .ValueGeneratedOnAdd()
                .UseIdentityColumn();

            entityBuilder.Property(activityEvent => activityEvent.EventId)
                .IsRequired();

            entityBuilder.HasIndex(activityEvent => activityEvent.EventId)
                .IsUnique();

            entityBuilder.Property(activityEvent => activityEvent.TimestampUtc)
                .IsRequired();

            entityBuilder.HasIndex(activityEvent => activityEvent.TimestampUtc)
                .HasDatabaseName("IX_ActivityEvents_TimestampUtc");

            entityBuilder.HasIndex(activityEvent => new
            {
                activityEvent.EntityType,
                activityEvent.EntityId,
                activityEvent.TimestampUtc,
            }).HasDatabaseName("IX_ActivityEvents_Entity_Timestamp");

            entityBuilder.HasIndex(activityEvent => new
            {
                activityEvent.ActorUserId,
                activityEvent.TimestampUtc,
            }).HasDatabaseName("IX_ActivityEvents_Actor_Timestamp");

            entityBuilder.Property(activityEvent => activityEvent.ActorEmail)
                .HasMaxLength(256)
                .IsRequired();

            entityBuilder.Property(activityEvent => activityEvent.ActorRoleSnapshot)
                .HasMaxLength(200)
                .IsRequired();

            entityBuilder.Property(activityEvent => activityEvent.ClientIp)
                .HasMaxLength(64)
                .IsRequired();

            entityBuilder.Property(activityEvent => activityEvent.CorrelationId)
                .HasMaxLength(128)
                .IsRequired();

            entityBuilder.Property(activityEvent => activityEvent.Category)
                .HasConversion<string>()
                .HasMaxLength(40)
                .IsRequired();

            entityBuilder.Property(activityEvent => activityEvent.Action)
                .HasConversion<string>()
                .HasMaxLength(40)
                .IsRequired();

            entityBuilder.Property(activityEvent => activityEvent.EntityType)
                .HasMaxLength(64)
                .IsRequired();

            entityBuilder.Property(activityEvent => activityEvent.EntityDisplayName)
                .HasMaxLength(256)
                .IsRequired();

            entityBuilder.Property(activityEvent => activityEvent.Reason)
                .HasMaxLength(1000);

            entityBuilder.Property(activityEvent => activityEvent.PreviousRowHash)
                .HasMaxLength(64)
                .IsFixedLength()
                .IsRequired();

            entityBuilder.Property(activityEvent => activityEvent.CurrentRowHash)
                .HasMaxLength(64)
                .IsFixedLength()
                .IsRequired();

            if (Database.IsRelational())
            {
                entityBuilder.ComplexCollection(
                    activityEvent => activityEvent.BeforeAfterDiff,
                    diffBuilder => diffBuilder.ToJson());
            }
            else
            {
                var diffsComparer = new ValueComparer<List<AuditFieldDiff>>(
                    (left, right) =>
                        JsonSerializer.Serialize(left, (JsonSerializerOptions?)null) ==
                        JsonSerializer.Serialize(right, (JsonSerializerOptions?)null),
                    diffs => JsonSerializer.Serialize(diffs, (JsonSerializerOptions?)null)
                        .GetHashCode(StringComparison.Ordinal),
                    diffs => JsonSerializer.Deserialize<List<AuditFieldDiff>>(
                        JsonSerializer.Serialize(diffs, (JsonSerializerOptions?)null),
                        (JsonSerializerOptions?)null) ?? new List<AuditFieldDiff>());

                entityBuilder.Property(activityEvent => activityEvent.BeforeAfterDiff)
                    .HasConversion(
                        diffs => JsonSerializer.Serialize(diffs, (JsonSerializerOptions?)null),
                        json => string.IsNullOrEmpty(json)
                            ? new List<AuditFieldDiff>()
                            : JsonSerializer.Deserialize<List<AuditFieldDiff>>(json, (JsonSerializerOptions?)null) ?? new List<AuditFieldDiff>(),
                        diffsComparer);
            }
        });

        modelBuilder.Entity<DatabaseBackupHistoryEntity>(entityBuilder =>
        {
            entityBuilder.ToTable("DatabaseBackupHistory");

            entityBuilder.HasKey(entry => entry.Id);

            entityBuilder.Property(entry => entry.TimestampUtc)
                .IsRequired();

            entityBuilder.HasIndex(entry => entry.TimestampUtc)
                .HasDatabaseName("IX_DatabaseBackupHistory_TimestampUtc");

            entityBuilder.HasIndex(entry => new
            {
                entry.Operation,
                entry.Status,
                entry.TimestampUtc,
            }).HasDatabaseName("IX_DatabaseBackupHistory_Operation_Status_Timestamp");

            entityBuilder.Property(entry => entry.Operation)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            entityBuilder.Property(entry => entry.FileName)
                .HasMaxLength(260)
                .IsRequired();

            entityBuilder.Property(entry => entry.FilePath)
                .HasMaxLength(1024)
                .IsRequired();

            entityBuilder.Property(entry => entry.FileSizeBytes)
                .IsRequired();

            entityBuilder.Property(entry => entry.InitiatedBy)
                .HasMaxLength(256)
                .IsRequired();

            entityBuilder.Property(entry => entry.Reason)
                .HasMaxLength(1000);

            entityBuilder.Property(entry => entry.Status)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            entityBuilder.Property(entry => entry.ErrorMessage)
                .HasMaxLength(2000);
        });

        modelBuilder.ApplyUtcDateTimeConversions();
    }
}
