using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Modules.Common.API.Abstractions;
using Modules.Common.API.Extensions;
using Modules.IdentityAccess.PublicApi.Contracts;
using Modules.Practitioner.Features.Abstractions;
using Modules.Practitioner.PublicApi.Contracts;

namespace Modules.Practitioner.Features.Features.Practitioners;

public sealed class QueryPractitionersEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/practitioners",
                async (
                    [FromQuery] string? search,
                    [FromQuery] PractitionerProfileStatusCode? profileStatus,
                    [FromQuery] PractitionerPsvStatusCode? psvStatus,
                    [FromQuery] string? specialty,
                    [FromQuery] int? expiryWindowDays,
                    [FromQuery] PractitionerSyncStatusCode? syncStatus,
                    [FromQuery] string? sortBy,
                    [FromQuery] string? sortDir,
                    [FromQuery] int? page,
                    [FromQuery] int? pageSize,
                    IPractitionerWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var query = new PractitionerQueryParameters(
                        search,
                        profileStatus,
                        psvStatus,
                        specialty,
                        expiryWindowDays,
                        syncStatus,
                        sortBy,
                        sortDir,
                        page ?? 1,
                        pageSize ?? 25);

                    var result = await workflowService.QueryPagedAsync(query, cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.PractitionerRead)
            .WithName(nameof(QueryPractitionersEndpoint))
            .WithTags("Practitioner");
    }
}

public sealed class CreatePractitionerEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/practitioners",
                async (
                    [FromBody] CreatePractitionerDraftRequest request,
                    HttpContext httpContext,
                    IPractitionerWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var actorContext = PractitionerActorResolver.Resolve(httpContext);
                    var result = await workflowService.CreateDraftAsync(
                        request,
                        actorContext,
                        cancellationToken);

                    return result.ToHttpResult(created =>
                        TypedResults.Created($"/api/v1/practitioners/{created.Id}", created));
                })
            .RequireAuthorization(IdentityPermissionCodes.PractitionerCreate)
            .WithName(nameof(CreatePractitionerEndpoint))
            .WithTags("Practitioner");
    }
}

public sealed class GetPractitionerByIdEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/practitioners/{id:guid}",
                async (
                    Guid id,
                    IPractitionerWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var result = await workflowService.GetByIdAsync(id, cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.PractitionerRead)
            .WithName(nameof(GetPractitionerByIdEndpoint))
            .WithTags("Practitioner");
    }
}

public sealed class PatchPractitionerDraftEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPatch(
                "/practitioners/{id:guid}/draft",
                async (
                    Guid id,
                    [FromBody] PatchPractitionerDraftRequest request,
                    [FromQuery] int? step,
                    [FromQuery] bool? wizardExit,
                    HttpContext httpContext,
                    IPractitionerWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var ifMatchHeader = httpContext.Request.Headers.IfMatch.FirstOrDefault();
                    var actorContext = PractitionerActorResolver.Resolve(httpContext);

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
            .RequireAuthorization(IdentityPermissionCodes.PractitionerEditCvo)
            .WithName(nameof(PatchPractitionerDraftEndpoint))
            .WithTags("Practitioner");
    }
}

public sealed class PatchPractitionerPsvEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPatch(
                "/practitioners/{id:guid}/psv",
                async (
                    Guid id,
                    [FromBody] PatchPractitionerPsvRequest request,
                    HttpContext httpContext,
                    IPractitionerWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var ifMatchHeader = httpContext.Request.Headers.IfMatch.FirstOrDefault();
                    var actorContext = PractitionerActorResolver.Resolve(httpContext);

                    var result = await workflowService.PatchPsvAsync(
                        id,
                        request,
                        ifMatchHeader,
                        actorContext,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.PractitionerEditPsv)
            .WithName(nameof(PatchPractitionerPsvEndpoint))
            .WithTags("Practitioner");
    }
}

public sealed class CompletePractitionerEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/practitioners/{id:guid}/complete",
                async (
                    Guid id,
                    HttpContext httpContext,
                    IPractitionerWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var actorContext = PractitionerActorResolver.Resolve(httpContext);
                    var result = await workflowService.CompleteAsync(id, actorContext, cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.ProfileApproveComplete)
            .WithName(nameof(CompletePractitionerEndpoint))
            .WithTags("Practitioner");
    }
}

public sealed class AmendPractitionerEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/practitioners/{id:guid}/amend",
                async (
                    Guid id,
                    HttpContext httpContext,
                    IPractitionerWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var actorContext = PractitionerActorResolver.Resolve(httpContext);
                    var result = await workflowService.AmendAsync(id, actorContext, cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.PractitionerEditCvo)
            .WithName(nameof(AmendPractitionerEndpoint))
            .WithTags("Practitioner");
    }
}

public sealed class DeletePractitionerEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapDelete(
                "/practitioners/{id:guid}",
                async (
                    Guid id,
                    [FromBody] DeletePractitionerRequest request,
                    HttpContext httpContext,
                    IPractitionerWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var actorContext = PractitionerActorResolver.Resolve(httpContext);
                    var result = await workflowService.SoftDeleteAsync(
                        id,
                        request,
                        actorContext,
                        cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.PractitionerDelete)
            .WithName(nameof(DeletePractitionerEndpoint))
            .WithTags("Practitioner");
    }
}

internal static class PractitionerActorResolver
{
    public static PractitionerActorContext Resolve(HttpContext httpContext)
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

        return new PractitionerActorContext(
            actorUserId,
            actorEmail,
            roleSnapshot,
            clientIp,
            httpContext.TraceIdentifier);
    }
}
