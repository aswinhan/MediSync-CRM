using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Modules.Common.API.Abstractions;
using Modules.Common.API.Extensions;
using Modules.Common.Domain.Primitives;
using Modules.IdentityAccess.PublicApi.Contracts;
using Modules.SalesforceIntegration.Features.Abstractions;
using Modules.SalesforceIntegration.PublicApi.Abstractions;
using Modules.SalesforceIntegration.PublicApi.Contracts;

namespace Modules.SalesforceIntegration.Features.Features.Salesforce;

public sealed class PreflightSalesforcePushEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/salesforce/preflight/{entityType}/{id:guid}",
                async (
                    string entityType,
                    Guid id,
                    [FromQuery] SalesforceEnvironmentCode? environment,
                    ISalesforceSyncWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    if (!SalesforceEndpointHelpers.TryParseEntityType(entityType, out var parsedType))
                    {
                        return Result.Failure<SalesforcePushPreflightResponse>(Error.Validation(
                                "Salesforce.InvalidEntityType",
                                $"Unsupported entityType '{entityType}'. Expected 'practitioner' or 'organization'."))
                            .ToHttpResult();
                    }

                    var result = await workflowService.PreflightPushAsync(
                        parsedType,
                        id,
                        environment,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.SalesforcePush)
            .WithName(nameof(PreflightSalesforcePushEndpoint))
            .WithTags("SalesforceIntegration");
    }
}

public sealed class PushToSalesforceEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/salesforce/push/{entityType}/{id:guid}",
                async (
                    string entityType,
                    Guid id,
                    [FromBody] SalesforcePushRequest? request,
                    HttpContext httpContext,
                    ISalesforceSyncWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    if (!SalesforceEndpointHelpers.TryParseEntityType(entityType, out var parsedType))
                    {
                        return Result.Failure<SalesforcePushResponse>(Error.Validation(
                                "Salesforce.InvalidEntityType",
                                $"Unsupported entityType '{entityType}'. Expected 'practitioner' or 'organization'."))
                            .ToHttpResult();
                    }

                    var actorContext = SalesforceEndpointHelpers.ResolveActor(httpContext);
                    var effectiveRequest = request ?? new SalesforcePushRequest(null, null);

                    var result = await workflowService.PushAsync(
                        parsedType,
                        id,
                        effectiveRequest,
                        actorContext,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.SalesforcePush)
            .WithName(nameof(PushToSalesforceEndpoint))
            .WithTags("SalesforceIntegration");
    }
}

public sealed class PullFromSalesforceEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/salesforce/pull/{entityType}",
                async (
                    string entityType,
                    [FromBody] SalesforcePullRequest request,
                    HttpContext httpContext,
                    ISalesforceSyncWorkflowService workflowService,
                    CancellationToken cancellationToken) =>
                {
                    if (!SalesforceEndpointHelpers.TryParseEntityType(entityType, out var parsedType))
                    {
                        return Result.Failure<SalesforcePullResponse>(Error.Validation(
                                "Salesforce.InvalidEntityType",
                                $"Unsupported entityType '{entityType}'. Expected 'practitioner' or 'organization'."))
                            .ToHttpResult();
                    }

                    var actorContext = SalesforceEndpointHelpers.ResolveActor(httpContext);
                    var result = await workflowService.PullCredentialingProfileAsync(
                        parsedType,
                        request.SalesforceProfileId,
                        request.TargetEnvironment,
                        actorContext.ActorUserId,
                        actorContext.ActorEmail,
                        actorContext.ActorRoleSnapshot,
                        actorContext.ClientIp,
                        actorContext.CorrelationId,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.SalesforcePull)
            .WithName(nameof(PullFromSalesforceEndpoint))
            .WithTags("SalesforceIntegration");
    }
}

public sealed class GetSalesforceServiceListingsEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/salesforce/lookups/service-listings",
                async (
                    [FromQuery] bool? refresh,
                    [FromQuery] SalesforceEnvironmentCode? environment,
                    ISalesforceIntegrationModuleApi moduleApi,
                    CancellationToken cancellationToken) =>
                {
                    var result = await moduleApi.GetServiceListingsAsync(
                        refresh ?? false,
                        environment,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.OrganizationRead)
            .WithName(nameof(GetSalesforceServiceListingsEndpoint))
            .WithTags("SalesforceIntegration");
    }
}

public sealed class GetSalesforceAccountSitesEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/salesforce/lookups/account-sites/{sfProfileId}",
                async (
                    string sfProfileId,
                    [FromQuery] SalesforceEnvironmentCode? environment,
                    ISalesforceIntegrationModuleApi moduleApi,
                    CancellationToken cancellationToken) =>
                {
                    var result = await moduleApi.GetAccountSitesAsync(
                        sfProfileId,
                        environment,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.OrganizationRead)
            .WithName(nameof(GetSalesforceAccountSitesEndpoint))
            .WithTags("SalesforceIntegration");
    }
}

public sealed class GetSalesforceEnvironmentEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/salesforce/environment",
                async (
                    ISalesforceIntegrationModuleApi moduleApi,
                    CancellationToken cancellationToken) =>
                {
                    var result = await moduleApi.GetEnvironmentConfigurationAsync(cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.RbacManage)
            .WithName(nameof(GetSalesforceEnvironmentEndpoint))
            .WithTags("SalesforceIntegration");
    }
}

public sealed class SwitchSalesforceEnvironmentEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPut(
                "/salesforce/environment",
                async (
                    [FromBody] SwitchSalesforceEnvironmentRequest request,
                    HttpContext httpContext,
                    ISalesforceIntegrationModuleApi moduleApi,
                    CancellationToken cancellationToken) =>
                {
                    var actor = SalesforceEndpointHelpers.ResolveActor(httpContext);
                    var result = await moduleApi.SwitchEnvironmentAsync(
                        request.Environment,
                        actor.ActorEmail,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.RbacManage)
            .WithName(nameof(SwitchSalesforceEnvironmentEndpoint))
            .WithTags("SalesforceIntegration");
    }
}

public sealed class GetSalesforceSettingsEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/salesforce/settings",
                async (
                    ISalesforceSettingsWorkflowService settingsService,
                    CancellationToken cancellationToken) =>
                {
                    var result = await settingsService.GetSettingsAsync(cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.RbacManage)
            .WithName(nameof(GetSalesforceSettingsEndpoint))
            .WithTags("SalesforceIntegration");
    }
}

public sealed class UpdateSalesforceSettingsEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPut(
                "/salesforce/settings/{environmentKey}",
                async (
                    string environmentKey,
                    [FromBody] UpdateSalesforceEnvironmentSettingsRequest request,
                    HttpContext httpContext,
                    ISalesforceSettingsWorkflowService settingsService,
                    CancellationToken cancellationToken) =>
                {
                    var actor = SalesforceEndpointHelpers.ResolveActor(httpContext);
                    var result = await settingsService.UpdateSettingsAsync(
                        environmentKey,
                        request,
                        actor,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.RbacManage)
            .WithName(nameof(UpdateSalesforceSettingsEndpoint))
            .WithTags("SalesforceIntegration");
    }
}

public sealed class TestSalesforceConnectionEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/salesforce/settings/{environmentKey}/test-connection",
                async (
                    string environmentKey,
                    ISalesforceSettingsWorkflowService settingsService,
                    CancellationToken cancellationToken) =>
                {
                    var result = await settingsService.TestConnectionAsync(
                        environmentKey,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.RbacManage)
            .WithName(nameof(TestSalesforceConnectionEndpoint))
            .WithTags("SalesforceIntegration");
    }
}

public sealed class SyncSalesforceCatalogEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/salesforce/settings/sync-catalog",
                async (
                    HttpContext httpContext,
                    ISalesforceSettingsWorkflowService settingsService,
                    CancellationToken cancellationToken) =>
                {
                    var actor = SalesforceEndpointHelpers.ResolveActor(httpContext);
                    var result = await settingsService.SyncCatalogAsync(
                        actor,
                        cancellationToken);

                    return result.ToHttpResult();
                })
            .RequireAuthorization(IdentityPermissionCodes.RbacManage)
            .WithName(nameof(SyncSalesforceCatalogEndpoint))
            .WithTags("SalesforceIntegration");
    }
}

internal static class SalesforceEndpointHelpers
{
    public static bool TryParseEntityType(string rawEntityType, out SalesforceSyncEntityType entityType)
    {
        if (string.Equals(rawEntityType, "practitioner", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(rawEntityType, "practitioners", StringComparison.OrdinalIgnoreCase))
        {
            entityType = SalesforceSyncEntityType.Practitioner;
            return true;
        }

        if (string.Equals(rawEntityType, "organization", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(rawEntityType, "organizations", StringComparison.OrdinalIgnoreCase))
        {
            entityType = SalesforceSyncEntityType.Organization;
            return true;
        }

        entityType = default;
        return false;
    }

    public static SalesforceActorContext ResolveActor(HttpContext httpContext)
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

        return new SalesforceActorContext(
            actorUserId,
            actorEmail,
            roleSnapshot,
            clientIp,
            httpContext.TraceIdentifier);
    }
}
