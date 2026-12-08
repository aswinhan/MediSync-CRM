namespace Modules.IdentityAccess.Domain.Entities;

public sealed class RolePermission
{
    public Guid RoleId { get; init; }

    public Guid PermissionId { get; init; }

    public DateTime GrantedAtUtc { get; init; }

    public string GrantedBy { get; init; } = "system";

    public ApplicationRole? Role { get; init; }

    public PermissionDefinition? Permission { get; init; }
}
