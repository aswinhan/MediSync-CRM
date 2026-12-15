import type { FieldPath } from 'react-hook-form';
import type { AttachedPdfFile } from '../../../components/ui';
import { getTodayIsoLocal } from '../../../utils/dateFormat';
import {
  normalizeProfileStatusLabel,
  normalizePsvStatusLabel,
  normalizeSyncStatusLabel,
  type BackendDocumentReferenceDto,
  type BackendOrganizationDetailDto,
  type BackendOrganizationDocumentDto,
  type BackendOrganizationDocumentSlotDto,
  type BackendOrganizationPsvSectionDto,
} from '../../../services/credentialingApi';
import {
  LICENSE_STATUS_OPTION,
  PSV_STATUS_DROPDOWN,
  YES_NO_CHOICE,
  type LicenseStatusOption,
  type PsvStatusDropdown,
  type YesNoChoice,
} from '../../practitioners/wizard/practitionerSchema';
import {
  createEmptyOrganizationDraft,
  THREE_OPTION_CHOICE,
  type OrganizationWizardFormValues,
  type ThreeOptionChoice,
} from './organizationSchema';

function toNullableString(value: string | null | undefined): string | null {
  if (!value) {
    return null;
  }
  const trimmed = value.trim();
  return trimmed.length > 0 ? trimmed : null;
}

function toNullableDate(value: string | null | undefined): string | null {
  if (!value) {
    return null;
  }
  const trimmed = value.trim();
  return trimmed.length > 0 ? trimmed.slice(0, 10) : null;
}

function fromBackendDate(value: string | null | undefined): string {
  if (!value) {
    return '';
  }
  return value.slice(0, 10);
}

function fromDocRef(
  ref: BackendDocumentReferenceDto | null | undefined,
): AttachedPdfFile | null {
  if (!ref || !ref.fileName) {
    return null;
  }
  const resolvedSize = ref.fileSizeBytes ?? ref.sizeBytes ?? 0;
  return {
    fileName: ref.fileName,
    fileSizeBytes: resolvedSize,
    sizeBytes: resolvedSize > 0 ? resolvedSize : undefined,
    sha256Hash: ref.sha256Hash,
    documentCategory: ref.documentCategory,
    documentId: ref.documentId ?? undefined,
    previewUrl: ref.documentId
      ? `/api/v1/documents/${ref.documentId}/stream`
      : undefined,
  };
}

function toDocRef(
  file: AttachedPdfFile | null,
  expirationDate?: string,
  status?: string,
): BackendDocumentReferenceDto | null {
  if (!file) {
    return null;
  }
  return {
    documentId: file.documentId ?? null,
    fileName: file.fileName,
    expirationDate: toNullableDate(expirationDate),
    status: toNullableString(status),
    sizeBytes: file.sizeBytes ?? file.fileSizeBytes,
    sha256Hash: file.sha256Hash,
    documentCategory: file.documentCategory,
  };
}

function toDocStatus(value: string | null | undefined): LicenseStatusOption {
  return value === LICENSE_STATUS_OPTION.EXPIRED
    ? LICENSE_STATUS_OPTION.EXPIRED
    : LICENSE_STATUS_OPTION.ACTIVE;
}

function fromThreeOption(raw: number | string | null | undefined): ThreeOptionChoice {
  if (typeof raw === 'number') {
    if (raw === 1) return THREE_OPTION_CHOICE.YES;
    if (raw === 2) return THREE_OPTION_CHOICE.NA;
    return THREE_OPTION_CHOICE.NO;
  }
  const normalized = String(raw ?? '').trim().toLowerCase();
  if (normalized === 'yes') return THREE_OPTION_CHOICE.YES;
  if (normalized === 'notapplicable' || normalized === 'na' || normalized === 'n/a') {
    return THREE_OPTION_CHOICE.NA;
  }
  return THREE_OPTION_CHOICE.NO;
}

