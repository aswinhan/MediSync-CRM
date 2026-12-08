using Modules.Common.Domain.Abstractions;
using Modules.SalesforceIntegration.Domain.Abstractions;
using Modules.SalesforceIntegration.Domain.Enums;

namespace Modules.SalesforceIntegration.Domain.Entities;

public sealed class SalesforceEnvironmentStateEntity
    : ISalesforceIntegrationDomainEntity, IAuditableEntity
{
    public Guid Id { get; init; }

    public SalesforceEnvironmentKey ActiveEnvironment { get; private set; }

    public string ApiVersion { get; private set; } = "v59.0";

    public DateTime? LastServiceListingRefreshUtc { get; private set; }

    public int CachedServiceListingCount { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public string? CreatedBy { get; private set; }

    public DateTime? UpdatedAtUtc { get; private set; }

    public string? UpdatedBy { get; private set; }

    private SalesforceEnvironmentStateEntity()
    {
    }

    public static SalesforceEnvironmentStateEntity CreateDefault(
        Guid id,
        SalesforceEnvironmentKey activeEnvironment,
        string apiVersion)
    {
        return new SalesforceEnvironmentStateEntity
        {
            Id = id,
            ActiveEnvironment = activeEnvironment,
            ApiVersion = apiVersion,
        };
    }

    public void SwitchEnvironment(SalesforceEnvironmentKey targetEnvironment, string updatedBy)
    {
        ActiveEnvironment = targetEnvironment;
        UpdatedBy = updatedBy;
    }

    public void RecordServiceListingCacheRefresh(int count, DateTime utcNow)
    {
        CachedServiceListingCount = count;
        LastServiceListingRefreshUtc = utcNow;
    }

    public void SetCreatedAudit(DateTime createdAtUtc, string? createdBy)
    {
        CreatedAtUtc = createdAtUtc;
        CreatedBy = createdBy;
    }

    public void SetUpdatedAudit(DateTime updatedAtUtc, string? updatedBy)
    {
        UpdatedAtUtc = updatedAtUtc;
        UpdatedBy = updatedBy;
    }
}
