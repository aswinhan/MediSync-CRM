namespace Modules.Common.Domain.Abstractions;

public interface ISoftDeletable
{
    bool IsDeleted { get; }

    DateTime? DeletedAtUtc { get; }

    string? DeletedBy { get; }

    string? DeletionReason { get; }

    void MarkDeleted(DateTime deletedAtUtc, string? deletedBy, string? deletionReason);
}