function toThreeOptionCode(choice: ThreeOptionChoice): number {
  switch (choice) {
    case THREE_OPTION_CHOICE.YES:
      return 1;
    case THREE_OPTION_CHOICE.NA:
      return 2;
    default:
      return 0;
  }
}

function fromYesNo(raw: number | string | null | undefined): YesNoChoice {
  if (typeof raw === 'number') {
    return raw === 1 ? YES_NO_CHOICE.YES : YES_NO_CHOICE.NO;
  }
  return String(raw ?? '').trim().toLowerCase() === 'yes'
    ? YES_NO_CHOICE.YES
    : YES_NO_CHOICE.NO;
}

function toYesNoCode(choice: YesNoChoice): number {
  return choice === YES_NO_CHOICE.YES ? 1 : 0;
}

function fromBackendPsvDropdown(raw: number | string): PsvStatusDropdown {
  if (typeof raw === 'number') {
    if (raw === 2) return PSV_STATUS_DROPDOWN.COMPLETE;
    if (raw === 3) return PSV_STATUS_DROPDOWN.EXPIRED_LICENSURE;
    if (raw === 4) return PSV_STATUS_DROPDOWN.EXPIRED;
    return PSV_STATUS_DROPDOWN.IN_PROGRESS;
  }
  switch (String(raw).trim().toLowerCase()) {
    case 'complete':
      return PSV_STATUS_DROPDOWN.COMPLETE;
    case 'expiredlicensure':
    case 'expired licensure/certification':
      return PSV_STATUS_DROPDOWN.EXPIRED_LICENSURE;
    case 'expired':
      return PSV_STATUS_DROPDOWN.EXPIRED;
    default:
      return PSV_STATUS_DROPDOWN.IN_PROGRESS;
  }
}

function toBackendPsvStatusCode(dropdown: PsvStatusDropdown): number {
  switch (dropdown) {
    case PSV_STATUS_DROPDOWN.COMPLETE:
      return 2;
    case PSV_STATUS_DROPDOWN.EXPIRED_LICENSURE:
      return 3;
    case PSV_STATUS_DROPDOWN.EXPIRED:
      return 4;
    default:
      return 1;
  }
}

function mapSlotToUi(slot: BackendOrganizationDocumentSlotDto | undefined) {
  return {
    pdfDocument: fromDocRef(slot?.documentRef),
    expirationDate: fromBackendDate(slot?.expirationDate),
    status: toDocStatus(slot?.status),
  };
}

function mapUiToSlot(slot: {
  pdfDocument: AttachedPdfFile | null;
  expirationDate: string;
  status: LicenseStatusOption;
}): BackendOrganizationDocumentSlotDto {
  return {
    documentRef: toDocRef(slot.pdfDocument, slot.expirationDate, slot.status),
    expirationDate: toNullableDate(slot.expirationDate),
    status: slot.status,
  };
}

