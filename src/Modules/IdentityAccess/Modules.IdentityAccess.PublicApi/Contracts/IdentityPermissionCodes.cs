namespace Modules.IdentityAccess.PublicApi.Contracts;

public static class IdentityPermissionCodes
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
}
