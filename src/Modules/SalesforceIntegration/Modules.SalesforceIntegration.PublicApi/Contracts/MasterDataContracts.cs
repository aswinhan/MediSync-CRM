namespace Modules.SalesforceIntegration.PublicApi.Contracts;

public sealed record MasterPicklistItemDto(
    Guid Id,
    string Category,
    string Code,
    string Label,
    string? SubCategoryOrOrg,
    int SortOrder,
    bool IsActive);

public sealed record MasterDataCategoryDto(
    string Category,
    IReadOnlyList<MasterPicklistItemDto> Items);

public sealed record UpsertMasterPicklistItemRequest(
    string Category,
    string Label,
    string? Code = null,
    string? SubCategoryOrOrg = null,
    int SortOrder = 0);
