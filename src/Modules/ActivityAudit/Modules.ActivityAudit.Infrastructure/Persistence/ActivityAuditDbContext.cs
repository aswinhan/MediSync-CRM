using Microsoft.EntityFrameworkCore;
using Modules.ActivityAudit.Domain.Entities;
using Modules.ActivityAudit.Infrastructure.Abstractions;

namespace Modules.ActivityAudit.Infrastructure.Persistence;

public sealed class ActivityAuditDbContext(
    DbContextOptions<ActivityAuditDbContext> options)
    : DbContext(options), IActivityAuditUnitOfWork
{
    public const string SchemaName = "audit";

    public DbSet<ActivityEventEntity> ActivityEvents => Set<ActivityEventEntity>();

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

            entityBuilder.ComplexCollection(
                activityEvent => activityEvent.BeforeAfterDiff,
                diffBuilder => diffBuilder.ToJson());
        });
    }
}