export function mapBackendOrganizationToFormValues(
  detail: BackendOrganizationDetailDto,
): OrganizationWizardFormValues {
  const defaults = createEmptyOrganizationDraft(detail.id);
  const doc = detail.profileDocument;
  const org = doc.organizationDetails;
  const acc = doc.accreditationInfo;
  const docs = doc.organizationDocuments;
  const disc = doc.organizationDisclosuresAndAttestation;
  const psv = doc.organizationPsvDetails;

  const serverTaxIdRaw = org.taxIdRaw?.trim() ?? '';
  const isMaskedServerTaxId = serverTaxIdRaw.includes('*');
  const savedMaskedTaxId = isMaskedServerTaxId
    ? serverTaxIdRaw
    : detail.taxIdLast4
      ? `**-***${detail.taxIdLast4}`
      : '';

  return {
    ...defaults,
    recordId: detail.id,
    profileStatus: normalizeProfileStatusLabel(detail.profileStatus),
    psvRecordStatus: normalizePsvStatusLabel(detail.psvStatus),
    syncStatus: normalizeSyncStatusLabel(detail.syncStatus),

    legalOrganizationName: org.legalOrganizationName ?? detail.legalOrganizationName ?? '',
    salesforceProfileId:
      detail.salesforceProfileId ??
      doc.submissionDetails.salesforceProfileId ??
      org.salesforceProfileId ??
      '',
    taxId: !isMaskedServerTaxId && !savedMaskedTaxId ? serverTaxIdRaw : '',
    savedMaskedTaxId,
    orgNpi: org.organizationNpi ?? detail.organizationNpi ?? '',
    groupAffiliation: org.groupAffiliation ?? '',
    website: org.website ?? '',
    primaryEmail:
      org.primaryEmail ?? doc.submissionDetails.submittedByEmail ?? '',
    culturalCompetencyTrained: org.culturalCompetencyTrained
      ? YES_NO_CHOICE.YES
      : YES_NO_CHOICE.NO,
    languagesSpoken:
      org.languagesSpoken.length > 0 ? org.languagesSpoken : ['English'],
    medicaidEnrolled: Boolean(org.medicaidEnrolled),
    medicareEnrolled: Boolean(org.medicareEnrolled),
    interpretationServicesOffered: Boolean(org.interpretationServicesOffered),
    isAccredited: Boolean(acc.isOrganizationAccredited || org.isOrganizationAccredited),
    hasSpecialtyKnownFor: Boolean(org.hasSpecialtyKnownFor),
    specialties: org.specialties ?? [],
    otherSpecialty: org.specialtyOther ?? '',
    officeAddress: {
      street1: doc.officeAddress.street1 ?? '',
      street2: doc.officeAddress.street2 ?? '',
      city: doc.officeAddress.city ?? '',
      state: doc.officeAddress.state ?? 'MI',
      zipcode: doc.officeAddress.zipCode ?? '',
      county: doc.officeAddress.county ?? '',
    },
    officePhone: org.officePhone ?? '',
    officeSecondaryPhone: org.officeSecondaryPhone ?? '',
    officeFax: org.officeFax ?? '',
    contacts:
      doc.credentialingContacts.length > 0
        ? doc.credentialingContacts.map((contact) => ({
            firstName: contact.firstName ?? '',
            lastName: contact.lastName ?? '',
            role: contact.role ?? '',
            email: contact.email ?? '',
            phone: contact.phone ?? '',
            isPrimary: Boolean(contact.isPrimary),
          }))
        : defaults.contacts,

    serviceLocations:
      doc.serviceLocations.length > 0
        ? doc.serviceLocations.map((location) => ({
            accountSiteId: location.accountSiteId ?? '',
            hoursOfOperation: location.hoursOfOperation ?? '',
            accessibilityOptions: location.accessibilityAccommodations ?? [],
            otherAccessibility: location.accessibilityOther ?? '',
            isLicensedFacility: Boolean(location.licensedFacility),
            facilityLicenseConfirmed: Boolean(location.facilityLicenseConfirmed),
            facilityLicenseNumber: location.facilityLicenseNumber ?? '',
            facilityLicenseExpirationDate: fromBackendDate(
              location.facilityLicenseExpiration,
            ),
            facilityLicenseStatus: toDocStatus(location.facilityLicenseStatus),
            directServices:
              location.directServices.length > 0
                ? location.directServices.map((svc) => ({
                    serviceName: svc.serviceListingId || svc.serviceName || '',
                    isCertification: Boolean(svc.isCertification),
                    serviceLicenseNumber: svc.serviceLocationLicenseNumber ?? '',
                    expirationDate: fromBackendDate(
                      svc.serviceLocationLicenseExpiration,
                    ),
                    status: toDocStatus(svc.serviceLocationLicenseStatus),
                  }))
                : defaults.serviceLocations[0]?.directServices ?? [],
          }))
        : defaults.serviceLocations,

    accreditingBody: acc.accreditingBody ?? '',
    otherAccreditingBody: acc.accreditingBodyOther ?? '',
    lastSurveyDate: fromBackendDate(acc.lastAccreditationSurveyDate),
    accreditationStartDate: fromBackendDate(acc.accreditationStartDate),
    accreditationEndDate: fromBackendDate(acc.accreditationEndDate),
    proofOfAccreditationAttached: Boolean(acc.proofOfAccreditation),
    proofExpirationDate: fromBackendDate(acc.proofOfAccreditationExpiration),
    proofStatus: toDocStatus(acc.proofOfAccreditationStatus),
    proofPdf: fromDocRef(acc.proofOfAccreditationDocumentRef),

    w9Document: mapSlotToUi(docs.w9),
    disclosureFormDocument: mapSlotToUi(docs.disclosureForm),
    professionalLiabilityDocument: mapSlotToUi(docs.professionalLiability),
    commercialLiabilityDocument: mapSlotToUi(docs.commercialLiability),
    workersCompDocument: mapSlotToUi(docs.workersCompensation),
    cyberLiabilityApplicable: Boolean(docs.cyberLiabilityApplicable),
    cyberLiabilityDocument: mapSlotToUi(docs.cyberLiability),

    appealNoticeAcknowledged: Boolean(disc.appealNoticeAcknowledged),
    liabilityClaims5Yr: fromThreeOption(disc.fiveYearOrgLiabilityClaims),
    liabilityClaims5YrExplanation:
      disc.fiveYearOrgLiabilityClaimsExplanation ?? '',
    accreditationRevokedLimited: fromThreeOption(
      disc.orgAccreditationRevokedOrLimited,
    ),
    accreditationRevokedLimitedExplanation:
      disc.orgAccreditationRevokedOrLimitedExplanation ?? '',
    accreditationActionPending: fromThreeOption(
      disc.actionPendingCurrentAccreditation,
    ),
    accreditationActionPendingExplanation:
      disc.actionPendingCurrentAccreditationExplanation ?? '',
    licenseActionPending: fromYesNo(disc.actionPendingOrgLicense),
    licenseActionPendingExplanation:
      disc.actionPendingOrgLicenseExplanation ?? '',
    medicaidSanctions: fromYesNo(disc.orgMedicaidSanctions),
    medicaidSanctionsExplanation: disc.orgMedicaidSanctionsExplanation ?? '',
    medicareSanctions: fromYesNo(disc.orgMedicareSanctions),
    medicareSanctionsExplanation: disc.orgMedicareSanctionsExplanation ?? '',
    liabilityInsuranceDeniedCancelled: fromYesNo(
      disc.orgInsuranceInitiallyRefused,
    ),
    liabilityInsuranceDeniedCancelledExplanation:
      disc.orgInsuranceInitiallyRefusedExplanation ?? '',
    sudLawsuit50kPlus: fromYesNo(disc.orgDefendantSudPayment50k),
    sudLawsuit50kPlusExplanation: disc.orgDefendantSudPayment50kExplanation ?? '',
    malpracticeClaimsHistory: fromYesNo(disc.orgMalpracticeClaimsSud),
    malpracticeClaimsHistoryExplanation:
      disc.orgMalpracticeClaimsSudExplanation ?? '',
    authorizedESignature: disc.attestationSignature ?? '',
    eSignatureDateIso:
      fromBackendDate(disc.attestationDate) || defaults.eSignatureDateIso,

    psvId: psv.psvId || defaults.psvId,
    psvType: psv.psvType || 'Cred',
    psvExpirationDate:
      fromBackendDate(psv.psvExpirationDate) || defaults.psvExpirationDate,
    psv180DaysPassed: Boolean(psv.oneHundredEightyDaysPassed),
    psvSubscriptionDeadline:
      fromBackendDate(psv.psvSubscriptionDeadline) ||
      defaults.psvSubscriptionDeadline,
    psvDaysUntilDeadline:
      psv.daysUntilSubscriptionDeadline ?? defaults.psvDaysUntilDeadline,
    psvStatusField: fromBackendPsvDropdown(psv.psvRecordStatus),
    psvCreationDate:
      fromBackendDate(psv.psvCreationDate) || defaults.psvCreationDate,
    psvCompletionDate: fromBackendDate(psv.psvCompletionDate),
    primarySourceVerifier: psv.primarySourceVerifier ?? '',
    psvOwner: psv.psvOwner || defaults.psvOwner,
    verifierAccreditingOrg: psv.verifierAccreditingOrganization ?? '',
    otherAccreditingOrgDetails: psv.otherAccreditingOrganization ?? '',
    mdhhsSanctionedCheck: {
      checked: Boolean(psv.mdhhsSanctionedProviderCheck),
      pdfDocument: fromDocRef(psv.mdhhsSanctionedDocumentRef),
    },
    oigCheck: {
      checked: Boolean(psv.officeOfInspectorGeneralCheck),
      pdfDocument: fromDocRef(psv.oigDocumentRef),
    },
    samGovCheck: {
      checked: Boolean(psv.samGovCheck),
      pdfDocument: fromDocRef(psv.samGovDocumentRef),
    },
    psvLaraLicenseVerified: Boolean(psv.laraUploaded),
    psvLaraLicenseType: psv.laraLicenseType ?? '',
    psvLaraLicensePdf: fromDocRef(psv.laraDocumentRef),
    proofOfAccreditationVerified: Boolean(psv.proofOfAccreditationVerified),
    proofOfAccreditationVerifiedPdf: null,
    disciplinaryStatusChecked: Boolean(psv.disciplinaryStatusChecked),
    disciplinaryStatusCheckedPdf: null,
    orgLiabilityClaimsVerified: Boolean(psv.orgLiabilityClaimsVerified),
    orgLiabilityClaimsVerifiedPdf: null,
    onSiteQualityAssessmentCompleted: Boolean(
      psv.onSiteQualityAssessmentCompleted,
    ),
    onSiteQualityAssessmentPdf: null,
  };
}

