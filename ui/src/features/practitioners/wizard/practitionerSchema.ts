import { z } from 'zod';
import type { PractitionerProfileRecord } from '../../../data/profileModels';
import {
  PROFILE_STATUS,
  PSV_STATUS,
  SYNC_STATUS,
} from '../../../types/constants';
import { isValidCountyName } from '../../../constants/credentialingConstants';
import { getTodayIsoLocal } from '../../../utils/dateFormat';

export const LICENSE_BRANCH_TYPE = {
  LICENSE: 'license',
  CERTIFICATION: 'certification',
  NURSING: 'nursing',
} as const;

export type LicenseBranchType =
  (typeof LICENSE_BRANCH_TYPE)[keyof typeof LICENSE_BRANCH_TYPE];

export const YES_NO_CHOICE = {
  YES: 'yes',
  NO: 'no',
} as const;

export type YesNoChoice = (typeof YES_NO_CHOICE)[keyof typeof YES_NO_CHOICE];

export const LICENSE_STATUS_OPTION = {
  ACTIVE: 'Active',
  EXPIRED: 'Expired',
} as const;

export type LicenseStatusOption =
  (typeof LICENSE_STATUS_OPTION)[keyof typeof LICENSE_STATUS_OPTION];

export function computeLicenseStatusFromExpiration(
  expirationDate: string,
): LicenseStatusOption {
  const trimmed = expirationDate.trim().slice(0, 10);
  if (!trimmed) {
    return LICENSE_STATUS_OPTION.ACTIVE;
  }
  const todayIso = getTodayIsoLocal();
  return trimmed >= todayIso
    ? LICENSE_STATUS_OPTION.ACTIVE
    : LICENSE_STATUS_OPTION.EXPIRED;
}

export const PSV_STATUS_DROPDOWN = {
  IN_PROGRESS: 'In-Progress',
  COMPLETE: 'Complete',
  EXPIRED_LICENSURE: 'Expired Licensure/Certification',
  EXPIRED: 'Expired',
} as const;

export type PsvStatusDropdown =
  (typeof PSV_STATUS_DROPDOWN)[keyof typeof PSV_STATUS_DROPDOWN];

export const attachedPdfSchema = z
  .object({
    fileName: z.string(),
    fileSizeBytes: z.number(),
    previewUrl: z.string().optional(),
    documentId: z.string().optional(),
  })
  .nullable();

const addressSchema = z.object({
  street1: z.string(),
  street2: z.string(),
  city: z.string(),
  state: z.string(),
  zipcode: z.string(),
  county: z.string(),
});

const educationRecordSchema = z.object({
  degree: z.string(),
  graduationDate: z.string(),
  institutionName: z.string(),
  institutionAddress: z.string(),
});

const trainingRecordSchema = z.object({
  trainingType: z.string(),
  specialty: z.string(),
  hospitalName: z.string(),
  hospitalAddress: z.string(),
  startDate: z.string(),
  endDate: z.string(),
});

const affiliationRecordSchema = z.object({
  hospitalName: z.string(),
  hospitalAddress: z.string(),
  membershipCategory: z.string(),
  isCurrent: z.boolean(),
  startDate: z.string(),
  endDate: z.string(),
});

const licenseRecordSchema = z.object({
  branchType: z.enum([
    LICENSE_BRANCH_TYPE.LICENSE,
    LICENSE_BRANCH_TYPE.CERTIFICATION,
    LICENSE_BRANCH_TYPE.NURSING,
  ]),
  laraLicenseType: z.string(),
  otherLaraLicenseType: z.string(),
  boardCertification: z.string(),
  otherBoardCertification: z.string(),
  nursingCertification: z.string(),
  expirationDate: z.string(),
  status: z.enum([LICENSE_STATUS_OPTION.ACTIVE, LICENSE_STATUS_OPTION.EXPIRED]),
  pdfDocument: attachedPdfSchema,
});

const psvCheckSlotSchema = z.object({
  checked: z.boolean(),
  pdfDocument: attachedPdfSchema,
});

