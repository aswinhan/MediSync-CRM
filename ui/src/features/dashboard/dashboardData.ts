import type { EntityType, ProfileStatus } from '../../types/constants';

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
