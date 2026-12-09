using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Modules.Common.API.Abstractions;
using Modules.Common.API.Extensions;
using Modules.IdentityAccess.Domain.Constants;
using Modules.IdentityAccess.Features.Abstractions;
using Modules.IdentityAccess.Features.Validation;
using Modules.IdentityAccess.PublicApi.Contracts;

namespace Modules.IdentityAccess.Features.Features.Rbac;

internal static class RbacActorClaimsHelper
{
    internal static (Guid ActorUserId, string ActorEmail) ExtractActor(ClaimsPrincipal userPrincipal)
    {
        var userIdClaim = userPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        var actorUserId = Guid.TryParse(userIdClaim, out var parsed) ? parsed : Guid.Empty;
        var actorEmail = userPrincipal.FindFirstValue(ClaimTypes.Email)
            ?? userPrincipal.Identity?.Name
            ?? "system@medisync.local";

        return (actorUserId, actorEmail);
    }
}

public sealed class GetRbacRolesEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/rbac/roles",
                async (
                    IRbacManagementService rbacService,
                    CancellationToken cancellationToken) =>
                {
                    var rolesResult = await rbacService.GetRolesAsync(cancellationToken);
                    return rolesResult.ToHttpResult();
                })
            .RequireAuthorization(Permissions.RbacManage)
            .WithName(nameof(GetRbacRolesEndpoint))
            .WithTags("RBAC");
    }
}

public sealed class UpdateRolePermissionsEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPut(
                "/rbac/roles/{roleId:guid}/permissions",
                async (
                    Guid roleId,
                    [FromBody] UpdateRolePermissionsRequest request,
                    IValidator<UpdateRolePermissionsRequest> validator,
                    ClaimsPrincipal userPrincipal,
                    IRbacManagementService rbacService,
                    CancellationToken cancellationToken) =>
                {
                    var validationError = await EndpointRequestValidation.ValidateAsync(
                        validator,
                        request,
                        cancellationToken);
                    if (validationError is not null)
                    {
                        return validationError.ToProblemDetailsResult();
                    }

                    var (_, actorEmail) = RbacActorClaimsHelper.ExtractActor(userPrincipal);

                    var updateResult = await rbacService.UpdateRolePermissionsAsync(
                        roleId,
                        request,
                        actorEmail,
                        cancellationToken);

                    return updateResult.ToHttpResult();
                })
            .RequireAuthorization(Permissions.RbacManage)
            .WithName(nameof(UpdateRolePermissionsEndpoint))
            .WithTags("RBAC");
    }
}

public sealed class GetRbacUsersEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/rbac/users",
                async (
                    [FromQuery] string? search,
                    [FromQuery] string? role,
                    [FromQuery] string? status,
                    [FromQuery] string? sortBy,
                    [FromQuery] string? sortDir,
                    [FromQuery] int? page,
                    [FromQuery] int? pageSize,
                    IRbacManagementService rbacService,
                    CancellationToken cancellationToken) =>
                {
                    var query = new RbacUsersQuery(
                        search,
                        role,
                        status,
                        sortBy,
                        sortDir,
                        page ?? 1,
                        pageSize ?? 25);

                    var usersResult = await rbacService.GetUsersAsync(query, cancellationToken);
                    return usersResult.ToHttpResult();
                })
            .RequireAuthorization(Permissions.RbacManage)
            .WithName(nameof(GetRbacUsersEndpoint))
            .WithTags("RBAC");
    }
}

public sealed class CreateRbacUserEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/rbac/users",
                async (
                    [FromBody] CreateRbacUserRequest request,
                    IValidator<CreateRbacUserRequest> validator,
                    ClaimsPrincipal userPrincipal,
                    IRbacManagementService rbacService,
                    CancellationToken cancellationToken) =>
                {
                    var validationError = await EndpointRequestValidation.ValidateAsync(
                        validator,
                        request,
                        cancellationToken);
                    if (validationError is not null)
                    {
                        return validationError.ToProblemDetailsResult();
                    }

                    var (actorUserId, actorEmail) = RbacActorClaimsHelper.ExtractActor(userPrincipal);

                    var createResult = await rbacService.CreateUserAsync(
                        request,
                        actorUserId,
                        actorEmail,
                        cancellationToken);

                    return createResult.ToHttpResult(createdUser =>
                        TypedResults.Created($"/api/v1/rbac/users/{createdUser.UserId}", createdUser));
                })
            .RequireAuthorization(Permissions.RbacManage)
            .WithName(nameof(CreateRbacUserEndpoint))
            .WithTags("RBAC");
    }
}

public sealed class UpdateRbacUserRoleEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPut(
                "/rbac/users/{userId:guid}/role",
                async (
                    Guid userId,
                    [FromBody] UpdateUserRoleRequest request,
                    IValidator<UpdateUserRoleRequest> validator,
                    ClaimsPrincipal userPrincipal,
                    IRbacManagementService rbacService,
                    CancellationToken cancellationToken) =>
                {
                    var validationError = await EndpointRequestValidation.ValidateAsync(
                        validator,
                        request,
                        cancellationToken);
                    if (validationError is not null)
                    {
                        return validationError.ToProblemDetailsResult();
                    }

                    var (actorUserId, actorEmail) = RbacActorClaimsHelper.ExtractActor(userPrincipal);

                    var roleResult = await rbacService.UpdateUserRoleAsync(
                        userId,
                        request,
                        actorUserId,
                        actorEmail,
                        cancellationToken);

                    return roleResult.ToHttpResult();
                })
            .RequireAuthorization(Permissions.RbacManage)
            .WithName(nameof(UpdateRbacUserRoleEndpoint))
            .WithTags("RBAC");
    }
}

public sealed class UpdateRbacUserStatusEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPatch(
                "/rbac/users/{userId:guid}/status",
                async (
                    Guid userId,
                    [FromBody] UpdateUserStatusRequest request,
                    ClaimsPrincipal userPrincipal,
                    IRbacManagementService rbacService,
                    CancellationToken cancellationToken) =>
                {
                    var (actorUserId, actorEmail) = RbacActorClaimsHelper.ExtractActor(userPrincipal);

                    var statusResult = await rbacService.UpdateUserStatusAsync(
                        userId,
                        request,
                        actorUserId,
                        actorEmail,
                        cancellationToken);

                    return statusResult.ToHttpResult();
                })
            .RequireAuthorization(Permissions.RbacManage)
            .WithName(nameof(UpdateRbacUserStatusEndpoint))
            .WithTags("RBAC");
    }
}