export const practitionerDraftSchema = z.object({
  recordId: z.string(),
  profileStatus: z.enum([
    PROFILE_STATUS.DRAFT,
    PROFILE_STATUS.IN_REVIEW,
    PROFILE_STATUS.COMPLETED,
    PROFILE_STATUS.PUBLISHED,
    PROFILE_STATUS.AMENDMENT_DRAFT,
    PROFILE_STATUS.READY_TO_SYNC,
    PROFILE_STATUS.SYNC_FAILED,
  ]),
  psvRecordStatus: z.enum([
    PSV_STATUS.NOT_STARTED,
    PSV_STATUS.IN_PROGRESS,
    PSV_STATUS.COMPLETE,
    PSV_STATUS.EXPIRED_LICENSURE,
    PSV_STATUS.EXPIRED,
  ]),
  syncStatus: z.enum([
    SYNC_STATUS.NOT_SYNCED,
    SYNC_STATUS.SYNCED,
    SYNC_STATUS.FAILED,
    SYNC_STATUS.EDIT_LOCKED,
  ]),

  // Step 1: Identity & Addresses
  submissionDate: z.string(),
  salesforceProfileId: z.string(),
  salesforceRecordTypeId: z.string(),
  firstName: z.string(),
  middleInitial: z.string(),
  lastName: z.string(),
  formerLastName: z.string(),
  dateOfBirth: z.string(),
  taxId: z.string(),
  savedMaskedTaxId: z.string(),
  npi: z.string(),
  medicareProvider: z.boolean(),
  medicareNumber: z.string(),
  officeAddress: addressSchema,
  sameAsOfficeAddress: z.boolean(),
  homeAddress: addressSchema,

  // Step 2: Education & Training
  hasEducationRecords: z.boolean(),
  educationRecords: z.array(educationRecordSchema),
  hasPostGradTraining: z.boolean(),
  trainingRecords: z.array(trainingRecordSchema),
  hasHospitalAffiliations: z.boolean(),
  hospitalAffiliations: z.array(affiliationRecordSchema),

  // Step 3: Licenses & Background
  licenses: z.array(licenseRecordSchema),
  specialties: z.array(z.string()),
  otherSpecialty: z.string(),
  languagesSpoken: z.array(z.string()),
  culturalCompetencyTrained: z.enum([YES_NO_CHOICE.YES, YES_NO_CHOICE.NO]),
  culturalCompetencyDetails: z.string(),
  certificateOfLiabilityChecked: z.boolean(),
  coiExpirationDate: z.string(),
  coiPdf: attachedPdfSchema,
  currentMalpracticeCoverage: z.enum([YES_NO_CHOICE.YES, YES_NO_CHOICE.NO]),
  malpracticePdf: attachedPdfSchema,
  malpracticeExpirationDate: z.string(),
  malpracticeStatus: z.enum([
    LICENSE_STATUS_OPTION.ACTIVE,
    LICENSE_STATUS_OPTION.EXPIRED,
  ]),
  malpracticeNoExplanation: z.string(),

  // Step 4: Work History & Attestations
  fiveYearWorkHistoryConfirmed: z.boolean(),
  resumePdf: attachedPdfSchema,
  hasSixMonthGap: z.enum([YES_NO_CHOICE.YES, YES_NO_CHOICE.NO]),
  gapStartDate: z.string(),
  gapEndDate: z.string(),
  gapActivity: z.string(),
  gapReason: z.string(),
  canPerformEssentialDuties: z.enum([YES_NO_CHOICE.YES, YES_NO_CHOICE.NO]),
  essentialDutiesExplanation: z.string(),
  lackIllegalDrugUse: z.enum([YES_NO_CHOICE.YES, YES_NO_CHOICE.NO]),
  illegalDrugUseExplanation: z.string(),
  lossOfLicenseHistory: z.enum([YES_NO_CHOICE.YES, YES_NO_CHOICE.NO]),
  lossOfLicenseExplanation: z.string(),
  felonyConvictionsHistory: z.enum([YES_NO_CHOICE.YES, YES_NO_CHOICE.NO]),
  felonyConvictionsExplanation: z.string(),
  disciplinaryActionHistory: z.enum([YES_NO_CHOICE.YES, YES_NO_CHOICE.NO]),
  disciplinaryActionExplanation: z.string(),
  appealNoticeAcknowledged: z.boolean(),
  applicantESignature: z.string(),
  eSignatureDateIso: z.string(),

  // Step 5: Primary Source Verification (PSV)
  psvId: z.string(),
  psvType: z.string(),
  psvExpirationDate: z.string(),
  psv180DaysPassed: z.boolean(),
  psvSubscriptionDeadline: z.string(),
  psvDaysUntilDeadline: z.number(),
  psvStatusField: z.enum([
    PSV_STATUS_DROPDOWN.IN_PROGRESS,
    PSV_STATUS_DROPDOWN.COMPLETE,
    PSV_STATUS_DROPDOWN.EXPIRED_LICENSURE,
    PSV_STATUS_DROPDOWN.EXPIRED,
  ]),
  psvCreationDate: z.string(),
  psvCompletionDate: z.string(),
  primarySourceVerifier: z.string(),
  psvOwner: z.string(),
  verifierAccreditingOrg: z.string(),
  otherAccreditingOrgDetails: z.string(),
  ichatBackgroundCheck: psvCheckSlotSchema,
  workforceBackgroundCheck: psvCheckSlotSchema,
  medicareBaseEnrollment: z.boolean(),
  medicareOptOut: z.boolean(),
  laraLicenseVerified: psvCheckSlotSchema,
  psvLaraLicenseType: z.string(),
  officialTranscriptVerified: psvCheckSlotSchema,
  degreeVerification: psvCheckSlotSchema,
  ecfmgVerification: psvCheckSlotSchema,
  amaVerification: psvCheckSlotSchema,
  aoaVerification: psvCheckSlotSchema,
  mcbapVerification: psvCheckSlotSchema,
  mdhhsSanctionedCheck: psvCheckSlotSchema,
  oigCheck: psvCheckSlotSchema,
  samGovCheck: psvCheckSlotSchema,
  miPsorCheck: psvCheckSlotSchema,
  nationalPsorCheck: psvCheckSlotSchema,
});

export type PractitionerWizardFormValues = z.infer<
  typeof practitionerDraftSchema
>;

export type AddressFormValues = z.infer<typeof addressSchema>;
export type EducationRecordFormValues = z.infer<typeof educationRecordSchema>;
export type TrainingRecordFormValues = z.infer<typeof trainingRecordSchema>;
export type AffiliationRecordFormValues = z.infer<typeof affiliationRecordSchema>;
export type LicenseRecordFormValues = z.infer<typeof licenseRecordSchema>;
export type PsvCheckSlotValues = z.infer<typeof psvCheckSlotSchema>;

function addRequiredIssue(
  context: z.RefinementCtx,
  path: Array<string | number>,
  message: string,
): void {
  context.addIssue({
    code: 'custom',
    path,
    message,
  });
}

