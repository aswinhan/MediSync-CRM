namespace Modules.Organization.Domain.Entities;

public sealed class OrganizationProfileEntity
    : IOrganizationDomainEntity, IAuditableEntity, ISoftDeletable
{
    public Guid Id { get; init; }

    public string? SalesforceProfileId { get; private set; }

    public string LegalOrganizationName { get; private set; } = string.Empty;

    public string TaxIdEncrypted { get; private set; } = string.Empty;

    public string TaxIdLast4 { get; private set; } = string.Empty;

    public string TaxIdHash { get; private set; } = string.Empty;

    public string? OrganizationNpi { get; private set; }

    public string PrimaryContactName { get; private set; } = string.Empty;

    public int ServiceLocationCount { get; private set; }

    public int DirectServiceCount { get; private set; }

    public string AccreditingBodySummary { get; private set; } = string.Empty;

    public OrganizationProfileStatus ProfileStatus { get; private set; }

    public OrganizationPsvStatus PsvStatus { get; private set; }

    public OrganizationSyncStatus SyncStatus { get; private set; }

    public byte CompletionPercentage { get; private set; }

    public DateOnly? NearestDocumentExpiryUtc { get; private set; }

    public DateTime? LastSyncedAtUtc { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public OrganizationProfileDocument ProfileDocument { get; private set; } = new();

    public OrganizationProfileDocument? LastPublishedSnapshot { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public string? CreatedBy { get; private set; }

    public DateTime? UpdatedAtUtc { get; private set; }

    public string? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTime? DeletedAtUtc { get; private set; }

    public string? DeletedBy { get; private set; }

    public string? DeletionReason { get; private set; }

    private OrganizationProfileEntity()
    {
    }

    public static OrganizationProfileEntity CreateDraft(
        Guid id,
        OrganizationProfileDocument profileDocument,
        string taxIdEncrypted,
        string taxIdLast4,
        string taxIdHash)
    {
        var entity = new OrganizationProfileEntity
        {
            Id = id,
            ProfileStatus = OrganizationProfileStatus.Draft,
            PsvStatus = OrganizationPsvStatus.NotStarted,
            SyncStatus = OrganizationSyncStatus.NotSynced,
            ProfileDocument = profileDocument,
            TaxIdEncrypted = taxIdEncrypted,
            TaxIdLast4 = taxIdLast4,
            TaxIdHash = taxIdHash,
        };

        entity.RefreshEnvelopeFromDocument();
        return entity;
    }

    public void ApplyDraftPatch(
        OrganizationProfileDocument updatedDocument,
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

        if (ProfileStatus == OrganizationProfileStatus.Published)
        {
            ProfileStatus = OrganizationProfileStatus.AmendmentDraft;
        }

        RefreshEnvelopeFromDocument();
    }

    public void ApplyPsvUpdate(OrganizationPsvSection updatedPsvDetails)
    {
        ProfileDocument.OrganizationPsvDetails = updatedPsvDetails;
        PsvStatus = updatedPsvDetails.PsvRecordStatus;
        RefreshEnvelopeFromDocument();
    }

    public void MarkCompleted()
    {
        ProfileStatus = OrganizationProfileStatus.Completed;
        RefreshEnvelopeFromDocument();
        CompletionPercentage = 100;
    }

    public void BeginAmendment(OrganizationProfileDocument frozenSnapshotCopy)
    {
        LastPublishedSnapshot ??= frozenSnapshotCopy;
        ProfileStatus = OrganizationProfileStatus.AmendmentDraft;
    }

    public void ApplySyncOutcome(
        OrganizationSyncStatus syncStatus,
        string? salesforceProfileId,
        OrganizationProfileDocument? publishedSnapshot,
        DateTime? syncedAtUtc = null)
    {
        SyncStatus = syncStatus;

        if (!string.IsNullOrWhiteSpace(salesforceProfileId))
        {
            SalesforceProfileId = salesforceProfileId.Trim();
            ProfileDocument.SubmissionDetails.SalesforceProfileId = SalesforceProfileId;
            ProfileDocument.OrganizationDetails.SalesforceProfileId = SalesforceProfileId;
        }

        if (syncStatus == OrganizationSyncStatus.Synced)
        {
            ProfileStatus = OrganizationProfileStatus.Published;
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
        OrganizationProfileDocument? frozenPublishedSnapshot,
        long? newSizeBytes = null)
    {
        if (ProfileStatus == OrganizationProfileStatus.Published)
        {
            LastPublishedSnapshot ??= frozenPublishedSnapshot;
            ProfileStatus = OrganizationProfileStatus.AmendmentDraft;
        }

        var updatedAnySlot = false;

        foreach (var location in ProfileDocument.ServiceLocations)
        {
            if (TryUpdateDocRef(location.FacilityLicenseDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes))
            {
                if (newExpirationDate.HasValue)
                {
                    location.FacilityLicenseExpiration = newExpirationDate;
                }

                location.FacilityLicenseStatus = newStatus;
                updatedAnySlot = true;
            }
        }

        if (TryUpdateDocRef(
                ProfileDocument.AccreditationInfo.ProofOfAccreditationDocumentRef,
                priorDocumentId,
                newDocumentId,
                newFileName,
                newExpirationDate,
                newStatus,
                newSizeBytes))
        {
            if (newExpirationDate.HasValue)
            {
                ProfileDocument.AccreditationInfo.ProofOfAccreditationExpiration = newExpirationDate;
            }

            ProfileDocument.AccreditationInfo.ProofOfAccreditationStatus = newStatus;
            updatedAnySlot = true;
        }

        var docs = ProfileDocument.OrganizationDocuments;
        updatedAnySlot |= TryUpdateSlot(docs.W9, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateSlot(docs.DisclosureForm, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateSlot(docs.ProfessionalLiability, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateSlot(docs.CommercialLiability, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateSlot(docs.WorkersCompensation, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateSlot(docs.CyberLiability, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);

        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.OrganizationPsvDetails.MdhhsSanctionedDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.OrganizationPsvDetails.OigDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.OrganizationPsvDetails.SamGovDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);
        updatedAnySlot |= TryUpdateDocRef(ProfileDocument.OrganizationPsvDetails.LaraDocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes);

        var computedNearest = ComputeNearestDocumentExpiration();
        NearestDocumentExpiryUtc = (computedNearest, nearestExpirationDate) switch
        {
            (not null, not null) => computedNearest.Value <= nearestExpirationDate.Value ? computedNearest : nearestExpirationDate,
            (not null, null) => computedNearest,
            _ => nearestExpirationDate,
        };

        return updatedAnySlot;
    }

    private static bool TryUpdateSlot(
        OrganizationDocumentSlot slot,
        Guid priorDocumentId,
        Guid newDocumentId,
        string newFileName,
        DateOnly? newExpirationDate,
        string newStatus,
        long? newSizeBytes = null)
    {
        if (!TryUpdateDocRef(slot.DocumentRef, priorDocumentId, newDocumentId, newFileName, newExpirationDate, newStatus, newSizeBytes))
        {
            return false;
        }

        if (newExpirationDate.HasValue)
        {
            slot.ExpirationDate = newExpirationDate;
        }

        slot.Status = newStatus;
        return true;
    }

    private static bool TryUpdateDocRef(
        OrganizationDocumentReference? docRef,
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
        var trimmedLegalName = ProfileDocument.OrganizationDetails.LegalOrganizationName?.Trim();
        LegalOrganizationName = string.IsNullOrWhiteSpace(trimmedLegalName)
            ? "Unnamed Organization"
            : trimmedLegalName;

        var rawNpi = ProfileDocument.OrganizationDetails.OrganizationNpi?.Trim();
        OrganizationNpi = string.IsNullOrWhiteSpace(rawNpi) ? null : rawNpi;

        var rawSfId = ProfileDocument.OrganizationDetails.SalesforceProfileId?.Trim()
            ?? ProfileDocument.SubmissionDetails.SalesforceProfileId?.Trim();
        if (!string.IsNullOrWhiteSpace(rawSfId))
        {
            SalesforceProfileId = rawSfId;
        }

        var primaryContact = ProfileDocument.CredentialingContacts.FirstOrDefault(contact => contact.IsPrimary)
            ?? ProfileDocument.CredentialingContacts.FirstOrDefault();

        var contactName = primaryContact is null
            ? string.Empty
            : string.Join(
                ' ',
                new[]
                {
                    primaryContact.FirstName?.Trim(),
                    primaryContact.LastName?.Trim(),
                }.Where(token => !string.IsNullOrWhiteSpace(token)));

        PrimaryContactName = string.IsNullOrWhiteSpace(contactName)
            ? "Unassigned"
            : contactName;

        ServiceLocationCount = ProfileDocument.ServiceLocations.Count;
        DirectServiceCount = ProfileDocument.ServiceLocations
            .Sum(location => location.DirectServices.Count);

        AccreditingBodySummary = ResolveAccreditingBodySummary();
        PsvStatus = ProfileDocument.OrganizationPsvDetails.PsvRecordStatus;

        if (!string.IsNullOrWhiteSpace(TaxIdLast4))
        {
            ProfileDocument.OrganizationDetails.TaxIdLast4 = TaxIdLast4;
        }

        CompletionPercentage = ComputeCompletionPercentage();
        NearestDocumentExpiryUtc = ComputeNearestDocumentExpiration();
    }

    private string ResolveAccreditingBodySummary()
    {
        var isAccredited = ProfileDocument.OrganizationDetails.IsOrganizationAccredited
            || ProfileDocument.AccreditationInfo.IsOrganizationAccredited;

        if (!isAccredited)
        {
            return "None";
        }

        var body = ProfileDocument.AccreditationInfo.AccreditingBody?.Trim();
        if (string.IsNullOrWhiteSpace(body))
        {
            return "Accredited (Pending Body)";
        }

        if (string.Equals(body, "Other", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(ProfileDocument.AccreditationInfo.AccreditingBodyOther))
        {
            return $"Other ({ProfileDocument.AccreditationInfo.AccreditingBodyOther.Trim()})";
        }

        return body;
    }

    private byte ComputeCompletionPercentage()
    {
        var completedSections = 0;

        if (!string.IsNullOrWhiteSpace(ProfileDocument.OrganizationDetails.LegalOrganizationName) &&
            !string.IsNullOrWhiteSpace(ProfileDocument.OfficeAddress.City) &&
            ProfileDocument.CredentialingContacts.Count > 0)
        {
            completedSections++;
        }

        if (ProfileDocument.ServiceLocations.Count > 0 &&
            ProfileDocument.ServiceLocations.All(location => !string.IsNullOrWhiteSpace(location.AccountSiteId)))
        {
            completedSections++;
        }

        var docs = ProfileDocument.OrganizationDocuments;
        if (docs.W9.DocumentRef is not null &&
            docs.DisclosureForm.DocumentRef is not null &&
            docs.ProfessionalLiability.DocumentRef is not null &&
            docs.CommercialLiability.DocumentRef is not null &&
            docs.WorkersCompensation.DocumentRef is not null)
        {
            completedSections++;
        }

        if (ProfileDocument.OrganizationDisclosuresAndAttestation.CredentialingAcknowledgement &&
            !string.IsNullOrWhiteSpace(ProfileDocument.OrganizationDisclosuresAndAttestation.AttestationSignature))
        {
            completedSections++;
        }

        if (ProfileDocument.OrganizationPsvDetails.MdhhsSanctionedProviderCheck &&
            ProfileDocument.OrganizationPsvDetails.OfficeOfInspectorGeneralCheck &&
            ProfileDocument.OrganizationPsvDetails.SamGovCheck)
        {
            completedSections++;
        }

        if (ProfileStatus is OrganizationProfileStatus.Completed or OrganizationProfileStatus.Published)
        {
            completedSections++;
        }

        return (byte)Math.Round(completedSections * 100.0 / 6.0);
    }

    private DateOnly? ComputeNearestDocumentExpiration()
    {
        var candidates = new List<DateOnly>();

        foreach (var location in ProfileDocument.ServiceLocations)
        {
            if (location.FacilityLicenseExpiration.HasValue)
            {
                candidates.Add(location.FacilityLicenseExpiration.Value);
            }

            if (location.FacilityLicenseDocumentRef?.ExpirationDate is { } facilityDocDate)
            {
                candidates.Add(facilityDocDate);
            }

            foreach (var service in location.DirectServices)
            {
                if (service.ServiceLocationLicenseExpiration.HasValue)
                {
                    candidates.Add(service.ServiceLocationLicenseExpiration.Value);
                }
            }
        }

        if (ProfileDocument.AccreditationInfo.ProofOfAccreditationExpiration is { } proofDate)
        {
            candidates.Add(proofDate);
        }

        if (ProfileDocument.AccreditationInfo.AccreditationEndDate is { } accreditationEnd)
        {
            candidates.Add(accreditationEnd);
        }

        var docs = ProfileDocument.OrganizationDocuments;
        AddSlotExpiration(candidates, docs.W9);
        AddSlotExpiration(candidates, docs.DisclosureForm);
        AddSlotExpiration(candidates, docs.ProfessionalLiability);
        AddSlotExpiration(candidates, docs.CommercialLiability);
        AddSlotExpiration(candidates, docs.WorkersCompensation);

        if (docs.CyberLiabilityApplicable)
        {
            AddSlotExpiration(candidates, docs.CyberLiability);
        }

        if (ProfileDocument.OrganizationPsvDetails.PsvExpirationDate is { } psvDate)
        {
            candidates.Add(psvDate);
        }

        return candidates.Count > 0 ? candidates.Min() : null;
    }

    private static void AddSlotExpiration(List<DateOnly> candidates, OrganizationDocumentSlot slot)
    {
        if (slot.ExpirationDate.HasValue)
        {
            candidates.Add(slot.ExpirationDate.Value);
        }

        if (slot.DocumentRef?.ExpirationDate is { } documentDate)
        {
            candidates.Add(documentDate);
        }
    }
}
