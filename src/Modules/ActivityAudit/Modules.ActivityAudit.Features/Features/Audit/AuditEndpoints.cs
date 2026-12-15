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
                    [FromQuery] string? category,
                    [FromQuery] string? entityType,
                    [FromQuery] Guid? entityId,
                    [FromQuery] Guid? eventId,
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

                    if (!AuditAuthorizationHelper.TryParseCategory(category, out var parsedCategory))
                    {
                        return Results.BadRequest(new ProblemDetails
                        {
                            Status = StatusCodes.Status400BadRequest,
                            Title = "Invalid audit category filter.",
                            Detail = $"Unrecognized audit category '{category}'.",
                        });
                    }

                    var hasFullAuditAccess = await AuditAuthorizationHelper.HasFullAuditViewAsync(
                        userPrincipal,
                        authorizationService);

                    var query = new AuditQueryParameters(
                        search,
                        parsedCategory,
                        entityType,
                        entityId,
                        fromUtc,
                        toUtc,
                        page ?? 1,
                        pageSize ?? 25,
                        action,
                        sortBy,
                        sortDir,
                        eventId);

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
                    [FromQuery] string? category,
                    [FromQuery] string? entityType,
                    [FromQuery] Guid? entityId,
                    [FromQuery] Guid? eventId,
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

                    if (!AuditAuthorizationHelper.TryParseCategory(category, out var parsedCategory))
                    {
                        return Results.BadRequest(new ProblemDetails
                        {
                            Status = StatusCodes.Status400BadRequest,
                            Title = "Invalid audit category filter.",
                            Detail = $"Unrecognized audit category '{category}'.",
                        });
                    }

                    var hasFullAuditAccess = await AuditAuthorizationHelper.HasFullAuditViewAsync(
                        userPrincipal,
                        authorizationService);

                    var query = new AuditQueryParameters(
                        search,
                        parsedCategory,
                        entityType,
                        entityId,
                        fromUtc,
                        toUtc,
                        1,
                        5000,
                        EventId: eventId);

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
    public static bool TryParseCategory(string? rawCategory, out AuditCategoryCode? parsedCategory)
    {
        if (string.IsNullOrWhiteSpace(rawCategory))
        {
            parsedCategory = null;
            return true;
        }

        var normalized = rawCategory.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Trim();

        if (Enum.TryParse<AuditCategoryCode>(normalized, ignoreCase: true, out var parsed) &&
            Enum.IsDefined(parsed))
        {
            parsedCategory = parsed;
            return true;
        }

        parsedCategory = null;
        return false;
    }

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