export const practitionerPublishSchema = practitionerDraftSchema.superRefine(
  (values, context) => {
    // Step 1 strict validations
    if (!values.submissionDate.trim()) {
      addRequiredIssue(context, ['submissionDate'], 'Submission Date is required.');
    }
    if (!values.firstName.trim()) {
      addRequiredIssue(context, ['firstName'], 'First Name is required.');
    }
    if (values.middleInitial.trim().length > 1) {
      addRequiredIssue(
        context,
        ['middleInitial'],
        'Middle Initial must be a single character.',
      );
    }
    if (!values.lastName.trim()) {
      addRequiredIssue(context, ['lastName'], 'Last Name is required.');
    }
    if (!values.dateOfBirth.trim()) {
      addRequiredIssue(context, ['dateOfBirth'], 'Date of Birth is required.');
    }
    const cleanTaxId = values.taxId.replace(/\D/g, '');
    const hasSavedMaskedTaxId = Boolean(values.savedMaskedTaxId.trim());
    if (cleanTaxId.length === 0) {
      if (!hasSavedMaskedTaxId) {
        addRequiredIssue(
          context,
          ['taxId'],
          'Tax ID # must be exactly 9 digits (SSN or EIN).',
        );
      }
    } else if (cleanTaxId.length !== 9) {
      addRequiredIssue(
        context,
        ['taxId'],
        'Tax ID # must be exactly 9 digits (SSN or EIN).',
      );
    }
    const cleanNpi = values.npi.replace(/\D/g, '');
    if (cleanNpi.length !== 10) {
      addRequiredIssue(
        context,
        ['npi'],
        'Individual Practitioner NPI # must be exactly 10 digits.',
      );
    }
    if (values.medicareProvider && !values.medicareNumber.trim()) {
      addRequiredIssue(
        context,
        ['medicareNumber'],
        'Medicare Number is required when enrolled as a Medicare Provider.',
      );
    }
    if (!values.officeAddress.street1.trim()) {
      addRequiredIssue(
        context,
        ['officeAddress', 'street1'],
        'Office street address is required.',
      );
    }
    if (!values.officeAddress.city.trim()) {
      addRequiredIssue(context, ['officeAddress', 'city'], 'Office city is required.');
    }
    if (!values.officeAddress.state.trim()) {
      addRequiredIssue(context, ['officeAddress', 'state'], 'Office state is required.');
    }
    if (!values.officeAddress.zipcode.trim()) {
      addRequiredIssue(
        context,
        ['officeAddress', 'zipcode'],
        'Office zipcode is required.',
      );
    }
    if (!values.officeAddress.county.trim()) {
      addRequiredIssue(
        context,
        ['officeAddress', 'county'],
        'Office county is required.',
      );
    } else if (!isValidCountyName(values.officeAddress.county)) {
      addRequiredIssue(
        context,
        ['officeAddress', 'county'],
        "Office County must be a valid county name (entries like 'USA' are rejected).",
      );
    }
    if (!values.sameAsOfficeAddress) {
      if (!values.homeAddress.street1.trim()) {
        addRequiredIssue(
          context,
          ['homeAddress', 'street1'],
          'Home street address is required.',
        );
      }
      if (!values.homeAddress.city.trim()) {
        addRequiredIssue(context, ['homeAddress', 'city'], 'Home city is required.');
      }
      if (!values.homeAddress.state.trim()) {
        addRequiredIssue(context, ['homeAddress', 'state'], 'Home state is required.');
      }
      if (!values.homeAddress.zipcode.trim()) {
        addRequiredIssue(
          context,
          ['homeAddress', 'zipcode'],
          'Home zipcode is required.',
        );
      }
      if (!values.homeAddress.county.trim()) {
        addRequiredIssue(
          context,
          ['homeAddress', 'county'],
          'Home county is required.',
        );
      } else if (!isValidCountyName(values.homeAddress.county)) {
        addRequiredIssue(
          context,
          ['homeAddress', 'county'],
          'Home County must be a valid county name.',
        );
      }
    }

    // Step 2 strict validations
    if (values.hasEducationRecords) {
      values.educationRecords.forEach((educationItem, itemIndex) => {
        if (!educationItem.degree.trim()) {
          addRequiredIssue(
            context,
            ['educationRecords', itemIndex, 'degree'],
            'Degree is required.',
          );
        }
        if (!educationItem.graduationDate.trim()) {
          addRequiredIssue(
            context,
            ['educationRecords', itemIndex, 'graduationDate'],
            'Graduation Date is required.',
          );
        }
        if (!educationItem.institutionName.trim()) {
          addRequiredIssue(
            context,
            ['educationRecords', itemIndex, 'institutionName'],
            'Institution Name is required.',
          );
        }
        if (!educationItem.institutionAddress.trim()) {
          addRequiredIssue(
            context,
            ['educationRecords', itemIndex, 'institutionAddress'],
            'Institution Address is required.',
          );
        }
      });
    }

    if (values.hasPostGradTraining) {
      values.trainingRecords.forEach((trainingItem, itemIndex) => {
        if (!trainingItem.trainingType.trim()) {
          addRequiredIssue(
            context,
            ['trainingRecords', itemIndex, 'trainingType'],
            'Training Type is required.',
          );
        }
        if (!trainingItem.specialty.trim()) {
          addRequiredIssue(
            context,
            ['trainingRecords', itemIndex, 'specialty'],
            'Specialty is required.',
          );
        }
        if (!trainingItem.hospitalName.trim()) {
          addRequiredIssue(
            context,
            ['trainingRecords', itemIndex, 'hospitalName'],
            'Training Facility Name is required.',
          );
        }
        if (!trainingItem.hospitalAddress.trim()) {
          addRequiredIssue(
            context,
            ['trainingRecords', itemIndex, 'hospitalAddress'],
            'Training Facility Address is required.',
          );
        }
        if (!trainingItem.startDate.trim()) {
          addRequiredIssue(
            context,
            ['trainingRecords', itemIndex, 'startDate'],
            'Training Start Date is required.',
          );
        }
        if (!trainingItem.endDate.trim()) {
          addRequiredIssue(
            context,
            ['trainingRecords', itemIndex, 'endDate'],
            'Training End Date is required.',
          );
        }
      });
    }

    if (values.hasHospitalAffiliations) {
      values.hospitalAffiliations.forEach((affiliationItem, itemIndex) => {
        if (!affiliationItem.hospitalName.trim()) {
          addRequiredIssue(
            context,
            ['hospitalAffiliations', itemIndex, 'hospitalName'],
            'Facility Affiliation Name is required.',
          );
        }
        if (!affiliationItem.hospitalAddress.trim()) {
          addRequiredIssue(
            context,
            ['hospitalAffiliations', itemIndex, 'hospitalAddress'],
            'Facility Affiliation Address is required.',
          );
        }
        if (!affiliationItem.membershipCategory.trim()) {
          addRequiredIssue(
            context,
            ['hospitalAffiliations', itemIndex, 'membershipCategory'],
            'Category of Membership is required.',
          );
        }
        if (!affiliationItem.startDate.trim()) {
          addRequiredIssue(
            context,
            ['hospitalAffiliations', itemIndex, 'startDate'],
            'Start Date of Affiliation is required.',
          );
        }
        if (!affiliationItem.isCurrent && !affiliationItem.endDate.trim()) {
          addRequiredIssue(
            context,
            ['hospitalAffiliations', itemIndex, 'endDate'],
            'End Date is required when affiliation is not current.',
          );
        }
      });
    }

    // Step 3 strict validations
    if (values.licenses.length === 0) {
      addRequiredIssue(
        context,
        ['licenses'],
        'At least one license or certification is required.',
      );
    }

    values.licenses.forEach((licenseItem, itemIndex) => {
      if (licenseItem.branchType === LICENSE_BRANCH_TYPE.LICENSE) {
        if (!licenseItem.laraLicenseType.trim()) {
          addRequiredIssue(
            context,
            ['licenses', itemIndex, 'laraLicenseType'],
            'Select a LARA License Type.',
          );
        }
        if (
          licenseItem.laraLicenseType === 'Other' &&
          !licenseItem.otherLaraLicenseType.trim()
        ) {
          addRequiredIssue(
            context,
            ['licenses', itemIndex, 'otherLaraLicenseType'],
            'Specify Other License Type.',
          );
        }
      } else if (licenseItem.branchType === LICENSE_BRANCH_TYPE.CERTIFICATION) {
        if (!licenseItem.boardCertification.trim()) {
          addRequiredIssue(
            context,
            ['licenses', itemIndex, 'boardCertification'],
            'Select a Board Certification.',
          );
        }
        if (
          licenseItem.boardCertification === 'Other' &&
          !licenseItem.otherBoardCertification.trim()
        ) {
          addRequiredIssue(
            context,
            ['licenses', itemIndex, 'otherBoardCertification'],
            'Specify Other Board Certification.',
          );
        }
      } else if (
        licenseItem.branchType === LICENSE_BRANCH_TYPE.NURSING &&
        !licenseItem.nursingCertification.trim()
      ) {
        addRequiredIssue(
          context,
          ['licenses', itemIndex, 'nursingCertification'],
          'Select a Nursing Certification.',
        );
      }

      if (!licenseItem.expirationDate.trim()) {
        addRequiredIssue(
          context,
          ['licenses', itemIndex, 'expirationDate'],
          'Expiration Date is required.',
        );
      }
      if (!licenseItem.pdfDocument) {
        addRequiredIssue(
          context,
          ['licenses', itemIndex, 'pdfDocument'],
          'Attach the License / Certificate PDF.',
        );
      }
    });

    if (values.specialties.length === 0) {
      addRequiredIssue(
        context,
        ['specialties'],
        'Select at least one behavioral health specialty.',
      );
    }
    if (values.specialties.includes('Other') && !values.otherSpecialty.trim()) {
      addRequiredIssue(
        context,
        ['otherSpecialty'],
        'Specify Other Specialty details.',
      );
    }
    if (values.languagesSpoken.length === 0) {
      addRequiredIssue(
        context,
        ['languagesSpoken'],
        'Select at least one spoken language.',
      );
    }
    if (
      values.culturalCompetencyTrained === YES_NO_CHOICE.YES &&
      !values.culturalCompetencyDetails.trim()
    ) {
      addRequiredIssue(
        context,
        ['culturalCompetencyDetails'],
        'Provide cultural competency training details.',
      );
    }
    if (values.certificateOfLiabilityChecked) {
      if (!values.coiExpirationDate.trim()) {
        addRequiredIssue(
          context,
          ['coiExpirationDate'],
          'Certificate of Liability Expiration Date is required.',
        );
      }
      if (!values.coiPdf) {
        addRequiredIssue(
          context,
          ['coiPdf'],
          'Certificate of Liability PDF is required.',
        );
      }
    } else {
      addRequiredIssue(
        context,
        ['certificateOfLiabilityChecked'],
        'Certificate of Liability ($1M per occurrence) is required.',
      );
    }

    if (values.currentMalpracticeCoverage === YES_NO_CHOICE.YES) {
      if (!values.malpracticePdf) {
        addRequiredIssue(
          context,
          ['malpracticePdf'],
          'Malpractice Insurance Coverage PDF is required.',
        );
      }
      if (!values.malpracticeExpirationDate.trim()) {
        addRequiredIssue(
          context,
          ['malpracticeExpirationDate'],
          'Malpractice Expiration Date is required.',
        );
      }
    } else if (!values.malpracticeNoExplanation.trim()) {
      addRequiredIssue(
        context,
        ['malpracticeNoExplanation'],
        'Explanation is required when malpractice coverage is No.',
      );
    }

    // Step 4 strict validations
    if (!values.fiveYearWorkHistoryConfirmed) {
      addRequiredIssue(
        context,
        ['fiveYearWorkHistoryConfirmed'],
        'Confirm Five-Year Work History.',
      );
    }
    if (!values.resumePdf) {
      addRequiredIssue(
        context,
        ['resumePdf'],
        '5-Year Work History / Resume PDF is required.',
      );
    }
    if (values.hasSixMonthGap === YES_NO_CHOICE.YES) {
      if (!values.gapStartDate.trim()) {
        addRequiredIssue(context, ['gapStartDate'], 'Gap Start Date is required.');
      }
      if (!values.gapEndDate.trim()) {
        addRequiredIssue(context, ['gapEndDate'], 'Gap End Date is required.');
      }
      if (!values.gapActivity.trim()) {
        addRequiredIssue(context, ['gapActivity'], 'Activity During Gap is required.');
      }
      if (!values.gapReason.trim()) {
        addRequiredIssue(context, ['gapReason'], 'Reason for Gap is required.');
      }
    }
    if (
      values.canPerformEssentialDuties === YES_NO_CHOICE.NO &&
      !values.essentialDutiesExplanation.trim()
    ) {
      addRequiredIssue(
        context,
        ['essentialDutiesExplanation'],
        'Explanation is required when answering No to essential duties.',
      );
    }
    if (
      values.lackIllegalDrugUse === YES_NO_CHOICE.NO &&
      !values.illegalDrugUseExplanation.trim()
    ) {
      addRequiredIssue(
        context,
        ['illegalDrugUseExplanation'],
        'Explanation is required when answering No to lack of illegal drug use.',
      );
    }
    if (
      values.lossOfLicenseHistory === YES_NO_CHOICE.YES &&
      !values.lossOfLicenseExplanation.trim()
    ) {
      addRequiredIssue(
        context,
        ['lossOfLicenseExplanation'],
        'Explanation is required when answering Yes to loss of license.',
      );
    }
    if (
      values.felonyConvictionsHistory === YES_NO_CHOICE.YES &&
      !values.felonyConvictionsExplanation.trim()
    ) {
      addRequiredIssue(
        context,
        ['felonyConvictionsExplanation'],
        'Explanation is required when answering Yes to felony convictions.',
      );
    }
    if (
      values.disciplinaryActionHistory === YES_NO_CHOICE.YES &&
      !values.disciplinaryActionExplanation.trim()
    ) {
      addRequiredIssue(
        context,
        ['disciplinaryActionExplanation'],
        'Explanation is required when answering Yes to disciplinary actions.',
      );
    }
    if (!values.appealNoticeAcknowledged) {
      addRequiredIssue(
        context,
        ['appealNoticeAcknowledged'],
        '30-day appeal acknowledgement is required.',
      );
    }
    if (!values.applicantESignature.trim()) {
      addRequiredIssue(
        context,
        ['applicantESignature'],
        'Applicant e-Signature is required.',
      );
    }

    // Step 5 strict validations
    if (!values.verifierAccreditingOrg.trim()) {
      addRequiredIssue(
        context,
        ['verifierAccreditingOrg'],
        "Select the Verifier's Accrediting Organization.",
      );
    }
    if (
      values.verifierAccreditingOrg === 'Other' &&
      !values.otherAccreditingOrgDetails.trim()
    ) {
      addRequiredIssue(
        context,
        ['otherAccreditingOrgDetails'],
        'Specify Other Accrediting Organization details.',
      );
    }

    const hasValidIchat =
      values.ichatBackgroundCheck.checked &&
      values.ichatBackgroundCheck.pdfDocument !== null;
    const hasValidWorkforce =
      values.workforceBackgroundCheck.checked &&
      values.workforceBackgroundCheck.pdfDocument !== null;

    if (!hasValidIchat && !hasValidWorkforce) {
      addRequiredIssue(
        context,
        ['workforceBackgroundCheck', 'checked'],
        'At least 1 of 2 background checks (ICHAT or Workforce) must be verified with PDF.',
      );
    }

    const eduLaraChecks = [
      values.laraLicenseVerified.checked,
      values.officialTranscriptVerified.checked,
      values.degreeVerification.checked,
      values.ecfmgVerification.checked,
      values.amaVerification.checked,
      values.aoaVerification.checked,
    ];
    if (!eduLaraChecks.some(Boolean)) {
      addRequiredIssue(
        context,
        ['laraLicenseVerified', 'checked'],
        'At least 1 of 6 Education / LARA verification pathways is required.',
      );
    }
    if (values.laraLicenseVerified.checked) {
      if (!values.psvLaraLicenseType.trim()) {
        addRequiredIssue(
          context,
          ['psvLaraLicenseType'],
          'LARA License Type is required when LARA License Uploaded is checked.',
        );
      }
      if (!values.laraLicenseVerified.pdfDocument) {
        addRequiredIssue(
          context,
          ['laraLicenseVerified', 'pdfDocument'],
          'Attach LARA License PDF.',
        );
      }
    }

    const mandatoryChecks: Array<[keyof PractitionerWizardFormValues, PsvCheckSlotValues, string]> = [
      ['mdhhsSanctionedCheck', values.mdhhsSanctionedCheck, 'MDHHS Sanctioned Provider Check'],
      ['oigCheck', values.oigCheck, 'OIG Check'],
      ['samGovCheck', values.samGovCheck, 'SAM.gov Check'],
      ['miPsorCheck', values.miPsorCheck, 'MI Public Sex Offender Registry Check'],
      ['nationalPsorCheck', values.nationalPsorCheck, 'National Sex Offender Registry Check'],
    ];

    for (const [fieldKey, checkSlot, label] of mandatoryChecks) {
      if (!checkSlot.checked || !checkSlot.pdfDocument) {
        addRequiredIssue(
          context,
          [fieldKey, 'checked'],
          `${label} checkbox and PDF proof are mandatory.`,
        );
      }
    }
  },
);

