using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Modules.Common.API.Abstractions;
using Modules.Common.API.Extensions;
using Modules.IdentityAccess.PublicApi.Contracts;
using Modules.Organization.Features.Abstractions;
using Modules.Organization.PublicApi.Contracts;

namespace Modules.Organization.Features.Features.Organizations;

public sealed class QueryOrganizationsEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/organizations",
                async (
                    [FromQuery] string? search,
                    [FromQuery] OrganizationProfileStatusCode? profileStatus,
                    [FromQuery] OrganizationPsvStatusCode? psvStatus,
                    [FromQuery] string? accreditationBody,
                    [FromQuery] bool? licensedFacilityOnly,
                    [FromQuery] int? expiryWindowDays,
                    [FromQuery] OrganizationSyncStatusCode? syncStatus,
                    [FromQuery] string? sortBy,
                    [FromQuery] string? sortDir,
                    [FromQuery] int? page,
                    [FromQuery] int? pageSize,
                    IOrganizationWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var query = new OrganizationQueryParameters(
                        search,
                        profileStatus,
                        psvStatus,
                        accreditationBody,
                        licensedFacilityOnly,
                        expiryWindowDays,
                        syncStatus,
                        sortBy,
                        sortDir,
                        page ?? 1,
                        pageSize ?? 25);

                    var result = await workflowService.QueryPagedAsync(query, cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.OrganizationRead)
            .WithName(nameof(QueryOrganizationsEndpoint))
            .WithTags("Organization");
    }
}

public sealed class CreateOrganizationEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/organizations",
                async (
                    [FromBody] CreateOrganizationDraftRequest request,
                    HttpContext httpContext,
                    IOrganizationWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var actorContext = OrganizationActorResolver.Resolve(httpContext);
                    var result = await workflowService.CreateDraftAsync(
                        request,
                        actorContext,
                        cancellationToken);

                    return result.ToHttpResult(created =>
                        TypedResults.Created($"/api/v1/organizations/{created.Id}", created));
                })
            .RequireAuthorization(IdentityPermissionCodes.OrganizationCreate)
            .WithName(nameof(CreateOrganizationEndpoint))
            .WithTags("Organization");
    }
}

public sealed class GetOrganizationByIdEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/organizations/{id:guid}",
                async (
                    Guid id,
                    IOrganizationWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var result = await workflowService.GetByIdAsync(id, cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.OrganizationRead)
            .WithName(nameof(GetOrganizationByIdEndpoint))
            .WithTags("Organization");
    }
}

public sealed class PatchOrganizationDraftEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPatch(
                "/organizations/{id:guid}/draft",
                async (
                    Guid id,
                    [FromBody] PatchOrganizationDraftRequest request,
                    [FromQuery] int? step,
                    [FromQuery] bool? wizardExit,
                    HttpContext httpContext,
                    IOrganizationWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var ifMatchHeader = httpContext.Request.Headers.IfMatch.FirstOrDefault();
                    var actorContext = OrganizationActorResolver.Resolve(httpContext);

                    var result = await workflowService.PatchDraftAsync(
                        id,
                        request,
                        ifMatchHeader,
                        step ?? 1,
                        wizardExit ?? false,
                        actorContext,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.OrganizationEditCvo)
            .WithName(nameof(PatchOrganizationDraftEndpoint))
            .WithTags("Organization");
    }
}

public sealed class PatchOrganizationPsvEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPatch(
                "/organizations/{id:guid}/psv",
                async (
                    Guid id,
                    [FromBody] PatchOrganizationPsvRequest request,
                    HttpContext httpContext,
                    IOrganizationWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var ifMatchHeader = httpContext.Request.Headers.IfMatch.FirstOrDefault();
                    var actorContext = OrganizationActorResolver.Resolve(httpContext);

                    var result = await workflowService.PatchPsvAsync(
                        id,
                        request,
                        ifMatchHeader,
                        actorContext,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.OrganizationEditPsv)
            .WithName(nameof(PatchOrganizationPsvEndpoint))
            .WithTags("Organization");
    }
}

public sealed class CompleteOrganizationEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/organizations/{id:guid}/complete",
                async (
                    Guid id,
                    HttpContext httpContext,
                    IOrganizationWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var actorContext = OrganizationActorResolver.Resolve(httpContext);
                    var result = await workflowService.CompleteAsync(id, actorContext, cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.ProfileApproveComplete)
            .WithName(nameof(CompleteOrganizationEndpoint))
            .WithTags("Organization");
    }
}

public sealed class AmendOrganizationEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/organizations/{id:guid}/amend",
                async (
                    Guid id,
                    HttpContext httpContext,
                    IOrganizationWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var actorContext = OrganizationActorResolver.Resolve(httpContext);
                    var result = await workflowService.AmendAsync(id, actorContext, cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.OrganizationEditCvo)
            .WithName(nameof(AmendOrganizationEndpoint))
            .WithTags("Organization");
    }
}

public sealed class DeleteOrganizationEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapDelete(
                "/organizations/{id:guid}",
                async (
                    Guid id,
                    [FromBody] DeleteOrganizationRequest request,
                    HttpContext httpContext,
                    IOrganizationWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var actorContext = OrganizationActorResolver.Resolve(httpContext);
                    var result = await workflowService.SoftDeleteAsync(
                        id,
                        request,
                        actorContext,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.OrganizationDelete)
            .WithName(nameof(DeleteOrganizationEndpoint))
            .WithTags("Organization");
    }
}

internal static class OrganizationActorResolver
{
    public static OrganizationActorContext Resolve(HttpContext httpContext)
    {
        var userPrincipal = httpContext.User;
        var userIdClaim = userPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        _ = Guid.TryParse(userIdClaim, out var actorUserId);

        var actorEmail = userPrincipal.FindFirstValue(ClaimTypes.Email)
            ?? userPrincipal.Identity?.Name
            ?? "anonymous@medisync.local";

        var roles = userPrincipal.FindAll(ClaimTypes.Role)
            .Select(claim => claim.Value)
            .ToArray();

        var roleSnapshot = roles.Length > 0 ? string.Join(", ", roles) : "AuthenticatedUser";
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";

        return new OrganizationActorContext(
            actorUserId,
            actorEmail,
            roleSnapshot,
            clientIp,
            httpContext.TraceIdentifier);
    }
}
