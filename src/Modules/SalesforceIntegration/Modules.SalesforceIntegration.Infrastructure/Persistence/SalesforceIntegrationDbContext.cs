namespace Modules.SalesforceIntegration.Infrastructure.Persistence;

public sealed class SalesforceIntegrationDbContext(
    DbContextOptions<SalesforceIntegrationDbContext> options)
    : DbContext(options), ISalesforceIntegrationUnitOfWork
{
    public const string SchemaName = "salesforce";

    public DbSet<SalesforceEnvironmentStateEntity> EnvironmentStates =>
        Set<SalesforceEnvironmentStateEntity>();

    public DbSet<SalesforceEnvironmentConfigEntity> EnvironmentConfigurations =>
        Set<SalesforceEnvironmentConfigEntity>();

    public DbSet<MasterPicklistItemEntity> MasterPicklistItems =>
        Set<MasterPicklistItemEntity>();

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

        modelBuilder.Entity<SalesforceEnvironmentConfigEntity>(entityBuilder =>
        {
            entityBuilder.ToTable("EnvironmentConfigurations");

            entityBuilder.HasKey(config => config.Id);

            entityBuilder.Property(config => config.EnvironmentKey)
                .HasColumnType("varchar(20)")
                .HasMaxLength(20)
                .IsRequired();

            entityBuilder.HasIndex(config => config.EnvironmentKey)
                .IsUnique()
                .HasDatabaseName("UX_EnvironmentConfigurations_EnvironmentKey");

            entityBuilder.Property(config => config.DisplayName)
                .HasMaxLength(64)
                .IsRequired();

            entityBuilder.Property(config => config.BaseUrl)
                .HasMaxLength(256)
                .IsRequired();

            entityBuilder.Property(config => config.TokenUrl)
                .HasMaxLength(256)
                .IsRequired();

            entityBuilder.Property(config => config.ApiVersion)
                .HasColumnType("varchar(16)")
                .HasMaxLength(16)
                .HasDefaultValue(SalesforceEnvironmentConfigEntity.DefaultApiVersion)
                .IsRequired();

            entityBuilder.Property(config => config.ClientId)
                .HasMaxLength(256)
                .IsRequired();

            entityBuilder.Property(config => config.ClientSecretEncrypted)
                .HasMaxLength(1024);

            entityBuilder.Property(config => config.IntegrationPasswordEncrypted)
                .HasMaxLength(1024);

            entityBuilder.Property(config => config.IntegrationUsername)
                .HasMaxLength(256)
                .IsRequired();

            entityBuilder.Property(config => config.IsActiveEnvironment)
                .IsRequired();

            entityBuilder.Property(config => config.ActiveServiceListingCount)
                .IsRequired();

            entityBuilder.Property(config => config.ModifiedBy)
                .HasMaxLength(256);

            entityBuilder.HasData(BuildDefaultSeedRows());
        });

        modelBuilder.Entity<MasterPicklistItemEntity>(entityBuilder =>
        {
            entityBuilder.ToTable("MasterPicklistItems");
            entityBuilder.HasKey(item => item.Id);
            entityBuilder.Property(item => item.Category).HasMaxLength(80).IsRequired();
            entityBuilder.Property(item => item.Code).HasMaxLength(160).IsRequired();
            entityBuilder.Property(item => item.Label).HasMaxLength(256).IsRequired();
            entityBuilder.Property(item => item.SubCategoryOrOrg).HasMaxLength(256);
            entityBuilder.Property(item => item.SortOrder).IsRequired();
            entityBuilder.Property(item => item.IsActive).IsRequired();
            entityBuilder.HasIndex(item => new { item.Category, item.Code, item.Label })
                .IsUnique()
                .HasDatabaseName("UX_MasterPicklistItems_Category_Code_Label");
        });

        modelBuilder.ApplyUtcDateTimeConversions();
    }

    public static SalesforceEnvironmentConfigEntity[] BuildDefaultSeedRows(string activeEnvironmentKey = "Production") =>
    [
        SalesforceEnvironmentConfigEntity.Create(
            Guid.Parse("22222222-0001-0001-0001-000000000004"),
            "Production",
            "Production",
            "https://mcal.my.salesforce.com",
            "https://mcal.my.salesforce.com/services/oauth2/token",
            SalesforceEnvironmentConfigEntity.DefaultApiVersion,
            string.Empty,
            null,
            string.Empty,
            string.Equals(activeEnvironmentKey, "Production", StringComparison.OrdinalIgnoreCase)),
    ];
}
