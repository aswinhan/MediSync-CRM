using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Modules.Submissions.Domain.Entities;
using Modules.Submissions.Domain.ValueObjects;
using Modules.Submissions.Infrastructure.Abstractions;

namespace Modules.Submissions.Infrastructure.Persistence;

public sealed class SubmissionsDbContext(
    DbContextOptions<SubmissionsDbContext> options)
    : DbContext(options), ISubmissionsUnitOfWork
{
    public const string SchemaName = "submissions";

    public DbSet<SubmissionJobEntity> SubmissionJobs => Set<SubmissionJobEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);

        modelBuilder.Entity<SubmissionJobEntity>(entityBuilder =>
        {
            entityBuilder.ToTable("SubmissionJobs");

            entityBuilder.HasKey(job => job.Id);

            entityBuilder.Property(job => job.IdempotencyKey)
                .HasMaxLength(128)
                .IsRequired();

            entityBuilder.HasIndex(job => job.IdempotencyKey)
                .IsUnique()
                .HasDatabaseName("UX_SubmissionJobs_IdempotencyKey");

            entityBuilder.Property(job => job.CorrelationId)
                .HasMaxLength(128)
                .IsRequired();

            entityBuilder.HasIndex(job => job.CorrelationId)
                .HasDatabaseName("IX_SubmissionJobs_CorrelationId");

            entityBuilder.Property(job => job.EntityType)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            entityBuilder.HasIndex(job => new { job.EntityType, job.EntityId, job.CreatedAtUtc })
                .HasDatabaseName("IX_SubmissionJobs_Entity_Created");

            entityBuilder.Property(job => job.SalesforceEnvironment)
                .HasMaxLength(32)
                .IsRequired();

            entityBuilder.Property(job => job.SalesforceProfileId)
                .HasColumnType("varchar(18)")
                .HasMaxLength(18);

            entityBuilder.Property(job => job.DispatchTier)
                .HasConversion<string>()
                .HasMaxLength(40)
                .IsRequired();

            entityBuilder.Property(job => job.Status)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            entityBuilder.Property(job => job.InitiatedByEmail)
                .HasMaxLength(256)
                .IsRequired();

            entityBuilder.Property(job => job.ErrorCode)
                .HasMaxLength(128);

            entityBuilder.Property(job => job.ErrorMessage)
                .HasMaxLength(2000);

            entityBuilder.HasIndex(job => job.BatchId)
                .HasDatabaseName("IX_SubmissionJobs_BatchId");

            entityBuilder.HasIndex(job => new { job.Status, job.CompletedAtUtc })
                .HasDatabaseName("IX_SubmissionJobs_Status_CompletedAt");

            entityBuilder.Property(job => job.RowVersion)
                .IsRowVersion();

            entityBuilder.Property(job => job.CreatedBy).HasMaxLength(256);
            entityBuilder.Property(job => job.UpdatedBy).HasMaxLength(256);

            if (Database.IsRelational())
            {
                entityBuilder.ComplexProperty(
                    job => job.RequestSummary,
                    summaryBuilder => summaryBuilder.ToJson("RequestSummaryJson"));

                entityBuilder.ComplexProperty(
                    job => job.SalesforceResponse,
                    responseBuilder => responseBuilder.ToJson("SalesforceResponseJson"));
            }
            else
            {
                var summaryComparer = new ValueComparer<SubmissionRequestSummary>(
                    (left, right) =>
                        JsonSerializer.Serialize(left, (JsonSerializerOptions?)null) ==
                        JsonSerializer.Serialize(right, (JsonSerializerOptions?)null),
                    summary => JsonSerializer.Serialize(summary, (JsonSerializerOptions?)null)
                        .GetHashCode(StringComparison.Ordinal),
                    summary => JsonSerializer.Deserialize<SubmissionRequestSummary>(
                        JsonSerializer.Serialize(summary, (JsonSerializerOptions?)null),
                        (JsonSerializerOptions?)null) ?? new());

                var responseComparer = new ValueComparer<SubmissionSalesforceResponse?>(
                    (left, right) =>
                        (left == null && right == null) ||
                        (left != null && right != null &&
                         JsonSerializer.Serialize(left, (JsonSerializerOptions?)null) ==
                         JsonSerializer.Serialize(right, (JsonSerializerOptions?)null)),
                    response => response == null
                        ? 0
                        : JsonSerializer.Serialize(response, (JsonSerializerOptions?)null)
                            .GetHashCode(StringComparison.Ordinal),
                    response => response == null
                        ? null
                        : JsonSerializer.Deserialize<SubmissionSalesforceResponse>(
                            JsonSerializer.Serialize(response, (JsonSerializerOptions?)null),
                            (JsonSerializerOptions?)null));

                entityBuilder.Property(job => job.RequestSummary)
                    .HasColumnName("RequestSummaryJson")
                    .HasConversion(
                        summary => JsonSerializer.Serialize(summary, (JsonSerializerOptions?)null),
                        json => JsonSerializer.Deserialize<SubmissionRequestSummary>(
                            json,
                            (JsonSerializerOptions?)null) ?? new(),
                        summaryComparer);

                entityBuilder.Property(job => job.SalesforceResponse)
                    .HasColumnName("SalesforceResponseJson")
                    .HasConversion(
                        response => response == null
                            ? null
                            : JsonSerializer.Serialize(response, (JsonSerializerOptions?)null),
                        json => string.IsNullOrEmpty(json)
                            ? null
                            : JsonSerializer.Deserialize<SubmissionSalesforceResponse>(
                                json,
                                (JsonSerializerOptions?)null),
                        responseComparer);
            }
        });
    }
}
