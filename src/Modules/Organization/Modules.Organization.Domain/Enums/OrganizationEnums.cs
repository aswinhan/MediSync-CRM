namespace Modules.Organization.Domain.Enums;

public enum OrganizationProfileStatus
{
    Draft = 0,
    InReview = 1,
    Completed = 2,
    Syncing = 3,
    Published = 4,
    AmendmentDraft = 5,
}

public enum OrganizationPsvStatus
{
    NotStarted = 0,
    InProgress = 1,
    Complete = 2,
    ExpiredLicensure = 3,
    Expired = 4,
}

public enum OrganizationSyncStatus
{
    NotSynced = 0,
    Queued = 1,
    Synced = 2,
    SyncFailed = 3,
    EditLockedInCrm = 4,
}

public enum ThreeOptionDisclosureAnswer
{
    No = 0,
    Yes = 1,
    NotApplicable = 2,
}

public enum YesNoDisclosureAnswer
{
    No = 0,
    Yes = 1,
}
