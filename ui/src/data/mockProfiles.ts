import {
  ENTITY_TYPE,
  PROFILE_STATUS,
  PSV_STATUS,
  SYNC_STATUS,
  USER_ROLE,
  type EntityType,
  type ProfileStatus,
  type PsvStatus,
  type SyncStatus,
  type UserRole,
} from '../types/constants';

export const EXPIRATION_RISK = {
  NONE: 'none',
  WITHIN_30D: 'within_30d',
  WITHIN_60D: 'within_60d',
  WITHIN_90D: 'within_90d',
  EXPIRED: 'expired',
} as const;

export type ExpirationRisk =
  (typeof EXPIRATION_RISK)[keyof typeof EXPIRATION_RISK];

export const ACCREDITATION_BODY = {
  CARF: 'CARF',
  TJC: 'TJC',
  NCQA: 'NCQA',
  MDCH: 'MDCH',
  COA: 'COA',
  NONE: 'Not Accredited',
} as const;

export type AccreditationBody =
  (typeof ACCREDITATION_BODY)[keyof typeof ACCREDITATION_BODY];

export const AUDIT_ACTION_TYPE = {
  CREATE: 'Create',
  UPDATE: 'Update',
  PSV_VERIFY: 'PSV Verify',
  SALESFORCE_PULL: 'Salesforce Pull',
  SALESFORCE_PUSH: 'Salesforce Push',
  SALESFORCE_SYNC_FAILED: 'Sync Failed',
  CATALOG_SYNC: 'Catalog Sync',
  DELETE: 'Admin Delete',
} as const;

export type AuditActionType =
  (typeof AUDIT_ACTION_TYPE)[keyof typeof AUDIT_ACTION_TYPE];

export interface PractitionerProfileRecord {
  id: string;
  fullName: string;
  email: string;
  npi: string;
  taxIdClear: string;
  taxIdMasked: string;
  specialty: string;
  credentialTitle: string;
  laraLicenseNumber: string;
  laraExpirationDate: string;
  expirationRisk: ExpirationRisk;
  completedSteps: number;
  totalSteps: number;
  profileStatus: ProfileStatus;
  psvStatus: PsvStatus;
  psvWindowDaysLeft?: number;
  syncStatus: SyncStatus;
  salesforceProfileId?: string;
  lastSyncedLabel?: string;
  editLocked?: boolean;
  updatedAgoLabel: string;
}

export interface OrganizationProfileRecord {
  id: string;
  organizationName: string;
  primaryContactName: string;
  primaryContactTitle: string;
  cityCounty: string;
  einClear: string;
  einMasked: string;
  orgNpi: string;
  siteCount: number;
  directServiceCount: number;
  siteNamesSummary: string;
  isLicensedFacility: boolean;
  accreditationBody: AccreditationBody;
  accreditationBadgeLabel: string;
  requiredDocsActiveCount: number;
  requiredDocsTotalCount: number;
  requiredDocsSummary: string;
  expirationRisk: ExpirationRisk;
  completedSteps: number;
  totalSteps: number;
  profileStatus: ProfileStatus;
  psvStatus: PsvStatus;
  syncStatus: SyncStatus;
  salesforceProfileId?: string;
  lastSyncedLabel?: string;
  editLocked?: boolean;
  updatedAgoLabel: string;
}

export interface AuditFieldDiff {
  fieldApiName: string;
  beforeValue: string;
  afterValue: string;
}

export interface AuditTrailEventRecord {
  id: string;
  timestampIso: string;
  timestampRelative: string;
  actorName: string;
  actorRole: UserRole;
  actionType: AuditActionType;
  entityType: EntityType | 'System';
  entityId: string;
  entityLabel: string;
  summary: string;
  reason?: string;
  correlationId?: string;
  sha256Hash?: string;
  fieldDiffs?: readonly AuditFieldDiff[];
  changeLogLines?: readonly string[];
  dotTone: 'tertiary' | 'success' | 'error' | 'primary' | 'warning';
}

