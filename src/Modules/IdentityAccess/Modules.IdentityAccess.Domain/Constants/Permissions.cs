namespace Modules.IdentityAccess.Domain.Constants;

public static class Permissions
{
    public const string PractitionerRead = "practitioner:read";
    public const string PractitionerCreate = "practitioner:create";
    public const string PractitionerEditCvo = "practitioner:edit_cvo";
    public const string PractitionerEditPsv = "practitioner:edit_psv";
    public const string PractitionerDelete = "practitioner:delete";

    public const string OrganizationRead = "organization:read";
    public const string OrganizationCreate = "organization:create";
    public const string OrganizationEditCvo = "organization:edit_cvo";
    public const string OrganizationEditPsv = "organization:edit_psv";
    public const string OrganizationDelete = "organization:delete";

    public const string ProfileApproveComplete = "profile:approve_complete";

    public const string DocumentsUpload = "documents:upload";
    public const string DocumentsDownload = "documents:download";

    public const string SalesforcePull = "salesforce:pull";
    public const string SalesforcePush = "salesforce:push";

    public const string AuditView = "audit:view";
    public const string AuditExport = "audit:export";

    public const string RbacManage = "rbac:manage";
    public const string MasterDataManage = "master_data:manage";
    public const string DatabaseBackupManage = "database_backup:manage";

    public static readonly IReadOnlyList<PermissionMetadata> Definitions =
    [
        new(PractitionerRead, nameof(PractitionerRead), "Practitioner", "Read practitioner directory and CVO/PSV profiles."),
        new(PractitionerCreate, nameof(PractitionerCreate), "Practitioner", "Create new practitioner credentialing applications."),
        new(PractitionerEditCvo, nameof(PractitionerEditCvo), "Practitioner", "Edit practitioner CVO identity, education, licenses, and disclosures."),
        new(PractitionerEditPsv, nameof(PractitionerEditPsv), "Practitioner", "Complete practitioner Step 5 primary source verification checks."),
        new(PractitionerDelete, nameof(PractitionerDelete), "Practitioner", "Soft-delete practitioner profiles with mandatory audit reason."),

        new(OrganizationRead, nameof(OrganizationRead), "Organization", "Read organization directory, sites, and direct service catalogs."),
        new(OrganizationCreate, nameof(OrganizationCreate), "Organization", "Create new multi-site organization credentialing profiles."),
        new(OrganizationEditCvo, nameof(OrganizationEditCvo), "Organization", "Edit organization CVO sites, contacts, documents, and disclosures."),
        new(OrganizationEditPsv, nameof(OrganizationEditPsv), "Organization", "Complete organization Step 5 primary source verification checks."),
        new(OrganizationDelete, nameof(OrganizationDelete), "Organization", "Soft-delete organization profiles with mandatory audit reason."),

        new(ProfileApproveComplete, nameof(ProfileApproveComplete), "Submissions", "Mark credentialing packets as Completed and ready for Salesforce publish."),

        new(DocumentsUpload, nameof(DocumentsUpload), "Documents", "Upload credentialing PDF evidence packets to blob storage."),
        new(DocumentsDownload, nameof(DocumentsDownload), "Documents", "Preview and download stored credentialing PDF documents."),

        new(SalesforcePull, nameof(SalesforcePull), "SalesforceIntegration", "Pull provider and catalog metadata from MDHHS Salesforce."),
        new(SalesforcePush, nameof(SalesforcePush), "SalesforceIntegration", "Publish validated provider payloads to Salesforce Composite/Graph API."),

        new(AuditView, nameof(AuditView), "ActivityAudit", "Inspect immutable audit events, field diffs, and change logs."),
        new(AuditExport, nameof(AuditExport), "ActivityAudit", "Export audit logs and compliance directories to CSV/JSON."),

        new(RbacManage, nameof(RbacManage), "IdentityAccess", "Manage users, roles, role assignments, and live RBAC permission grants."),
        new(MasterDataManage, nameof(MasterDataManage), "MasterData", "View and manage application master picklists."),
        new(DatabaseBackupManage, nameof(DatabaseBackupManage), "ActivityAudit", "Manage SQL Server database backups, downloads, and restores."),
    ];

    public static readonly IReadOnlySet<string> AllCodes =
        Definitions.Select(definition => definition.Code).ToHashSet(StringComparer.Ordinal);

    public sealed record PermissionMetadata(
        string Code,
        string ConstantName,
        string ModuleName,
        string Description);
}
