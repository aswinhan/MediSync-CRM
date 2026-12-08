export const PROFILE_STATUS = {
  DRAFT: 'Draft',
  IN_REVIEW: 'In Review',
  COMPLETED: 'Completed',
  PUBLISHED: 'Published',
  AMENDMENT_DRAFT: 'Amendment Draft',
  READY_TO_SYNC: 'Ready to Sync',
  SYNC_FAILED: 'Sync Failed',
} as const;

export type ProfileStatus = (typeof PROFILE_STATUS)[keyof typeof PROFILE_STATUS];

export const PSV_STATUS = {
  NOT_STARTED: 'Not Started',
  IN_PROGRESS: 'In-Progress',
  COMPLETE: 'Complete',
  EXPIRED_LICENSURE: 'Expired Licensure/Cert',
  EXPIRED: 'Expired',
} as const;

export type PsvStatus = (typeof PSV_STATUS)[keyof typeof PSV_STATUS];

export const SYNC_STATUS = {
  NOT_SYNCED: 'Not Synced',
  SYNCED: 'Synced',
  FAILED: 'Sync Failed',
  EDIT_LOCKED: 'Edit Locked',
} as const;

export type SyncStatus = (typeof SYNC_STATUS)[keyof typeof SYNC_STATUS];

export const DOCUMENT_STATUS = {
  ACTIVE: 'Active',
  EXPIRING_SOON: 'Expiring Soon',
  EXPIRED: 'Expired',
  MISSING: 'Missing',
} as const;

export type DocumentStatus = (typeof DOCUMENT_STATUS)[keyof typeof DOCUMENT_STATUS];

export const DOCUMENT_TYPE = {
  W9: 'W-9',
  DISCLOSURE_FORM: 'Disclosure Form',
  PROFESSIONAL_LIABILITY: 'Professional Liability',
  COMMERCIAL_LIABILITY: 'Commercial Liability',
  WORKERS_COMPENSATION: 'Workers Compensation',
  CYBER_LIABILITY: 'Cyber Liability',
  ACCREDITATION_PROOF: 'Proof of Accreditation',
  CERTIFICATE_OF_LIABILITY: 'Certificate of Liability',
  MALPRACTICE_INSURANCE: 'Malpractice Insurance',
  LARA_LICENSE: 'LARA License',
  RESUME_CV: '5-Year Work History / Resume',
  WORKFORCE_BACKGROUND_CHECK: 'Workforce Background Check',
} as const;

export type DocumentType = (typeof DOCUMENT_TYPE)[keyof typeof DOCUMENT_TYPE];

export const ENTITY_TYPE = {
  PRACTITIONER: 'Practitioner',
  ORGANIZATION: 'Organization',
} as const;

export type EntityType = (typeof ENTITY_TYPE)[keyof typeof ENTITY_TYPE];

export const USER_ROLE = {
  SUPER_ADMIN: 'Super Admin',
  CREDENTIALING_ADMIN: 'Credentialing Admin',
  CVO_SPECIALIST: 'CVO Specialist',
  PSV_VERIFIER: 'PSV Verifier',
  COMPLIANCE_AUDITOR: 'Compliance Auditor',
  READ_ONLY_VIEWER: 'Read-Only Viewer',
} as const;

export type UserRole = (typeof USER_ROLE)[keyof typeof USER_ROLE];

export const SALESFORCE_ENVIRONMENT = {
  SIT: 'sit',
  UAT: 'uat',
  TRAINING: 'training',
  PROD: 'prod',
} as const;

export type SalesforceEnvironment =
  (typeof SALESFORCE_ENVIRONMENT)[keyof typeof SALESFORCE_ENVIRONMENT];

export const SALESFORCE_ENVIRONMENT_LABELS: Record<SalesforceEnvironment, string> = {
  [SALESFORCE_ENVIRONMENT.SIT]: 'SIT Sandbox',
  [SALESFORCE_ENVIRONMENT.UAT]: 'UAT Sandbox',
  [SALESFORCE_ENVIRONMENT.TRAINING]: 'Training',
  [SALESFORCE_ENVIRONMENT.PROD]: 'Production',
};

export const WIZARD_STEP_STATE = {
  NOT_STARTED: 'not_started',
  IN_PROGRESS: 'in_progress',
  COMPLETED: 'completed',
  PSV_REQUIRED: 'psv_required',
  ERROR: 'error',
} as const;

export type WizardStepState = (typeof WIZARD_STEP_STATE)[keyof typeof WIZARD_STEP_STATE];

export const AUTOSAVE_STATE = {
  IDLE: 'idle',
  SAVING: 'saving',
  SAVED: 'saved',
  ERROR: 'error',
} as const;

export type AutosaveState = (typeof AUTOSAVE_STATE)[keyof typeof AUTOSAVE_STATE];

export const CONDITIONAL_PANEL_TONE = {
  INFO: 'info',
  WARNING: 'warning',
} as const;

export type ConditionalPanelTone =
  (typeof CONDITIONAL_PANEL_TONE)[keyof typeof CONDITIONAL_PANEL_TONE];

export const BADGE_VARIANT = {
  VERIFIED: 'verified',
  DRAFT: 'draft',
  ERROR: 'error',
  INFO: 'info',
  PSV: 'psv',
  NEUTRAL: 'neutral',
} as const;

export type BadgeVariant = (typeof BADGE_VARIANT)[keyof typeof BADGE_VARIANT];

export const BUTTON_VARIANT = {
  PRIMARY: 'primary',
  SECONDARY: 'secondary',
  DESTRUCTIVE: 'destructive',
  TERTIARY: 'tertiary',
  GHOST: 'ghost',
} as const;

export type ButtonVariant = (typeof BUTTON_VARIANT)[keyof typeof BUTTON_VARIANT];

export const BUTTON_SIZE = {
  SM: 'sm',
  MD: 'md',
} as const;

export type ButtonSize = (typeof BUTTON_SIZE)[keyof typeof BUTTON_SIZE];

export const APP_NAV_KEY = {
  DASHBOARD: 'dashboard',
  PRACTITIONERS: 'practitioners',
  ORGANIZATIONS: 'organizations',
  DOCUMENTS: 'documents',
  SYNC_QUEUE: 'sync-queue',
  ACTIVITY_AUDIT: 'activity-audit',
  USERS_RBAC: 'users-rbac',
  SALESFORCE_SETTINGS: 'salesforce-settings',
} as const;

export type AppNavKey = (typeof APP_NAV_KEY)[keyof typeof APP_NAV_KEY];

export const ROUTE_PATH = {
  ROOT: '/',
  LOGIN: '/login',
  DASHBOARD: '/dashboard',
  PRACTITIONERS: '/practitioners',
  PRACTITIONER_NEW: '/practitioners/new',
  PRACTITIONER_EDIT: '/practitioners/:id/edit',
  ORGANIZATIONS: '/organizations',
  ORGANIZATION_NEW: '/organizations/new',
  ORGANIZATION_EDIT: '/organizations/:id/edit',
  DOCUMENTS: '/documents',
  SYNC_QUEUE: '/sync-queue',
  AUDIT: '/audit',
  ADMIN_RBAC: '/admin/rbac',
  SALESFORCE_SETTINGS: '/settings/salesforce',
} as const;

export type RoutePath = (typeof ROUTE_PATH)[keyof typeof ROUTE_PATH];