export const SEED_PRACTITIONERS: readonly PractitionerProfileRecord[] = [
  {
    id: 'prac-ebony-reynolds',
    fullName: 'Ebony Reynolds',
    email: 'ebony.reynolds@detroitwayne.org',
    npi: '1124391891',
    taxIdClear: '384-92-2043',
    taxIdMasked: '•••-••-2043',
    specialty: 'Social Worker',
    credentialTitle: 'CSW',
    laraLicenseNumber: '6801094821',
    laraExpirationDate: '2028-02-15',
    expirationRisk: EXPIRATION_RISK.NONE,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.PUBLISHED,
    psvStatus: PSV_STATUS.COMPLETE,
    syncStatus: SYNC_STATUS.SYNCED,
    salesforceProfileId: 'a20BZ000001sVvXYAU',
    lastSyncedLabel: 'Synced • Today 10:14 AM',
    updatedAgoLabel: '14m ago',
  },
  {
    id: 'prac-marissa-preston',
    fullName: 'Marissa Preston',
    email: 'm.preston@oaklandcmh.org',
    npi: '1487203914',
    taxIdClear: '419-55-8812',
    taxIdMasked: '•••-••-8812',
    specialty: 'Adult Psych',
    credentialTitle: 'MD',
    laraLicenseNumber: '4301105298',
    laraExpirationDate: '2027-09-30',
    expirationRisk: EXPIRATION_RISK.NONE,
    completedSteps: 4,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.DRAFT,
    psvStatus: PSV_STATUS.IN_PROGRESS,
    syncStatus: SYNC_STATUS.NOT_SYNCED,
    updatedAgoLabel: '4m ago',
  },
  {
    id: 'prac-alexis-mitchell',
    fullName: 'Dr. Alexis Mitchell',
    email: 'amitchell@network180.org',
    npi: '1938472015',
    taxIdClear: '502-18-5519',
    taxIdMasked: '•••-••-5519',
    specialty: 'Child Psych',
    credentialTitle: 'DO',
    laraLicenseNumber: '5101048290',
    laraExpirationDate: '2028-06-30',
    expirationRisk: EXPIRATION_RISK.NONE,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.COMPLETED,
    psvStatus: PSV_STATUS.COMPLETE,
    syncStatus: SYNC_STATUS.NOT_SYNCED,
    updatedAgoLabel: '19m ago',
  },
  {
    id: 'prac-marcus-vance',
    fullName: 'Marcus Vance, PhD',
    email: 'mvance@washtenawcmh.org',
    npi: '1982746105',
    taxIdClear: '621-40-3190',
    taxIdMasked: '•••-••-3190',
    specialty: 'Adult Psych',
    credentialTitle: 'LP',
    laraLicenseNumber: '6301014833',
    laraExpirationDate: '2026-12-28',
    expirationRisk: EXPIRATION_RISK.WITHIN_30D,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.PUBLISHED,
    psvStatus: PSV_STATUS.COMPLETE,
    psvWindowDaysLeft: 18,
    syncStatus: SYNC_STATUS.SYNCED,
    salesforceProfileId: 'a20BZ000001sVw8YAE',
    lastSyncedLabel: 'Synced • Dec 04',
    updatedAgoLabel: '2h ago',
  },
  {
    id: 'prac-tariq-mansour',
    fullName: 'Dr. Tariq Mansour',
    email: 'tmansour@geneseehealth.org',
    npi: '1740829514',
    taxIdClear: '735-29-9041',
    taxIdMasked: '•••-••-9041',
    specialty: 'SUD Detox',
    credentialTitle: 'MD',
    laraLicenseNumber: '4301089122',
    laraExpirationDate: '2028-03-31',
    expirationRisk: EXPIRATION_RISK.NONE,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.COMPLETED,
    psvStatus: PSV_STATUS.COMPLETE,
    psvWindowDaysLeft: 42,
    syncStatus: SYNC_STATUS.FAILED,
    updatedAgoLabel: '41m ago',
  },
  {
    id: 'prac-priya-nair',
    fullName: 'Priya Nair, LMSW',
    email: 'pnair@macombcmh.org',
    npi: '1659402381',
    taxIdClear: '812-34-7721',
    taxIdMasked: '•••-••-7721',
    specialty: 'Co-occurring',
    credentialTitle: 'CAADC',
    laraLicenseNumber: '6801112944',
    laraExpirationDate: '2027-08-15',
    expirationRisk: EXPIRATION_RISK.NONE,
    completedSteps: 5,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.AMENDMENT_DRAFT,
    psvStatus: PSV_STATUS.IN_PROGRESS,
    syncStatus: SYNC_STATUS.EDIT_LOCKED,
    salesforceProfileId: 'a20BZ000001sVx2YAU',
    editLocked: true,
    updatedAgoLabel: '1h ago',
  },
  {
    id: 'prac-claire-kowalczyk',
    fullName: 'Claire Kowalczyk, BCBA',
    email: 'ckowalczyk@lakeshorecare.org',
    npi: '1938472610',
    taxIdClear: '391-74-6620',
    taxIdMasked: '•••-••-6620',
    specialty: 'Child Psych',
    credentialTitle: 'BCBA',
    laraLicenseNumber: '4101007812',
    laraExpirationDate: '2027-01-22',
    expirationRisk: EXPIRATION_RISK.WITHIN_60D,
    completedSteps: 5,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.DRAFT,
    psvStatus: PSV_STATUS.IN_PROGRESS,
    syncStatus: SYNC_STATUS.NOT_SYNCED,
    updatedAgoLabel: '2h ago',
  },
  {
    id: 'prac-david-okonkwo',
    fullName: 'Dr. David Okonkwo',
    email: 'dokonkwo@ceicmh.org',
    npi: '1528394011',
    taxIdClear: '447-81-1904',
    taxIdMasked: '•••-••-1904',
    specialty: 'Adult Psych',
    credentialTitle: 'MD',
    laraLicenseNumber: '4301092041',
    laraExpirationDate: '2028-11-30',
    expirationRisk: EXPIRATION_RISK.NONE,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.PUBLISHED,
    psvStatus: PSV_STATUS.COMPLETE,
    syncStatus: SYNC_STATUS.SYNCED,
    salesforceProfileId: 'a20BZ000001sVy1YAU',
    lastSyncedLabel: 'Synced • Dec 02',
    updatedAgoLabel: '1d ago',
  },
  {
    id: 'prac-sarah-lindqvist',
    fullName: 'Sarah Lindqvist, LPC',
    email: 'slindqvist@northernlakes.org',
    npi: '1884720193',
    taxIdClear: '519-02-4481',
    taxIdMasked: '•••-••-4481',
    specialty: 'Co-occurring',
    credentialTitle: 'LPC',
    laraLicenseNumber: '6401038219',
    laraExpirationDate: '2026-11-15',
    expirationRisk: EXPIRATION_RISK.EXPIRED,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.IN_REVIEW,
    psvStatus: PSV_STATUS.EXPIRED_LICENSURE,
    syncStatus: SYNC_STATUS.NOT_SYNCED,
    updatedAgoLabel: '3h ago',
  },
  {
    id: 'prac-jordan-alvarez',
    fullName: 'Jordan Alvarez, NP',
    email: 'jalvarez@swmbh.org',
    npi: '1349012847',
    taxIdClear: '604-93-7152',
    taxIdMasked: '•••-••-7152',
    specialty: 'SUD Detox',
    credentialTitle: 'PMHNP',
    laraLicenseNumber: '4704319201',
    laraExpirationDate: '2027-02-28',
    expirationRisk: EXPIRATION_RISK.WITHIN_90D,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.COMPLETED,
    psvStatus: PSV_STATUS.COMPLETE,
    syncStatus: SYNC_STATUS.NOT_SYNCED,
    updatedAgoLabel: '4h ago',
  },
  {
    id: 'prac-monica-chen',
    fullName: 'Monica Chen, LMSW',
    email: 'mchen@kazoocmh.org',
    npi: '1290481725',
    taxIdClear: '718-66-3902',
    taxIdMasked: '•••-••-3902',
    specialty: 'Social Worker',
    credentialTitle: 'LMSW',
    laraLicenseNumber: '6801100492',
    laraExpirationDate: '2028-09-30',
    expirationRisk: EXPIRATION_RISK.NONE,
    completedSteps: 3,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.DRAFT,
    psvStatus: PSV_STATUS.NOT_STARTED,
    syncStatus: SYNC_STATUS.NOT_SYNCED,
    updatedAgoLabel: '5h ago',
  },
  {
    id: 'prac-kevin-patel',
    fullName: 'Dr. Kevin Patel',
    email: 'kpatel@saginawcmh.org',
    npi: '1673920418',
    taxIdClear: '892-14-5083',
    taxIdMasked: '•••-••-5083',
    specialty: 'Adult Psych',
    credentialTitle: 'DO',
    laraLicenseNumber: '5101059201',
    laraExpirationDate: '2028-04-30',
    expirationRisk: EXPIRATION_RISK.NONE,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.PUBLISHED,
    psvStatus: PSV_STATUS.COMPLETE,
    syncStatus: SYNC_STATUS.SYNCED,
    salesforceProfileId: 'a20BZ000001sVz9YAU',
    lastSyncedLabel: 'Synced • Dec 01',
    updatedAgoLabel: '2d ago',
  },
];

