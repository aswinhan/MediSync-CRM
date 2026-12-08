namespace Modules.Practitioner.Domain.Enums;

public enum PractitionerProfileStatus
{
    Draft = 0,
    InReview = 1,
    Completed = 2,
    Syncing = 3,
    Published = 4,
    AmendmentDraft = 5,
}

public enum PractitionerPsvStatus
{
    NotStarted = 0,
    InProgress = 1,
    Complete = 2,
    ExpiredLicensure = 3,
    Expired = 4,
}

public enum PractitionerSyncStatus
{
    NotSynced = 0,
    Queued = 1,
    Synced = 2,
    SyncFailed = 3,
    EditLockedInCrm = 4,
}

public enum LicenseCertificationType
{
    License = 0,
    Certification = 1,
    NursingCertification = 2,
}
