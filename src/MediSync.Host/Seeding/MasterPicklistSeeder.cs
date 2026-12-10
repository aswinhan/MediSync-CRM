using System.Text.Json;
using Modules.SalesforceIntegration.Domain.Entities;

namespace MediSync.Host.Seeding;

public static class MasterPicklistSeeder
{
    private const string ResourceName = "MediSync.Host.Seeding.MasterPicklistData.json";

    public static async Task SeedAsync(
        SalesforceIntegrationDbContext dbContext,
        CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.MasterPicklistItems
            .Select(item => new { item.Category, item.Code, item.Label })
            .ToListAsync(cancellationToken);
        var existingKeys = existing
            .Select(item => MakeKey(item.Category, item.Code, item.Label))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var item in LoadDefaults())
        {
            if (!existingKeys.Add(MakeKey(item.Category, item.Code, item.Label)))
            {
                continue;
            }

            dbContext.MasterPicklistItems.Add(MasterPicklistItemEntity.Create(
                Guid.NewGuid(),
                item.Category,
                item.Code,
                item.Label,
                item.SubCategoryOrOrg,
                item.SortOrder));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static IReadOnlyList<MasterPicklistSeedRow> LoadDefaults()
    {
        using var stream = typeof(MasterPicklistSeeder).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded master-picklist resource '{ResourceName}' is missing.");

        return JsonSerializer.Deserialize<MasterPicklistSeedRow[]>(stream)
            ?? throw new InvalidOperationException("Embedded master-picklist resource is empty or invalid.");
    }

    private static string MakeKey(string category, string code, string label) =>
        $"{category}\u001f{code}\u001f{label}";

    private sealed record MasterPicklistSeedRow(
        string Category,
        string Code,
        string Label,
        string? SubCategoryOrOrg,
        int SortOrder);
}