export const SEED_ORGANIZATIONS: readonly OrganizationProfileRecord[] = [
  {
    id: 'org-great-lakes-bh',
    organizationName: 'Great Lakes Behavioral Health Network',
    primaryContactName: 'John Smith',
    primaryContactTitle: 'Credentialing Contact',
    cityCounty: 'Lansing / Ingham',
    einClear: '38-2914821',
    einMasked: '••-•••4821',
    orgNpi: '1093847561',
    siteCount: 4,
    directServiceCount: 9,
    siteNamesSummary: 'Lansing Main, Grand Rapids North, Kalamazoo West, Flint East',
    isLicensedFacility: true,
    accreditationBody: ACCREDITATION_BODY.CARF,
    accreditationBadgeLabel: 'CARF • Active',
    requiredDocsActiveCount: 6,
    requiredDocsTotalCount: 6,
    requiredDocsSummary: '6/6 Active',
    expirationRisk: EXPIRATION_RISK.NONE,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.PUBLISHED,
    psvStatus: PSV_STATUS.COMPLETE,
    syncStatus: SYNC_STATUS.SYNCED,
    salesforceProfileId: 'a20BZ000001sOrg1AU',
    lastSyncedLabel: 'Synced • Today 09:42 AM',
    updatedAgoLabel: '22m ago',
  },
  {
    id: 'org-detroit-recovery',
    organizationName: 'Detroit Community Recovery Center',
    primaryContactName: 'Angela Carter',
    primaryContactTitle: 'Program Director',
    cityCounty: 'Detroit / Wayne',
    einClear: '38-4107309',
    einMasked: '••-•••7309',
    orgNpi: '1582910432',
    siteCount: 2,
    directServiceCount: 5,
    siteNamesSummary: 'Midtown Detroit, Dearborn Heights',
    isLicensedFacility: true,
    accreditationBody: ACCREDITATION_BODY.MDCH,
    accreditationBadgeLabel: 'MDCH • Expiring 18d',
    requiredDocsActiveCount: 4,
    requiredDocsTotalCount: 6,
    requiredDocsSummary: '4/6 Pending',
    expirationRisk: EXPIRATION_RISK.WITHIN_30D,
    completedSteps: 3,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.DRAFT,
    psvStatus: PSV_STATUS.IN_PROGRESS,
    syncStatus: SYNC_STATUS.NOT_SYNCED,
    updatedAgoLabel: '35m ago',
  },
  {
    id: 'org-huron-valley',
    organizationName: 'Huron Valley Outpatient Clinic',
    primaryContactName: 'Robert Chen',
    primaryContactTitle: 'Compliance Lead',
    cityCounty: 'Ann Arbor / Washtenaw',
    einClear: '38-4481194',
    einMasked: '••-•••1194',
    orgNpi: '1847209153',
    siteCount: 1,
    directServiceCount: 4,
    siteNamesSummary: 'Ann Arbor Huron Pkwy',
    isLicensedFacility: true,
    accreditationBody: ACCREDITATION_BODY.TJC,
    accreditationBadgeLabel: 'TJC • Active',
    requiredDocsActiveCount: 6,
    requiredDocsTotalCount: 6,
    requiredDocsSummary: '6/6 Active',
    expirationRisk: EXPIRATION_RISK.NONE,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.COMPLETED,
    psvStatus: PSV_STATUS.COMPLETE,
    syncStatus: SYNC_STATUS.NOT_SYNCED,
    updatedAgoLabel: '1h ago',
  },
  {
    id: 'org-washtenaw-crisis',
    organizationName: 'Washtenaw Crisis & Stabilization',
    primaryContactName: 'Brenda Miller',
    primaryContactTitle: 'Operations VP',
    cityCounty: 'Ypsilanti / Washtenaw',
    einClear: '38-3926640',
    einMasked: '••-•••6640',
    orgNpi: '1294857301',
    siteCount: 3,
    directServiceCount: 7,
    siteNamesSummary: 'Ypsilanti East, Ann Arbor South, Chelsea Clinic',
    isLicensedFacility: true,
    accreditationBody: ACCREDITATION_BODY.NCQA,
    accreditationBadgeLabel: 'NCQA • Active',
    requiredDocsActiveCount: 5,
    requiredDocsTotalCount: 6,
    requiredDocsSummary: '5/6 • Cyber <30d',
    expirationRisk: EXPIRATION_RISK.WITHIN_30D,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.PUBLISHED,
    psvStatus: PSV_STATUS.COMPLETE,
    syncStatus: SYNC_STATUS.SYNCED,
    salesforceProfileId: 'a20BZ000001sOrg4AE',
    lastSyncedLabel: 'Synced • Dec 03',
    updatedAgoLabel: '3h ago',
  },
  {
    id: 'org-northern-michigan-sud',
    organizationName: 'Northern Michigan SUD Alliance',
    primaryContactName: "Kevin O'Connor",
    primaryContactTitle: 'Admin Lead',
    cityCounty: 'Traverse City / Grand Traverse',
    einClear: '38-5183058',
    einMasked: '••-•••3058',
    orgNpi: '1739204816',
    siteCount: 2,
    directServiceCount: 6,
    siteNamesSummary: 'Traverse City, Petoskey',
    isLicensedFacility: false,
    accreditationBody: ACCREDITATION_BODY.NONE,
    accreditationBadgeLabel: 'Not Accredited',
    requiredDocsActiveCount: 5,
    requiredDocsTotalCount: 6,
    requiredDocsSummary: '5/6 • W-9 Expired',
    expirationRisk: EXPIRATION_RISK.EXPIRED,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.IN_REVIEW,
    psvStatus: PSV_STATUS.IN_PROGRESS,
    syncStatus: SYNC_STATUS.EDIT_LOCKED,
    editLocked: true,
    updatedAgoLabel: '4h ago',
  },
  {
    id: 'org-oakland-child-guidance',
    organizationName: 'Oakland Child & Family Guidance',
    primaryContactName: 'Elena Rodriguez',
    primaryContactTitle: 'Director of Credentialing',
    cityCounty: 'Pontiac / Oakland',
    einClear: '38-2049182',
    einMasked: '••-•••9182',
    orgNpi: '1402938471',
    siteCount: 3,
    directServiceCount: 8,
    siteNamesSummary: 'Pontiac Hub, Royal Oak, Novi West',
    isLicensedFacility: true,
    accreditationBody: ACCREDITATION_BODY.COA,
    accreditationBadgeLabel: 'COA • Active',
    requiredDocsActiveCount: 6,
    requiredDocsTotalCount: 6,
    requiredDocsSummary: '6/6 Active',
    expirationRisk: EXPIRATION_RISK.NONE,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.PUBLISHED,
    psvStatus: PSV_STATUS.COMPLETE,
    syncStatus: SYNC_STATUS.SYNCED,
    salesforceProfileId: 'a20BZ000001sOrg6AU',
    lastSyncedLabel: 'Synced • Dec 02',
    updatedAgoLabel: '6h ago',
  },
  {
    id: 'org-kalamazoo-integrated',
    organizationName: 'Kalamazoo Integrated Behavioral Services',
    primaryContactName: 'Denise Foster',
    primaryContactTitle: 'VP Quality',
    cityCounty: 'Kalamazoo / Kalamazoo',
    einClear: '38-6192045',
    einMasked: '••-•••2045',
    orgNpi: '1664829103',
    siteCount: 2,
    directServiceCount: 5,
    siteNamesSummary: 'Kalamazoo Central, Portage South',
    isLicensedFacility: true,
    accreditationBody: ACCREDITATION_BODY.CARF,
    accreditationBadgeLabel: 'CARF • Active',
    requiredDocsActiveCount: 6,
    requiredDocsTotalCount: 6,
    requiredDocsSummary: '6/6 Active',
    expirationRisk: EXPIRATION_RISK.WITHIN_60D,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.COMPLETED,
    psvStatus: PSV_STATUS.COMPLETE,
    syncStatus: SYNC_STATUS.FAILED,
    updatedAgoLabel: '1d ago',
  },
  {
    id: 'org-upper-peninsula-care',
    organizationName: 'Upper Peninsula Wellness Partners',
    primaryContactName: 'Thomas Niemi',
    primaryContactTitle: 'Executive Director',
    cityCounty: 'Marquette / Marquette',
    einClear: '38-7739104',
    einMasked: '••-•••9104',
    orgNpi: '1192837465',
    siteCount: 5,
    directServiceCount: 11,
    siteNamesSummary: 'Marquette, Escanaba, Houghton, Sault Ste. Marie, Ironwood',
    isLicensedFacility: true,
    accreditationBody: ACCREDITATION_BODY.TJC,
    accreditationBadgeLabel: 'TJC • Active',
    requiredDocsActiveCount: 6,
    requiredDocsTotalCount: 6,
    requiredDocsSummary: '6/6 Active',
    expirationRisk: EXPIRATION_RISK.NONE,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.PUBLISHED,
    psvStatus: PSV_STATUS.COMPLETE,
    syncStatus: SYNC_STATUS.SYNCED,
    salesforceProfileId: 'a20BZ000001sOrg8AU',
    lastSyncedLabel: 'Synced • Nov 30',
    updatedAgoLabel: '2d ago',
  },
  {
    id: 'org-saginaw-bay-rehab',
    organizationName: 'Saginaw Bay Behavioral & Rehab',
    primaryContactName: 'Patricia Holmes',
    primaryContactTitle: 'Compliance Coordinator',
    cityCounty: 'Saginaw / Saginaw',
    einClear: '38-8820147',
    einMasked: '••-•••0147',
    orgNpi: '1902837461',
    siteCount: 2,
    directServiceCount: 4,
    siteNamesSummary: 'Saginaw Main, Bay City Annex',
    isLicensedFacility: false,
    accreditationBody: ACCREDITATION_BODY.NONE,
    accreditationBadgeLabel: 'Not Accredited',
    requiredDocsActiveCount: 3,
    requiredDocsTotalCount: 6,
    requiredDocsSummary: '3/6 Pending',
    expirationRisk: EXPIRATION_RISK.WITHIN_90D,
    completedSteps: 2,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.DRAFT,
    psvStatus: PSV_STATUS.NOT_STARTED,
    syncStatus: SYNC_STATUS.NOT_SYNCED,
    updatedAgoLabel: '3d ago',
  },
  {
    id: 'org-macomb-autism-network',
    organizationName: 'Macomb Autism & ABA Network',
    primaryContactName: 'Samuel Park',
    primaryContactTitle: 'Operations Director',
    cityCounty: 'Warren / Macomb',
    einClear: '38-9104726',
    einMasked: '••-•••4726',
    orgNpi: '1482019384',
    siteCount: 2,
    directServiceCount: 3,
    siteNamesSummary: 'Warren Center, Sterling Heights',
    isLicensedFacility: true,
    accreditationBody: ACCREDITATION_BODY.CARF,
    accreditationBadgeLabel: 'CARF • Active',
    requiredDocsActiveCount: 6,
    requiredDocsTotalCount: 6,
    requiredDocsSummary: '6/6 Active',
    expirationRisk: EXPIRATION_RISK.NONE,
    completedSteps: 6,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.PUBLISHED,
    psvStatus: PSV_STATUS.COMPLETE,
    syncStatus: SYNC_STATUS.SYNCED,
    salesforceProfileId: 'a20BZ000001sOrg10U',
    lastSyncedLabel: 'Synced • Nov 29',
    updatedAgoLabel: '3d ago',
  },
  {
    id: 'org-flint-community-clinic',
    organizationName: 'Flint Community Behavioral Clinic',
    primaryContactName: 'Lydia Washington',
    primaryContactTitle: 'Medical Staff Coordinator',
    cityCounty: 'Flint / Genesee',
    einClear: '38-3391820',
    einMasked: '••-•••1820',
    orgNpi: '1758293014',
    siteCount: 1,
    directServiceCount: 5,
    siteNamesSummary: 'Flint Downtown Clinic',
    isLicensedFacility: true,
    accreditationBody: ACCREDITATION_BODY.NCQA,
    accreditationBadgeLabel: 'NCQA • Active',
    requiredDocsActiveCount: 5,
    requiredDocsTotalCount: 6,
    requiredDocsSummary: '5/6 • Prof Liab <60d',
    expirationRisk: EXPIRATION_RISK.WITHIN_60D,
    completedSteps: 5,
    totalSteps: 6,
    profileStatus: PROFILE_STATUS.AMENDMENT_DRAFT,
    psvStatus: PSV_STATUS.IN_PROGRESS,
    syncStatus: SYNC_STATUS.EDIT_LOCKED,
    salesforceProfileId: 'a20BZ000001sOrg11U',
    editLocked: true,
    updatedAgoLabel: '4d ago',
  },
];

