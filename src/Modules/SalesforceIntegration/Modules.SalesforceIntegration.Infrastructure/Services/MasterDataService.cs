namespace Modules.SalesforceIntegration.Infrastructure.Services;

public sealed class MasterDataService(
    SalesforceIntegrationDbContext dbContext,
    IDistributedCache distributedCache) : IMasterDataService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(6);

    public async Task<Result<IReadOnlyList<MasterDataCategoryDto>>> GetAsync(CancellationToken cancellationToken)
    {
        var cached = await distributedCache.GetStringAsync(SalesforceConstants.MasterDataCacheKey, cancellationToken);
        if (!string.IsNullOrWhiteSpace(cached))
        {
            var cachedItems = JsonSerializer.Deserialize<MasterDataCategoryDto[]>(cached);
            if (cachedItems is not null)
            {
                return Result.Success<IReadOnlyList<MasterDataCategoryDto>>(cachedItems);
            }
        }

        var items = await dbContext.MasterPicklistItems
            .AsNoTracking()
            .Where(item => item.IsActive)
            .OrderBy(item => item.Category)
            .ThenBy(item => item.SortOrder)
            .ThenBy(item => item.Label)
            .Select(item => new MasterPicklistItemDto(
                item.Id,
                item.Category,
                item.Code,
                item.Label,
                item.SubCategoryOrOrg,
                item.SortOrder,
                item.IsActive))
            .ToListAsync(cancellationToken);

        var grouped = items
            .GroupBy(item => item.Category, StringComparer.OrdinalIgnoreCase)
            .Select(group => new MasterDataCategoryDto(group.Key, group.ToArray()))
            .ToArray();

        await distributedCache.SetStringAsync(
            SalesforceConstants.MasterDataCacheKey,
            JsonSerializer.Serialize(grouped),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = CacheDuration },
            cancellationToken);

        return Result.Success<IReadOnlyList<MasterDataCategoryDto>>(grouped);
    }

    public async Task<Result<IReadOnlyList<MasterDataCategoryDto>>> GetAllAsync(CancellationToken cancellationToken)
    {
        var items = await dbContext.MasterPicklistItems
            .AsNoTracking()
            .OrderBy(item => item.Category)
            .ThenBy(item => item.SortOrder)
            .ThenBy(item => item.Label)
            .Select(item => new MasterPicklistItemDto(
                item.Id,
                item.Category,
                item.Code,
                item.Label,
                item.SubCategoryOrOrg,
                item.SortOrder,
                item.IsActive))
            .ToListAsync(cancellationToken);

        var grouped = items
            .GroupBy(item => item.Category, StringComparer.OrdinalIgnoreCase)
            .Select(group => new MasterDataCategoryDto(group.Key, group.ToArray()))
            .ToArray();

        return Result.Success<IReadOnlyList<MasterDataCategoryDto>>(grouped);
    }

    public async Task<Result<MasterPicklistItemDto>> CreateAsync(
        UpsertMasterPicklistItemRequest request,
        CancellationToken cancellationToken)
    {
        var validation = Validate(request);
        if (validation is not null)
        {
            return validation;
        }

        if (await HasDuplicateAsync(request, null, cancellationToken))
        {
            return Error.Validation("MasterData.DuplicateCode", "An item with this category and code already exists.");
        }

        var item = MasterPicklistItemEntity.Create(
            Guid.NewGuid(), request.Category, request.Code, request.Label, request.SubCategoryOrOrg, request.SortOrder);
        dbContext.MasterPicklistItems.Add(item);
        await dbContext.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(cancellationToken);

        return Result.Success(ToDto(item));
    }

    public async Task<Result<MasterPicklistItemDto>> UpdateAsync(
        Guid id,
        UpsertMasterPicklistItemRequest request,
        CancellationToken cancellationToken)
    {
        var validation = Validate(request);
        if (validation is not null)
        {
            return validation;
        }

        var item = await dbContext.MasterPicklistItems.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (item is null)
        {
            return Error.NotFound("MasterData.ItemNotFound", $"Master picklist item '{id}' was not found.");
        }

        if (await HasDuplicateAsync(request, id, cancellationToken))
        {
            return Error.Validation("MasterData.DuplicateCode", "An item with this category and code already exists.");
        }

        item.Update(request.Category, request.Code, request.Label, request.SubCategoryOrOrg, request.SortOrder);
        await dbContext.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(cancellationToken);

        return Result.Success(ToDto(item));
    }

    public async Task<Result<MasterPicklistItemDto>> ToggleActiveAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await dbContext.MasterPicklistItems.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (item is null)
        {
            return Error.NotFound("MasterData.ItemNotFound", $"Master picklist item '{id}' was not found.");
        }

        item.ToggleActive();
        await dbContext.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(cancellationToken);

        return Result.Success(ToDto(item));
    }

    private async Task<bool> HasDuplicateAsync(
        UpsertMasterPicklistItemRequest request,
        Guid? exceptId,
        CancellationToken cancellationToken) =>
        await dbContext.MasterPicklistItems.AnyAsync(
            item => item.Id != exceptId &&
                item.Category == request.Category.Trim() &&
                item.Code == request.Code.Trim() &&
                item.Label == request.Label.Trim(),
            cancellationToken);

    private static Error? Validate(UpsertMasterPicklistItemRequest request)
    {
        if (request is null ||
            string.IsNullOrWhiteSpace(request.Category) ||
            string.IsNullOrWhiteSpace(request.Code) ||
            string.IsNullOrWhiteSpace(request.Label))
        {
            return Error.Validation("MasterData.RequiredFields", "Category, code, and label are required.");
        }

        if (request.Category.Trim().Length > 80 || request.Code.Trim().Length > 160 || request.Label.Trim().Length > 256)
        {
            return Error.Validation("MasterData.FieldTooLong", "Category, code, or label exceeds its maximum length.");
        }

        return null;
    }

    private Task InvalidateCacheAsync(CancellationToken cancellationToken) =>
        distributedCache.RemoveAsync(SalesforceConstants.MasterDataCacheKey, cancellationToken);

    private static MasterPicklistItemDto ToDto(MasterPicklistItemEntity item) => new(
        item.Id,
        item.Category,
        item.Code,
        item.Label,
        item.SubCategoryOrOrg,
        item.SortOrder,
        item.IsActive);
}
