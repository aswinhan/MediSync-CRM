using MediatR;
using Modules.IdentityAccess.Features.Abstractions;
using Modules.IdentityAccess.PublicApi.Events;

namespace Modules.IdentityAccess.Infrastructure.Authorization;

public sealed class RolePermissionsChangedEventHandler(
    IPermissionCacheService permissionCacheService) : INotificationHandler<RolePermissionsChangedEvent>
{
    public Task Handle(
        RolePermissionsChangedEvent notification,
        CancellationToken cancellationToken)
    {
        return permissionCacheService.InvalidateUsersAsync(
            notification.AffectedUserIds,
            cancellationToken);
    }
}
