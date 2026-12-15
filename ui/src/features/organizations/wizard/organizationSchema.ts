import { z } from 'zod';
import {
  ACCREDITATION_BODY,
  EXPIRATION_RISK,
  type AccreditationBody,
  type OrganizationProfileRecord,
} from '../../../data/profileModels';
import {
  PROFILE_STATUS,
  PSV_STATUS,
  SYNC_STATUS,
} from '../../../types/constants';
import { isValidCountyName } from '../../../constants/credentialingConstants';
import {
  LICENSE_STATUS_OPTION,
  PSV_STATUS_DROPDOWN,
  YES_NO_CHOICE,
  attachedPdfSchema,
} from '../../practitioners/wizard/practitionerSchema';

export const THREE_OPTION_CHOICE = {
  YES: 'yes',
  NO: 'no',
  NA: 'na',
} as const;

export type ThreeOptionChoice =
  (typeof THREE_OPTION_CHOICE)[keyof typeof THREE_OPTION_CHOICE];

const orgContactSchema = z.object({
  firstName: z.string(),
  lastName: z.string(),
  role: z.string(),
  email: z.string(),
  phone: z.string(),
  isPrimary: z.boolean(),
});

const orgDirectServiceSchema = z.object({
  serviceName: z.string(),
  isCertification: z.boolean(),
  serviceLicenseNumber: z.string(),
  expirationDate: z.string(),
  status: z.enum([LICENSE_STATUS_OPTION.ACTIVE, LICENSE_STATUS_OPTION.EXPIRED]),
});

const orgServiceLocationSchema = z.object({
  accountSiteId: z.string(),
  hoursOfOperation: z.string(),
  accessibilityOptions: z.array(z.string()),
  otherAccessibility: z.string(),
  isLicensedFacility: z.boolean(),
  facilityLicenseConfirmed: z.boolean(),
  facilityLicenseNumber: z.string(),
  facilityLicenseExpirationDate: z.string(),
  facilityLicenseStatus: z.enum([
    LICENSE_STATUS_OPTION.ACTIVE,
    LICENSE_STATUS_OPTION.EXPIRED,
  ]),
  directServices: z.array(orgDirectServiceSchema),
});

const orgDocumentSlotSchema = z.object({
  pdfDocument: attachedPdfSchema,
  expirationDate: z.string(),
  status: z.enum([LICENSE_STATUS_OPTION.ACTIVE, LICENSE_STATUS_OPTION.EXPIRED]),
});

const orgPsvCheckSlotSchema = z.object({
  checked: z.boolean(),
  pdfDocument: attachedPdfSchema,
});

export const organizationDraftSchema = z.object({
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

  // Step 1: Organization Identity & Contacts
  legalOrganizationName: z.string(),
  salesforceProfileId: z.string(),
  salesforceRecordTypeId: z.string(),
  taxId: z.string(),
  savedMaskedTaxId: z.string(),
  orgNpi: z.string(),
  groupAffiliation: z.string(),
  website: z.string(),
  primaryEmail: z.string(),
  culturalCompetencyTrained: z.enum([YES_NO_CHOICE.YES, YES_NO_CHOICE.NO]),
  languagesSpoken: z.array(z.string()),
  medicaidEnrolled: z.boolean(),
  medicareEnrolled: z.boolean(),
  interpretationServicesOffered: z.boolean(),
  isAccredited: z.boolean(),
  hasSpecialtyKnownFor: z.boolean(),
  specialties: z.array(z.string()),
  otherSpecialty: z.string(),
  officeAddress: z.object({
    street1: z.string(),
    street2: z.string(),
    city: z.string(),
    state: z.string(),
    zipcode: z.string(),
    county: z.string(),
  }),
  officePhone: z.string(),
  officeSecondaryPhone: z.string(),
  officeFax: z.string(),
  contacts: z.array(orgContactSchema),

  // Step 2: Service Locations & Services
  serviceLocations: z.array(orgServiceLocationSchema),

  // Step 3: Accreditation & Documents
  accreditingBody: z.string(),
  otherAccreditingBody: z.string(),
  lastSurveyDate: z.string(),
  accreditationStartDate: z.string(),
  accreditationEndDate: z.string(),
  proofOfAccreditationAttached: z.boolean(),
  proofExpirationDate: z.string(),
  proofStatus: z.enum([
    LICENSE_STATUS_OPTION.ACTIVE,
    LICENSE_STATUS_OPTION.EXPIRED,
  ]),
  proofPdf: attachedPdfSchema,
  w9Document: orgDocumentSlotSchema,
  disclosureFormDocument: orgDocumentSlotSchema,
  professionalLiabilityDocument: orgDocumentSlotSchema,
  commercialLiabilityDocument: orgDocumentSlotSchema,
  workersCompDocument: orgDocumentSlotSchema,
  cyberLiabilityApplicable: z.boolean(),
  cyberLiabilityDocument: orgDocumentSlotSchema,

  // Step 4: Disclosures & Attestations
  appealNoticeAcknowledged: z.boolean(),
  liabilityClaims5Yr: z.enum([
    THREE_OPTION_CHOICE.YES,
    THREE_OPTION_CHOICE.NO,
    THREE_OPTION_CHOICE.NA,
  ]),
  liabilityClaims5YrExplanation: z.string(),
  accreditationRevokedLimited: z.enum([
    THREE_OPTION_CHOICE.YES,
    THREE_OPTION_CHOICE.NO,
    THREE_OPTION_CHOICE.NA,
  ]),
  accreditationRevokedLimitedExplanation: z.string(),
  accreditationActionPending: z.enum([
    THREE_OPTION_CHOICE.YES,
    THREE_OPTION_CHOICE.NO,
    THREE_OPTION_CHOICE.NA,
  ]),
  accreditationActionPendingExplanation: z.string(),
  licenseActionPending: z.enum([YES_NO_CHOICE.YES, YES_NO_CHOICE.NO]),
  licenseActionPendingExplanation: z.string(),
  medicaidSanctions: z.enum([YES_NO_CHOICE.YES, YES_NO_CHOICE.NO]),
  medicaidSanctionsExplanation: z.string(),
  medicareSanctions: z.enum([YES_NO_CHOICE.YES, YES_NO_CHOICE.NO]),
  medicareSanctionsExplanation: z.string(),
  liabilityInsuranceDeniedCancelled: z.enum([
    YES_NO_CHOICE.YES,
    YES_NO_CHOICE.NO,
  ]),
  liabilityInsuranceDeniedCancelledExplanation: z.string(),
  sudLawsuit50kPlus: z.enum([YES_NO_CHOICE.YES, YES_NO_CHOICE.NO]),
  sudLawsuit50kPlusExplanation: z.string(),
  malpracticeClaimsHistory: z.enum([YES_NO_CHOICE.YES, YES_NO_CHOICE.NO]),
  malpracticeClaimsHistoryExplanation: z.string(),
  authorizedESignature: z.string(),

  // Step 5: Organization PSV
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
  mdhhsSanctionedCheck: orgPsvCheckSlotSchema,
  oigCheck: orgPsvCheckSlotSchema,
  samGovCheck: orgPsvCheckSlotSchema,
  psvLaraLicenseVerified: z.boolean(),
  psvLaraLicenseType: z.string(),
  psvLaraLicensePdf: attachedPdfSchema,
  proofOfAccreditationVerified: z.boolean(),
  disciplinaryStatusChecked: z.boolean(),
  orgLiabilityClaimsVerified: z.boolean(),
  onSiteQualityAssessmentCompleted: z.boolean(),
});

