namespace Modules.IdentityAccess.Infrastructure.Persistence;

public sealed class IdentityAccessDbContext(
    DbContextOptions<IdentityAccessDbContext> options)
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>(options), IIdentityAccessUnitOfWork
{
    public const string SchemaName = "auth";

    public DbSet<PermissionDefinition> PermissionDefinitions => Set<PermissionDefinition>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IdentityAccessDbContext).Assembly);
        modelBuilder.ApplyUtcDateTimeConversions();
    }
}
