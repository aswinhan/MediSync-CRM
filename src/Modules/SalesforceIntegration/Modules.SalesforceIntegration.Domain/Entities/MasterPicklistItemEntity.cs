namespace Modules.SalesforceIntegration.Domain.Entities;

public sealed class MasterPicklistItemEntity : ISalesforceIntegrationDomainEntity
{
    public Guid Id { get; private set; }

    public string Category { get; private set; } = string.Empty;

    public string Code { get; private set; } = string.Empty;

    public string Label { get; private set; } = string.Empty;

    public string? SubCategoryOrOrg { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; }

    private MasterPicklistItemEntity()
    {
    }

    public static MasterPicklistItemEntity Create(
        Guid id,
        string category,
        string code,
        string label,
        string? subCategoryOrOrg,
        int sortOrder,
        bool isActive = true) => new()
    {
        Id = id,
        Category = category.Trim(),
        Code = code.Trim(),
        Label = label.Trim(),
        SubCategoryOrOrg = string.IsNullOrWhiteSpace(subCategoryOrOrg) ? null : subCategoryOrOrg.Trim(),
        SortOrder = sortOrder,
        IsActive = isActive,
    };

    public void Update(string category, string code, string label, string? subCategoryOrOrg, int sortOrder)
    {
        Category = category.Trim();
        Code = code.Trim();
        Label = label.Trim();
        SubCategoryOrOrg = string.IsNullOrWhiteSpace(subCategoryOrOrg) ? null : subCategoryOrOrg.Trim();
        SortOrder = sortOrder;
    }

    public void ToggleActive() => IsActive = !IsActive;
}
