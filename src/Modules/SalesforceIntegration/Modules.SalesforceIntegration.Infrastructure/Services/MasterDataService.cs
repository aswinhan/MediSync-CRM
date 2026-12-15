using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace Modules.SalesforceIntegration.Infrastructure.Services;

public sealed class MasterDataService(
    SalesforceIntegrationDbContext dbContext,
    IDistributedCache distributedCache,
    IAuditModuleApi auditModuleApi,
    IHttpContextAccessor? httpContextAccessor = null) : IMasterDataService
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
                var sortedCachedItems = cachedItems
                    .Select(group => group with
                    {
                        Items = group.Items
                            .OrderBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
                            .ThenBy(item => item.Label, StringComparer.Ordinal)
                            .ToArray(),
                    })
                    .OrderBy(group => group.Category, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(group => group.Category, StringComparer.Ordinal)
                    .ToArray();
                return Result.Success<IReadOnlyList<MasterDataCategoryDto>>(sortedCachedItems);
            }
        }

        var items = await dbContext.MasterPicklistItems
            .AsNoTracking()
            .Where(item => item.IsActive)
            .OrderBy(item => item.Category)
            .ThenBy(item => item.Label.ToUpper())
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
            .ThenBy(item => item.Label.ToUpper())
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
        CancellationToken cancellationToken,
        SalesforceActorContext? actorContext = null)
    {
        var validation = Validate(request);
        if (validation is not null)
        {
            return validation;
        }

        var label = request.Label.Trim();
        var code = string.IsNullOrWhiteSpace(request.Code) ? label : request.Code.Trim();
        if (await HasDuplicateAsync(request.Category, code, label, null, cancellationToken))
        {
            return Error.Validation("MasterData.DuplicateCode", "An item with this category and code already exists.");
        }

        var item = MasterPicklistItemEntity.Create(
            Guid.NewGuid(),
            request.Category,
            code,
            label,
            request.SubCategoryOrOrg,
            request.SortOrder);
        dbContext.MasterPicklistItems.Add(item);
        await dbContext.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(cancellationToken);

        await EmitAuditAsync(
            actorContext,
            AuditActionCode.Created,
            item,
            $"Created master picklist item '{item.Label}' in '{item.Category}'.",
            previousSnapshotJson: null,
            currentSnapshotJson: BuildAuditSnapshotJson(item),
            cancellationToken);

        return Result.Success(ToDto(item));
    }

    public async Task<Result<MasterPicklistItemDto>> UpdateAsync(
        Guid id,
        UpsertMasterPicklistItemRequest request,
        CancellationToken cancellationToken,
        SalesforceActorContext? actorContext = null)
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

        var label = request.Label.Trim();
        var code = string.IsNullOrWhiteSpace(request.Code) ? label : request.Code.Trim();
        if (await HasDuplicateAsync(request.Category, code, label, id, cancellationToken))
        {
            return Error.Validation("MasterData.DuplicateCode", "An item with this category and code already exists.");
        }

        var beforeSnapshotJson = BuildAuditSnapshotJson(item);
        var effectiveSubCategory = request.SubCategoryOrOrg ?? item.SubCategoryOrOrg;
        var effectiveSortOrder = request.SortOrder != 0 ? request.SortOrder : item.SortOrder;

        item.Update(request.Category, code, label, effectiveSubCategory, effectiveSortOrder);
        await dbContext.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(cancellationToken);

        await EmitAuditAsync(
            actorContext,
            AuditActionCode.Updated,
            item,
            $"Updated master picklist item '{item.Label}' in '{item.Category}'.",
            previousSnapshotJson: beforeSnapshotJson,
            currentSnapshotJson: BuildAuditSnapshotJson(item),
            cancellationToken);

        return Result.Success(ToDto(item));
    }

    public async Task<Result<MasterPicklistItemDto>> ToggleActiveAsync(
        Guid id,
        CancellationToken cancellationToken,
        SalesforceActorContext? actorContext = null)
    {
        var item = await dbContext.MasterPicklistItems.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (item is null)
        {
            return Error.NotFound("MasterData.ItemNotFound", $"Master picklist item '{id}' was not found.");
        }

        var beforeSnapshotJson = BuildAuditSnapshotJson(item);
        item.ToggleActive();
        await dbContext.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(cancellationToken);

        var action = item.IsActive ? AuditActionCode.Activated : AuditActionCode.Deactivated;
        var reason = item.IsActive
            ? $"Activated master picklist item '{item.Label}' in '{item.Category}'."
            : $"Deactivated master picklist item '{item.Label}' in '{item.Category}'.";

        await EmitAuditAsync(
            actorContext,
            action,
            item,
            reason,
            previousSnapshotJson: beforeSnapshotJson,
            currentSnapshotJson: BuildAuditSnapshotJson(item),
            cancellationToken);

        return Result.Success(ToDto(item));
    }

    private async Task<bool> HasDuplicateAsync(
        string category,
        string code,
        string label,
        Guid? exceptId,
        CancellationToken cancellationToken) =>
        await dbContext.MasterPicklistItems.AnyAsync(
            item => item.Id != exceptId &&
                item.Category == category.Trim() &&
                item.Code == code &&
                item.Label == label,
            cancellationToken);

    private Task EmitAuditAsync(
        SalesforceActorContext? actorContext,
        AuditActionCode action,
        MasterPicklistItemEntity item,
        string reason,
        string? previousSnapshotJson,
        string? currentSnapshotJson,
        CancellationToken cancellationToken)
    {
        var actor = ResolveActorContext(actorContext);
        return auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                ActorUserId: actor.ActorUserId,
                ActorEmail: actor.ActorEmail,
                ActorRoleSnapshot: actor.ActorRoleSnapshot,
                ClientIp: actor.ClientIp,
                CorrelationId: actor.CorrelationId,
                Category: AuditCategoryCode.MasterData,
                Action: action,
                EntityType: "MasterPicklistItem",
                EntityId: item.Id,
                EntityDisplayName: $"{item.Category}: {item.Label}",
                Reason: reason,
                PreviousSnapshotJson: previousSnapshotJson,
                CurrentSnapshotJson: currentSnapshotJson),
            cancellationToken);
    }

    private SalesforceActorContext ResolveActorContext(SalesforceActorContext? actorContext)
    {
        if (actorContext is not null)
        {
            return actorContext;
        }

        var httpContext = httpContextAccessor?.HttpContext;
        if (httpContext is not null)
        {
            var userPrincipal = httpContext.User;
            _ = Guid.TryParse(userPrincipal.FindFirstValue(ClaimTypes.NameIdentifier), out var actorUserId);

            var actorEmail = userPrincipal.FindFirstValue(ClaimTypes.Email)
                ?? userPrincipal.Identity?.Name
                ?? "system@medisync.local";

            var roles = userPrincipal.FindAll(ClaimTypes.Role)
                .Select(claim => claim.Value)
                .ToArray();

            var roleSnapshot = roles.Length > 0 ? string.Join(", ", roles) : "System";
            var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";

            return new SalesforceActorContext(
                actorUserId,
                actorEmail,
                roleSnapshot,
                clientIp,
                httpContext.TraceIdentifier);
        }

        return new SalesforceActorContext(
            Guid.Empty,
            "system@medisync.local",
            "System",
            "127.0.0.1",
            Guid.NewGuid().ToString("D"));
    }

    private static string BuildAuditSnapshotJson(MasterPicklistItemEntity item)
    {
        var snapshot = new Dictionary<string, object?>
        {
            ["Category"] = item.Category,
            ["Label"] = item.Label,
            ["Value"] = item.Code,
            ["SortOrder"] = item.SortOrder,
            ["IsActive"] = item.IsActive,
        };

        if (!string.IsNullOrWhiteSpace(item.SubCategoryOrOrg))
        {
            snapshot["SubCategory"] = item.SubCategoryOrOrg;
        }

        return JsonSerializer.Serialize(snapshot);
    }

    private static Error? Validate(UpsertMasterPicklistItemRequest request)
    {
        if (request is null ||
            string.IsNullOrWhiteSpace(request.Category) ||
            string.IsNullOrWhiteSpace(request.Label))
        {
            return Error.Validation("MasterData.RequiredFields", "Category and label are required.");
        }

        if (request.Category.Trim().Length > 80 || request.Label.Trim().Length > 160)
        {
            return Error.Validation("MasterData.FieldTooLong", "Category or label exceeds its maximum length.");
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