export const SEED_AUDIT_EVENTS: readonly AuditTrailEventRecord[] = [
  {
    id: 'audit-1',
    timestampIso: '2026-12-08T16:15:00Z',
    timestampRelative: '6m ago • LARA License Check',
    actorName: 'Priya V.',
    actorRole: USER_ROLE.PSV_VERIFIER,
    actionType: AUDIT_ACTION_TYPE.PSV_VERIFY,
    entityType: ENTITY_TYPE.PRACTITIONER,
    entityId: 'prac-ebony-reynolds',
    entityLabel: 'Ebony Reynolds',
    summary: 'Priya V. updated Practitioner PSV for Ebony Reynolds',
    dotTone: 'tertiary',
  },
  {
    id: 'audit-2',
    timestampIso: '2026-12-08T15:59:00Z',
    timestampRelative: '22m ago • Composite API 200',
    actorName: 'Aswin Admin',
    actorRole: USER_ROLE.SUPER_ADMIN,
    actionType: AUDIT_ACTION_TYPE.SALESFORCE_PUSH,
    entityType: ENTITY_TYPE.ORGANIZATION,
    entityId: 'org-great-lakes-bh',
    entityLabel: 'Great Lakes Behavioral Health Network',
    summary: 'Aswin Admin pushed Great Lakes Behavioral Health Network to Salesforce SIT',
    dotTone: 'success',
  },
  {
    id: 'audit-3',
    timestampIso: '2026-12-08T15:40:00Z',
    timestampRelative: '41m ago • Missing DEA PDF',
    actorName: 'System Sync',
    actorRole: USER_ROLE.CREDENTIALING_ADMIN,
    actionType: AUDIT_ACTION_TYPE.SALESFORCE_SYNC_FAILED,
    entityType: ENTITY_TYPE.PRACTITIONER,
    entityId: 'prac-tariq-mansour',
    entityLabel: 'Dr. Tariq Mansour',
    summary: 'Salesforce Composite Sync failed for Dr. Tariq Mansour',
    dotTone: 'error',
  },
  {
    id: 'audit-4',
    timestampIso: '2026-12-08T15:10:00Z',
    timestampRelative: '1h ago • Exp. 2028-04-01',
    actorName: 'Hannah K.',
    actorRole: USER_ROLE.CVO_SPECIALIST,
    actionType: AUDIT_ACTION_TYPE.UPDATE,
    entityType: ENTITY_TYPE.ORGANIZATION,
    entityId: 'org-huron-valley',
    entityLabel: 'Huron Valley Outpatient Clinic',
    summary: 'Hannah K. uploaded TJC Accreditation PDF for Huron Valley Outpatient Clinic',
    dotTone: 'primary',
  },
  {
    id: 'audit-5',
    timestampIso: '2026-12-08T14:15:00Z',
    timestampRelative: '2h ago • HIPAA Audit Logged',
    actorName: 'System Monitor',
    actorRole: USER_ROLE.COMPLIANCE_AUDITOR,
    actionType: AUDIT_ACTION_TYPE.UPDATE,
    entityType: ENTITY_TYPE.PRACTITIONER,
    entityId: 'prac-marcus-vance',
    entityLabel: 'Marcus Vance, PhD',
    summary: 'Automated 30-day expiration alert triggered for Marcus Vance, PhD',
    dotTone: 'warning',
  },
];

