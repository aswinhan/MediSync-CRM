import { getTodayIsoLocal } from '../../../utils/dateFormat';
import type { FieldPath } from 'react-hook-form';
import type { AttachedPdfFile } from '../../../components/ui';
import {
  normalizeProfileStatusLabel,
  normalizePsvStatusLabel,
  normalizeSyncStatusLabel,
  type BackendDocumentReferenceDto,
  type BackendPractitionerDetailDto,
  type BackendPractitionerDocumentDto,
  type BackendPsvDetailsDto,
} from '../../../services/credentialingApi';
import {
  computeLicenseStatusFromExpiration,
  createEmptyPractitionerDraft,
  LICENSE_BRANCH_TYPE,
  LICENSE_STATUS_OPTION,
  PSV_STATUS_DROPDOWN,
  YES_NO_CHOICE,
  type LicenseBranchType,
  type LicenseStatusOption,
  type PractitionerWizardFormValues,
  type PsvStatusDropdown,
  type YesNoChoice,
} from './practitionerSchema';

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

function toYesNoTitle(choice: YesNoChoice): string {
  return choice === YES_NO_CHOICE.YES ? 'Yes' : 'No';
}

function fromYesNoTitle(
  value: string | null | undefined,
  defaultChoice: YesNoChoice,
): YesNoChoice {
  const normalized = (value ?? '').trim().toLowerCase();
  if (normalized === 'yes') {
    return YES_NO_CHOICE.YES;
  }
  if (normalized === 'no') {
    return YES_NO_CHOICE.NO;
  }
  return defaultChoice;
}

function toLicenseStatus(value: string | null | undefined): LicenseStatusOption {
  return value === LICENSE_STATUS_OPTION.EXPIRED
    ? LICENSE_STATUS_OPTION.EXPIRED
    : LICENSE_STATUS_OPTION.ACTIVE;
}

function fromBackendLicenseType(raw: number | string): LicenseBranchType {
  if (typeof raw === 'number') {
    if (raw === 1) {
      return LICENSE_BRANCH_TYPE.CERTIFICATION;
    }
    if (raw === 2) {
      return LICENSE_BRANCH_TYPE.NURSING;
    }
    return LICENSE_BRANCH_TYPE.LICENSE;
  }
  const normalized = String(raw).trim().toLowerCase();
  if (normalized === 'certification') {
    return LICENSE_BRANCH_TYPE.CERTIFICATION;
  }
  if (normalized === 'nursingcertification' || normalized === 'nursing') {
    return LICENSE_BRANCH_TYPE.NURSING;
  }
  return LICENSE_BRANCH_TYPE.LICENSE;
}

function toBackendLicenseTypeCode(branch: LicenseBranchType): number {
  switch (branch) {
    case LICENSE_BRANCH_TYPE.CERTIFICATION:
      return 1;
    case LICENSE_BRANCH_TYPE.NURSING:
      return 2;
    default:
      return 0;
  }
}

