using System.Text.Json;

namespace Modules.ActivityAudit.Features.Features.DatabaseBackup;

public sealed class DatabaseBackupEndpoints : IApiEndpoint
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        var group = routeBuilder.MapGroup("/admin/database-backup")
            .RequireAuthorization(IdentityPermissionCodes.DatabaseBackupManage)
            .WithTags("DatabaseBackup");

        group.MapGet(
                "/summary",
                async (
                    IDatabaseBackupService service,
                    CancellationToken cancellationToken) =>
                    (await service.GetSummaryAsync(cancellationToken)).ToHttpResult())
            .WithName("GetDatabaseBackupSummary");

        group.MapGet(
                "/history",
                async (
                    [FromQuery] string? search,
                    [FromQuery] DatabaseBackupOperationCode? operation,
                    [FromQuery] DatabaseBackupStatusCode? status,
                    [FromQuery] string? sortBy,
                    [FromQuery] string? sortDir,
                    [FromQuery] int? page,
                    [FromQuery] int? pageSize,
                    IDatabaseBackupService service,
                    CancellationToken cancellationToken) =>
                {
                    var query = new DatabaseBackupHistoryQuery(
                        search,
                        operation,
                        status,
                        sortBy,
                        sortDir,
                        page ?? 1,
                        pageSize ?? 10);

                    return (await service.GetHistoryAsync(query, cancellationToken)).ToHttpResult();
                })
            .WithName("GetDatabaseBackupHistory");

        group.MapGet(
                "/files",
                async (
                    [FromQuery] string? directory,
                    IDatabaseBackupService service,
                    CancellationToken cancellationToken) =>
                    (await service.ListBackupFilesAsync(directory, cancellationToken)).ToHttpResult())
            .WithName("GetDatabaseBackupFiles");

        group.MapPost(
                "/create",
                async (
                    [FromBody] CreateDatabaseBackupRequest request,
                    HttpContext httpContext,
                    IDatabaseBackupService service,
                    CancellationToken cancellationToken) =>
                {
                    var actor = ResolveActor(httpContext);
                    return (await service.CreateBackupAsync(request, actor, cancellationToken)).ToHttpResult();
                })
            .WithName("CreateDatabaseBackup");

        group.MapPost(
                "/restore",
                async (
                    HttpContext httpContext,
                    IDatabaseBackupService service,
                    CancellationToken cancellationToken) =>
                {
                    var actor = ResolveActor(httpContext);

                    if (httpContext.Request.HasFormContentType)
                    {
                        var form = await httpContext.Request.ReadFormAsync(cancellationToken);
                        var reason = form["reason"].ToString();
                        var existingFilePath = form["existingFilePath"].ToString();
                        var uploadedFile = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();

                        if (uploadedFile is not null && uploadedFile.Length > 0)
                        {
                            await using var stream = uploadedFile.OpenReadStream();
                            var uploadResult = await service.RestoreFromUploadedStreamAsync(
                                uploadedFile.FileName,
                                stream,
                                reason,
                                actor,
                                cancellationToken);
                            return uploadResult.ToHttpResult();
                        }

                        if (!string.IsNullOrWhiteSpace(existingFilePath))
                        {
                            var existingResult = await service.RestoreFromExistingFileAsync(
                                existingFilePath,
                                reason,
                                actor,
                                cancellationToken);
                            return existingResult.ToHttpResult();
                        }

                        return Result.Failure<DatabaseBackupHistoryDto>(
                            Error.Validation(
                                "DatabaseBackup.RestoreSourceRequired",
                                "Provide either a .bak file upload or an existing server .bak file path."))
                            .ToHttpResult();
                    }

                    RestoreDatabaseBackupRequest? jsonRequest = null;
                    try
                    {
                        jsonRequest = await JsonSerializer.DeserializeAsync<RestoreDatabaseBackupRequest>(
                            httpContext.Request.Body,
                            JsonOptions,
                            cancellationToken);
                    }
                    catch (JsonException)
                    {
                        return Result.Failure<DatabaseBackupHistoryDto>(
                            Error.Validation(
                                "DatabaseBackup.InvalidPayload",
                                "Invalid JSON restore request payload."))
                            .ToHttpResult();
                    }

                    if (jsonRequest is null || string.IsNullOrWhiteSpace(jsonRequest.ExistingFilePath))
                    {
                        return Result.Failure<DatabaseBackupHistoryDto>(
                            Error.Validation(
                                "DatabaseBackup.RestoreSourceRequired",
                                "Provide an existing server .bak file path or upload a .bak file."))
                            .ToHttpResult();
                    }

                    var result = await service.RestoreFromExistingFileAsync(
                        jsonRequest.ExistingFilePath,
                        jsonRequest.Reason,
                        actor,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .WithMetadata(new RequestSizeLimitAttribute(1024L * 1024 * 1024))
            .WithName("RestoreDatabaseBackup");

        group.MapGet(
                "/{id:guid}/download",
                async (
                    Guid id,
                    IDatabaseBackupService service,
                    CancellationToken cancellationToken) =>
                {
                    var descriptorResult = await service.GetDownloadDescriptorAsync(id, cancellationToken);
                    return descriptorResult.ToHttpResult(descriptor =>
                        Results.File(
                            descriptor.FilePath,
                            "application/octet-stream",
                            descriptor.FileName,
                            enableRangeProcessing: true));
                })
            .WithName("DownloadDatabaseBackup");

        group.MapDelete(
                "/{id:guid}",
                async (
                    Guid id,
                    [FromQuery] string? reason,
                    [FromQuery] bool? deleteFile,
                    HttpContext httpContext,
                    IDatabaseBackupService service,
                    CancellationToken cancellationToken) =>
                {
                    if (!httpContext.User.IsInRole("SuperAdmin"))
                    {
                        return Results.Forbid();
                    }

                    DeleteDatabaseBackupRequest? bodyRequest = null;
                    if (httpContext.Request.ContentLength is > 0 ||
                        (!string.IsNullOrWhiteSpace(httpContext.Request.ContentType) &&
                         httpContext.Request.ContentType.Contains("json", StringComparison.OrdinalIgnoreCase)))
                    {
                        try
                        {
                            bodyRequest = await JsonSerializer.DeserializeAsync<DeleteDatabaseBackupRequest>(
                                httpContext.Request.Body,
                                JsonOptions,
                                cancellationToken);
                        }
                        catch (JsonException)
                        {
                            return Result.Failure<DeleteDatabaseBackupResponse>(
                                Error.Validation("DatabaseBackup.InvalidPayload", "Invalid JSON delete request payload."))
                                .ToHttpResult();
                        }
                    }

                    var effectiveRequest = bodyRequest ?? new DeleteDatabaseBackupRequest(
                        reason ?? string.Empty,
                        deleteFile ?? true);

                    var actor = ResolveActor(httpContext);
                    return (await service.DeleteBackupAsync(id, effectiveRequest, actor, cancellationToken)).ToHttpResult();
                })
            .RequireAuthorization(policy => policy.RequireRole("SuperAdmin"))
            .WithName("DeleteDatabaseBackup");

        group.MapDelete(
                "/bulk",
                async (
                    [FromBody] BulkDeleteDatabaseBackupsRequest request,
                    HttpContext httpContext,
                    IDatabaseBackupService service,
                    CancellationToken cancellationToken) =>
                {
                    if (!httpContext.User.IsInRole("SuperAdmin"))
                    {
                        return Results.Forbid();
                    }

                    var actor = ResolveActor(httpContext);
                    return (await service.BulkDeleteBackupsAsync(request, actor, cancellationToken)).ToHttpResult();
                })
            .RequireAuthorization(policy => policy.RequireRole("SuperAdmin"))
            .WithName("BulkDeleteDatabaseBackups");
    }

    private static DatabaseBackupActorContext ResolveActor(HttpContext httpContext)
    {
        var userPrincipal = httpContext.User;
        _ = Guid.TryParse(userPrincipal.FindFirstValue(ClaimTypes.NameIdentifier), out var actorUserId);

        var actorEmail = userPrincipal.FindFirstValue(ClaimTypes.Email)
            ?? userPrincipal.Identity?.Name
            ?? "anonymous@medisync.local";

        var roles = userPrincipal.FindAll(ClaimTypes.Role)
            .Select(claim => claim.Value)
            .ToArray();

        var roleSnapshot = roles.Length > 0 ? string.Join(", ", roles) : "AuthenticatedUser";
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";

        return new DatabaseBackupActorContext(
            actorUserId,
            actorEmail,
            roleSnapshot,
            clientIp,
            httpContext.TraceIdentifier);
    }
}
