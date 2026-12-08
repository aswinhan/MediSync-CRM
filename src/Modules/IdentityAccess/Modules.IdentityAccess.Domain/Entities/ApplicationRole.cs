using Microsoft.AspNetCore.Identity;
using Modules.IdentityAccess.Domain.Abstractions;

namespace Modules.IdentityAccess.Domain.Entities;

public sealed class ApplicationRole : IdentityRole<Guid>, IIdentityAccessDomainEntity
{
    public string Description { get; set; } = string.Empty;

    public bool IsSystemRole { get; set; }

    public ICollection<RolePermission> RolePermissions { get; } = [];
}
