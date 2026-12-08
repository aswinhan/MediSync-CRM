namespace Modules.Submissions.Domain.ValueObjects;

public sealed class SubmissionRequestSummary
{
    public string EntityType { get; set; } = string.Empty;

    public Guid EntityId { get; set; }

    public string EntityDisplayName { get; set; } = string.Empty;

    public string SalesforceEnvironment { get; set; } = string.Empty;

    public string? SalesforceProfileId { get; set; }

    public string DispatchTier { get; set; } = string.Empty;

    public int TotalSubrequests { get; set; }

    public int TotalAttachments { get; set; }

    public long TotalRawPdfBytes { get; set; }

    public bool IsPostPublishAmendment { get; set; }

    public string? GeneratedChangeLogSummary { get; set; }

    public List<string> SubrequestPaths { get; set; } = [];
}

public sealed class SubmissionSalesforceResponse
{
    public int HttpStatusCode { get; set; }

    public bool OverallSuccess { get; set; }

    public bool AllOrNoneRolledBack { get; set; }

    public string? FailedSubrequestReferenceId { get; set; }

    public string? ErrorCode { get; set; }

    public string? ErrorMessage { get; set; }

    public string? RawResponseExcerpt { get; set; }

    public List<SubmissionCreatedRecord> CreatedRecords { get; set; } = [];
}

public sealed class SubmissionCreatedRecord
{
    public string ReferenceId { get; set; } = string.Empty;

    public string? SalesforceId { get; set; }

    public string ObjectApiName { get; set; } = string.Empty;

    public int HttpStatusCode { get; set; }
}