// =========================================================================
// Document Vault Seed Data
// =========================================================================

export const VAULT_DOC_CATEGORY = {
  CVO_APPLICATION: 'CVO Application Docs',
  PSV_VERIFICATION: 'PSV Verification Docs',
} as const;

export type VaultDocCategory =
  (typeof VAULT_DOC_CATEGORY)[keyof typeof VAULT_DOC_CATEGORY];

export const VAULT_SF_SYNC_STATE = {
  SYNCED: 'Synced to ContentVersion',
  PENDING: 'Pending Push',
  SUPERSEDED: 'Superseded',
} as const;

export type VaultSfSyncState =
  (typeof VAULT_SF_SYNC_STATE)[keyof typeof VAULT_SF_SYNC_STATE];

export interface VaultDocumentRecord {
  id: string;
  fileName: string;
  sizeBytes: number;
  sha256Short: string;
  ucDocumentType: string;
  category: VaultDocCategory;
  ownerEntityType: EntityType;
  ownerEntityId: string;
  ownerEntityName: string;
  expirationDate: string;
  expirationRisk: ExpirationRisk;
  statusLabel: string;
  sfSyncState: VaultSfSyncState;
  sfContentVersionId?: string;
  isSuperseded: boolean;
  supersededById?: string;
  base64Hydrated: boolean;
  uploadedAtIso: string;
}

