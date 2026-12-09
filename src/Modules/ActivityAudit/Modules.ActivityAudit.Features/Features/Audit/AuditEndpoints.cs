using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Modules.ActivityAudit.Features.Abstractions;
using Modules.ActivityAudit.PublicApi.Contracts;
using Modules.Common.API.Abstractions;
using Modules.Common.API.Extensions;
using Modules.IdentityAccess.PublicApi.Contracts;

namespace Modules.ActivityAudit.Features.Features.Audit;

public sealed class GetAuditSummaryEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/audit/summary",
                async (
                    ClaimsPrincipal userPrincipal,
                    IAuthorizationService authorizationService,
                    IAuditQueryAndExportService auditQueryService,
                    CancellationToken cancellationToken) =>
                {
                    if (!AuditAuthorizationHelper.TryGetActorUserId(userPrincipal, out var actorUserId))
                    {
                        return Results.Unauthorized();
                    }

                    var hasFullAuditAccess = await AuditAuthorizationHelper.HasFullAuditViewAsync(
                        userPrincipal,
                        authorizationService);

                    var result = await auditQueryService.GetSummaryAsync(
                        actorUserId,
                        hasFullAuditAccess,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.AuditView)
            .WithName(nameof(GetAuditSummaryEndpoint))
            .WithTags("ActivityAudit");
    }
}

public sealed class GetAuditEventsEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/audit",
                async (
                    [FromQuery] string? search,
                    [FromQuery] AuditCategoryCode? category,
                    [FromQuery] string? entityType,
                    [FromQuery] Guid? entityId,
                    [FromQuery] AuditActionCode? action,
                    [FromQuery] DateTime? fromUtc,
                    [FromQuery] DateTime? toUtc,
                    [FromQuery] string? sortBy,
                    [FromQuery] string? sortDir,
                    [FromQuery] int? page,
                    [FromQuery] int? pageSize,
                    ClaimsPrincipal userPrincipal,
                    IAuthorizationService authorizationService,
                    IAuditQueryAndExportService auditQueryService,
                    CancellationToken cancellationToken) =>
                {
                    if (!AuditAuthorizationHelper.TryGetActorUserId(userPrincipal, out var actorUserId))
                    {
                        return Results.Unauthorized();
                    }

                    var hasFullAuditAccess = await AuditAuthorizationHelper.HasFullAuditViewAsync(
                        userPrincipal,
                        authorizationService);

                    var query = new AuditQueryParameters(
                        search,
                        category,
                        entityType,
                        entityId,
                        fromUtc,
                        toUtc,
                        page ?? 1,
                        pageSize ?? 25,
                        action,
                        sortBy,
                        sortDir);

                    var result = await auditQueryService.GetPagedAuditEventsAsync(
                        query,
                        actorUserId,
                        hasFullAuditAccess,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.AuditView)
            .WithName(nameof(GetAuditEventsEndpoint))
            .WithTags("ActivityAudit");
    }
}

public sealed class GetAuditEventDetailEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/audit/{eventId:guid}",
                async (
                    Guid eventId,
                    ClaimsPrincipal userPrincipal,
                    IAuthorizationService authorizationService,
                    IAuditQueryAndExportService auditQueryService,
                    CancellationToken cancellationToken) =>
                {
                    if (!AuditAuthorizationHelper.TryGetActorUserId(userPrincipal, out var actorUserId))
                    {
                        return Results.Unauthorized();
                    }

                    var hasFullAuditAccess = await AuditAuthorizationHelper.HasFullAuditViewAsync(
                        userPrincipal,
                        authorizationService);

                    var result = await auditQueryService.GetAuditEventByIdAsync(
                        eventId,
                        actorUserId,
                        hasFullAuditAccess,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.AuditView)
            .WithName(nameof(GetAuditEventDetailEndpoint))
            .WithTags("ActivityAudit");
    }
}

public sealed class VerifyAuditChainEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/audit/verify-chain",
                async (
                    IAuditQueryAndExportService auditQueryService,
                    CancellationToken cancellationToken) =>
                {
                    var result = await auditQueryService.VerifyHashChainAsync(cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.AuditView)
            .WithName(nameof(VerifyAuditChainEndpoint))
            .WithTags("ActivityAudit");
    }
}

public sealed class ExportAuditCsvEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/audit/export",
                async (
                    [FromQuery] string? search,
                    [FromQuery] AuditCategoryCode? category,
                    [FromQuery] string? entityType,
                    [FromQuery] Guid? entityId,
                    [FromQuery] DateTime? fromUtc,
                    [FromQuery] DateTime? toUtc,
                    ClaimsPrincipal userPrincipal,
                    IAuthorizationService authorizationService,
                    IAuditQueryAndExportService auditQueryService,
                    CancellationToken cancellationToken) =>
                {
                    if (!AuditAuthorizationHelper.TryGetActorUserId(userPrincipal, out var actorUserId))
                    {
                        return Results.Unauthorized();
                    }

                    var hasFullAuditAccess = await AuditAuthorizationHelper.HasFullAuditViewAsync(
                        userPrincipal,
                        authorizationService);

                    var query = new AuditQueryParameters(
                        search,
                        category,
                        entityType,
                        entityId,
                        fromUtc,
                        toUtc,
                        1,
                        5000);

                    var exportResult = await auditQueryService.ExportFilteredCsvAsync(
                        query,
                        actorUserId,
                        hasFullAuditAccess,
                        cancellationToken);

                    return exportResult.ToHttpResult(csvBytes => Results.File(
                        csvBytes,
                        "text/csv",
                        $"medisync-audit-export-{DateTime.UtcNow:yyyyMMddHHmmss}.csv"));
                })
            .RequireAuthorization(IdentityPermissionCodes.AuditExport)
            .WithName(nameof(ExportAuditCsvEndpoint))
            .WithTags("ActivityAudit");
    }
}

internal static class AuditAuthorizationHelper
{
    public static bool TryGetActorUserId(ClaimsPrincipal userPrincipal, out Guid actorUserId)
    {
        var userIdClaim = userPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(userIdClaim, out actorUserId);
    }

    public static async Task<bool> HasFullAuditViewAsync(
        ClaimsPrincipal userPrincipal,
        IAuthorizationService authorizationService)
    {
        var auditViewResult = await authorizationService.AuthorizeAsync(
            userPrincipal,
            IdentityPermissionCodes.AuditView);

        if (!auditViewResult.Succeeded)
        {
            return false;
        }

        if (userPrincipal.IsInRole("SuperAdmin") ||
            userPrincipal.IsInRole("CredentialingAdmin") ||
            userPrincipal.IsInRole("ComplianceAuditor"))
        {
            return true;
        }

        var exportAuthResult = await authorizationService.AuthorizeAsync(
            userPrincipal,
            IdentityPermissionCodes.AuditExport);

        return exportAuthResult.Succeeded;
    }
}
