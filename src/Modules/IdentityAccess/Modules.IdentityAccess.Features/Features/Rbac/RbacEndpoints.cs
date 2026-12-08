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

                    var actorEmail = userPrincipal.FindFirstValue(ClaimTypes.Email)
                        ?? userPrincipal.Identity?.Name
                        ?? "system";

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
                    IRbacManagementService rbacService,
                    CancellationToken cancellationToken) =>
                {
                    var usersResult = await rbacService.GetUsersAsync(cancellationToken);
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

                    var createResult = await rbacService.CreateUserAsync(request, cancellationToken);
                    return createResult.ToHttpResult(createdUser =>
                        TypedResults.Created($"/api/v1/rbac/users/{createdUser.UserId}", createdUser));
                })
            .RequireAuthorization(Permissions.RbacManage)
            .WithName(nameof(CreateRbacUserEndpoint))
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
                    IRbacManagementService rbacService,
                    CancellationToken cancellationToken) =>
                {
                    var statusResult = await rbacService.UpdateUserStatusAsync(
                        userId,
                        request,
                        cancellationToken);
                    return statusResult.ToHttpResult();
                })
            .RequireAuthorization(Permissions.RbacManage)
            .WithName(nameof(UpdateRbacUserStatusEndpoint))
            .WithTags("RBAC");
    }
}