export const SEED_VAULT_DOCUMENTS: readonly VaultDocumentRecord[] = [
  {
    id: 'doc-vault-001',
    fileName: 'LARA-Ebony-License.pdf',
    sizeBytes: 421_888,
    sha256Short: '9f84...c21a',
    ucDocumentType: 'LARA License',
    category: VAULT_DOC_CATEGORY.CVO_APPLICATION,
    ownerEntityType: ENTITY_TYPE.PRACTITIONER,
    ownerEntityId: 'prac-ebony-reynolds',
    ownerEntityName: 'Ebony Reynolds, LMSW',
    expirationDate: '2026-12-26',
    expirationRisk: EXPIRATION_RISK.WITHIN_30D,
    statusLabel: 'Expiring in 18d',
    sfSyncState: VAULT_SF_SYNC_STATE.SYNCED,
    sfContentVersionId: '068BZ000002FGclYAG',
    isSuperseded: false,
    base64Hydrated: true,
    uploadedAtIso: '2026-12-06T14:20:00Z',
  },
  {
    id: 'doc-vault-002',
    fileName: 'GreatLakes-COI-2026.pdf',
    sizeBytes: 700_416,
    sha256Short: '4b12...a09e',
    ucDocumentType: 'Certificate of Liability',
    category: VAULT_DOC_CATEGORY.CVO_APPLICATION,
    ownerEntityType: ENTITY_TYPE.ORGANIZATION,
    ownerEntityId: 'org-great-lakes',
    ownerEntityName: 'Great Lakes Behavioral Health Network',
    expirationDate: '2027-03-29',
    expirationRisk: EXPIRATION_RISK.NONE,
    statusLabel: 'Active',
    sfSyncState: VAULT_SF_SYNC_STATE.SYNCED,
    sfContentVersionId: '068BZ000002H9mQAS',
    isSuperseded: false,
    base64Hydrated: true,
    uploadedAtIso: '2026-12-05T11:10:00Z',
  },
  {
    id: 'doc-vault-003',
    fileName: 'Preston-W9-Signed.pdf',
    sizeBytes: 202_752,
    sha256Short: '7c31...d44b',
    ucDocumentType: 'W9',
    category: VAULT_DOC_CATEGORY.CVO_APPLICATION,
    ownerEntityType: ENTITY_TYPE.PRACTITIONER,
    ownerEntityId: 'prac-marissa-preston',
    ownerEntityName: 'Marissa Preston, MD',
    expirationDate: '',
    expirationRisk: EXPIRATION_RISK.NONE,
    statusLabel: 'Active',
    sfSyncState: VAULT_SF_SYNC_STATE.PENDING,
    isSuperseded: false,
    base64Hydrated: true,
    uploadedAtIso: '2026-12-08T09:15:00Z',
  },
  {
    id: 'doc-vault-004',
    fileName: 'Vance-SAM-Check-2026.pdf',
    sizeBytes: 317_440,
    sha256Short: '2d19...88ef',
    ucDocumentType: 'SAM.gov Check',
    category: VAULT_DOC_CATEGORY.PSV_VERIFICATION,
    ownerEntityType: ENTITY_TYPE.PRACTITIONER,
    ownerEntityId: 'prac-marcus-vance',
    ownerEntityName: 'Marcus Vance, PhD',
    expirationDate: '2027-02-20',
    expirationRisk: EXPIRATION_RISK.WITHIN_90D,
    statusLabel: 'Expiring in 74d',
    sfSyncState: VAULT_SF_SYNC_STATE.SYNCED,
    sfContentVersionId: '068BZ000002K8pRTY',
    isSuperseded: false,
    base64Hydrated: true,
    uploadedAtIso: '2026-12-04T16:40:00Z',
  },
  {
    id: 'doc-vault-005',
    fileName: 'DetroitRecovery-Malpractice-2025.pdf',
    sizeBytes: 1_245_184,
    sha256Short: '8a01...e37c',
    ucDocumentType: 'Professional Liability',
    category: VAULT_DOC_CATEGORY.CVO_APPLICATION,
    ownerEntityType: ENTITY_TYPE.ORGANIZATION,
    ownerEntityId: 'org-detroit-recovery',
    ownerEntityName: 'Detroit Community Recovery Center',
    expirationDate: '2026-11-30',
    expirationRisk: EXPIRATION_RISK.EXPIRED,
    statusLabel: 'Expired',
    sfSyncState: VAULT_SF_SYNC_STATE.PENDING,
    isSuperseded: false,
    base64Hydrated: false,
    uploadedAtIso: '2025-11-30T10:00:00Z',
  },
  {
    id: 'doc-vault-006',
    fileName: 'HuronValley-OIG-Check-2026.pdf',
    sizeBytes: 289_792,
    sha256Short: '5e22...91b0',
    ucDocumentType: 'Office of Inspector General Check',
    category: VAULT_DOC_CATEGORY.PSV_VERIFICATION,
    ownerEntityType: ENTITY_TYPE.ORGANIZATION,
    ownerEntityId: 'org-huron-valley',
    ownerEntityName: 'Huron Valley Outpatient Clinic',
    expirationDate: '2027-01-25',
    expirationRisk: EXPIRATION_RISK.WITHIN_60D,
    statusLabel: 'Expiring in 48d',
    sfSyncState: VAULT_SF_SYNC_STATE.SYNCED,
    sfContentVersionId: '068BZ000002M4wPLQ',
    isSuperseded: false,
    base64Hydrated: true,
    uploadedAtIso: '2026-12-02T15:20:00Z',
  },
];

