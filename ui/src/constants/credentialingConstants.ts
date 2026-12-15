export const SALESFORCE = {
  apiVersion52: 'v52.0',
  apiVersion59: 'v59.0',
  environment: 'Production',
  productionHost: 'mcal.my.salesforce.com',
  recordTypeId: '0128z0000004TU4AAM',
  objects: {
    credentialingProfile: 'Credentialing_Profile__c',
    contentVersion: 'ContentVersion',
    education: 'Education__c',
    postGraduateMedicalTraining: 'Post_Graduate_Medical_Training__c',
    hospitalAffiliations: 'Hospital_Affiliations__c',
    practitionerLicensesCertifications: 'Practitioner_Licenses_Certifications__c',
    credentialingContacts: 'Credentialing_Contacts__c',
    serviceLocations: 'Service_Locations__c',
    directService: 'Direct_Service__c',
    serviceLocationLicense: 'Service_Location_License__c',
    primarySourceVerification: 'Primary_Source_Verification__c',
  },
  documentTypes: {
    certificateOfLiability: 'Certificate of Liability',
    malpracticeInsurance: 'Current Malpractice Insurance Coverage',
    fiveYearWorkHistory: 'Five year work history',
    ichatBackgroundCheck: 'Ichat Background Check',
    workforceBackgroundCheck: 'Workforce Background Check',
    laraLicense: 'LARA License',
    officialTranscript: 'Official Transcript from Accredited School',
    mdhhsSanctionCheck: 'MDHHS Sanctioned Provider Check',
    oigCheck: 'Office of Inspector General Check',
    samGovCheck: 'SAM.gov Check',
    miSexOffenderRegistryCheck: 'MI Public Sex Offender Registry Check',
    nationalSexOffenderRegistryCheck: 'National Sex Offender Registry Check',
    w9: 'W9',
    disclosureForm: 'Disclosure Form',
    professionalLiability: 'Professional Liability',
    commercialLiability: 'Commercial Liability',
    workersCompensation: "Workers' Compensation",
    cyberLiability: 'Cyber Liability (if applicable)',
  },
} as const;

export const PICKLIST_CATEGORIES = {
  nursingCertification: 'NursingCertification',
  licenseCertificationType: 'LicenseCertificationType',
  laraLicenseType: 'LaraLicenseType',
  boardCertification: 'BoardCertification',
  specialty: 'Specialty',
  languageSpoken: 'LanguageSpoken',
  medicalTrainingType: 'MedicalTrainingType',
  verifierAccreditingOrg: 'VerifierAccreditingOrg',
  orgAccreditingBody: 'OrgAccreditingBody',
  contactPersonRole: 'ContactPersonRole',
  accessibilityAccommodation: 'AccessibilityAccommodation',
  yesNoNa: 'YesNoNa',
  licenseStatus: 'LicenseStatus',
  psvStatus: 'PsvStatus',
  serviceListing: 'ServiceListing',
  usState: 'UsState',
  degree: 'Degree',
} as const;

export const CREDENTIALING_STATUS = {
  draft: 'Draft',
  completed: 'Completed',
  inProgress: 'In-Progress',
  complete: 'Complete',
  expired: 'Expired',
  expiredLicensureCertification: 'Expired Licensure/Certification',
} as const;

export const INVALID_COUNTY_ENTRIES = new Set([
  'usa',
  'u.s.a.',
  'united states',
  'united states of america',
  'us',
  'n/a',
  'none',
  'unknown',
]);

export function isValidCountyName(county: string): boolean {
  const trimmed = county.trim().toLowerCase();
  return trimmed.length > 0 && !INVALID_COUNTY_ENTRIES.has(trimmed);
}

export const US_STATE_NAME_TO_CODE: Record<string, string> = {
  alabama: 'AL',
  alaska: 'AK',
  arizona: 'AZ',
  arkansas: 'AR',
  california: 'CA',
  colorado: 'CO',
  connecticut: 'CT',
  delaware: 'DE',
  'district of columbia': 'DC',
  florida: 'FL',
  georgia: 'GA',
  hawaii: 'HI',
  idaho: 'ID',
  illinois: 'IL',
  indiana: 'IN',
  iowa: 'IA',
  kansas: 'KS',
  kentucky: 'KY',
  louisiana: 'LA',
  maine: 'ME',
  maryland: 'MD',
  massachusetts: 'MA',
  michigan: 'MI',
  minnesota: 'MN',
  mississippi: 'MS',
  missouri: 'MO',
  montana: 'MT',
  nebraska: 'NE',
  nevada: 'NV',
  'new hampshire': 'NH',
  'new jersey': 'NJ',
  'new mexico': 'NM',
  'new york': 'NY',
  'north carolina': 'NC',
  'north dakota': 'ND',
  ohio: 'OH',
  oklahoma: 'OK',
  oregon: 'OR',
  pennsylvania: 'PA',
  'rhode island': 'RI',
  'south carolina': 'SC',
  'south dakota': 'SD',
  tennessee: 'TN',
  texas: 'TX',
  utah: 'UT',
  vermont: 'VT',
  virginia: 'VA',
  washington: 'WA',
  'west virginia': 'WV',
  wisconsin: 'WI',
  wyoming: 'WY',
};

const VALID_US_STATE_CODES = new Set(Object.values(US_STATE_NAME_TO_CODE));

export function normalizeUsStateCode(rawValue: string | null | undefined): string {
  if (!rawValue) {
    return '';
  }

  const trimmed = rawValue.trim();
  if (!trimmed) {
    return '';
  }

  const upper = trimmed.toUpperCase();
  if (upper.length === 2 && VALID_US_STATE_CODES.has(upper)) {
    return upper;
  }

  const mappedFromName = US_STATE_NAME_TO_CODE[trimmed.toLowerCase()];
  if (mappedFromName) {
    return mappedFromName;
  }

  const parenMatch = /\(([A-Za-z]{2})\)$/.exec(trimmed);
  if (parenMatch?.[1]) {
    const innerCode = parenMatch[1].toUpperCase();
    if (VALID_US_STATE_CODES.has(innerCode)) {
      return innerCode;
    }
  }

  return trimmed;
}