export function createEmptyLicenseRecord(): LicenseRecordFormValues {
  return {
    branchType: LICENSE_BRANCH_TYPE.LICENSE,
    laraLicenseType: '',
    otherLaraLicenseType: '',
    boardCertification: '',
    otherBoardCertification: '',
    nursingCertification: '',
    expirationDate: '',
    status: LICENSE_STATUS_OPTION.ACTIVE,
    pdfDocument: null,
  };
}

export function createDefaultPractitionerValues(
  existingSummary?: PractitionerProfileRecord,
): PractitionerWizardFormValues {
  const todayIso = '2026-12-08';

  if (existingSummary) {
    const nameTokens = existingSummary.fullName
      .replace(/^Dr\.\s+/i, '')
      .replace(/,\s*(LMSW|MD|DO|PhD|LP|CAADC|BCBA|LPC|NP)$/i, '')
      .trim()
      .split(/\s+/);
    const firstName = nameTokens[0] ?? 'Practitioner';
    const lastName = nameTokens.slice(1).join(' ') || 'Provider';
    const isCompletedOrPublished =
      existingSummary.profileStatus === PROFILE_STATUS.PUBLISHED ||
      existingSummary.profileStatus === PROFILE_STATUS.COMPLETED;

    return {
      recordId: existingSummary.id,
      profileStatus: existingSummary.profileStatus,
      psvRecordStatus: existingSummary.psvStatus,
      syncStatus: existingSummary.syncStatus,
      submissionDate: '2026-12-07',
      salesforceProfileId: existingSummary.salesforceProfileId ?? '',
      salesforceRecordTypeId: '',
      firstName,
      middleInitial: 'M',
      lastName,
      formerLastName: '',
      dateOfBirth: '1984-05-19',
      taxId: existingSummary.taxIdClear.replace(/\D/g, ''),
      savedMaskedTaxId: '',
      npi: existingSummary.npi,
      medicareProvider: true,
      medicareNumber: '1094827561',
      officeAddress: {
        street1: '800 Woodward Ave, Ste 400',
        street2: '',
        city: 'Detroit',
        state: 'MI',
        zipcode: '48226',
        county: 'Wayne',
      },
      sameAsOfficeAddress: false,
      homeAddress: {
        street1: '1420 Parker St, Apt 3B',
        street2: '',
        city: 'Detroit',
        state: 'MI',
        zipcode: '48214',
        county: 'Wayne',
      },
      hasEducationRecords: true,
      educationRecords: [
        {
          degree: existingSummary.credentialTitle === 'MD' ? 'MD' : 'MSW',
          graduationDate: '2011-05-01',
          institutionName: 'Eastern Michigan University',
          institutionAddress: 'Ypsilanti, MI 48197',
        },
      ],
      hasPostGradTraining: true,
      trainingRecords: [
        {
          trainingType: 'Internship',
          specialty: 'Co-occurring (MH & SUD)',
          hospitalName: 'Henry Ford Behavioral Health',
          hospitalAddress: '1 Ford Pl, Detroit, MI 48202',
          startDate: '2011-07-01',
          endDate: '2012-06-30',
        },
      ],
      hasHospitalAffiliations: true,
      hospitalAffiliations: [
        {
          hospitalName: 'Detroit Receiving Medical Center',
          hospitalAddress: '4201 St Antoine St, Detroit, MI 48201',
          membershipCategory: 'Consulting Staff',
          isCurrent: false,
          startDate: '2014-09-01',
          endDate: '2019-08-31',
        },
        {
          hospitalName: 'Ascension St. John Medical Center',
          hospitalAddress: '22101 Moross Rd, Detroit, MI 48236',
          membershipCategory: 'Active Attending',
          isCurrent: true,
          startDate: '2020-02-15',
          endDate: '',
        },
      ],
      licenses: [
        {
          branchType: LICENSE_BRANCH_TYPE.LICENSE,
          laraLicenseType:
            existingSummary.specialty === 'Social Worker'
              ? 'Social Worker'
              : 'Medicine',
          otherLaraLicenseType: '',
          boardCertification: '',
          otherBoardCertification: '',
          nursingCertification: '',
          expirationDate: existingSummary.laraExpirationDate,
          status: LICENSE_STATUS_OPTION.ACTIVE,
          pdfDocument: {
            fileName: `LARA-${firstName}-License.pdf`,
            fileSizeBytes: 421888,
          },
        },
      ],
      specialties: [
        existingSummary.specialty === 'Child Psych'
          ? 'Child Psych'
          : 'Co-occuring (MH & SUD)',
      ],
      otherSpecialty: '',
      languagesSpoken: ['English', 'Spanish'],
      culturalCompetencyTrained: YES_NO_CHOICE.YES,
      culturalCompetencyDetails:
        'Completed MDHHS Cultural & Linguistic Competency 8-hour CEU module (2025) and annual Trauma-Informed Equity training.',
      certificateOfLiabilityChecked: true,
      coiExpirationDate: '2027-06-30',
      coiPdf: {
        fileName: 'COI-General-Prof-1M.pdf',
        fileSizeBytes: 530432,
      },
      currentMalpracticeCoverage: YES_NO_CHOICE.YES,
      malpracticePdf: {
        fileName: 'Malpractice-Policy-2026.pdf',
        fileSizeBytes: 655360,
      },
      malpracticeExpirationDate: '2027-06-30',
      malpracticeStatus: LICENSE_STATUS_OPTION.ACTIVE,
      malpracticeNoExplanation: '',
      fiveYearWorkHistoryConfirmed: true,
      resumePdf: {
        fileName: `${firstName}-${lastName}-Resume-5Yr.pdf`,
        fileSizeBytes: 497664,
      },
      hasSixMonthGap: YES_NO_CHOICE.NO,
      gapStartDate: '',
      gapEndDate: '',
      gapActivity: '',
      gapReason: '',
      canPerformEssentialDuties: YES_NO_CHOICE.YES,
      essentialDutiesExplanation: '',
      lackIllegalDrugUse: YES_NO_CHOICE.YES,
      illegalDrugUseExplanation: '',
      lossOfLicenseHistory: YES_NO_CHOICE.NO,
      lossOfLicenseExplanation: '',
      felonyConvictionsHistory: YES_NO_CHOICE.NO,
      felonyConvictionsExplanation: '',
      disciplinaryActionHistory: YES_NO_CHOICE.NO,
      disciplinaryActionExplanation: '',
      appealNoticeAcknowledged: isCompletedOrPublished,
      applicantESignature: isCompletedOrPublished ? `${firstName} ${lastName}` : '',
      eSignatureDateIso: isCompletedOrPublished ? '2026-12-06' : todayIso,
      psvId: 'PSV-004192',
      psvType: 'Cred',
      psvExpirationDate: '2028-12-08',
      psv180DaysPassed: false,
      psvSubscriptionDeadline: '2027-06-06',
      psvDaysUntilDeadline: 180,
      psvStatusField:
        existingSummary.psvStatus === PSV_STATUS.COMPLETE
          ? PSV_STATUS_DROPDOWN.COMPLETE
          : PSV_STATUS_DROPDOWN.IN_PROGRESS,
      psvCreationDate: '2026-12-01',
      psvCompletionDate:
        existingSummary.psvStatus === PSV_STATUS.COMPLETE ? todayIso : '',
      primarySourceVerifier: '',
      psvOwner: '',
      verifierAccreditingOrg: 'NCQA',
      otherAccreditingOrgDetails: '',
      ichatBackgroundCheck: { checked: false, pdfDocument: null },
      workforceBackgroundCheck: {
        checked: true,
        pdfDocument: {
          fileName: `Background-${firstName.toLowerCase()}.pdf`,
          fileSizeBytes: 350208,
        },
      },
      medicareBaseEnrollment: true,
      medicareOptOut: false,
      laraLicenseVerified: {
        checked: true,
        pdfDocument: {
          fileName: `LARA-${firstName}-License.pdf`,
          fileSizeBytes: 421888,
        },
      },
      psvLaraLicenseType:
        existingSummary.specialty === 'Social Worker'
          ? 'Social Worker'
          : 'Medicine',
      officialTranscriptVerified: { checked: false, pdfDocument: null },
      degreeVerification: { checked: false, pdfDocument: null },
      ecfmgVerification: { checked: false, pdfDocument: null },
      amaVerification: { checked: false, pdfDocument: null },
      aoaVerification: { checked: false, pdfDocument: null },
      mcbapVerification: { checked: false, pdfDocument: null },
      mdhhsSanctionedCheck: {
        checked: isCompletedOrPublished,
        pdfDocument: isCompletedOrPublished
          ? { fileName: 'MDHHS-Sanction-Check.pdf', fileSizeBytes: 184320 }
          : null,
      },
      oigCheck: {
        checked: isCompletedOrPublished,
        pdfDocument: isCompletedOrPublished
          ? { fileName: 'OIG-Check.pdf', fileSizeBytes: 163840 }
          : null,
      },
      samGovCheck: {
        checked: isCompletedOrPublished,
        pdfDocument: isCompletedOrPublished
          ? { fileName: `SAM-${firstName}.pdf`, fileSizeBytes: 174080 }
          : null,
      },
      miPsorCheck: {
        checked: isCompletedOrPublished,
        pdfDocument: isCompletedOrPublished
          ? { fileName: 'MI-PSOR.pdf', fileSizeBytes: 153600 }
          : null,
      },
      nationalPsorCheck: {
        checked: isCompletedOrPublished,
        pdfDocument: isCompletedOrPublished
          ? { fileName: 'NSOR.pdf', fileSizeBytes: 159744 }
          : null,
      },
    };
  }

  const generatedDraftId = `prac-draft-${Date.now()}`;

  return {
    recordId: generatedDraftId,
    profileStatus: PROFILE_STATUS.DRAFT,
    psvRecordStatus: PSV_STATUS.IN_PROGRESS,
    syncStatus: SYNC_STATUS.NOT_SYNCED,
    submissionDate: todayIso,
    salesforceProfileId: '',
    salesforceRecordTypeId: '',
    firstName: '',
    middleInitial: '',
    lastName: '',
    formerLastName: '',
    dateOfBirth: '',
    taxId: '',
    savedMaskedTaxId: '',
    npi: '',
    medicareProvider: false,
    medicareNumber: '',
    officeAddress: {
      street1: '',
      street2: '',
      city: '',
      state: 'MI',
      zipcode: '',
      county: '',
    },
    sameAsOfficeAddress: false,
    homeAddress: {
      street1: '',
      street2: '',
      city: '',
      state: 'MI',
      zipcode: '',
      county: '',
    },
    hasEducationRecords: true,
    educationRecords: [
      {
        degree: '',
        graduationDate: '',
        institutionName: '',
        institutionAddress: '',
      },
    ],
    hasPostGradTraining: false,
    trainingRecords: [],
    hasHospitalAffiliations: false,
    hospitalAffiliations: [],
    licenses: [createEmptyLicenseRecord()],
    specialties: [],
    otherSpecialty: '',
    languagesSpoken: ['English'],
    culturalCompetencyTrained: YES_NO_CHOICE.YES,
    culturalCompetencyDetails: '',
    certificateOfLiabilityChecked: false,
    coiExpirationDate: '',
    coiPdf: null,
    currentMalpracticeCoverage: YES_NO_CHOICE.YES,
    malpracticePdf: null,
    malpracticeExpirationDate: '',
    malpracticeStatus: LICENSE_STATUS_OPTION.ACTIVE,
    malpracticeNoExplanation: '',
    fiveYearWorkHistoryConfirmed: false,
    resumePdf: null,
    hasSixMonthGap: YES_NO_CHOICE.NO,
    gapStartDate: '',
    gapEndDate: '',
    gapActivity: '',
    gapReason: '',
    canPerformEssentialDuties: YES_NO_CHOICE.YES,
    essentialDutiesExplanation: '',
    lackIllegalDrugUse: YES_NO_CHOICE.YES,
    illegalDrugUseExplanation: '',
    lossOfLicenseHistory: YES_NO_CHOICE.NO,
    lossOfLicenseExplanation: '',
    felonyConvictionsHistory: YES_NO_CHOICE.NO,
    felonyConvictionsExplanation: '',
    disciplinaryActionHistory: YES_NO_CHOICE.NO,
    disciplinaryActionExplanation: '',
    appealNoticeAcknowledged: false,
    applicantESignature: '',
    eSignatureDateIso: todayIso,
    psvId: `PSV-${Math.floor(100000 + Math.random() * 899999)}`,
    psvType: 'Cred',
    psvExpirationDate: '2028-12-08',
    psv180DaysPassed: false,
    psvSubscriptionDeadline: '2027-06-06',
    psvDaysUntilDeadline: 180,
    psvStatusField: PSV_STATUS_DROPDOWN.IN_PROGRESS,
    psvCreationDate: todayIso,
    psvCompletionDate: '',
    primarySourceVerifier: '',
    psvOwner: '',
    verifierAccreditingOrg: '',
    otherAccreditingOrgDetails: '',
    ichatBackgroundCheck: { checked: false, pdfDocument: null },
    workforceBackgroundCheck: { checked: false, pdfDocument: null },
    medicareBaseEnrollment: false,
    medicareOptOut: false,
    laraLicenseVerified: { checked: false, pdfDocument: null },
    psvLaraLicenseType: '',
    officialTranscriptVerified: { checked: false, pdfDocument: null },
    degreeVerification: { checked: false, pdfDocument: null },
    ecfmgVerification: { checked: false, pdfDocument: null },
    amaVerification: { checked: false, pdfDocument: null },
    aoaVerification: { checked: false, pdfDocument: null },
    mcbapVerification: { checked: false, pdfDocument: null },
    mdhhsSanctionedCheck: { checked: false, pdfDocument: null },
    oigCheck: { checked: false, pdfDocument: null },
    samGovCheck: { checked: false, pdfDocument: null },
    miPsorCheck: { checked: false, pdfDocument: null },
    nationalPsorCheck: { checked: false, pdfDocument: null },
  };
}