export function mapFormValuesToBackendOrganizationPsv(
  values: OrganizationWizardFormValues,
): BackendOrganizationPsvSectionDto {
  return {
    psvId: toNullableString(values.psvId),
    psvType: toNullableString(values.psvType),
    psvExpirationDate: toNullableDate(values.psvExpirationDate),
    oneHundredEightyDaysPassed: values.psv180DaysPassed,
    psvSubscriptionDeadline: toNullableDate(values.psvSubscriptionDeadline),
    daysUntilSubscriptionDeadline: values.psvDaysUntilDeadline,
    psvRecordStatus: toBackendPsvStatusCode(values.psvStatusField),
    psvCreationDate: toNullableDate(values.psvCreationDate),
    psvCompletionDate: toNullableDate(values.psvCompletionDate),
    primarySourceVerifier: toNullableString(values.primarySourceVerifier),
    psvOwner: toNullableString(values.psvOwner),
    verifierAccreditingOrganization: toNullableString(
      values.verifierAccreditingOrg,
    ),
    otherAccreditingOrganization: toNullableString(
      values.otherAccreditingOrgDetails,
    ),
    mdhhsSanctionedProviderCheck: values.mdhhsSanctionedCheck.checked,
    mdhhsSanctionedDocumentRef: toDocRef(
      values.mdhhsSanctionedCheck.pdfDocument,
    ),
    officeOfInspectorGeneralCheck: values.oigCheck.checked,
    oigDocumentRef: toDocRef(values.oigCheck.pdfDocument),
    samGovCheck: values.samGovCheck.checked,
    samGovDocumentRef: toDocRef(values.samGovCheck.pdfDocument),
    laraUploaded: values.psvLaraLicenseVerified,
    laraLicenseType: toNullableString(values.psvLaraLicenseType),
    laraDocumentRef: toDocRef(values.psvLaraLicensePdf),
    proofOfAccreditationVerified: values.proofOfAccreditationVerified,
    disciplinaryStatusChecked: values.disciplinaryStatusChecked,
    orgLiabilityClaimsVerified: values.orgLiabilityClaimsVerified,
    onSiteQualityAssessmentCompleted: values.onSiteQualityAssessmentCompleted,
  };
}

