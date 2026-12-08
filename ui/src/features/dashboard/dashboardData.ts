import {
  ENTITY_TYPE,
  PROFILE_STATUS,
  type EntityType,
  type ProfileStatus,
} from '../../types/constants';

export const KPI_ACCENT_TONE = {
  WARNING: 'warning',
  TERTIARY: 'tertiary',
  ERROR: 'error',
  SUCCESS: 'success',
} as const;

export type KpiAccentTone = (typeof KPI_ACCENT_TONE)[keyof typeof KPI_ACCENT_TONE];

export const AUDIT_DOT_TONE = {
  TERTIARY: 'tertiary',
  SUCCESS: 'success',
  ERROR: 'error',
  PRIMARY: 'primary',
  WARNING: 'warning',
} as const;

export type AuditDotTone = (typeof AUDIT_DOT_TONE)[keyof typeof AUDIT_DOT_TONE];

export interface DashboardKpiMetric {
  id: string;
  label: string;
  value: number;
  sublabel: string;
  accentTone: KpiAccentTone;
}

export interface IncompleteDraftItem {
  id: string;
  displayName: string;
  entityType: EntityType;
  identifier: string;
  currentStep: number;
  totalSteps: number;
  completionPercent: number;
  status: ProfileStatus;
  savedAgoLabel: string;
}

export interface RecentAuditItem {
  id: string;
  dotTone: AuditDotTone;
  actorName?: string;
  actionSummary: string;
  targetName: string;
  trailingSuffix?: string;
  timestampMeta: string;
}

export const DASHBOARD_KPI_METRICS: readonly DashboardKpiMetric[] = [
  {
    id: 'in-progress-drafts',
    label: 'In-Progress Drafts',
    value: 18,
    sublabel: '12 Practitioners • 6 Organizations',
    accentTone: KPI_ACCENT_TONE.WARNING,
  },
  {
    id: 'pending-psv',
    label: 'Pending PSV Verification',
    value: 11,
    sublabel: '3 nearing 180-day deadline',
    accentTone: KPI_ACCENT_TONE.TERTIARY,
  },
  {
    id: 'expiring-docs',
    label: 'Expiring Docs (30/60/90d)',
    value: 7,
    sublabel: '2 within 30d • 5 within 60d',
    accentTone: KPI_ACCENT_TONE.ERROR,
  },
  {
    id: 'synced-salesforce',
    label: 'Synced to Salesforce',
    value: 151,
    sublabel: '99.3% Composite success',
    accentTone: KPI_ACCENT_TONE.SUCCESS,
  },
];

export const INITIAL_INCOMPLETE_DRAFTS: readonly IncompleteDraftItem[] = [
  {
    id: 'prac-ebony-reynolds',
    displayName: 'Ebony Reynolds, LMSW',
    entityType: ENTITY_TYPE.PRACTITIONER,
    identifier: 'NPI 1124391891',
    currentStep: 3,
    totalSteps: 6,
    completionPercent: 52,
    status: PROFILE_STATUS.DRAFT,
    savedAgoLabel: '4m ago',
  },
  {
    id: 'org-great-lakes-bh',
    displayName: 'Great Lakes Behavioral',
    entityType: ENTITY_TYPE.ORGANIZATION,
    identifier: 'EIN 38-2910482',
    currentStep: 6,
    totalSteps: 6,
    completionPercent: 100,
    status: PROFILE_STATUS.COMPLETED,
    savedAgoLabel: '22m ago',
  },
  {
    id: 'prac-tariq-mansour',
    displayName: 'Dr. Tariq Mansour, MD',
    entityType: ENTITY_TYPE.PRACTITIONER,
    identifier: 'NPI 1740829514',
    currentStep: 6,
    totalSteps: 6,
    completionPercent: 100,
    status: PROFILE_STATUS.SYNC_FAILED,
    savedAgoLabel: '41m ago',
  },
  {
    id: 'org-huron-valley',
    displayName: 'Huron Valley Recovery',
    entityType: ENTITY_TYPE.ORGANIZATION,
    identifier: 'EIN 38-4481029',
    currentStep: 2,
    totalSteps: 6,
    completionPercent: 34,
    status: PROFILE_STATUS.DRAFT,
    savedAgoLabel: '1h ago',
  },
  {
    id: 'prac-claire-kowalczyk',
    displayName: 'Claire Kowalczyk, BCBA',
    entityType: ENTITY_TYPE.PRACTITIONER,
    identifier: 'NPI 1938472610',
    currentStep: 5,
    totalSteps: 6,
    completionPercent: 84,
    status: PROFILE_STATUS.DRAFT,
    savedAgoLabel: '2h ago',
  },
];

export const RECENT_ACTIVITY_FEED: readonly RecentAuditItem[] = [
  {
    id: 'audit-1',
    dotTone: AUDIT_DOT_TONE.TERTIARY,
    actorName: 'Priya V.',
    actionSummary: 'updated Practitioner PSV for',
    targetName: 'Ebony Reynolds',
    timestampMeta: '6m ago • LARA License Check',
  },
  {
    id: 'audit-2',
    dotTone: AUDIT_DOT_TONE.SUCCESS,
    actorName: 'Aswin Admin',
    actionSummary: 'pushed',
    targetName: 'Great Lakes Behavioral Health',
    trailingSuffix: 'to Salesforce SIT',
    timestampMeta: '22m ago • Composite API 200',
  },
  {
    id: 'audit-3',
    dotTone: AUDIT_DOT_TONE.ERROR,
    actionSummary: 'Salesforce Composite Sync failed for',
    targetName: 'Dr. Tariq Mansour',
    timestampMeta: '41m ago • Missing DEA PDF',
  },
  {
    id: 'audit-4',
    dotTone: AUDIT_DOT_TONE.PRIMARY,
    actorName: 'Hannah K.',
    actionSummary: 'uploaded CARF Accreditation PDF for',
    targetName: 'Huron Valley Recovery',
    timestampMeta: '1h ago • Exp. 2028-04-01',
  },
  {
    id: 'audit-5',
    dotTone: AUDIT_DOT_TONE.WARNING,
    actionSummary: 'Automated 30-day expiration alert triggered for',
    targetName: 'Marcus Vance, PhD',
    timestampMeta: '2h ago • HIPAA Audit Logged',
  },
];
