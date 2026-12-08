using Microsoft.AspNetCore.Identity;
using Modules.Common.Domain.Abstractions;
using Modules.IdentityAccess.Domain.Abstractions;

namespace Modules.IdentityAccess.Domain.Entities;

public sealed class ApplicationUser : IdentityUser<Guid>, IIdentityAccessDomainEntity, IAuditableEntity, ISoftDeletable
{
    public string FullName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public bool MfaEnabled { get; set; }

    public DateTime? LastLoginUtc { get; set; }

    public DateTime CreatedAtUtc { get; private set; }

    public string? CreatedBy { get; private set; }

    public DateTime? UpdatedAtUtc { get; private set; }

    public string? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTime? DeletedAtUtc { get; private set; }

    public string? DeletedBy { get; private set; }

    public string? DeletionReason { get; private set; }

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

    public void MarkDeleted(DateTime deletedAtUtc, string? deletedBy, string? deletionReason)
    {
        IsDeleted = true;
        IsActive = false;
        DeletedAtUtc = deletedAtUtc;
        DeletedBy = deletedBy;
        DeletionReason = deletionReason;
    }
}
