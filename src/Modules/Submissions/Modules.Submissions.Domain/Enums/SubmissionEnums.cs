namespace Modules.Submissions.Domain.Enums;

public enum SubmissionEntityType
{
    Practitioner = 0,
    Organization = 1,
}

public enum SubmissionDispatchTier
{
    StandardComposite = 0,
    CompressedCollections = 1,
    CompositeGraphMultipart = 2,
}

public enum SubmissionJobStatus
{
    Pending = 0,
    InProgress = 1,
    Succeeded = 2,
    Failed = 3,
    RolledBack = 4,
    DeadLettered = 5,
}
