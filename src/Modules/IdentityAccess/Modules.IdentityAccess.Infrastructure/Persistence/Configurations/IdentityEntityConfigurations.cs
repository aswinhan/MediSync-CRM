using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Modules.IdentityAccess.Domain.Entities;

namespace Modules.IdentityAccess.Infrastructure.Persistence.Configurations;

internal sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(user => user.FullName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(user => user.CreatedBy)
            .HasMaxLength(256);

        builder.Property(user => user.UpdatedBy)
            .HasMaxLength(256);

        builder.Property(user => user.DeletedBy)
            .HasMaxLength(256);

        builder.Property(user => user.DeletionReason)
            .HasMaxLength(500);

        builder.HasIndex(user => user.NormalizedEmail)
            .HasDatabaseName("IX_AspNetUsers_NormalizedEmail");

        builder.HasQueryFilter(user => !user.IsDeleted);
    }
}

internal sealed class ApplicationRoleConfiguration : IEntityTypeConfiguration<ApplicationRole>
{
    public void Configure(EntityTypeBuilder<ApplicationRole> builder)
    {
        builder.Property(role => role.Description)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(role => role.IsSystemRole)
            .IsRequired();
    }
}

internal sealed class PermissionDefinitionConfiguration : IEntityTypeConfiguration<PermissionDefinition>
{
    public void Configure(EntityTypeBuilder<PermissionDefinition> builder)
    {
        builder.ToTable("PermissionDefinitions");

        builder.HasKey(permission => permission.Id);

        builder.Property(permission => permission.Code)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(permission => permission.ModuleName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(permission => permission.DisplayName)
            .HasMaxLength(120)
            .IsRequired();

        builder.Property(permission => permission.Description)
            .HasMaxLength(500)
            .IsRequired();

        builder.HasIndex(permission => permission.Code)
            .IsUnique();
    }
}

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("RolePermissions");

        builder.HasKey(rolePermission => new { rolePermission.RoleId, rolePermission.PermissionId });

        builder.Property(rolePermission => rolePermission.GrantedBy)
            .HasMaxLength(256)
            .IsRequired();

        builder.HasOne(rolePermission => rolePermission.Role)
            .WithMany(role => role.RolePermissions)
            .HasForeignKey(rolePermission => rolePermission.RoleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(rolePermission => rolePermission.Permission)
            .WithMany(permission => permission.RolePermissions)
            .HasForeignKey(rolePermission => rolePermission.PermissionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
