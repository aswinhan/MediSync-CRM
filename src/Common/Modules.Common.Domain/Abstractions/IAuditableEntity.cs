namespace Modules.Common.Domain.Abstractions;

public interface IAuditableEntity
{
    DateTime CreatedAtUtc { get; }

    string? CreatedBy { get; }

    DateTime? UpdatedAtUtc { get; }

    string? UpdatedBy { get; }

    void SetCreatedAudit(DateTime createdAtUtc, string? createdBy);

    void SetUpdatedAudit(DateTime updatedAtUtc, string? updatedBy);
}
