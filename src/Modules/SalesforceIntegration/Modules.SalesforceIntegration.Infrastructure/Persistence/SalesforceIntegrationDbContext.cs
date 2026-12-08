using Microsoft.EntityFrameworkCore;
using Modules.SalesforceIntegration.Domain.Entities;
using Modules.SalesforceIntegration.Infrastructure.Abstractions;

namespace Modules.SalesforceIntegration.Infrastructure.Persistence;

public sealed class SalesforceIntegrationDbContext(
    DbContextOptions<SalesforceIntegrationDbContext> options)
    : DbContext(options), ISalesforceIntegrationUnitOfWork
{
    public const string SchemaName = "salesforce";

    public DbSet<SalesforceEnvironmentStateEntity> EnvironmentStates =>
        Set<SalesforceEnvironmentStateEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);

        modelBuilder.Entity<SalesforceEnvironmentStateEntity>(entityBuilder =>
        {
            entityBuilder.ToTable("EnvironmentStates");

            entityBuilder.HasKey(state => state.Id);

            entityBuilder.Property(state => state.ActiveEnvironment)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            entityBuilder.Property(state => state.ApiVersion)
                .HasMaxLength(16)
                .IsRequired();

            entityBuilder.Property(state => state.CreatedBy).HasMaxLength(256);
            entityBuilder.Property(state => state.UpdatedBy).HasMaxLength(256);
        });
    }
}
