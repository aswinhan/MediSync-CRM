namespace Modules.Practitioner.Domain.Entities;

public sealed class PractitionerProfileEntity
    : IPractitionerDomainEntity, IAuditableEntity, ISoftDeletable
{
    public Guid Id { get; init; }

    public string? SalesforceProfileId { get; private set; }

    public string DisplayName { get; private set; } = string.Empty;

    public string TaxIdEncrypted { get; private set; } = string.Empty;

    public string TaxIdLast4 { get; private set; } = string.Empty;

    public string TaxIdHash { get; private set; } = string.Empty;

    public string? NpiNumber { get; private set; }

    public PractitionerProfileStatus ProfileStatus { get; private set; }

    public PractitionerPsvStatus PsvStatus { get; private set; }

    public PractitionerSyncStatus SyncStatus { get; private set; }

    public byte CompletionPercentage { get; private set; }

    public DateOnly? NearestDocumentExpiryUtc { get; private set; }

    public DateTime? LastSyncedAtUtc { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public PractitionerProfileDocument ProfileDocument { get; private set; } = new();

    public PractitionerProfileDocument? LastPublishedSnapshot { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public string? CreatedBy { get; private set; }

    public DateTime? UpdatedAtUtc { get; private set; }

    public string? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTime? DeletedAtUtc { get; private set; }

    public string? DeletedBy { get; private set; }

    public string? DeletionReason { get; private set; }

    private PractitionerProfileEntity()
    {
    }

    public static PractitionerProfileEntity CreateDraft(
        Guid id,
        PractitionerProfileDocument profileDocument,
        string taxIdEncrypted,
        string taxIdLast4,
        string taxIdHash)
    {
        var entity = new PractitionerProfileEntity
        {
            Id = id,
            ProfileStatus = PractitionerProfileStatus.Draft,
            PsvStatus = PractitionerPsvStatus.NotStarted,
            SyncStatus = PractitionerSyncStatus.NotSynced,
            ProfileDocument = profileDocument,
            TaxIdEncrypted = taxIdEncrypted,
            TaxIdLast4 = taxIdLast4,
            TaxIdHash = taxIdHash,
        };

        entity.RefreshEnvelopeFromDocument();
        return entity;
    }

    public void ApplyDraftPatch(
        PractitionerProfileDocument updatedDocument,
        string? taxIdEncrypted,
        string? taxIdLast4,
        string? taxIdHash)
    {
        ProfileDocument = updatedDocument;

        if (!string.IsNullOrWhiteSpace(taxIdEncrypted) &&
            !string.IsNullOrWhiteSpace(taxIdLast4) &&
            !string.IsNullOrWhiteSpace(taxIdHash))
        {
            TaxIdEncrypted = taxIdEncrypted;
            TaxIdLast4 = taxIdLast4;
            TaxIdHash = taxIdHash;
        }

        if (ProfileStatus == PractitionerProfileStatus.Published)
        {
            ProfileStatus = PractitionerProfileStatus.AmendmentDraft;
        }

        RefreshEnvelopeFromDocument();
    }

    public void ApplyPsvUpdate(PsvDetailsSection updatedPsvDetails)
    {
        ProfileDocument.PsvDetails = updatedPsvDetails;
        PsvStatus = updatedPsvDetails.PsvRecordStatus;
        RefreshEnvelopeFromDocument();
    }

    public void MarkCompleted()
    {
        ProfileStatus = PractitionerProfileStatus.Completed;
        RefreshEnvelopeFromDocument();
        CompletionPercentage = 100;
    }

    public void BeginAmendment(PractitionerProfileDocument frozenSnapshotCopy)
    {
        LastPublishedSnapshot ??= frozenSnapshotCopy;
        ProfileStatus = PractitionerProfileStatus.AmendmentDraft;
    }

    public void ApplySyncOutcome(
        PractitionerSyncStatus syncStatus,
        string? salesforceProfileId,
        PractitionerProfileDocument? publishedSnapshot,
        DateTime? syncedAtUtc = null)
    {
        SyncStatus = syncStatus;

        if (!string.IsNullOrWhiteSpace(salesforceProfileId))
        {
            SalesforceProfileId = salesforceProfileId.Trim();
            ProfileDocument.SubmissionDetails.SalesforceProfileId = SalesforceProfileId;
        }

        if (syncStatus == PractitionerSyncStatus.Synced)
        {
            ProfileStatus = PractitionerProfileStatus.Published;
            LastSyncedAtUtc = syncedAtUtc ?? LastSyncedAtUtc ?? DateTime.UtcNow;
            if (publishedSnapshot is not null)
            {
                LastPublishedSnapshot = publishedSnapshot;
            }
        }
    }

    public void SetNearestDocumentExpiry(DateOnly? nearestExpirationDate)
    {
        NearestDocumentExpiryUtc = nearestExpirationDate;
    }

    public bool ApplyReplacedDocumentReference(
        Guid priorDocumentId,
        Guid newDocumentId,
        string newFileName,
        DateOnly? newExpirationDate,
        string newStatus,
        DateOnly? nearestExpirationDate,
        PractitionerProfileDocument? frozenPublishedSnapshot,
        long? newSizeBytes = null)
    {
        if (ProfileStatus == PractitionerProfileStatus.Published)
        {
            LastPublishedSnapshot ??= frozenPublishedSnapshot;
            ProfileStatus = PractitionerProfileStatus.AmendmentDraft;
        }

        var updatedAnySlot = false;

        foreach (var license in ProfileDocument.LicensesAndCertifications)
        {
            if (TryUpdateDocRef(license.DocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes))
            {
                if (newExpirationDate.HasValue)
                {
                    license.ExpirationDate = newExpirationDate;
                }

                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                var computedStatus = license.ExpirationDate.HasValue && license.ExpirationDate.Value < today
                    ? "Expired"
                    : "Active";
                license.Status = computedStatus;
                if (license.DocumentRef is not null)
                {
                    license.DocumentRef.Status = computedStatus;
                }

                updatedAnySlot = true;
            }
        }

        if (TryUpdateDocRef(
                ProfileDocument.ProfessionalBackground.CertificateOfLiabilityDocumentRef,
                priorDocumentId,
                newDocumentId,
                newFileName,
                newExpirationDate,
                newStatus,
                newSizeBytes))
        {
            if (newExpirationDate.HasValue)
            {
                ProfileDocument.ProfessionalBackground.CertificateOfLiabilityExpirationDate = newExpirationDate;
            }

            updatedAnySlot = true;
        }

        if (TryUpdateDocRef(
                ProfileDocument.ProfessionalBackground.MalpracticeDocumentRef,
                priorDocumentId,
                newDocumentId,
                newFileName,
                newExpirationDate,
                newStatus,
                newSizeBytes))
        {
            if (newExpirationDate.HasValue)
            {
                ProfileDocument.ProfessionalBackground.MalpracticeExpirationDate = newExpirationDate;
            }

            updatedAnySlot = true;
        }

        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.WorkHistory.FiveYearWorkHistoryDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.IchatDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.WorkforceDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.MedicareOptOutDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.LaraDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.OfficialTranscriptDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.DegreeVerificationDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.EcfmgDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.AmaDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.AoaDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.McbapDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.MdhhsSanctionedDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.OigDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.SamGovDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.MiPsorDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.PsvDetails.NationalPsorDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);

        var computedNearest = ComputeNearestDocumentExpiration();
        NearestDocumentExpiryUtc = (computedNearest, nearestExpirationDate) switch
        {
            (not null, not null) => computedNearest.Value <= nearestExpirationDate.Value ? computedNearest : nearestExpirationDate,
            (not null, null) => computedNearest,
            _ => nearestExpirationDate,
        };

        return updatedAnySlot;
    }

    private static bool TryUpdateDocRef(
        PractitionerDocumentReference? docRef,
        Guid priorDocumentId,
        Guid newDocumentId,
        string newFileName,
        DateOnly? newExpirationDate,
        string newStatus,
        long? newSizeBytes = null)
    {
        if (docRef is null || docRef.DocumentId != priorDocumentId)
        {
            return false;
        }

        docRef.DocumentId = newDocumentId;
        docRef.FileName = newFileName;
        docRef.ExpirationDate = newExpirationDate;
        docRef.Status = newStatus;
        if (newSizeBytes is > 0)
        {
            docRef.SizeBytes = newSizeBytes;
        }
        return true;
    }

    public void SetCreatedAudit(DateTime createdAtUtc, string? createdBy)
    {
        CreatedAtUtc = createdAtUtc;
        CreatedBy = createdBy;
    }

    public void SetUpdatedAudit(DateTime updatedAtUtc, string? updatedBy)
    {
        UpdatedAtUtc = updatedAtUtc;
        UpdatedBy = updatedBy;
    }

    public void MarkDeleted(DateTime deletedAtUtc, string? deletedBy, string? deletionReason)
    {
        IsDeleted = true;
        DeletedAtUtc = deletedAtUtc;
        DeletedBy = deletedBy;
        DeletionReason = deletionReason;
    }

    private void RefreshEnvelopeFromDocument()
    {
        var fullName = string.Join(
            ' ',
            new[]
            {
                ProfileDocument.PractitionerIdentity.FirstName?.Trim(),
                ProfileDocument.PractitionerIdentity.LastName?.Trim(),
            }.Where(token => !string.IsNullOrWhiteSpace(token)));

        DisplayName = string.IsNullOrWhiteSpace(fullName) ? "Unnamed Practitioner" : fullName;

        var rawNpi = ProfileDocument.PractitionerIdentity.IndividualNpi?.Trim();
        NpiNumber = string.IsNullOrWhiteSpace(rawNpi) ? null : rawNpi;

        var rawSfId = ProfileDocument.SubmissionDetails.SalesforceProfileId?.Trim();
        if (!string.IsNullOrWhiteSpace(rawSfId))
        {
            SalesforceProfileId = rawSfId;
        }

        PsvStatus = ProfileDocument.PsvDetails.PsvRecordStatus;

        if (!string.IsNullOrWhiteSpace(TaxIdLast4))
        {
            ProfileDocument.PractitionerIdentity.TaxIdLast4 = TaxIdLast4;
        }

        CompletionPercentage = ComputeCompletionPercentage();
        NearestDocumentExpiryUtc = ComputeNearestDocumentExpiration();
    }

    private byte ComputeCompletionPercentage()
    {
        var completedSections = 0;

        if (!string.IsNullOrWhiteSpace(ProfileDocument.PractitionerIdentity.FirstName) &&
            !string.IsNullOrWhiteSpace(ProfileDocument.PractitionerIdentity.LastName) &&
            !string.IsNullOrWhiteSpace(ProfileDocument.OfficeAddress.City))
        {
            completedSections++;
        }

        if (ProfileDocument.EducationRecords.Count > 0 ||
            ProfileDocument.HospitalAffiliations.Count > 0)
        {
            completedSections++;
        }

        if (ProfileDocument.LicensesAndCertifications.Count > 0)
        {
            completedSections++;
        }

        if (ProfileDocument.WorkHistory.FiveYearWorkHistory &&
            ProfileDocument.DisclosuresAndAttestations.CredentialingAcknowledgement &&
            !string.IsNullOrWhiteSpace(ProfileDocument.DisclosuresAndAttestations.AttestationSignature))
        {
            completedSections++;
        }

        if (ProfileDocument.PsvDetails.MdhhsSanctionedProviderCheck &&
            ProfileDocument.PsvDetails.OfficeOfInspectorGeneralCheck &&
            ProfileDocument.PsvDetails.SamGovCheck)
        {
            completedSections++;
        }

        if (ProfileStatus is PractitionerProfileStatus.Completed or PractitionerProfileStatus.Published)
        {
            completedSections++;
        }

        return (byte)Math.Round(completedSections * 100.0 / 6.0);
    }

    private DateOnly? ComputeNearestDocumentExpiration()
    {
        var candidates = new List<DateOnly>();

        foreach (var license in ProfileDocument.LicensesAndCertifications)
        {
            if (license.ExpirationDate.HasValue)
            {
                candidates.Add(license.ExpirationDate.Value);
            }

            if (license.DocumentRef?.ExpirationDate is { } docExp)
            {
                candidates.Add(docExp);
            }
        }

        if (ProfileDocument.ProfessionalBackground.CertificateOfLiabilityExpirationDate is { } coiDate)
        {
            candidates.Add(coiDate);
        }

        if (ProfileDocument.ProfessionalBackground.MalpracticeExpirationDate is { } malDate)
        {
            candidates.Add(malDate);
        }

        return candidates.Count > 0 ? candidates.Min() : null;
    }
}