export function mapFormValuesToBackendOrganizationDoc(
  values: OrganizationWizardFormValues,
  serviceCatalogMap?: Map<string, string>,
  accountSiteLabelMap?: Map<string, string>,
): BackendOrganizationDocumentDto {
  return {
    submissionDetails: {
      submissionDate: getTodayIsoLocal(),
      submittedByEmail: toNullableString(values.primaryEmail),
      salesforceProfileId: toNullableString(values.salesforceProfileId),
    },
    organizationDetails: {
      legalOrganizationName: toNullableString(values.legalOrganizationName),
      salesforceProfileId: toNullableString(values.salesforceProfileId),
      taxIdRaw:
        values.taxId.trim() && !values.taxId.includes('*')
          ? toNullableString(values.taxId.replace(/\D/g, ''))
          : null,
      organizationNpi: toNullableString(values.orgNpi),
      groupAffiliation: toNullableString(values.groupAffiliation),
      website: toNullableString(values.website),
      primaryEmail: toNullableString(values.primaryEmail),
      culturalCompetencyTrained:
        values.culturalCompetencyTrained === YES_NO_CHOICE.YES,
      languagesSpoken: values.languagesSpoken,
      medicaidEnrolled: values.medicaidEnrolled,
      medicareEnrolled: values.medicareEnrolled,
      interpretationServicesOffered: values.interpretationServicesOffered,
      isOrganizationAccredited: values.isAccredited,
      hasSpecialtyKnownFor: values.hasSpecialtyKnownFor,
      specialties: values.specialties,
      specialtyOther: toNullableString(values.otherSpecialty),
      officeSecondaryPhone: toNullableString(values.officeSecondaryPhone),
      officePhone: toNullableString(values.officePhone),
      officeFax: toNullableString(values.officeFax),
    },
    officeAddress: {
      street1: toNullableString(values.officeAddress.street1),
      street2: toNullableString(values.officeAddress.street2),
      city: toNullableString(values.officeAddress.city),
      state: toNullableString(values.officeAddress.state),
      zipCode: toNullableString(values.officeAddress.zipcode),
      county: toNullableString(values.officeAddress.county),
    },
    credentialingContacts: values.contacts.map((contact) => ({
      firstName: toNullableString(contact.firstName),
      lastName: toNullableString(contact.lastName),
      role: toNullableString(contact.role),
      email: toNullableString(contact.email),
      phone: toNullableString(contact.phone),
      isPrimary: contact.isPrimary,
    })),
    serviceLocations: values.serviceLocations.map((location) => ({
      accountSiteId: toNullableString(location.accountSiteId),
      accountSiteLabel:
        accountSiteLabelMap?.get(location.accountSiteId) ??
        toNullableString(location.accountSiteId),
      hoursOfOperation: toNullableString(location.hoursOfOperation),
      accessibilityAccommodations: location.accessibilityOptions,
      accessibilityOther: toNullableString(location.otherAccessibility),
      licensedFacility: location.isLicensedFacility,
      facilityLicenseConfirmed: location.facilityLicenseConfirmed,
      facilityLicenseNumber: toNullableString(location.facilityLicenseNumber),
      facilityLicenseExpiration: toNullableDate(
        location.facilityLicenseExpirationDate,
      ),
      facilityLicenseStatus: location.facilityLicenseStatus,
      facilityLicenseDocumentRef: null,
      directServices: location.directServices.map((svc) => ({
        serviceListingId: toNullableString(svc.serviceName),
        serviceName:
          serviceCatalogMap?.get(svc.serviceName) ??
          toNullableString(svc.serviceName),
        isCertification: svc.isCertification,
        serviceLocationLicenseNumber: toNullableString(svc.serviceLicenseNumber),
        serviceLocationLicenseExpiration: toNullableDate(svc.expirationDate),
        serviceLocationLicenseStatus: svc.status,
      })),
    })),
    accreditationInfo: {
      isOrganizationAccredited: values.isAccredited,
      accreditingBody: toNullableString(values.accreditingBody),
      accreditingBodyOther: toNullableString(values.otherAccreditingBody),
      lastAccreditationSurveyDate: toNullableDate(values.lastSurveyDate),
      accreditationStartDate: toNullableDate(values.accreditationStartDate),
      accreditationEndDate: toNullableDate(values.accreditationEndDate),
      proofOfAccreditation: values.proofOfAccreditationAttached,
      proofOfAccreditationExpiration: toNullableDate(
        values.proofExpirationDate,
      ),
      proofOfAccreditationStatus: values.proofStatus,
      proofOfAccreditationDocumentRef: toDocRef(
        values.proofPdf,
        values.proofExpirationDate,
        values.proofStatus,
      ),
    },
    organizationDocuments: {
      w9: mapUiToSlot(values.w9Document),
      disclosureForm: mapUiToSlot(values.disclosureFormDocument),
      professionalLiability: mapUiToSlot(values.professionalLiabilityDocument),
      commercialLiability: mapUiToSlot(values.commercialLiabilityDocument),
      workersCompensation: mapUiToSlot(values.workersCompDocument),
      cyberLiabilityApplicable: values.cyberLiabilityApplicable,
      cyberLiability: mapUiToSlot(values.cyberLiabilityDocument),
    },
    organizationDisclosuresAndAttestation: {
      appealNoticeAcknowledged: values.appealNoticeAcknowledged,
      fiveYearOrgLiabilityClaims: toThreeOptionCode(values.liabilityClaims5Yr),
      fiveYearOrgLiabilityClaimsExplanation: toNullableString(
        values.liabilityClaims5YrExplanation,
      ),
      orgAccreditationRevokedOrLimited: toThreeOptionCode(
        values.accreditationRevokedLimited,
      ),
      orgAccreditationRevokedOrLimitedExplanation: toNullableString(
        values.accreditationRevokedLimitedExplanation,
      ),
      actionPendingCurrentAccreditation: toThreeOptionCode(
        values.accreditationActionPending,
      ),
      actionPendingCurrentAccreditationExplanation: toNullableString(
        values.accreditationActionPendingExplanation,
      ),
      actionPendingOrgLicense: toYesNoCode(values.licenseActionPending),
      actionPendingOrgLicenseExplanation: toNullableString(
        values.licenseActionPendingExplanation,
      ),
      orgMedicaidSanctions: toYesNoCode(values.medicaidSanctions),
      orgMedicaidSanctionsExplanation: toNullableString(
        values.medicaidSanctionsExplanation,
      ),
      orgMedicareSanctions: toYesNoCode(values.medicareSanctions),
      orgMedicareSanctionsExplanation: toNullableString(
        values.medicareSanctionsExplanation,
      ),
      orgInsuranceInitiallyRefused: toYesNoCode(
        values.liabilityInsuranceDeniedCancelled,
      ),
      orgInsuranceInitiallyRefusedExplanation: toNullableString(
        values.liabilityInsuranceDeniedCancelledExplanation,
      ),
      orgDefendantSudPayment50k: toYesNoCode(values.sudLawsuit50kPlus),
      orgDefendantSudPayment50kExplanation: toNullableString(
        values.sudLawsuit50kPlusExplanation,
      ),
      orgMalpracticeClaimsSud: toYesNoCode(values.malpracticeClaimsHistory),
      orgMalpracticeClaimsSudExplanation: toNullableString(
        values.malpracticeClaimsHistoryExplanation,
      ),
      credentialingAcknowledgement: values.appealNoticeAcknowledged,
      attestationSignature: toNullableString(values.authorizedESignature),
      attestationDate: toNullableDate(values.eSignatureDateIso),
    },
    organizationPsvDetails: mapFormValuesToBackendOrganizationPsv(values),
  };
}

