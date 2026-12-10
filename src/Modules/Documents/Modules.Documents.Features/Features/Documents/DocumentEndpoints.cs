using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Modules.Common.API.Abstractions;
using Modules.Common.API.Extensions;
using Modules.Documents.Features.Abstractions;
using Modules.Documents.PublicApi.Contracts;
using Modules.IdentityAccess.PublicApi.Contracts;

namespace Modules.Documents.Features.Features.Documents;

public sealed class GetDocumentVaultSummaryEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/documents/summary",
                async (
                    IDocumentWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var summaryResult = await workflowService.GetVaultSummaryAsync(cancellationToken);
                    return summaryResult.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.PractitionerRead)
            .WithName(nameof(GetDocumentVaultSummaryEndpoint))
            .WithTags("Documents");
    }
}

public sealed class GetDocumentVaultEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/documents",
                async (
                    [FromQuery] string? search,
                    [FromQuery] string? entityType,
                    [FromQuery] string? documentCategory,
                    [FromQuery] string? expirationStatus,
                    [FromQuery] string? syncStatus,
                    [FromQuery] string? sortBy,
                    [FromQuery] string? sortDir,
                    [FromQuery] int? page,
                    [FromQuery] int? pageSize,
                    IDocumentWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var query = new DocumentsVaultQuery(
                        search,
                        entityType,
                        documentCategory,
                        expirationStatus,
                        syncStatus,
                        sortBy,
                        sortDir,
                        page ?? 1,
                        pageSize ?? 25);

                    var result = await workflowService.GetVaultDocumentsAsync(query, cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.PractitionerRead)
            .WithName(nameof(GetDocumentVaultEndpoint))
            .WithTags("Documents");
    }
}

public sealed class UploadDocumentEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/documents/upload",
                async (
                    HttpContext httpContext,
                    IFormFile file,
                    [FromForm] CredentialingEntityType ownerEntityType,
                    [FromForm] Guid ownerEntityId,
                    [FromForm] UcDocumentTypeCode ucDocumentType,
                    [FromForm] DocumentCategoryCode? documentCategory,
                    [FromForm] string? childItemKey,
                    [FromForm] DateOnly? expirationDate,
                    IDocumentWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var actorContext = DocumentHttpActorResolver.Resolve(httpContext);

                    await using var fileStream = file.OpenReadStream();
                    var uploadResult = await workflowService.UploadPdfAsync(
                        ownerEntityType,
                        ownerEntityId,
                        ucDocumentType,
                        childItemKey,
                        expirationDate,
                        file.FileName,
                        file.Length,
                        fileStream,
                        actorContext,
                        cancellationToken,
                        documentCategory);

                    return uploadResult.ToHttpResult(createdDocument =>
                        TypedResults.Created(
                            $"/api/v1/documents/{createdDocument.DocumentId}/stream",
                            createdDocument));
                })
            .DisableAntiforgery()
            .RequireAuthorization(IdentityPermissionCodes.DocumentsUpload)
            .WithName(nameof(UploadDocumentEndpoint))
            .WithTags("Documents");
    }
}

public sealed class ReplaceDocumentEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/documents/{documentId:guid}/replace",
                async (
                    Guid documentId,
                    HttpContext httpContext,
                    IFormFile file,
                    [FromForm] DateOnly? expirationDate,
                    [FromForm] DocumentStatusCode? documentStatus,
                    IDocumentWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var actorContext = DocumentHttpActorResolver.Resolve(httpContext);

                    await using var fileStream = file.OpenReadStream();
                    var replaceResult = await workflowService.ReplaceDocumentAsync(
                        documentId,
                        expirationDate,
                        documentStatus,
                        file.FileName,
                        file.Length,
                        fileStream,
                        actorContext,
                        cancellationToken);

                    return replaceResult.ToHttpResult();
                })
            .DisableAntiforgery()
            .RequireAuthorization(IdentityPermissionCodes.DocumentsUpload)
            .WithName(nameof(ReplaceDocumentEndpoint))
            .WithTags("Documents");
    }
}

public sealed class ArchiveDocumentEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/documents/{documentId:guid}/archive",
                async (
                    Guid documentId,
                    [FromBody] ArchiveDocumentRequest request,
                    HttpContext httpContext,
                    IDocumentWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var actorContext = DocumentHttpActorResolver.Resolve(httpContext);
                    var archiveResult = await workflowService.ArchiveDocumentAsync(
                        documentId,
                        request,
                        actorContext,
                        cancellationToken);

                    return archiveResult.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.PractitionerDelete)
            .WithName(nameof(ArchiveDocumentEndpoint))
            .WithTags("Documents");
    }
}

public sealed class StreamDocumentEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/documents/{documentId:guid}/stream",
                async (
                    Guid documentId,
                    HttpContext httpContext,
                    IDocumentWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var actorContext = DocumentHttpActorResolver.Resolve(httpContext);
                    var streamResult = await workflowService.OpenPreviewStreamAsync(
                        documentId,
                        actorContext,
                        cancellationToken);

                    return streamResult.ToHttpResult(payload =>
                    {
                        httpContext.Response.Headers.ContentDisposition =
                            $"inline; filename=\"{payload.FileName}\"";
                        return Results.File(
                            payload.ContentStream,
                            "application/pdf",
                            enableRangeProcessing: true);
                    });
                })
            .RequireAuthorization(IdentityPermissionCodes.DocumentsDownload)
            .WithName(nameof(StreamDocumentEndpoint))
            .WithTags("Documents");
    }
}

public sealed class UpdateDocumentMetadataEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPatch(
                "/documents/{documentId:guid}/metadata",
                async (
                    Guid documentId,
                    [FromBody] UpdateDocumentMetadataRequest request,
                    HttpContext httpContext,
                    IDocumentWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var actorContext = DocumentHttpActorResolver.Resolve(httpContext);
                    var updateResult = await workflowService.UpdateMetadataAsync(
                        documentId,
                        request,
                        actorContext,
                        cancellationToken);

                    return updateResult.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.DocumentsUpload)
            .WithName(nameof(UpdateDocumentMetadataEndpoint))
            .WithTags("Documents");
    }
}

public sealed class GetExpiringDocumentsEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/documents/expiring",
                async (
                    [FromQuery] int? days,
                    [FromQuery] bool? includeExpired,
                    IDocumentWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    var result = await workflowService.GetExpiringDocumentsAsync(
                        days ?? 90,
                        includeExpired ?? true,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.PractitionerRead)
            .WithName(nameof(GetExpiringDocumentsEndpoint))
            .WithTags("Documents");
    }
}

internal static class DocumentHttpActorResolver
{
    public static DocumentActorContext Resolve(HttpContext httpContext)
    {
        var userPrincipal = httpContext.User;
        var userIdClaim = userPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        _ = Guid.TryParse(userIdClaim, out var actorUserId);

        var actorEmail = userPrincipal.FindFirstValue(ClaimTypes.Email)
            ?? userPrincipal.Identity?.Name
            ?? "anonymous@medisync.local";

        var roleClaims = userPrincipal.FindAll(ClaimTypes.Role)
            .Select(claim => claim.Value)
            .ToArray();

        var roleSnapshot = roleClaims.Length > 0
            ? string.Join(", ", roleClaims)
            : "AuthenticatedUser";

        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
        var correlationId = httpContext.TraceIdentifier;

        return new DocumentActorContext(
            actorUserId,
            actorEmail,
            roleSnapshot,
            clientIp,
            correlationId);
    }
}
