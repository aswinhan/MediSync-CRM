using Modules.IdentityAccess.Domain.Abstractions;

namespace Modules.IdentityAccess.Domain.Entities;

public sealed class PermissionDefinition : IIdentityAccessDomainEntity
{
    public Guid Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string ModuleName { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public ICollection<RolePermission> RolePermissions { get; } = [];
}
