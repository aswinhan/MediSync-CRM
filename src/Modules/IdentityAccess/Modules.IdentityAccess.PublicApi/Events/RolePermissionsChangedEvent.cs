using Modules.Common.Domain.Abstractions;

namespace Modules.IdentityAccess.PublicApi.Events;

public sealed record RolePermissionsChangedEvent(
    Guid EventId,
    DateTime OccurredAtUtc,
    Guid RoleId,
    string RoleName,
    IReadOnlyCollection<Guid> AffectedUserIds,
    IReadOnlyCollection<string> GrantedPermissions) : IDomainEvent;
