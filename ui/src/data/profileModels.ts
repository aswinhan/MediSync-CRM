import type {
  EntityType,
  ProfileStatus,
  PsvStatus,
  SyncStatus,
  UserRole,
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
  ACTIVATED: 'Activated',
  DEACTIVATED: 'Deactivated',
  PSV_VERIFY: 'PSV Verify',
  SALESFORCE_PULL: 'Salesforce Pull',
  SALESFORCE_PUSH: 'Salesforce Push',
  SALESFORCE_SYNC_FAILED: 'Sync Failed',
  CATALOG_SYNC: 'Catalog Sync',
  DELETE: 'Admin Delete',
  BACKUP_CREATED: 'Backup Created',
  BACKUP_FAILED: 'Backup Failed',
  DATABASE_RESTORED: 'Database Restored',
  RESTORE_FAILED: 'Restore Failed',
} as const;

export type AuditActionType =
  (typeof AUDIT_ACTION_TYPE)[keyof typeof AUDIT_ACTION_TYPE];

export interface PractitionerProfileRecord {
  id: string;
  fullName: string;
  npi: string;
  taxIdClear: string;
  taxIdMasked: string;
  specialty: string;
  credentialTitle: string;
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
  categoryLabel?: string;
  entityType: EntityType | 'MasterPicklistItem' | 'DatabaseBackup' | 'System';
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

export interface SalesforceSettingsRecord {
  activeEnvironment: 'production';
  baseUrl: string;
  tokenUrl: string;
  apiVersion: string;
  clientId: string;
  clientSecretMasked: string;
  integrationPasswordMasked: string;
  lastVerifiedLabel: string;
  isConnected: boolean;
  serviceListingsCount: number;
  lastServiceCatalogSyncLabel: string;
}
