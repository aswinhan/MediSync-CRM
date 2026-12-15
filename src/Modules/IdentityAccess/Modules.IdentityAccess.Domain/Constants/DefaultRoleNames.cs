namespace Modules.IdentityAccess.Domain.Constants;

public static class DefaultRoleNames
{
    public const string SuperAdmin = nameof(SuperAdmin);
    public const string CredentialingAdmin = nameof(CredentialingAdmin);
    public const string CvoSpecialist = nameof(CvoSpecialist);
    public const string PsvVerifier = nameof(PsvVerifier);
    public const string ComplianceAuditor = nameof(ComplianceAuditor);
    public const string ReadOnlyViewer = nameof(ReadOnlyViewer);

    public static readonly IReadOnlyList<RoleSeedSpecification> DefaultRoles =
    [
        new(
            SuperAdmin,
            "Full enterprise control across CVO/PSV workflows, Salesforce sync, deletions, and RBAC administration.",
            IsSystemRole: true,
            Permissions.Definitions.Select(definition => definition.Code).ToArray()),

        new(
            CredentialingAdmin,
            "Manages CVO/PSV credentialing queues, Salesforce pushes, approvals, and soft-deletes without RBAC management.",
            IsSystemRole: true,
            [
                Permissions.PractitionerRead,
                Permissions.PractitionerCreate,
                Permissions.PractitionerEditCvo,
                Permissions.PractitionerEditPsv,
                Permissions.PractitionerDelete,
                Permissions.OrganizationRead,
                Permissions.OrganizationCreate,
                Permissions.OrganizationEditCvo,
                Permissions.OrganizationEditPsv,
                Permissions.OrganizationDelete,
                Permissions.ProfileApproveComplete,
                Permissions.DocumentsUpload,
                Permissions.DocumentsDownload,
                Permissions.SalesforcePull,
                Permissions.SalesforcePush,
                Permissions.AuditView,
                Permissions.AuditExport,
                Permissions.DatabaseBackupManage,
            ]),

        new(
            CvoSpecialist,
            "Authors and updates practitioner and organization CVO intake packets (Steps 1-4) and pulls Salesforce prefill data.",
            IsSystemRole: true,
            [
                Permissions.PractitionerRead,
                Permissions.PractitionerCreate,
                Permissions.PractitionerEditCvo,
                Permissions.OrganizationRead,
                Permissions.OrganizationCreate,
                Permissions.OrganizationEditCvo,
                Permissions.DocumentsUpload,
                Permissions.DocumentsDownload,
                Permissions.SalesforcePull,
            ]),

        new(
            PsvVerifier,
            "Executes Step 5 primary source verification checks, sanctions uploads, and packet completion sign-off.",
            IsSystemRole: true,
            [
                Permissions.PractitionerRead,
                Permissions.PractitionerEditPsv,
                Permissions.OrganizationRead,
                Permissions.OrganizationEditPsv,
                Permissions.ProfileApproveComplete,
                Permissions.DocumentsUpload,
                Permissions.DocumentsDownload,
                Permissions.AuditView,
            ]),

        new(
            ComplianceAuditor,
            "Read-only oversight with full access to immutable Activity Audit trail, diffs, documents, and compliance exports.",
            IsSystemRole: true,
            [
                Permissions.PractitionerRead,
                Permissions.OrganizationRead,
                Permissions.DocumentsDownload,
                Permissions.AuditView,
                Permissions.AuditExport,
            ]),

        new(
            ReadOnlyViewer,
            "View-only access to practitioner and organization directories without edit, push, or delete rights.",
            IsSystemRole: true,
            [
                Permissions.PractitionerRead,
                Permissions.OrganizationRead,
            ]),
    ];

    public sealed record RoleSeedSpecification(
        string Name,
        string Description,
        bool IsSystemRole,
        IReadOnlyCollection<string> PermissionCodes);
}