// =========================================================================
// Enterprise Staff Users Seed Data
// =========================================================================

export interface StaffUserRecord {
  id: string;
  fullName: string;
  initials: string;
  email: string;
  password?: string;
  department: string;
  role: UserRole;
  lastActiveLabel: string;
  isActive: boolean;
}

export const SEED_STAFF_USERS: readonly StaffUserRecord[] = [
  {
    id: 'usr-01',
    fullName: 'Aswin Admin',
    initials: 'AA',
    email: 'aswin.admin@medisync.org',
    department: 'Platform Security & Architecture',
    role: USER_ROLE.SUPER_ADMIN,
    lastActiveLabel: 'Active now',
    isActive: true,
  },
  {
    id: 'usr-02',
    fullName: 'Hannah Kowalski',
    initials: 'HK',
    email: 'h.kowalski@mdhhs-cvo.org',
    department: 'Region 4 Credentialing Operations',
    role: USER_ROLE.SUPER_ADMIN,
    lastActiveLabel: '14 mins ago',
    isActive: true,
  },
  {
    id: 'usr-03',
    fullName: 'Marcus Vance',
    initials: 'MV',
    email: 'marcus.vance@region4pihp.org',
    department: 'CVO Intake Team',
    role: USER_ROLE.CVO_SPECIALIST,
    lastActiveLabel: '38 mins ago',
    isActive: true,
  },
  {
    id: 'usr-04',
    fullName: 'Priya Patel',
    initials: 'PP',
    email: 'priya.patel@region4pihp.org',
    department: 'Primary Source Verification Unit',
    role: USER_ROLE.PSV_VERIFIER,
    lastActiveLabel: '1 hr ago',
    isActive: true,
  },
  {
    id: 'usr-05',
    fullName: 'Elena Rostova',
    initials: 'ER',
    email: 'elena.rostova@mdhhs-audit.gov',
    department: 'MDHHS Network Compliance',
    role: USER_ROLE.COMPLIANCE_AUDITOR,
    lastActiveLabel: 'Today, 09:15 AM',
    isActive: true,
  },
  {
    id: 'usr-06',
    fullName: 'David Kim',
    initials: 'DK',
    email: 'david.kim@region4pihp.org',
    department: 'Provider Network Relations',
    role: USER_ROLE.CREDENTIALING_ADMIN,
    lastActiveLabel: 'Yesterday',
    isActive: true,
  },
  {
    id: 'usr-07',
    fullName: 'Samantha Reed',
    initials: 'SR',
    email: 'samantha.reed@region4pihp.org',
    department: 'Quality Improvement Oversight',
    role: USER_ROLE.READ_ONLY_VIEWER,
    lastActiveLabel: '2 days ago',
    isActive: true,
  },
];