export interface MappedOrgServerValidationIssue {
  fieldPath?: FieldPath<OrganizationWizardFormValues>;
  step: number;
  message: string;
}

export function mapOrganizationServerValidationErrors(
  errors?: Record<string, string[]>,
): MappedOrgServerValidationIssue[] {
  if (!errors) {
    return [];
  }

  const issues: MappedOrgServerValidationIssue[] = [];

  for (const [rawKey, messages] of Object.entries(errors)) {
    const cleanKey = rawKey.replace(/^ProfileDocument\./i, '');
    const normalizedLower = cleanKey.toLowerCase();

    let step = 6;
    let fieldPath: FieldPath<OrganizationWizardFormValues> | undefined;

    if (
      normalizedLower.startsWith('organizationdetails') ||
      normalizedLower.startsWith('officeaddress') ||
      normalizedLower.startsWith('credentialingcontacts')
    ) {
      step = 1;
      if (normalizedLower.includes('legalorganizationname')) fieldPath = 'legalOrganizationName';
      else if (normalizedLower.includes('taxid')) fieldPath = 'taxId';
      else if (normalizedLower.includes('organizationnpi')) fieldPath = 'orgNpi';
      else if (normalizedLower.includes('primaryemail')) fieldPath = 'primaryEmail';
      else if (normalizedLower.includes('specialtyother')) fieldPath = 'otherSpecialty';
      else if (normalizedLower.includes('specialties')) fieldPath = 'specialties';
      else if (normalizedLower.includes('officeaddress.street1')) fieldPath = 'officeAddress.street1';
      else if (normalizedLower.includes('officeaddress.city')) fieldPath = 'officeAddress.city';
      else if (normalizedLower.includes('officeaddress.zipcode')) fieldPath = 'officeAddress.zipcode';
      else if (normalizedLower.includes('officeaddress.county')) fieldPath = 'officeAddress.county';
    } else if (normalizedLower.startsWith('servicelocations')) {
      step = 2;
    } else if (
      normalizedLower.startsWith('accreditationinfo') ||
      normalizedLower.startsWith('organizationdocuments')
    ) {
      step = 3;
      if (normalizedLower.includes('accreditingbodyother')) fieldPath = 'otherAccreditingBody';
      else if (normalizedLower.includes('accreditingbody')) fieldPath = 'accreditingBody';
    } else if (
      normalizedLower.startsWith('organizationdisclosuresandattestation')
    ) {
      step = 4;
      if (normalizedLower.includes('attestationsignature')) fieldPath = 'authorizedESignature';
      else if (normalizedLower.includes('appealnoticeacknowledged')) fieldPath = 'appealNoticeAcknowledged';
    } else if (normalizedLower.startsWith('organizationpsvdetails')) {
      step = 5;
      if (normalizedLower.includes('primarysourceverifier')) fieldPath = 'primarySourceVerifier';
      else if (normalizedLower.includes('otheraccreditingorganization')) fieldPath = 'otherAccreditingOrgDetails';
      else if (normalizedLower.includes('laralicensetype')) fieldPath = 'psvLaraLicenseType';
    }

    for (const msg of messages) {
      if (msg && msg.trim()) {
        issues.push({
          fieldPath,
          step,
          message: msg.trim(),
        });
      }
    }
  }

  return issues;
}