function fromBackendPsvDropdown(raw: number | string): PsvStatusDropdown {
  if (typeof raw === 'number') {
    if (raw === 2) {
      return PSV_STATUS_DROPDOWN.COMPLETE;
    }
    if (raw === 3) {
      return PSV_STATUS_DROPDOWN.EXPIRED_LICENSURE;
    }
    if (raw === 4) {
      return PSV_STATUS_DROPDOWN.EXPIRED;
    }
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

function computeDaysUntilDate(dateIso: string): number {
  if (!dateIso) {
    return 180;
  }
  const targetMs = Date.parse(dateIso);
  if (Number.isNaN(targetMs)) {
    return 180;
  }
  return Math.max(0, Math.ceil((targetMs - Date.now()) / (1000 * 60 * 60 * 24)));
}

export function mapBackendPractitionerToFormValues(
  detail: BackendPractitionerDetailDto,
): PractitionerWizardFormValues {
  const defaults = createEmptyPractitionerDraft(detail.id);
  const doc = detail.profileDocument;
  const identity = doc.practitionerIdentity;
  const bg = doc.professionalBackground;
  const wh = doc.workHistory;
  const disc = doc.disclosuresAndAttestations;
  const psv = doc.psvDetails;

  const submissionDate = fromBackendDate(doc.submissionDetails.submissionDate);
  const psvDeadline = fromBackendDate(psv.psvExpirationDate) || defaults.psvSubscriptionDeadline;
  const serverTaxIdRaw = identity.taxIdRaw?.trim() ?? '';
  const isMaskedServerTaxId = serverTaxIdRaw.includes('*');
  const savedMaskedTaxId = isMaskedServerTaxId
    ? serverTaxIdRaw
    : detail.taxIdLast4
      ? `***-**-${detail.taxIdLast4}`
      : '';

  return {
    ...defaults,
    recordId: detail.id,
    profileStatus: normalizeProfileStatusLabel(detail.profileStatus),
    psvRecordStatus: normalizePsvStatusLabel(detail.psvStatus),
    syncStatus: normalizeSyncStatusLabel(detail.syncStatus),

    submissionDate: submissionDate || defaults.submissionDate,
    salesforceProfileId:
      detail.salesforceProfileId ?? doc.submissionDetails.salesforceProfileId ?? '',
    firstName: identity.firstName ?? '',
    middleInitial: identity.middleName ?? '',
    lastName: identity.lastName ?? '',
    formerLastName: identity.preferredName ?? '',
    email: identity.primaryEmail ?? doc.submissionDetails.submittedByEmail ?? '',
    dateOfBirth: fromBackendDate(identity.dateOfBirth),
    taxId: !isMaskedServerTaxId && !savedMaskedTaxId ? serverTaxIdRaw : '',
    savedMaskedTaxId,
    npi: identity.individualNpi ?? detail.npiNumber ?? '',
    medicareProvider: Boolean(identity.isMedicareProvider),
    medicareNumber: identity.medicareNumber ?? '',
    officeAddress: {
      street1: doc.officeAddress.street1 ?? '',
      street2: doc.officeAddress.street2 ?? '',
      city: doc.officeAddress.city ?? '',
      state: doc.officeAddress.state ?? 'MI',
      zipcode: doc.officeAddress.zipCode ?? '',
      county: doc.officeAddress.county ?? '',
    },
    sameAsOfficeAddress: Boolean(doc.sameAsOfficeAddress),
    homeAddress: {
      street1: doc.homeAddress.street1 ?? '',
      street2: doc.homeAddress.street2 ?? '',
      city: doc.homeAddress.city ?? '',
      state: doc.homeAddress.state ?? 'MI',
      zipcode: doc.homeAddress.zipCode ?? '',
      county: doc.homeAddress.county ?? '',
    },

    hasEducationRecords: doc.educationRecords.length > 0,
    educationRecords:
      doc.educationRecords.length > 0
        ? doc.educationRecords.map((item) => ({
            degree: item.degree ?? '',
            graduationDate: fromBackendDate(item.graduationDate),
            institutionName: item.collegeName ?? '',
            institutionAddress: item.collegeAddress ?? '',
          }))
        : defaults.educationRecords,
    hasPostGradTraining: doc.postGraduateMedicalTrainingRecords.length > 0,
    trainingRecords: doc.postGraduateMedicalTrainingRecords.map((item) => ({
      trainingType: item.trainingType ?? '',
      specialty: item.specialty ?? '',
      hospitalName: item.institutionName ?? '',
      hospitalAddress: item.programName ?? '',
      startDate: fromBackendDate(item.startDate),
      endDate: fromBackendDate(item.endDate),
    })),
    hasHospitalAffiliations: doc.hospitalAffiliations.length > 0,
    hospitalAffiliations: doc.hospitalAffiliations.map((item) => ({
      hospitalName: item.hospitalName ?? '',
      hospitalAddress: item.hospitalAddress ?? '',
      membershipCategory: item.category ?? '',
      isCurrent: Boolean(item.isCurrentAffiliation),
      startDate: fromBackendDate(item.startDate),
      endDate: fromBackendDate(item.endDate),
    })),

    licenses:
      doc.licensesAndCertifications.length > 0
        ? doc.licensesAndCertifications.map((item) => {
            const expirationDate = fromBackendDate(
              item.expirationDate ?? item.documentRef?.expirationDate,
            );
            return {
              branchType: fromBackendLicenseType(item.licenseCertificationType),
              laraLicenseType: item.laraLicenseType ?? '',
              otherLaraLicenseType: item.otherLicenseType ?? '',
              boardCertification: item.boardCertification ?? '',
              otherBoardCertification: item.otherBoardCertification ?? '',
              nursingCertification: item.nursingCertification ?? '',
              expirationDate,
              status: computeLicenseStatusFromExpiration(expirationDate),
              pdfDocument: fromDocRef(item.documentRef),
            };
          })
        : defaults.licenses,
    specialties: bg.specialties ?? [],
    otherSpecialty: bg.otherSpecialty ?? '',
    languagesSpoken:
      bg.languagesSpoken.length > 0 ? bg.languagesSpoken : ['English'],
    culturalCompetencyTrained: fromYesNoTitle(
      bg.culturalCompetencyTrained,
      YES_NO_CHOICE.NO,
    ),
    culturalCompetencyDetails: bg.culturalCompetencyDetails ?? '',
    certificateOfLiabilityChecked: Boolean(bg.certificateOfLiability),
    coiExpirationDate: fromBackendDate(bg.certificateOfLiabilityExpirationDate),
    coiPdf: fromDocRef(bg.certificateOfLiabilityDocumentRef),
    currentMalpracticeCoverage: fromYesNoTitle(
      bg.currentMalpracticeInsuranceCoverage,
      YES_NO_CHOICE.YES,
    ),
    malpracticePdf: fromDocRef(bg.malpracticeDocumentRef),
    malpracticeExpirationDate: fromBackendDate(bg.malpracticeExpirationDate),
    malpracticeStatus: toLicenseStatus(bg.malpracticeDocumentRef?.status),
    malpracticeNoExplanation: bg.malpracticeExplanation ?? '',

    fiveYearWorkHistoryConfirmed: Boolean(wh.fiveYearWorkHistory),
    resumePdf: fromDocRef(wh.fiveYearWorkHistoryDocumentRef),
    hasSixMonthGap: fromYesNoTitle(wh.sixMonthEmploymentGap, YES_NO_CHOICE.NO),
    gapStartDate: fromBackendDate(wh.gapStartDate),
    gapEndDate: fromBackendDate(wh.gapEndDate),
    gapActivity: wh.gapActivity ?? '',
    gapReason: wh.gapReason ?? '',
    canPerformEssentialDuties: fromYesNoTitle(
      disc.canPerformEssentialDuties,
      YES_NO_CHOICE.YES,
    ),
    essentialDutiesExplanation: disc.canPerformEssentialDutiesReason ?? '',
    lackIllegalDrugUse: fromYesNoTitle(
      disc.lackOfPresentIllegalDrugUse,
      YES_NO_CHOICE.YES,
    ),
    illegalDrugUseExplanation:
      disc.lackOfPresentIllegalDrugUseExplanation ?? '',
    lossOfLicenseHistory: fromYesNoTitle(
      disc.historyOfLossOfLicense,
      YES_NO_CHOICE.NO,
    ),
    lossOfLicenseExplanation: disc.historyOfLossOfLicenseExplanation ?? '',
    felonyConvictionsHistory: fromYesNoTitle(
      disc.historyOfFelonyConvictions,
      YES_NO_CHOICE.NO,
    ),
    felonyConvictionsExplanation:
      disc.historyOfFelonyConvictionsExplanation ?? '',
    disciplinaryActionHistory: fromYesNoTitle(
      disc.historyOfLossOrLimitationsOfPrivileges,
      YES_NO_CHOICE.NO,
    ),
    disciplinaryActionExplanation:
      disc.historyOfLossOrLimitationsOfPrivilegesExplanation ?? '',
    appealNoticeAcknowledged: Boolean(disc.appealNoticeAcknowledged),
    applicantESignature: disc.attestationSignature ?? '',
    eSignatureDateIso:
      fromBackendDate(disc.attestationSignedAtUtc) || defaults.eSignatureDateIso,

    psvId: psv.psvId || defaults.psvId,
    psvType: psv.psvType || 'Cred',
    psvExpirationDate:
      fromBackendDate(psv.psvExpirationDate) || defaults.psvExpirationDate,
    psv180DaysPassed: false,
    psvSubscriptionDeadline: psvDeadline,
    psvDaysUntilDeadline: computeDaysUntilDate(psvDeadline),
    psvStatusField: fromBackendPsvDropdown(psv.psvRecordStatus),
    psvCreationDate:
      fromBackendDate(psv.psvCreationDate) || defaults.psvCreationDate,
    psvCompletionDate: fromBackendDate(psv.psvCompletionDate),
    primarySourceVerifier: psv.primarySourceVerifier ?? '',
    psvOwner: psv.psvOwner || defaults.psvOwner,
    verifierAccreditingOrg: psv.verifierAccreditingOrganization ?? '',
    otherAccreditingOrgDetails: psv.otherAccreditingOrganization ?? '',
    ichatBackgroundCheck: {
      checked: Boolean(psv.ichatBackgroundCheck),
      pdfDocument: fromDocRef(psv.ichatDocumentRef),
    },
    workforceBackgroundCheck: {
      checked: Boolean(psv.workforceBackgroundCheck),
      pdfDocument: fromDocRef(psv.workforceDocumentRef),
    },
    medicareBaseEnrollment: false,
    medicareBaseEnrollmentPdf: null,
    medicareOptOut: {
      checked: Boolean(psv.medicareOptOut),
      pdfDocument: fromDocRef(psv.medicareOptOutDocumentRef),
    },
    laraLicenseVerified: {
      checked: Boolean(psv.laraUploaded),
      pdfDocument: fromDocRef(psv.laraDocumentRef),
    },
    psvLaraLicenseType: psv.laraLicenseType ?? '',
    officialTranscriptVerified: {
      checked: Boolean(psv.officialTranscript),
      pdfDocument: fromDocRef(psv.officialTranscriptDocumentRef),
    },
    degreeVerification: {
      checked: Boolean(psv.degreeVerification),
      pdfDocument: fromDocRef(psv.degreeVerificationDocumentRef),
    },
    ecfmgVerification: {
      checked: Boolean(psv.ecfmg),
      pdfDocument: fromDocRef(psv.ecfmgDocumentRef),
    },
    amaVerification: {
      checked: Boolean(psv.amaVerification),
      pdfDocument: fromDocRef(psv.amaDocumentRef),
    },
    aoaVerification: {
      checked: Boolean(psv.aoaVerification),
      pdfDocument: fromDocRef(psv.aoaDocumentRef),
    },
    mcbapVerification: {
      checked: Boolean(psv.mcbapVerification),
      pdfDocument: fromDocRef(psv.mcbapDocumentRef),
    },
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
    miPsorCheck: {
      checked: Boolean(psv.miPublicSexOffenderRegistryCheck),
      pdfDocument: fromDocRef(psv.miPsorDocumentRef),
    },
    nationalPsorCheck: {
      checked: Boolean(psv.nationalSexOffenderRegistryCheck),
      pdfDocument: fromDocRef(psv.nationalPsorDocumentRef),
    },
  };
}

export function mapFormValuesToBackendPractitionerPsv(
  values: PractitionerWizardFormValues,
): BackendPsvDetailsDto {
  return {
    psvId: toNullableString(values.psvId),
    psvType: toNullableString(values.psvType),
    psvRecordStatus: toBackendPsvStatusCode(values.psvStatusField),
    psvCreationDate: toNullableDate(values.psvCreationDate),
    psvCompletionDate: toNullableDate(values.psvCompletionDate),
    psvExpirationDate: toNullableDate(values.psvExpirationDate),
    primarySourceVerifier: toNullableString(values.primarySourceVerifier),
    psvOwner: toNullableString(values.psvOwner),
    verifierAccreditingOrganization: toNullableString(
      values.verifierAccreditingOrg,
    ),
    otherAccreditingOrganization: toNullableString(
      values.otherAccreditingOrgDetails,
    ),
    ichatBackgroundCheck: values.ichatBackgroundCheck.checked,
    ichatDocumentRef: toDocRef(values.ichatBackgroundCheck.pdfDocument),
    workforceBackgroundCheck: values.workforceBackgroundCheck.checked,
    workforceDocumentRef: toDocRef(
      values.workforceBackgroundCheck.pdfDocument,
    ),
    medicareOptOut: values.medicareOptOut.checked,
    medicareOptOutDocumentRef: toDocRef(values.medicareOptOut.pdfDocument),
    laraUploaded: values.laraLicenseVerified.checked,
    laraLicenseType: toNullableString(values.psvLaraLicenseType),
    laraDocumentRef: toDocRef(values.laraLicenseVerified.pdfDocument),
    officialTranscript: values.officialTranscriptVerified.checked,
    officialTranscriptDocumentRef: toDocRef(
      values.officialTranscriptVerified.pdfDocument,
    ),
    degreeVerification: values.degreeVerification.checked,
    degreeVerificationDocumentRef: toDocRef(
      values.degreeVerification.pdfDocument,
    ),
    ecfmg: values.ecfmgVerification.checked,
    ecfmgDocumentRef: toDocRef(values.ecfmgVerification.pdfDocument),
    amaVerification: values.amaVerification.checked,
    amaDocumentRef: toDocRef(values.amaVerification.pdfDocument),
    aoaVerification: values.aoaVerification.checked,
    aoaDocumentRef: toDocRef(values.aoaVerification.pdfDocument),
    mcbapVerification: values.mcbapVerification.checked,
    mcbapDocumentRef: toDocRef(values.mcbapVerification.pdfDocument),
    mdhhsSanctionedProviderCheck: values.mdhhsSanctionedCheck.checked,
    mdhhsSanctionedDocumentRef: toDocRef(
      values.mdhhsSanctionedCheck.pdfDocument,
    ),
    officeOfInspectorGeneralCheck: values.oigCheck.checked,
    oigDocumentRef: toDocRef(values.oigCheck.pdfDocument),
    samGovCheck: values.samGovCheck.checked,
    samGovDocumentRef: toDocRef(values.samGovCheck.pdfDocument),
    miPublicSexOffenderRegistryCheck: values.miPsorCheck.checked,
    miPsorDocumentRef: toDocRef(values.miPsorCheck.pdfDocument),
    nationalSexOffenderRegistryCheck: values.nationalPsorCheck.checked,
    nationalPsorDocumentRef: toDocRef(values.nationalPsorCheck.pdfDocument),
  };
}

export function mapFormValuesToBackendPractitionerDoc(
  values: PractitionerWizardFormValues,
): BackendPractitionerDocumentDto {
  const effectiveHome = values.sameAsOfficeAddress
    ? values.officeAddress
    : values.homeAddress;

  return {
    submissionDetails: {
      submissionDate: toNullableDate(values.submissionDate),
      submittedByEmail: toNullableString(values.email),
      salesforceProfileId: toNullableString(values.salesforceProfileId),
    },
    practitionerIdentity: {
      firstName: toNullableString(values.firstName),
      middleName: toNullableString(values.middleInitial),
      lastName: toNullableString(values.lastName),
      preferredName: toNullableString(values.formerLastName),
      dateOfBirth: toNullableDate(values.dateOfBirth),
      taxIdRaw:
        values.taxId.trim() && !values.taxId.includes('*')
          ? values.taxId.replace(/\D/g, '') || null
          : null,
      individualNpi: toNullableString(values.npi),
      isMedicareProvider: values.medicareProvider,
      medicareNumber: toNullableString(values.medicareNumber),
      caqhId: null,
      primaryEmail: toNullableString(values.email),
      phoneNumber: null,
    },
    officeAddress: {
      street1: toNullableString(values.officeAddress.street1),
      street2: toNullableString(values.officeAddress.street2),
      city: toNullableString(values.officeAddress.city),
      state: toNullableString(values.officeAddress.state),
      zipCode: toNullableString(values.officeAddress.zipcode),
      county: toNullableString(values.officeAddress.county),
    },
    homeAddress: {
      street1: toNullableString(effectiveHome.street1),
      street2: toNullableString(effectiveHome.street2),
      city: toNullableString(effectiveHome.city),
      state: toNullableString(effectiveHome.state),
      zipCode: toNullableString(effectiveHome.zipcode),
      county: toNullableString(effectiveHome.county),
    },
    sameAsOfficeAddress: values.sameAsOfficeAddress,
    educationRecords: values.hasEducationRecords
      ? values.educationRecords.map((item) => ({
          degree: toNullableString(item.degree),
          collegeName: toNullableString(item.institutionName),
          collegeAddress: toNullableString(item.institutionAddress),
          graduationDate: toNullableDate(item.graduationDate),
        }))
      : [],
    postGraduateMedicalTrainingRecords: values.hasPostGradTraining
      ? values.trainingRecords.map((item) => ({
          programName: toNullableString(item.hospitalAddress),
          institutionName: toNullableString(item.hospitalName),
          trainingType: toNullableString(item.trainingType),
          specialty: toNullableString(item.specialty),
          startDate: toNullableDate(item.startDate),
          endDate: toNullableDate(item.endDate),
        }))
      : [],
    hospitalAffiliations: values.hasHospitalAffiliations
      ? values.hospitalAffiliations.map((item) => ({
          hospitalName: toNullableString(item.hospitalName),
          hospitalAddress: toNullableString(item.hospitalAddress),
          category: toNullableString(item.membershipCategory),
          startDate: toNullableDate(item.startDate),
          endDate: item.isCurrent ? null : toNullableDate(item.endDate),
          isCurrentAffiliation: item.isCurrent,
        }))
      : [],
    licensesAndCertifications: values.licenses.map((item) => {
      const computedStatus = computeLicenseStatusFromExpiration(
        item.expirationDate,
      );
      return {
        licenseCertificationType: toBackendLicenseTypeCode(item.branchType),
        laraLicenseType: toNullableString(item.laraLicenseType),
        otherLicenseType: toNullableString(item.otherLaraLicenseType),
        boardCertification: toNullableString(item.boardCertification),
        otherBoardCertification: toNullableString(item.otherBoardCertification),
        nursingCertification: toNullableString(item.nursingCertification),
        licenseNumber: null,
        issueDate: null,
        expirationDate: toNullableDate(item.expirationDate),
        issuingState: 'MI',
        status: computedStatus,
        documentRef: toDocRef(
          item.pdfDocument,
          item.expirationDate,
          computedStatus,
        ),
      };
    }),
    professionalBackground: {
      specialties: values.specialties,
      otherSpecialty: toNullableString(values.otherSpecialty),
      languagesSpoken: values.languagesSpoken,
      culturalCompetencyTrained: toYesNoTitle(
        values.culturalCompetencyTrained,
      ),
      culturalCompetencyDetails: toNullableString(
        values.culturalCompetencyDetails,
      ),
      certificateOfLiability: values.certificateOfLiabilityChecked,
      certificateOfLiabilityExpirationDate: toNullableDate(
        values.coiExpirationDate,
      ),
      certificateOfLiabilityDocumentRef: toDocRef(
        values.coiPdf,
        values.coiExpirationDate,
        LICENSE_STATUS_OPTION.ACTIVE,
      ),
      currentMalpracticeInsuranceCoverage: toYesNoTitle(
        values.currentMalpracticeCoverage,
      ),
      malpracticeExpirationDate: toNullableDate(
        values.malpracticeExpirationDate,
      ),
      malpracticeDocumentRef: toDocRef(
        values.malpracticePdf,
        values.malpracticeExpirationDate,
        values.malpracticeStatus,
      ),
      malpracticeExplanation: toNullableString(values.malpracticeNoExplanation),
      malpracticeCarrier: null,
      malpracticePolicyNumber: null,
      malpracticeCoverageAmount: null,
    },
    workHistory: {
      fiveYearWorkHistory: values.fiveYearWorkHistoryConfirmed,
      fiveYearWorkHistoryDocumentRef: toDocRef(values.resumePdf),
      sixMonthEmploymentGap: toYesNoTitle(values.hasSixMonthGap),
      gapStartDate: toNullableDate(values.gapStartDate),
      gapEndDate: toNullableDate(values.gapEndDate),
      gapActivity: toNullableString(values.gapActivity),
      gapReason: toNullableString(values.gapReason),
    },
    disclosuresAndAttestations: {
      canPerformEssentialDuties: toYesNoTitle(
        values.canPerformEssentialDuties,
      ),
      canPerformEssentialDutiesReason: toNullableString(
        values.essentialDutiesExplanation,
      ),
      lackOfPresentIllegalDrugUse: toYesNoTitle(values.lackIllegalDrugUse),
      lackOfPresentIllegalDrugUseExplanation: toNullableString(
        values.illegalDrugUseExplanation,
      ),
      historyOfLossOfLicense: toYesNoTitle(values.lossOfLicenseHistory),
      historyOfLossOfLicenseExplanation: toNullableString(
        values.lossOfLicenseExplanation,
      ),
      historyOfFelonyConvictions: toYesNoTitle(values.felonyConvictionsHistory),
      historyOfFelonyConvictionsExplanation: toNullableString(
        values.felonyConvictionsExplanation,
      ),
      historyOfLossOrLimitationsOfPrivileges: toYesNoTitle(
        values.disciplinaryActionHistory,
      ),
      historyOfLossOrLimitationsOfPrivilegesExplanation: toNullableString(
        values.disciplinaryActionExplanation,
      ),
      appealNoticeAcknowledged: values.appealNoticeAcknowledged,
      credentialingAcknowledgement: values.appealNoticeAcknowledged,
      attestationSignature: toNullableString(values.applicantESignature),
      attestationSignedAtUtc: values.applicantESignature.trim()
        ? `${values.eSignatureDateIso || getTodayIsoLocal()}T00:00:00Z`
        : null,
    },
    psvDetails: mapFormValuesToBackendPractitionerPsv(values),
  };
}

export interface MappedServerValidationIssue {
  fieldPath?: FieldPath<PractitionerWizardFormValues>;
  step: number;
  message: string;
}

export function mapPractitionerServerValidationErrors(
  errors?: Record<string, string[]>,
): MappedServerValidationIssue[] {
  if (!errors) {
    return [];
  }

  const issues: MappedServerValidationIssue[] = [];

  for (const [rawKey, messages] of Object.entries(errors)) {
    const cleanKey = rawKey.replace(/^ProfileDocument\./i, '');
    const normalizedLower = cleanKey.toLowerCase();

    let step = 6;
    let fieldPath: FieldPath<PractitionerWizardFormValues> | undefined;

    if (normalizedLower.startsWith('practitioneridentity.')) {
      step = 1;
      if (normalizedLower.includes('firstname')) fieldPath = 'firstName';
      else if (normalizedLower.includes('lastname')) fieldPath = 'lastName';
      else if (normalizedLower.includes('dateofbirth')) fieldPath = 'dateOfBirth';
      else if (normalizedLower.includes('primaryemail')) fieldPath = 'email';
      else if (normalizedLower.includes('taxid')) fieldPath = 'taxId';
      else if (normalizedLower.includes('individualnpi')) fieldPath = 'npi';
      else if (normalizedLower.includes('medicarenumber')) fieldPath = 'medicareNumber';
    } else if (normalizedLower.startsWith('officeaddress.')) {
      step = 1;
      if (normalizedLower.includes('street1')) fieldPath = 'officeAddress.street1';
      else if (normalizedLower.includes('city')) fieldPath = 'officeAddress.city';
      else if (normalizedLower.includes('state')) fieldPath = 'officeAddress.state';
      else if (normalizedLower.includes('zipcode')) fieldPath = 'officeAddress.zipcode';
      else if (normalizedLower.includes('county')) fieldPath = 'officeAddress.county';
    } else if (normalizedLower.startsWith('homeaddress.')) {
      step = 1;
      if (normalizedLower.includes('street1')) fieldPath = 'homeAddress.street1';
      else if (normalizedLower.includes('city')) fieldPath = 'homeAddress.city';
      else if (normalizedLower.includes('state')) fieldPath = 'homeAddress.state';
      else if (normalizedLower.includes('zipcode')) fieldPath = 'homeAddress.zipcode';
      else if (normalizedLower.includes('county')) fieldPath = 'homeAddress.county';
    } else if (
      normalizedLower.startsWith('educationrecords') ||
      normalizedLower.startsWith('postgraduatemedicaltrainingrecords') ||
      normalizedLower.startsWith('hospitalaffiliations')
    ) {
      step = 2;
    } else if (
      normalizedLower.startsWith('licensesandcertifications') ||
      normalizedLower.startsWith('professionalbackground')
    ) {
      step = 3;
      if (normalizedLower.includes('otherspecialty')) fieldPath = 'otherSpecialty';
      else if (normalizedLower.includes('specialties')) fieldPath = 'specialties';
      else if (normalizedLower.includes('certificateofliabilityexpirationdate')) fieldPath = 'coiExpirationDate';
      else if (normalizedLower.includes('certificateofliabilitydocumentref')) fieldPath = 'coiPdf';
      else if (normalizedLower.includes('malpracticeexpirationdate')) fieldPath = 'malpracticeExpirationDate';
      else if (normalizedLower.includes('malpracticedocumentref')) fieldPath = 'malpracticePdf';
      else if (normalizedLower.includes('malpracticeexplanation')) fieldPath = 'malpracticeNoExplanation';
    } else if (
      normalizedLower.startsWith('workhistory') ||
      normalizedLower.startsWith('disclosuresandattestations')
    ) {
      step = 4;
      if (normalizedLower.includes('fiveyearworkhistorydocumentref')) fieldPath = 'resumePdf';
      else if (normalizedLower.includes('fiveyearworkhistory')) fieldPath = 'fiveYearWorkHistoryConfirmed';
      else if (normalizedLower.includes('gapstartdate')) fieldPath = 'gapStartDate';
      else if (normalizedLower.includes('gapenddate')) fieldPath = 'gapEndDate';
      else if (normalizedLower.includes('gapactivity')) fieldPath = 'gapActivity';
      else if (normalizedLower.includes('gapreason')) fieldPath = 'gapReason';
      else if (normalizedLower.includes('canperformessentialdutiesreason')) fieldPath = 'essentialDutiesExplanation';
      else if (normalizedLower.includes('lackofpresentillegaldruguseexplanation')) fieldPath = 'illegalDrugUseExplanation';
      else if (normalizedLower.includes('historyoflossoflicenseexplanation')) fieldPath = 'lossOfLicenseExplanation';
      else if (normalizedLower.includes('historyoffelonyconvictionsexplanation')) fieldPath = 'felonyConvictionsExplanation';
      else if (normalizedLower.includes('historyoflossorlimitationsofprivilegesexplanation')) fieldPath = 'disciplinaryActionExplanation';
      else if (normalizedLower.includes('appealnoticeacknowledged')) fieldPath = 'appealNoticeAcknowledged';
      else if (normalizedLower.includes('attestationsignature')) fieldPath = 'applicantESignature';
    } else if (normalizedLower.startsWith('psvdetails')) {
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
