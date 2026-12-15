namespace Modules.Documents.Domain.Enums;

public enum OwnerEntityType
{
    Practitioner = 0,
    Organization = 1,
}

public enum CredentialingDocumentStatus
{
    Active = 0,
    Expired = 1,
}

public enum DocumentCategory
{
    CvoApplication = 1,
    PsvVerification = 2,
}

public enum DocumentSyncStatus
{
    PendingSync = 1,
    Synced = 2,
    Superseded = 3,
}

public static class DocumentCategoryClassificationExtensions
{
    public static DocumentCategory ResolveDefaultCategory(this UcDocumentType ucDocumentType) =>
        ucDocumentType switch
        {
            UcDocumentType.IchatBackgroundCheck => DocumentCategory.PsvVerification,
            UcDocumentType.WorkforceBackgroundCheck => DocumentCategory.PsvVerification,
            UcDocumentType.MedicareOptOut => DocumentCategory.PsvVerification,
            UcDocumentType.OfficialTranscriptFromAccreditedSchool => DocumentCategory.PsvVerification,
            UcDocumentType.MdhhsSanctionedProviderCheck => DocumentCategory.PsvVerification,
            UcDocumentType.OfficeOfInspectorGeneralCheck => DocumentCategory.PsvVerification,
            UcDocumentType.SamGovCheck => DocumentCategory.PsvVerification,
            UcDocumentType.MiPublicSexOffenderRegistryCheck => DocumentCategory.PsvVerification,
            UcDocumentType.NationalSexOffenderRegistryCheck => DocumentCategory.PsvVerification,
            UcDocumentType.McbapVerification => DocumentCategory.PsvVerification,
            _ => DocumentCategory.CvoApplication,
        };
}
