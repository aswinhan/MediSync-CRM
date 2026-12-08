namespace Modules.ActivityAudit.Domain.ValueObjects;

public sealed class AuditFieldDiff
{
    public string FieldPath { get; set; } = string.Empty;

    public string FieldLabel { get; set; } = string.Empty;

    public string BeforeValue { get; set; } = string.Empty;

    public string AfterValue { get; set; } = string.Empty;
}