// =========================================================================
// Salesforce Sync Settings & Dispatch History Seed Data
// =========================================================================

export interface SalesforceSettingsRecord {
  activeEnvironment: 'sit' | 'uat' | 'training' | 'prod';
  baseUrl: string;
  tokenUrl: string;
  apiVersion: string;
  clientId: string;
  clientSecretMasked: string;
  lastVerifiedLabel: string;
  isConnected: boolean;
  serviceListingsCount: number;
  lastServiceCatalogSyncLabel: string;
  accountSitesCount: number;
  lastAccountSitesSyncLabel: string;
}

export const DEFAULT_SALESFORCE_SETTINGS: SalesforceSettingsRecord = {
  activeEnvironment: 'sit',
  baseUrl: 'https://mdhhs--sit.sandbox.my.salesforce.com',
  tokenUrl: 'https://mdhhs--sit.sandbox.my.salesforce.com/services/oauth2/token',
  apiVersion: 'v59.0',
  clientId: '3MVG9pRzvMkjMb6m.MediSync.SIT.OAuthClient',
  clientSecretMasked: '••••••••••••••••••••••••9F4A',
  lastVerifiedLabel: 'Today at 09:42 AM',
  isConnected: true,
  serviceListingsCount: 42,
  lastServiceCatalogSyncLabel: 'Today, 08:15 AM',
  accountSitesCount: 128,
  lastAccountSitesSyncLabel: 'Yesterday, 05:40 PM',
};

export interface SyncDispatchHistoryItem {
  id: string;
  entityType: EntityType;
  entityId: string;
  entityName: string;
  salesforceProfileId: string;
  dispatchTierLabel: string;
  outcomeLabel: string;
  isSuccess: boolean;
  dispatchedAtLabel: string;
}

export const SEED_SYNC_HISTORY: readonly SyncDispatchHistoryItem[] = [
  {
    id: 'sync-hist-001',
    entityType: ENTITY_TYPE.PRACTITIONER,
    entityId: 'prac-ebony-reynolds',
    entityName: 'Ebony Reynolds, LMSW',
    salesforceProfileId: 'a20BZ000001sVvXYAU',
    dispatchTierLabel: 'Tier 1 Composite',
    outcomeLabel: '200 OK • Composite',
    isSuccess: true,
    dispatchedAtLabel: 'Today, 10:14 AM',
  },
  {
    id: 'sync-hist-002',
    entityType: ENTITY_TYPE.ORGANIZATION,
    entityId: 'org-great-lakes',
    entityName: 'Great Lakes Behavioral Health Network',
    salesforceProfileId: 'a20BZ000001sOrg1AU',
    dispatchTierLabel: 'Tier 3 Composite Graph',
    outcomeLabel: '200 OK • Composite Graph',
    isSuccess: true,
    dispatchedAtLabel: 'Today, 09:42 AM',
  },
  {
    id: 'sync-hist-003',
    entityType: ENTITY_TYPE.PRACTITIONER,
    entityId: 'prac-marcus-vance',
    entityName: 'Marcus Vance, PhD',
    salesforceProfileId: 'a20BZ000001sVw8YAE',
    dispatchTierLabel: 'Tier 1 Composite',
    outcomeLabel: '200 OK • Composite',
    isSuccess: true,
    dispatchedAtLabel: 'Dec 04, 04:22 PM',
  },
];