export type OrganizationWizardFormValues = z.infer<
  typeof organizationDraftSchema
>;
export type OrgContactValues = z.infer<typeof orgContactSchema>;
export type OrgDirectServiceValues = z.infer<typeof orgDirectServiceSchema>;
export type OrgServiceLocationValues = z.infer<typeof orgServiceLocationSchema>;

function addOrgIssue(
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

export const organizationPublishSchema = organizationDraftSchema.superRefine(
  (values, context) => {
    // Step 1
    if (!values.legalOrganizationName.trim()) {
      addOrgIssue(
        context,
        ['legalOrganizationName'],
        'Legal Organization Name is required.',
      );
    }
    const cleanTaxId = values.taxId.replace(/\D/g, '');
    const hasSavedMaskedTaxId = Boolean(values.savedMaskedTaxId.trim());
    if (
      !(cleanTaxId.length === 0 && hasSavedMaskedTaxId) &&
      cleanTaxId.length !== 9
    ) {
      addOrgIssue(
        context,
        ['taxId'],
        'Tax ID # must be exactly 9 digits.',
      );
    }
    const cleanOrgNpi = values.orgNpi.replace(/\D/g, '');
    if (values.orgNpi.trim() && cleanOrgNpi.length !== 10) {
      addOrgIssue(
        context,
        ['orgNpi'],
        'Organization NPI must contain exactly 10 numeric digits when provided.',
      );
    }
    if (!values.primaryEmail.trim()) {
      addOrgIssue(context, ['primaryEmail'], 'Primary Email is required.');
    } else if (!z.string().email().safeParse(values.primaryEmail.trim()).success) {
      addOrgIssue(
        context,
        ['primaryEmail'],
        'Primary Email must be a valid email address.',
      );
    }
    if (values.languagesSpoken.length === 0) {
      addOrgIssue(
        context,
        ['languagesSpoken'],
        'Select at least one spoken language.',
      );
    }
    if (values.hasSpecialtyKnownFor) {
      if (values.specialties.length === 0) {
        addOrgIssue(
          context,
          ['specialties'],
          'Select at least one specialty.',
        );
      }
      if (
        values.specialties.includes('Other (Specify)') &&
        !values.otherSpecialty.trim()
      ) {
        addOrgIssue(
          context,
          ['otherSpecialty'],
          'Specify Other Specialty details.',
        );
      }
    }
    if (!values.officeAddress.street1.trim()) {
      addOrgIssue(
        context,
        ['officeAddress', 'street1'],
        'Primary office street is required.',
      );
    }
    if (!values.officeAddress.city.trim()) {
      addOrgIssue(
        context,
        ['officeAddress', 'city'],
        'Primary office city is required.',
      );
    }
    if (!values.officeAddress.state.trim()) {
      addOrgIssue(
        context,
        ['officeAddress', 'state'],
        'Primary office state is required.',
      );
    }
    if (!values.officeAddress.zipcode.trim()) {
      addOrgIssue(
        context,
        ['officeAddress', 'zipcode'],
        'Primary office zipcode is required.',
      );
    }
    if (!values.officeAddress.county.trim()) {
      addOrgIssue(
        context,
        ['officeAddress', 'county'],
        'Primary office county is required.',
      );
    } else if (!isValidCountyName(values.officeAddress.county)) {
      addOrgIssue(
        context,
        ['officeAddress', 'county'],
        "Primary office county must be a valid county name (entries like 'USA' are rejected).",
      );
    }
    if (!values.officePhone.trim()) {
      addOrgIssue(
        context,
        ['officePhone'],
        'Office Phone Number is required.',
      );
    }
    if (values.contacts.length === 0) {
      addOrgIssue(
        context,
        ['contacts'],
        'At least one Credentialing Contact is required.',
      );
    }
    values.contacts.forEach((contactItem, contactIndex) => {
      if (!contactItem.firstName.trim()) {
        addOrgIssue(
          context,
          ['contacts', contactIndex, 'firstName'],
          'Contact First Name is required.',
        );
      }
      if (!contactItem.lastName.trim()) {
        addOrgIssue(
          context,
          ['contacts', contactIndex, 'lastName'],
          'Contact Last Name is required.',
        );
      }
      if (!contactItem.role.trim()) {
        addOrgIssue(
          context,
          ['contacts', contactIndex, 'role'],
          'Contact Role is required.',
        );
      }
      if (!contactItem.email.trim()) {
        addOrgIssue(
          context,
          ['contacts', contactIndex, 'email'],
          'Contact Email is required.',
        );
      } else if (!z.string().email().safeParse(contactItem.email.trim()).success) {
        addOrgIssue(
          context,
          ['contacts', contactIndex, 'email'],
          'Contact Email must be a valid email address.',
        );
      }
      if (!contactItem.phone.trim()) {
        addOrgIssue(
          context,
          ['contacts', contactIndex, 'phone'],
          'Contact Phone is required.',
        );
      }
    });

    // Step 2
    if (values.serviceLocations.length === 0) {
      addOrgIssue(
        context,
        ['serviceLocations'],
        'At least one Service Location is required.',
      );
    }
    values.serviceLocations.forEach((locationItem, locationIndex) => {
      if (!locationItem.accountSiteId.trim()) {
        addOrgIssue(
          context,
          ['serviceLocations', locationIndex, 'accountSiteId'],
          'Account Site selection is required.',
        );
      }
      if (
        locationItem.accessibilityOptions.includes('Other') &&
        !locationItem.otherAccessibility.trim()
      ) {
        addOrgIssue(
          context,
          ['serviceLocations', locationIndex, 'otherAccessibility'],
          'Specify Other Accessibility accommodation.',
        );
      }
      if (locationItem.isLicensedFacility) {
        if (!locationItem.facilityLicenseConfirmed) {
          addOrgIssue(
            context,
            ['serviceLocations', locationIndex, 'facilityLicenseConfirmed'],
            'Confirm Facility License when Licensed Facility is checked.',
          );
        } else {
          if (!locationItem.facilityLicenseNumber.trim()) {
            addOrgIssue(
              context,
              ['serviceLocations', locationIndex, 'facilityLicenseNumber'],
              'Facility License Number is required.',
            );
          }
          if (!locationItem.facilityLicenseExpirationDate.trim()) {
            addOrgIssue(
              context,
              [
                'serviceLocations',
                locationIndex,
                'facilityLicenseExpirationDate',
              ],
              'Facility License Expiration Date is required.',
            );
          }
          if (!locationItem.facilityLicenseStatus) {
            addOrgIssue(
              context,
              [
                'serviceLocations',
                locationIndex,
                'facilityLicenseStatus',
              ],
              'Facility License Status is required.',
            );
          }
        }
      }
      if (locationItem.accountSiteId.trim()) {
        locationItem.directServices.forEach((serviceItem, serviceIndex) => {
          if (!serviceItem.serviceName.trim()) {
            addOrgIssue(
              context,
              [
                'serviceLocations',
                locationIndex,
                'directServices',
                serviceIndex,
                'serviceName',
              ],
              'Service Name is required.',
            );
          }
          if (serviceItem.isCertification && !serviceItem.serviceLicenseNumber.trim()) {
            addOrgIssue(
              context,
              [
                'serviceLocations',
                locationIndex,
                'directServices',
                serviceIndex,
                'serviceLicenseNumber',
              ],
              'Service Location License Number is required for certification services.',
            );
          }
          if (
            (serviceItem.isCertification || serviceItem.serviceLicenseNumber.trim()) &&
            !serviceItem.expirationDate.trim()
          ) {
            addOrgIssue(
              context,
              [
                'serviceLocations',
                locationIndex,
                'directServices',
                serviceIndex,
                'expirationDate',
              ],
              'Service Location License Expiration is required.',
            );
          }
          if (
            (serviceItem.isCertification || serviceItem.serviceLicenseNumber.trim()) &&
            !serviceItem.status
          ) {
            addOrgIssue(
              context,
              [
                'serviceLocations',
                locationIndex,
                'directServices',
                serviceIndex,
                'status',
              ],
              'Service Location License Status is required.',
            );
          }
        });
      }
    });

    // Step 3
    if (values.isAccredited) {
      if (!values.accreditingBody.trim()) {
        addOrgIssue(
          context,
          ['accreditingBody'],
          'Accrediting Body is required.',
        );
      }
      if (
        values.accreditingBody === 'Other' &&
        !values.otherAccreditingBody.trim()
      ) {
        addOrgIssue(
          context,
          ['otherAccreditingBody'],
          'Specify Other Accrediting Body.',
        );
      }
      if (!values.lastSurveyDate.trim()) {
        addOrgIssue(
          context,
          ['lastSurveyDate'],
          'Date of Last Accreditation Survey is required.',
        );
      }
      if (!values.accreditationStartDate.trim()) {
        addOrgIssue(
          context,
          ['accreditationStartDate'],
          'Accreditation Start Date is required.',
        );
      }
      if (!values.accreditationEndDate.trim()) {
        addOrgIssue(
          context,
          ['accreditationEndDate'],
          'Accreditation End Date is required.',
        );
      }
      if (!values.proofOfAccreditationAttached) {
        addOrgIssue(
          context,
          ['proofOfAccreditationAttached'],
          'Confirm Proof of Accreditation Attached.',
        );
      } else {
        if (!values.proofPdf) {
          addOrgIssue(
            context,
            ['proofPdf'],
            'Proof of Accreditation PDF is required.',
          );
        }
        if (!values.proofExpirationDate.trim()) {
          addOrgIssue(
            context,
            ['proofExpirationDate'],
            'Proof of Accreditation Expiration Date is required.',
          );
        }
      }
    }

    const mandatoryDocs: Array<
      [
        keyof OrganizationWizardFormValues,
        typeof values.w9Document,
        string,
      ]
    > = [
      ['w9Document', values.w9Document, 'W-9'],
      ['disclosureFormDocument', values.disclosureFormDocument, 'Disclosure Form'],
      [
        'professionalLiabilityDocument',
        values.professionalLiabilityDocument,
        'Professional Liability',
      ],
      [
        'commercialLiabilityDocument',
        values.commercialLiabilityDocument,
        'Commercial Liability',
      ],
      [
        'workersCompDocument',
        values.workersCompDocument,
        "Workers' Compensation",
      ],
    ];

    for (const [docKey, docValue, docLabel] of mandatoryDocs) {
      if (!docValue.pdfDocument) {
        addOrgIssue(context, [docKey, 'pdfDocument'], `${docLabel} PDF is required.`);
      }
      if (!docValue.expirationDate.trim()) {
        addOrgIssue(
          context,
          [docKey, 'expirationDate'],
          `${docLabel} Expiration Date is required.`,
        );
      }
    }

    if (values.cyberLiabilityApplicable) {
      if (!values.cyberLiabilityDocument.pdfDocument) {
        addOrgIssue(
          context,
          ['cyberLiabilityDocument', 'pdfDocument'],
          'Cyber Liability PDF is required when applicable.',
        );
      }
      if (!values.cyberLiabilityDocument.expirationDate.trim()) {
        addOrgIssue(
          context,
          ['cyberLiabilityDocument', 'expirationDate'],
          'Cyber Liability Expiration Date is required.',
        );
      }
    }

    // Step 4
    if (!values.appealNoticeAcknowledged) {
      addOrgIssue(
        context,
        ['appealNoticeAcknowledged'],
        '30-day appeal acknowledgement is required.',
      );
    }

    const threeOptionTriggers: Array<
      [
        ThreeOptionChoice,
        string,
        keyof OrganizationWizardFormValues,
        string,
      ]
    > = [
      [
        values.liabilityClaims5Yr,
        values.liabilityClaims5YrExplanation,
        'liabilityClaims5YrExplanation',
        '5-year liability claims explanation is required for Yes or N/A.',
      ],
      [
        values.accreditationRevokedLimited,
        values.accreditationRevokedLimitedExplanation,
        'accreditationRevokedLimitedExplanation',
        'Accreditation revoked/limited explanation is required for Yes or N/A.',
      ],
      [
        values.accreditationActionPending,
        values.accreditationActionPendingExplanation,
        'accreditationActionPendingExplanation',
        'Pending accreditation action explanation is required for Yes or N/A.',
      ],
    ];

    for (const [choice, explanation, fieldKey, message] of threeOptionTriggers) {
      if (
        (choice === THREE_OPTION_CHOICE.YES ||
          choice === THREE_OPTION_CHOICE.NA) &&
        !explanation.trim()
      ) {
        addOrgIssue(context, [fieldKey], message);
      }
    }

    const yesOnlyTriggers: Array<
      [string, string, keyof OrganizationWizardFormValues, string]
    > = [
      [
        values.licenseActionPending,
        values.licenseActionPendingExplanation,
        'licenseActionPendingExplanation',
        'Pending license action explanation is required when Yes.',
      ],
      [
        values.medicaidSanctions,
        values.medicaidSanctionsExplanation,
        'medicaidSanctionsExplanation',
        'Medicaid sanctions explanation is required when Yes.',
      ],
      [
        values.medicareSanctions,
        values.medicareSanctionsExplanation,
        'medicareSanctionsExplanation',
        'Medicare sanctions explanation is required when Yes.',
      ],
      [
        values.liabilityInsuranceDeniedCancelled,
        values.liabilityInsuranceDeniedCancelledExplanation,
        'liabilityInsuranceDeniedCancelledExplanation',
        'Liability insurance denial/cancellation explanation is required when Yes.',
      ],
      [
        values.sudLawsuit50kPlus,
        values.sudLawsuit50kPlusExplanation,
        'sudLawsuit50kPlusExplanation',
        'SUD lawsuit explanation is required when Yes.',
      ],
      [
        values.malpracticeClaimsHistory,
        values.malpracticeClaimsHistoryExplanation,
        'malpracticeClaimsHistoryExplanation',
        'Malpractice claims explanation is required when Yes.',
      ],
    ];

    for (const [choice, explanation, fieldKey, message] of yesOnlyTriggers) {
      if (choice === YES_NO_CHOICE.YES && !explanation.trim()) {
        addOrgIssue(context, [fieldKey], message);
      }
    }

    if (!values.authorizedESignature.trim()) {
      addOrgIssue(
        context,
        ['authorizedESignature'],
        'Authorized organizational e-Signature is required.',
      );
    }

    // Step 5
    if (!values.verifierAccreditingOrg.trim()) {
      addOrgIssue(
        context,
        ['verifierAccreditingOrg'],
        "Verifier's Accrediting Organization is required.",
      );
    }
    if (
      values.verifierAccreditingOrg === 'Other' &&
      !values.otherAccreditingOrgDetails.trim()
    ) {
      addOrgIssue(
        context,
        ['otherAccreditingOrgDetails'],
        'Specify Other Accrediting Organization details.',
      );
    }

    const mandatorySanctions: Array<
      [keyof OrganizationWizardFormValues, typeof values.mdhhsSanctionedCheck, string]
    > = [
      [
        'mdhhsSanctionedCheck',
        values.mdhhsSanctionedCheck,
        'MDHHS Sanctioned Provider Check',
      ],
      ['oigCheck', values.oigCheck, 'Office of Inspector General (OIG) Check'],
      ['samGovCheck', values.samGovCheck, 'SAM.gov Check'],
    ];

    for (const [key, slot, label] of mandatorySanctions) {
      if (!slot.checked || !slot.pdfDocument) {
        addOrgIssue(
          context,
          [key, 'checked'],
          `${label} checkbox and PDF are mandatory.`,
        );
      }
    }
  },
);

export function createEmptyOrgContact(isPrimary = false): OrgContactValues {
  return {
    firstName: '',
    lastName: '',
    role: 'Credentialing Contact',
    email: '',
    phone: '',
    isPrimary,
  };
}

export function createEmptyOrgDirectService(): OrgDirectServiceValues {
  return {
    serviceName: '',
    isCertification: false,
    serviceLicenseNumber: '',
    expirationDate: '',
    status: LICENSE_STATUS_OPTION.ACTIVE,
  };
}

export function createEmptyOrgServiceLocation(): OrgServiceLocationValues {
  return {
    accountSiteId: '',
    hoursOfOperation: '',
    accessibilityOptions: [],
    otherAccessibility: '',
    isLicensedFacility: false,
    facilityLicenseConfirmed: false,
    facilityLicenseNumber: '',
    facilityLicenseExpirationDate: '',
    facilityLicenseStatus: LICENSE_STATUS_OPTION.ACTIVE,
    directServices: [createEmptyOrgDirectService()],
  };
}

export function createDefaultOrganizationValues(
  existingSummary?: OrganizationProfileRecord,
): OrganizationWizardFormValues {
  const todayIso = '2026-12-08';

  if (existingSummary) {
    const contactTokens = existingSummary.primaryContactName.split(/\s+/);
    const contactFirst = contactTokens[0] ?? 'John';
    const contactLast = contactTokens.slice(1).join(' ') || 'Smith';
    const isCompletedOrPublished =
      existingSummary.profileStatus === PROFILE_STATUS.PUBLISHED ||
      existingSummary.profileStatus === PROFILE_STATUS.COMPLETED;
    const isAccredited =
      existingSummary.accreditationBody !== ACCREDITATION_BODY.NONE;

    return {
      recordId: existingSummary.id,
      profileStatus: existingSummary.profileStatus,
      psvRecordStatus: existingSummary.psvStatus,
      syncStatus: existingSummary.syncStatus,
      legalOrganizationName: existingSummary.organizationName,
      salesforceProfileId: existingSummary.salesforceProfileId ?? '',
      salesforceRecordTypeId: '',
      taxId: existingSummary.einClear.replace(/\D/g, ''),
      savedMaskedTaxId: '',
      orgNpi: existingSummary.orgNpi,
      groupAffiliation: '',
      website: 'https://greatlakesbhn.org',
      primaryEmail: 'credentialing@greatlakesbhn.org',
      culturalCompetencyTrained: YES_NO_CHOICE.YES,
      languagesSpoken: ['English', 'Spanish', 'Arabic'],
      medicaidEnrolled: true,
      medicareEnrolled: true,
      interpretationServicesOffered: true,
      isAccredited,
      hasSpecialtyKnownFor: true,
      specialties: ['Adult Psych', 'Co-occurring (MH & SUD)'],
      otherSpecialty: '',
      officeAddress: {
        street1: '2450 Telegraph Rd, Suite 210',
        street2: '',
        city: 'Southfield',
        state: 'MI',
        zipcode: '48033',
        county: 'Oakland',
      },
      officePhone: '(248) 555-0194',
      officeSecondaryPhone: '',
      officeFax: '(248) 555-0199',
      contacts: [
        {
          firstName: contactFirst,
          lastName: contactLast,
          role: existingSummary.primaryContactTitle || 'Credentialing Contact',
          email: `${contactFirst.toLowerCase()}@greatlakesbhn.org`,
          phone: '(248) 555-0142',
          isPrimary: true,
        },
        {
          firstName: 'Sarah',
          lastName: 'Lee',
          role: 'Compliance Officer',
          email: 'slee@greatlakesbhn.org',
          phone: '(248) 555-0188',
          isPrimary: false,
        },
      ],
      serviceLocations: [
        {
          accountSiteId: '001t000000e2Q8tAAE',
          hoursOfOperation: 'Mon–Fri 8:00 AM – 6:00 PM',
          accessibilityOptions: ['Wheelchair', 'Accessible Entrance'],
          otherAccessibility: '',
          isLicensedFacility: existingSummary.isLicensedFacility,
          facilityLicenseConfirmed: existingSummary.isLicensedFacility,
          facilityLicenseNumber: existingSummary.isLicensedFacility
            ? 'MI-BHA-48201'
            : '',
          facilityLicenseExpirationDate: existingSummary.isLicensedFacility
            ? '2027-09-30'
            : '',
          facilityLicenseStatus: LICENSE_STATUS_OPTION.ACTIVE,
          directServices: [
            {
              serviceName: 'Outpatient Mental Health Therapy',
              isCertification: true,
              serviceLicenseNumber: 'SVC-OMH-9041',
              expirationDate: '2027-08-31',
              status: LICENSE_STATUS_OPTION.ACTIVE,
            },
            {
              serviceName: 'Substance Use Disorder (SUD) Outpatient',
              isCertification: true,
              serviceLicenseNumber: 'SVC-SUD-3318',
              expirationDate: '2027-10-15',
              status: LICENSE_STATUS_OPTION.ACTIVE,
            },
          ],
        },
        ...(existingSummary.siteCount > 1
          ? [
              {
                accountSiteId: '001t000000e2Q8uAAE',
                hoursOfOperation: 'Mon–Fri 9:00 AM – 5:00 PM',
                accessibilityOptions: ['Accessible Parking', 'Elevator or No Steps'],
                otherAccessibility: '',
                isLicensedFacility: false,
                facilityLicenseConfirmed: false,
                facilityLicenseNumber: '',
                facilityLicenseExpirationDate: '',
                facilityLicenseStatus: LICENSE_STATUS_OPTION.ACTIVE,
                directServices: [
                  {
                    serviceName: 'Targeted Case Management',
                    isCertification: false,
                    serviceLicenseNumber: 'SVC-TCM-1120',
                    expirationDate: '2027-11-30',
                    status: LICENSE_STATUS_OPTION.ACTIVE,
                  },
                ],
              },
            ]
          : []),
      ],
      accreditingBody: isAccredited ? existingSummary.accreditationBody : '',
      otherAccreditingBody: '',
      lastSurveyDate: isAccredited ? '2025-04-18' : '',
      accreditationStartDate: isAccredited ? '2025-06-01' : '',
      accreditationEndDate: isAccredited ? '2028-05-31' : '',
      proofOfAccreditationAttached: isAccredited,
      proofExpirationDate: isAccredited ? '2028-05-31' : '',
      proofStatus: LICENSE_STATUS_OPTION.ACTIVE,
      proofPdf: isAccredited
        ? { fileName: 'Accreditation-Survey-2025.pdf', fileSizeBytes: 1228800 }
        : null,
      w9Document: {
        pdfDocument: { fileName: 'Org-W9-2026.pdf', fileSizeBytes: 219136 },
        expirationDate: '2027-12-31',
        status: LICENSE_STATUS_OPTION.ACTIVE,
      },
      disclosureFormDocument: {
        pdfDocument: { fileName: 'Disclosure-Form.pdf', fileSizeBytes: 655360 },
        expirationDate: '2027-12-31',
        status: LICENSE_STATUS_OPTION.ACTIVE,
      },
      professionalLiabilityDocument: {
        pdfDocument: { fileName: 'Prof-Liability.pdf', fileSizeBytes: 831488 },
        expirationDate: '2027-06-30',
        status: LICENSE_STATUS_OPTION.ACTIVE,
      },
      commercialLiabilityDocument: {
        pdfDocument: { fileName: 'Comm-Liability.pdf', fileSizeBytes: 808960 },
        expirationDate: '2027-06-30',
        status: LICENSE_STATUS_OPTION.ACTIVE,
      },
      workersCompDocument: {
        pdfDocument: isCompletedOrPublished
          ? { fileName: 'Workers-Comp-2026.pdf', fileSizeBytes: 512000 }
          : null,
        expirationDate: isCompletedOrPublished ? '2027-12-31' : '',
        status: LICENSE_STATUS_OPTION.ACTIVE,
      },
      cyberLiabilityApplicable: true,
      cyberLiabilityDocument: {
        pdfDocument: { fileName: 'Cyber-Liability-2026.pdf', fileSizeBytes: 421888 },
        expirationDate: '2027-09-30',
        status: LICENSE_STATUS_OPTION.ACTIVE,
      },
      appealNoticeAcknowledged: isCompletedOrPublished,
      liabilityClaims5Yr: THREE_OPTION_CHOICE.NO,
      liabilityClaims5YrExplanation: '',
      accreditationRevokedLimited: THREE_OPTION_CHOICE.NO,
      accreditationRevokedLimitedExplanation: '',
      accreditationActionPending: THREE_OPTION_CHOICE.NO,
      accreditationActionPendingExplanation: '',
      licenseActionPending: YES_NO_CHOICE.NO,
      licenseActionPendingExplanation: '',
      medicaidSanctions: YES_NO_CHOICE.NO,
      medicaidSanctionsExplanation: '',
      medicareSanctions: YES_NO_CHOICE.NO,
      medicareSanctionsExplanation: '',
      liabilityInsuranceDeniedCancelled: YES_NO_CHOICE.NO,
      liabilityInsuranceDeniedCancelledExplanation: '',
      sudLawsuit50kPlus: YES_NO_CHOICE.NO,
      sudLawsuit50kPlusExplanation: '',
      malpracticeClaimsHistory: YES_NO_CHOICE.NO,
      malpracticeClaimsHistoryExplanation: '',
      authorizedESignature: isCompletedOrPublished
        ? `${contactFirst} ${contactLast}, CEO`
        : '',
      psvId: 'PSV-ORG-0884',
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
      psvCompletionDate: isCompletedOrPublished ? todayIso : '',
      primarySourceVerifier: '',
      psvOwner: '',
      verifierAccreditingOrg: 'NCQA',
      otherAccreditingOrgDetails: '',
      mdhhsSanctionedCheck: {
        checked: isCompletedOrPublished,
        pdfDocument: isCompletedOrPublished
          ? { fileName: 'MDHHS-Sanction-Org.pdf', fileSizeBytes: 184320 }
          : null,
      },
      oigCheck: {
        checked: isCompletedOrPublished,
        pdfDocument: isCompletedOrPublished
          ? { fileName: 'OIG-Org-Check.pdf', fileSizeBytes: 163840 }
          : null,
      },
      samGovCheck: {
        checked: isCompletedOrPublished,
        pdfDocument: isCompletedOrPublished
          ? { fileName: 'SAM-Gov-Org.pdf', fileSizeBytes: 174080 }
          : null,
      },
      psvLaraLicenseVerified: Boolean(isCompletedOrPublished),
      psvLaraLicenseType: 'Social Worker',
      psvLaraLicensePdf: {
        fileName: 'LARA-Facility-License.pdf',
        fileSizeBytes: 342016,
      },
      proofOfAccreditationVerified: isCompletedOrPublished,
      disciplinaryStatusChecked: isCompletedOrPublished,
      orgLiabilityClaimsVerified: isCompletedOrPublished,
      onSiteQualityAssessmentCompleted: false,
    };
  }

  return {
    recordId: `org-draft-${Date.now()}`,
    profileStatus: PROFILE_STATUS.DRAFT,
    psvRecordStatus: PSV_STATUS.IN_PROGRESS,
    syncStatus: SYNC_STATUS.NOT_SYNCED,
    legalOrganizationName: '',
    salesforceProfileId: '',
    salesforceRecordTypeId: '',
    taxId: '',
    savedMaskedTaxId: '',
    orgNpi: '',
    groupAffiliation: '',
    website: '',
    primaryEmail: '',
    culturalCompetencyTrained: YES_NO_CHOICE.YES,
    languagesSpoken: ['English'],
    medicaidEnrolled: false,
    medicareEnrolled: false,
    interpretationServicesOffered: false,
    isAccredited: false,
    hasSpecialtyKnownFor: false,
    specialties: [],
    otherSpecialty: '',
    officeAddress: {
      street1: '',
      street2: '',
      city: '',
      state: 'MI',
      zipcode: '',
      county: '',
    },
    officePhone: '',
    officeSecondaryPhone: '',
    officeFax: '',
    contacts: [createEmptyOrgContact(true)],
    serviceLocations: [createEmptyOrgServiceLocation()],
    accreditingBody: '',
    otherAccreditingBody: '',
    lastSurveyDate: '',
    accreditationStartDate: '',
    accreditationEndDate: '',
    proofOfAccreditationAttached: false,
    proofExpirationDate: '',
    proofStatus: LICENSE_STATUS_OPTION.ACTIVE,
    proofPdf: null,
    w9Document: {
      pdfDocument: null,
      expirationDate: '',
      status: LICENSE_STATUS_OPTION.ACTIVE,
    },
    disclosureFormDocument: {
      pdfDocument: null,
      expirationDate: '',
      status: LICENSE_STATUS_OPTION.ACTIVE,
    },
    professionalLiabilityDocument: {
      pdfDocument: null,
      expirationDate: '',
      status: LICENSE_STATUS_OPTION.ACTIVE,
    },
    commercialLiabilityDocument: {
      pdfDocument: null,
      expirationDate: '',
      status: LICENSE_STATUS_OPTION.ACTIVE,
    },
    workersCompDocument: {
      pdfDocument: null,
      expirationDate: '',
      status: LICENSE_STATUS_OPTION.ACTIVE,
    },
    cyberLiabilityApplicable: false,
    cyberLiabilityDocument: {
      pdfDocument: null,
      expirationDate: '',
      status: LICENSE_STATUS_OPTION.ACTIVE,
    },
    appealNoticeAcknowledged: false,
    liabilityClaims5Yr: THREE_OPTION_CHOICE.NO,
    liabilityClaims5YrExplanation: '',
    accreditationRevokedLimited: THREE_OPTION_CHOICE.NO,
    accreditationRevokedLimitedExplanation: '',
    accreditationActionPending: THREE_OPTION_CHOICE.NO,
    accreditationActionPendingExplanation: '',
    licenseActionPending: YES_NO_CHOICE.NO,
    licenseActionPendingExplanation: '',
    medicaidSanctions: YES_NO_CHOICE.NO,
    medicaidSanctionsExplanation: '',
    medicareSanctions: YES_NO_CHOICE.NO,
    medicareSanctionsExplanation: '',
    liabilityInsuranceDeniedCancelled: YES_NO_CHOICE.NO,
    liabilityInsuranceDeniedCancelledExplanation: '',
    sudLawsuit50kPlus: YES_NO_CHOICE.NO,
    sudLawsuit50kPlusExplanation: '',
    malpracticeClaimsHistory: YES_NO_CHOICE.NO,
    malpracticeClaimsHistoryExplanation: '',
    authorizedESignature: '',
    psvId: `PSV-ORG-${Math.floor(1000 + Math.random() * 8999)}`,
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
    mdhhsSanctionedCheck: { checked: false, pdfDocument: null },
    oigCheck: { checked: false, pdfDocument: null },
    samGovCheck: { checked: false, pdfDocument: null },
    psvLaraLicenseVerified: false,
    psvLaraLicenseType: '',
    psvLaraLicensePdf: null,
    proofOfAccreditationVerified: false,
    disciplinaryStatusChecked: false,
    orgLiabilityClaimsVerified: false,
    onSiteQualityAssessmentCompleted: false,
  };
}

export function computeOrganizationStepCompletion(
  values: OrganizationWizardFormValues,
): { completedStepsCount: number; stepCompletionFlags: readonly boolean[] } {
  const step1Done = Boolean(
    values.legalOrganizationName.trim() &&
      (Boolean(values.savedMaskedTaxId.trim()) ||
        values.taxId.replace(/\D/g, '').length === 9) &&
      values.officeAddress.street1.trim() &&
      values.contacts.length > 0,
  );
  const step2Done = Boolean(
    values.serviceLocations.length > 0 &&
      values.serviceLocations.every((locationItem) =>
        Boolean(locationItem.accountSiteId.trim()),
      ),
  );
  const step3Done = Boolean(
    values.w9Document.pdfDocument &&
      values.disclosureFormDocument.pdfDocument &&
      values.professionalLiabilityDocument.pdfDocument &&
      values.commercialLiabilityDocument.pdfDocument &&
      values.workersCompDocument.pdfDocument,
  );
  const step4Done = Boolean(
    values.appealNoticeAcknowledged && values.authorizedESignature.trim(),
  );
  const step5Done = Boolean(
    values.mdhhsSanctionedCheck.checked &&
      values.mdhhsSanctionedCheck.pdfDocument &&
      values.oigCheck.checked &&
      values.oigCheck.pdfDocument &&
      values.samGovCheck.checked &&
      values.samGovCheck.pdfDocument,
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

  return {
    completedStepsCount: Math.max(1, flags.filter(Boolean).length),
    stepCompletionFlags: flags,
  };
}

export function deriveAccreditationBadge(
  values: OrganizationWizardFormValues,
): {
  accreditationBody: AccreditationBody;
  accreditationBadgeLabel: string;
  expirationRisk: typeof EXPIRATION_RISK[keyof typeof EXPIRATION_RISK];
} {
  if (!values.isAccredited || !values.accreditingBody) {
    return {
      accreditationBody: ACCREDITATION_BODY.NONE,
      accreditationBadgeLabel: 'Not Accredited',
      expirationRisk: EXPIRATION_RISK.NONE,
    };
  }
  const body =
    values.accreditingBody === 'Other'
      ? ACCREDITATION_BODY.CARF
      : (values.accreditingBody as AccreditationBody);
  return {
    accreditationBody: body,
    accreditationBadgeLabel: `${values.accreditingBody} • Active`,
    expirationRisk: EXPIRATION_RISK.NONE,
  };
}

export function createEmptyOrganizationDraft(
  recordId?: string,
): OrganizationWizardFormValues {
  const defaults = createDefaultOrganizationValues();
  return recordId ? { ...defaults, recordId } : defaults;
}
