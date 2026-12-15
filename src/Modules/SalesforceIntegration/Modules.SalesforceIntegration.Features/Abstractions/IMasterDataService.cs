namespace Modules.SalesforceIntegration.Features.Abstractions;

public interface IMasterDataService
{
    Task<Result<IReadOnlyList<MasterDataCategoryDto>>> GetAsync(CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<MasterDataCategoryDto>>> GetAllAsync(CancellationToken cancellationToken);

    Task<Result<MasterPicklistItemDto>> CreateAsync(
        UpsertMasterPicklistItemRequest request,
        CancellationToken cancellationToken,
        SalesforceActorContext? actorContext = null);

    Task<Result<MasterPicklistItemDto>> UpdateAsync(
        Guid id,
        UpsertMasterPicklistItemRequest request,
        CancellationToken cancellationToken,
        SalesforceActorContext? actorContext = null);

    Task<Result<MasterPicklistItemDto>> ToggleActiveAsync(
        Guid id,
        CancellationToken cancellationToken,
        SalesforceActorContext? actorContext = null);
}
