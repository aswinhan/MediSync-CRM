using Modules.SalesforceIntegration.Features.Features.Salesforce;

namespace Modules.SalesforceIntegration.Features.Features.MasterData;

public sealed class MasterDataEndpoints : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/master-data",
                async (IMasterDataService service, CancellationToken cancellationToken) =>
                    (await service.GetAsync(cancellationToken)).ToHttpResult())
            .RequireAuthorization(IdentityPermissionCodes.PractitionerRead)
            .WithName("GetMasterData")
            .WithTags("MasterData");

        routeBuilder.MapGet(
                "/admin/master-data",
                async (IMasterDataService service, CancellationToken cancellationToken) =>
                    (await service.GetAllAsync(cancellationToken)).ToHttpResult())
            .RequireAuthorization(IdentityPermissionCodes.MasterDataManage)
            .WithName("GetAllMasterData")
            .WithTags("MasterData");

        routeBuilder.MapPost(
                "/admin/master-data",
                async (
                    [FromBody] UpsertMasterPicklistItemRequest request,
                    HttpContext httpContext,
                    IMasterDataService service,
                    CancellationToken cancellationToken) =>
                    (await service.CreateAsync(
                        request,
                        cancellationToken,
                        SalesforceEndpointHelpers.ResolveActor(httpContext))).ToHttpResult())
            .RequireAuthorization(IdentityPermissionCodes.MasterDataManage)
            .WithName("CreateMasterPicklistItem")
            .WithTags("MasterData");

        routeBuilder.MapPut(
                "/admin/master-data/{id:guid}",
                async (
                    Guid id,
                    [FromBody] UpsertMasterPicklistItemRequest request,
                    HttpContext httpContext,
                    IMasterDataService service,
                    CancellationToken cancellationToken) =>
                    (await service.UpdateAsync(
                        id,
                        request,
                        cancellationToken,
                        SalesforceEndpointHelpers.ResolveActor(httpContext))).ToHttpResult())
            .RequireAuthorization(IdentityPermissionCodes.MasterDataManage)
            .WithName("UpdateMasterPicklistItem")
            .WithTags("MasterData");

        routeBuilder.MapPatch(
                "/admin/master-data/{id:guid}/toggle-active",
                async (
                    Guid id,
                    HttpContext httpContext,
                    IMasterDataService service,
                    CancellationToken cancellationToken) =>
                    (await service.ToggleActiveAsync(
                        id,
                        cancellationToken,
                        SalesforceEndpointHelpers.ResolveActor(httpContext))).ToHttpResult())
            .RequireAuthorization(IdentityPermissionCodes.MasterDataManage)
            .WithName("ToggleMasterPicklistItemActive")
            .WithTags("MasterData");
    }
}