export function computePractitionerStepCompletion(
  values: PractitionerWizardFormValues,
): { completedStepsCount: number; stepCompletionFlags: readonly boolean[] } {
  const step1Done = Boolean(
    values.firstName.trim() &&
      values.lastName.trim() &&
      values.npi.replace(/\D/g, '').length === 10 &&
      values.officeAddress.street1.trim(),
  );
  const step2Done =
    (!values.hasEducationRecords ||
      (values.educationRecords.length > 0 &&
        Boolean(values.educationRecords[0]?.institutionName.trim()))) &&
    (!values.hasHospitalAffiliations || values.hospitalAffiliations.length > 0);
  const step3Done = Boolean(
    values.licenses.length > 0 &&
      values.specialties.length > 0 &&
      values.certificateOfLiabilityChecked,
  );
  const step4Done = Boolean(
    values.fiveYearWorkHistoryConfirmed &&
      values.appealNoticeAcknowledged &&
      values.applicantESignature.trim(),
  );
  const step5Done = Boolean(
    (values.ichatBackgroundCheck.checked ||
      values.workforceBackgroundCheck.checked) &&
      values.mdhhsSanctionedCheck.checked &&
      values.oigCheck.checked &&
      values.samGovCheck.checked &&
      values.miPsorCheck.checked &&
      values.nationalPsorCheck.checked,
  );
  const step6Done =
    values.profileStatus === PROFILE_STATUS.COMPLETED ||
    values.profileStatus === PROFILE_STATUS.PUBLISHED;

  const flags = [
    step1Done,
    step2Done,
    step3Done,
    step4Done,
    step5Done,
    step6Done,
  ] as const;

  const completedStepsCount = Math.max(
    1,
    flags.filter(Boolean).length,
  );

  return { completedStepsCount, stepCompletionFlags: flags };
}

export function createEmptyPractitionerDraft(
  recordId?: string,
): PractitionerWizardFormValues {
  const defaults = createDefaultPractitionerValues();
  return recordId ? { ...defaults, recordId } : defaults;
}
