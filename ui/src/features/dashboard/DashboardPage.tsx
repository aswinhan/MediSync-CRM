import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Building2, History, Loader2, Stethoscope, Trash2 } from 'lucide-react';
import {
  Button,
  ConfirmDeleteModal,
  StatusBadge,
} from '../../components/ui';
import { parseUtcTimestamp } from '../../utils/dateFormat';
import { extractApiErrorMessage } from '../../services/apiClient';
import {
  credentialingApi,
  formatRelativeTimeFromUtc,
  normalizeProfileStatusLabel,
  normalizePsvStatusLabel,
  normalizeSyncStatusLabel,
  type BackendAuditEventSummaryDto,
  type BackendExpiringDocumentDto,
  type BackendOrganizationSummaryDto,
  type BackendPractitionerSummaryDto,
} from '../../services/credentialingApi';
import {
  BADGE_VARIANT,
  BUTTON_SIZE,
  BUTTON_VARIANT,
  ENTITY_TYPE,
  PROFILE_STATUS,
  PSV_STATUS,
  ROUTE_PATH,
  SYNC_STATUS,
  type BadgeVariant,
  type ProfileStatus,
} from '../../types/constants';
import { PERMISSION_KEY, useAuth } from '../auth';
import { mapFormValuesToBackendOrganizationDoc } from '../organizations/wizard/organizationApiMapper';
import { createEmptyOrganizationDraft } from '../organizations/wizard/organizationSchema';
import { mapFormValuesToBackendPractitionerDoc } from '../practitioners/wizard/practitionerApiMapper';
import { createEmptyPractitionerDraft } from '../practitioners/wizard/practitionerSchema';
import {
  AUDIT_DOT_TONE,
  KPI_ACCENT_TONE,
  type AuditDotTone,
  type DashboardKpiMetric,
  type IncompleteDraftItem,
  type KpiAccentTone,
  type RecentAuditItem,
} from './dashboardData';

const KPI_BORDER_CLASS_MAP: Record<KpiAccentTone, string> = {
  [KPI_ACCENT_TONE.WARNING]: 'border-t-warning',
  [KPI_ACCENT_TONE.TERTIARY]: 'border-t-tertiary',
  [KPI_ACCENT_TONE.ERROR]: 'border-t-error',
  [KPI_ACCENT_TONE.SUCCESS]: 'border-t-success',
};

const KPI_SUBLABEL_CLASS_MAP: Record<KpiAccentTone, string> = {
  [KPI_ACCENT_TONE.WARNING]: 'text-on-surface-muted',
  [KPI_ACCENT_TONE.TERTIARY]: 'text-on-tertiary-subtle',
  [KPI_ACCENT_TONE.ERROR]: 'text-on-error-subtle',
  [KPI_ACCENT_TONE.SUCCESS]: 'text-on-success-subtle',
};

const AUDIT_DOT_CLASS_MAP: Record<AuditDotTone, string> = {
  [AUDIT_DOT_TONE.TERTIARY]: 'bg-tertiary',
  [AUDIT_DOT_TONE.SUCCESS]: 'bg-success',
  [AUDIT_DOT_TONE.ERROR]: 'bg-error',
  [AUDIT_DOT_TONE.PRIMARY]: 'bg-primary',
  [AUDIT_DOT_TONE.WARNING]: 'bg-warning',
};

const DRAFT_STATUS_BADGE_MAP: Record<ProfileStatus, BadgeVariant> = {
  [PROFILE_STATUS.DRAFT]: BADGE_VARIANT.DRAFT,
  [PROFILE_STATUS.IN_REVIEW]: BADGE_VARIANT.INFO,
  [PROFILE_STATUS.COMPLETED]: BADGE_VARIANT.VERIFIED,
  [PROFILE_STATUS.PUBLISHED]: BADGE_VARIANT.VERIFIED,
  [PROFILE_STATUS.AMENDMENT_DRAFT]: BADGE_VARIANT.INFO,
  [PROFILE_STATUS.READY_TO_SYNC]: BADGE_VARIANT.VERIFIED,
  [PROFILE_STATUS.SYNC_FAILED]: BADGE_VARIANT.ERROR,
};

const AUDIT_ACTION_LABELS: readonly string[] = [
  'created',
  'checkpointed',
  'updated',
  'changed status on',
  'soft-deleted',
  'uploaded document for',
  'replaced document for',
  'previewed document for',
  'pulled from Salesforce for',
  'queued Salesforce push for',
  'pushed to Salesforce for',
  'failed Salesforce push for',
  'signed in',
  'failed sign-in',
  'updated role permissions for',
  'updated user status for',
  'registered account',
  'changed role for',
  'archived document for',
  'updated Salesforce settings',
  'synced service catalog',
];

function resolveAuditActionLabel(action: number | string): string {
  if (typeof action === 'number') {
    return AUDIT_ACTION_LABELS[action] ?? 'updated';
  }
  return String(action)
    .replace(/([a-z])([A-Z])/g, '$1 $2')
    .toLowerCase();
}

function resolveAuditDotTone(action: number | string): AuditDotTone {
  const num = typeof action === 'number' ? action : -1;
  const str = String(action).toLowerCase();
  if (num === 4 || num === 11 || num === 13 || str.includes('delete') || str.includes('failed')) {
    return AUDIT_DOT_TONE.ERROR;
  }
  if (num === 10 || num === 12 || num === 20 || str.includes('succeeded') || str.includes('synced')) {
    return AUDIT_DOT_TONE.SUCCESS;
  }
  if (num === 8 || num === 9 || num === 19 || str.includes('pull') || str.includes('push') || str.includes('salesforce')) {
    return AUDIT_DOT_TONE.PRIMARY;
  }
  if (num === 5 || num === 6 || num === 14 || num === 17 || str.includes('role') || str.includes('document')) {
    return AUDIT_DOT_TONE.TERTIARY;
  }
  return AUDIT_DOT_TONE.WARNING;
}

function mapAuditSummaryToFeedItem(entry: BackendAuditEventSummaryDto): RecentAuditItem {
  return {
    id: entry.eventId,
    dotTone: resolveAuditDotTone(entry.action),
    actorName: entry.actorEmail,
    actionSummary: resolveAuditActionLabel(entry.action),
    targetName: entry.entityDisplayName || entry.entityType,
    trailingSuffix: entry.reason ? `• ${entry.reason}` : undefined,
    timestampMeta: `${formatRelativeTimeFromUtc(entry.timestampUtc)} • ${entry.actorRoleSnapshot}`,
  };
}

export function DashboardPage() {
  const navigate = useNavigate();
  const { user, hasPermission, hasAnyPermission } = useAuth();

  const [practitioners, setPractitioners] = useState<
    BackendPractitionerSummaryDto[]
  >([]);
  const [organizations, setOrganizations] = useState<
    BackendOrganizationSummaryDto[]
  >([]);
  const [expiringDocs, setExpiringDocs] = useState<BackendExpiringDocumentDto[]>(
    [],
  );
  const [auditFeed, setAuditFeed] = useState<RecentAuditItem[]>([]);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [errorMessage, setErrorMessage] = useState<string>('');
  const [isCreatingPractitioner, setIsCreatingPractitioner] =
    useState<boolean>(false);
  const [isCreatingOrganization, setIsCreatingOrganization] =
    useState<boolean>(false);

  const [deleteTarget, setDeleteTarget] = useState<IncompleteDraftItem | null>(
    null,
  );
  const [isDeleting, setIsDeleting] = useState<boolean>(false);

  const canCreatePractitioner = hasPermission(
    PERMISSION_KEY.PRACTITIONER_CREATE,
  );
  const canCreateOrganization = hasPermission(
    PERMISSION_KEY.ORGANIZATION_CREATE,
  );
  const canDeletePractitioner = hasPermission(
    PERMISSION_KEY.PRACTITIONER_DELETE,
  );
  const canDeleteOrganization = hasPermission(
    PERMISSION_KEY.ORGANIZATION_DELETE,
  );
  const canViewAudit = hasPermission(PERMISSION_KEY.AUDIT_VIEW);

  const loadDashboardData = useCallback(async () => {
    setIsLoading(true);
    setErrorMessage('');

    const [pracRes, orgRes, docsRes, auditRes] = await Promise.allSettled([
      credentialingApi.listPractitioners({ page: 1, pageSize: 100 }),
      credentialingApi.listOrganizations({ page: 1, pageSize: 100 }),
      credentialingApi.getExpiringDocuments(90, true),
      canViewAudit
        ? credentialingApi.getRecentAuditEvents(5)
        : Promise.resolve({ items: [], page: 1, pageSize: 5, totalCount: 0 }),
    ]);

    if (pracRes.status === 'fulfilled') {
      setPractitioners(pracRes.value.items);
    }
    if (orgRes.status === 'fulfilled') {
      setOrganizations(orgRes.value.items);
    }
    if (docsRes.status === 'fulfilled') {
      setExpiringDocs(docsRes.value);
    }
    if (auditRes.status === 'fulfilled') {
      setAuditFeed(auditRes.value.items.map(mapAuditSummaryToFeedItem));
    }

    if (pracRes.status === 'rejected' && orgRes.status === 'rejected') {
      setErrorMessage(
        extractApiErrorMessage(
          pracRes.reason,
          'Unable to load dashboard metrics. Please try again.',
        ),
      );
    }

    setIsLoading(false);
  }, [canViewAudit]);

  useEffect(() => {
    void loadDashboardData();
  }, [loadDashboardData]);

  const kpiMetrics: readonly DashboardKpiMetric[] = useMemo(() => {
    const inProgressStatuses = new Set<ProfileStatus>([
      PROFILE_STATUS.DRAFT,
      PROFILE_STATUS.IN_REVIEW,
      PROFILE_STATUS.AMENDMENT_DRAFT,
    ]);

    const pracDraftCount = practitioners.filter((p) =>
      inProgressStatuses.has(normalizeProfileStatusLabel(p.profileStatus)),
    ).length;
    const orgDraftCount = organizations.filter((o) =>
      inProgressStatuses.has(normalizeProfileStatusLabel(o.profileStatus)),
    ).length;

    const psvPendingCount =
      practitioners.filter((p) => {
        const s = normalizePsvStatusLabel(p.psvStatus);
        return s === PSV_STATUS.NOT_STARTED || s === PSV_STATUS.IN_PROGRESS;
      }).length +
      organizations.filter((o) => {
        const s = normalizePsvStatusLabel(o.psvStatus);
        return s === PSV_STATUS.NOT_STARTED || s === PSV_STATUS.IN_PROGRESS;
      }).length;

    const urgentExpiryCount = expiringDocs.filter(
      (doc) => doc.daysRemaining === null || doc.daysRemaining <= 30,
    ).length;

    const totalProfiles = practitioners.length + organizations.length;
    const readyOrSyncedCount =
      practitioners.filter((p) => {
        const status = normalizeProfileStatusLabel(p.profileStatus);
        const sync = normalizeSyncStatusLabel(p.syncStatus);
        return (
          status === PROFILE_STATUS.COMPLETED ||
          status === PROFILE_STATUS.PUBLISHED ||
          sync === SYNC_STATUS.SYNCED
        );
      }).length +
      organizations.filter((o) => {
        const status = normalizeProfileStatusLabel(o.profileStatus);
        const sync = normalizeSyncStatusLabel(o.syncStatus);
        return (
          status === PROFILE_STATUS.COMPLETED ||
          status === PROFILE_STATUS.PUBLISHED ||
          sync === SYNC_STATUS.SYNCED
        );
      }).length;

    return [
      {
        id: 'in-progress-drafts',
        label: 'In-Progress Drafts',
        value: pracDraftCount + orgDraftCount,
        sublabel: `${pracDraftCount} Practitioners • ${orgDraftCount} Organizations`,
        accentTone: KPI_ACCENT_TONE.WARNING,
      },
      {
        id: 'psv-verification-queue',
        label: 'PSV Verification Queue',
        value: psvPendingCount,
        sublabel: 'Action Required: 6-Month Rule',
        accentTone: KPI_ACCENT_TONE.TERTIARY,
      },
      {
        id: 'expiring-docs',
        label: 'Expiring Docs (Next 90d)',
        value: expiringDocs.length,
        sublabel: `<30d & Expired: ${urgentExpiryCount} alert${urgentExpiryCount === 1 ? '' : 's'}`,
        accentTone: KPI_ACCENT_TONE.ERROR,
      },
      {
        id: 'synced-published',
        label: 'Ready / Synced to Salesforce',
        value: readyOrSyncedCount,
        sublabel: `Out of ${totalProfiles} total profile${totalProfiles === 1 ? '' : 's'}`,
        accentTone: KPI_ACCENT_TONE.SUCCESS,
      },
    ];
  }, [practitioners, organizations, expiringDocs]);

  const draftRecords: readonly IncompleteDraftItem[] = useMemo(() => {
    const combined: Array<IncompleteDraftItem & { sortStamp: number }> = [];

    for (const prac of practitioners) {
      const profileStatus = normalizeProfileStatusLabel(prac.profileStatus);
      const syncStatus = normalizeSyncStatusLabel(prac.syncStatus);
      const isActionable =
        profileStatus !== PROFILE_STATUS.PUBLISHED ||
        syncStatus === SYNC_STATUS.FAILED;
      if (!isActionable) {
        continue;
      }

      const displayStatus =
        syncStatus === SYNC_STATUS.FAILED
          ? PROFILE_STATUS.SYNC_FAILED
          : profileStatus;
      const pct = Math.min(100, Math.max(0, prac.completionPercentage));
      const stepEstimate = Math.max(1, Math.min(6, Math.round((pct / 100) * 6) || 1));
      const rawTimestamp = prac.updatedAtUtc ?? prac.createdAtUtc;

      combined.push({
        id: prac.id,
        displayName: prac.displayName || 'Untitled Practitioner Draft',
        entityType: ENTITY_TYPE.PRACTITIONER,
        identifier: prac.npiNumber || prac.salesforceProfileId || prac.id,
        currentStep: stepEstimate,
        totalSteps: 6,
        completionPercent: pct,
        status: displayStatus,
        savedAgoLabel: formatRelativeTimeFromUtc(rawTimestamp),
        sortStamp: parseUtcTimestamp(rawTimestamp)?.getTime() ?? 0,
      });
    }

    for (const org of organizations) {
      const profileStatus = normalizeProfileStatusLabel(org.profileStatus);
      const syncStatus = normalizeSyncStatusLabel(org.syncStatus);
      const isActionable =
        profileStatus !== PROFILE_STATUS.PUBLISHED ||
        syncStatus === SYNC_STATUS.FAILED;
      if (!isActionable) {
        continue;
      }

      const displayStatus =
        syncStatus === SYNC_STATUS.FAILED
          ? PROFILE_STATUS.SYNC_FAILED
          : profileStatus;
      const pct = Math.min(100, Math.max(0, org.completionPercentage));
      const stepEstimate = Math.max(1, Math.min(6, Math.round((pct / 100) * 6) || 1));
      const rawTimestamp = org.updatedAtUtc ?? org.createdAtUtc;

      combined.push({
        id: org.id,
        displayName: org.legalOrganizationName || 'Untitled Organization Draft',
        entityType: ENTITY_TYPE.ORGANIZATION,
        identifier: org.organizationNpi || org.salesforceProfileId || org.id,
        currentStep: stepEstimate,
        totalSteps: 6,
        completionPercent: pct,
        status: displayStatus,
        savedAgoLabel: formatRelativeTimeFromUtc(rawTimestamp),
        sortStamp: parseUtcTimestamp(rawTimestamp)?.getTime() ?? 0,
      });
    }

    return combined
      .sort((a, b) => b.sortStamp - a.sortStamp)
      .slice(0, 8);
  }, [practitioners, organizations]);

  function buildResumePath(draftItem: IncompleteDraftItem): string {
    return draftItem.entityType === ENTITY_TYPE.PRACTITIONER
      ? `/practitioners/${draftItem.id}/edit`
      : `/organizations/${draftItem.id}/edit`;
  }

  function canResumeItem(draftItem: IncompleteDraftItem): boolean {
    if (draftItem.entityType === ENTITY_TYPE.PRACTITIONER) {
      return hasAnyPermission([
        PERMISSION_KEY.PRACTITIONER_EDIT_CVO,
        PERMISSION_KEY.PRACTITIONER_EDIT_PSV,
      ]);
    }
    return hasAnyPermission([
      PERMISSION_KEY.ORGANIZATION_EDIT_CVO,
      PERMISSION_KEY.ORGANIZATION_EDIT_PSV,
    ]);
  }

  function canDeleteItem(draftItem: IncompleteDraftItem): boolean {
    return draftItem.entityType === ENTITY_TYPE.PRACTITIONER
      ? canDeletePractitioner
      : canDeleteOrganization;
  }

  async function handleStartNewPractitioner() {
    if (isCreatingPractitioner) return;
    setIsCreatingPractitioner(true);
    setErrorMessage('');
    try {
      const initialForm = createEmptyPractitionerDraft();
      initialForm.psvOwner = user?.fullName ?? '';
      const created = await credentialingApi.createPractitioner(
        mapFormValuesToBackendPractitionerDoc(initialForm),
      );
      navigate(`/practitioners/${created.data.id}/edit`);
    } catch (error) {
      setErrorMessage(
        extractApiErrorMessage(error, 'Failed to create new practitioner draft.'),
      );
      setIsCreatingPractitioner(false);
    }
  }

  async function handleStartNewOrganization() {
    if (isCreatingOrganization) return;
    setIsCreatingOrganization(true);
    setErrorMessage('');
    try {
      const initialForm = createEmptyOrganizationDraft();
      initialForm.primaryEmail = user?.email ?? '';
      initialForm.psvOwner = user?.fullName ?? '';
      const created = await credentialingApi.createOrganization(
        mapFormValuesToBackendOrganizationDoc(initialForm),
      );
      navigate(`/organizations/${created.data.id}/edit`);
    } catch (error) {
      setErrorMessage(
        extractApiErrorMessage(error, 'Failed to create new organization draft.'),
      );
      setIsCreatingOrganization(false);
    }
  }

  async function handleConfirmDelete(deletionReason: string) {
    if (!deleteTarget || isDeleting) {
      return;
    }
    setIsDeleting(true);
    setErrorMessage('');
    try {
      if (deleteTarget.entityType === ENTITY_TYPE.PRACTITIONER) {
        await credentialingApi.deletePractitioner(deleteTarget.id, deletionReason);
      } else {
        await credentialingApi.deleteOrganization(deleteTarget.id, deletionReason);
      }
      setDeleteTarget(null);
      await loadDashboardData();
    } catch (error) {
      setErrorMessage(
        extractApiErrorMessage(error, 'Unable to delete credentialing draft.'),
      );
    } finally {
      setIsDeleting(false);
    }
  }

  return (
    <div className="flex flex-col gap-lg">
      {/* Welcome Row */}
      <div className="flex flex-col gap-xs">
        <h1 className="font-headline text-headline-display text-on-surface">
          Credentialing Command Center
        </h1>
        <p className="font-body text-body-md text-on-surface-muted">
          Manage Practitioner and Organization CVO/PSV profiles and dispatch
          verified records to MDHHS Salesforce.
        </p>
      </div>

      {errorMessage ? (
        <div
          role="alert"
          className="rounded-lg border border-error/40 bg-error-subtle px-md py-sm font-body text-body-sm text-on-error-subtle"
        >
          {errorMessage}
        </div>
      ) : null}

      {/* Two Prominent Side-by-Side Quick Action Cards */}
      <section
        aria-label="Create new credentialing record"
        className="grid grid-cols-1 lg:grid-cols-2 gap-md items-stretch"
      >
        <article className="h-full bg-surface border border-border-subtle rounded-lg p-4 sm:p-lg flex flex-col sm:flex-row sm:items-center sm:justify-between gap-md kpi-card-interactive">
          <div className="flex items-start gap-md min-w-0">
            <div className="size-11 sm:size-12 rounded-full bg-primary-subtle text-primary flex items-center justify-center shrink-0">
              <Stethoscope className="size-5.5 sm:size-6" aria-hidden="true" />
            </div>
            <div className="flex flex-col gap-xs min-w-0">
              <h2 className="font-headline text-headline-md text-on-surface">
                Add New Practitioner
              </h2>
              <p className="font-body text-body-sm text-on-surface-muted">
                Start a 6-step Individual Practitioner CVO &amp; PSV profile with
                auto-save drafts.
              </p>
            </div>
          </div>

          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            className="w-full sm:w-auto shrink-0"
            disabled={!canCreatePractitioner || isCreatingPractitioner}
            leftIcon={
              isCreatingPractitioner ? (
                <Loader2 className="size-4 animate-spin" aria-hidden="true" />
              ) : undefined
            }
            title={
              canCreatePractitioner
                ? 'Start a new practitioner profile'
                : 'Requires practitioner:create permission'
            }
            onClick={() => void handleStartNewPractitioner()}
          >
            {isCreatingPractitioner ? 'Creating...' : '+ New Practitioner'}
          </Button>
        </article>

        <article className="h-full bg-surface border border-border-subtle rounded-lg p-4 sm:p-lg flex flex-col sm:flex-row sm:items-center sm:justify-between gap-md kpi-card-interactive">
          <div className="flex items-start gap-md min-w-0">
            <div className="size-11 sm:size-12 rounded-full bg-tertiary-subtle text-tertiary flex items-center justify-center shrink-0">
              <Building2 className="size-5.5 sm:size-6" aria-hidden="true" />
            </div>
            <div className="flex flex-col gap-xs min-w-0">
              <h2 className="font-headline text-headline-md text-on-surface">
                Add New Organization
              </h2>
              <p className="font-body text-body-sm text-on-surface-muted">
                Start a 6-step Facility/Organization profile with multi-site
                Service Locations &amp; PSV.
              </p>
            </div>
          </div>

          <Button
            variant={BUTTON_VARIANT.TERTIARY}
            className="w-full sm:w-auto shrink-0"
            disabled={!canCreateOrganization || isCreatingOrganization}
            leftIcon={
              isCreatingOrganization ? (
                <Loader2 className="size-4 animate-spin" aria-hidden="true" />
              ) : undefined
            }
            title={
              canCreateOrganization
                ? 'Start a new organization profile'
                : 'Requires organization:create permission'
            }
            onClick={() => void handleStartNewOrganization()}
          >
            {isCreatingOrganization ? 'Creating...' : '+ New Organization'}
          </Button>
        </article>
      </section>

      {/* 4 Compact KPI Metric Cards */}
      <section
        aria-label="Operational metrics"
        className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3.5 items-stretch"
      >
        {kpiMetrics.map((kpiItem) => (
          <article
            key={kpiItem.id}
            className={`h-full bg-surface border border-border-subtle border-t-3 ${KPI_BORDER_CLASS_MAP[kpiItem.accentTone]} rounded-lg p-4 sm:p-lg flex flex-col justify-between gap-sm kpi-card-interactive`}
          >
            <h2 className="font-label text-label-md text-on-surface-muted">
              {kpiItem.label}
            </h2>
            <div>
              {isLoading ? (
                <div className="flex flex-col gap-2 py-1">
                  <div className="h-7 w-16 rounded-md skeleton-shimmer" />
                  <div className="h-3.5 w-28 rounded-sm skeleton-shimmer" />
                </div>
              ) : (
                <>
                  <p className="font-headline text-headline-display text-on-surface tabular-nums">
                    {kpiItem.value}
                  </p>
                  <p
                    className={`font-body text-body-sm mt-xs tabular-nums ${KPI_SUBLABEL_CLASS_MAP[kpiItem.accentTone]}`}
                  >
                    {kpiItem.sublabel}
                  </p>
                </>
              )}
            </div>
          </article>
        ))}
      </section>

      {/* Two-Column Lower Section (65% / 35% split) */}
      <section className="grid grid-cols-1 lg:grid-cols-12 gap-lg items-stretch">
        {/* Left Card (8 cols): Resume Incomplete Drafts & Pending Syncs */}
        <div className="lg:col-span-8 bg-surface border border-border-subtle rounded-lg overflow-hidden flex flex-col">
          <header className="px-lg py-md border-b border-border-subtle flex items-center justify-between gap-md">
            <div>
              <h2 className="font-headline text-headline-md text-on-surface">
                Resume Incomplete Drafts &amp; Pending Syncs
              </h2>
              <p className="font-body text-body-sm text-on-surface-muted">
                Pick up where your CVO team left off or retry failed Salesforce
                pushes.
              </p>
            </div>
          </header>

          <div className="overflow-x-auto flex-1">
            <table className="w-full border-collapse text-left">
              <thead className="bg-surface-subtle border-b border-border-subtle">
                <tr className="h-11">
                  <th
                    scope="col"
                    className="px-md font-label text-label-md uppercase text-on-surface-muted"
                  >
                    Provider / Org
                  </th>
                  <th
                    scope="col"
                    className="px-sm font-label text-label-md uppercase text-on-surface-muted"
                  >
                    Progress
                  </th>
                  <th
                    scope="col"
                    className="px-sm font-label text-label-md uppercase text-on-surface-muted"
                  >
                    Status
                  </th>
                  <th
                    scope="col"
                    className="px-sm font-label text-label-md uppercase text-on-surface-muted"
                  >
                    Saved
                  </th>
                  <th
                    scope="col"
                    className="px-md font-label text-label-md uppercase text-on-surface-muted text-right"
                  >
                    Action
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border-subtle">
                {isLoading ? (
                  <tr>
                    <td
                      colSpan={5}
                      className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted"
                    >
                      Loading active credentialing queue...
                    </td>
                  </tr>
                ) : draftRecords.length === 0 ? (
                  <tr>
                    <td
                      colSpan={5}
                      className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted"
                    >
                      No pending drafts in queue.
                    </td>
                  </tr>
                ) : (
                  draftRecords.map((draftItem) => {
                    const progressBarColor =
                      draftItem.status === PROFILE_STATUS.SYNC_FAILED
                        ? 'bg-error'
                        : draftItem.completionPercent === 100
                          ? 'bg-success'
                          : 'bg-primary';
                    const isResumeAllowed = canResumeItem(draftItem);
                    const isDeleteAllowed = canDeleteItem(draftItem);
                    const resumePath = buildResumePath(draftItem);

                    return (
                      <tr
                        key={draftItem.id}
                        className="h-14 hover:bg-surface-subtle/60 table-row-interactive"
                      >
                        <td className="px-md py-sm">
                          <div className="flex flex-col gap-xs">
                            <button
                              type="button"
                              disabled={!isResumeAllowed}
                              onClick={() => navigate(resumePath)}
                              className="text-left font-label text-label-lg text-on-surface hover:text-primary disabled:hover:text-on-surface disabled:cursor-default transition-colors"
                            >
                              {draftItem.displayName}
                            </button>
                            <StatusBadge
                              variant={
                                draftItem.entityType === ENTITY_TYPE.PRACTITIONER
                                  ? BADGE_VARIANT.INFO
                                  : BADGE_VARIANT.PSV
                              }
                              label={draftItem.entityType}
                            />
                          </div>
                        </td>

                        <td className="px-sm py-sm">
                          <div className="flex flex-col gap-xs w-29">
                            <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
                              Step {draftItem.currentStep}/{draftItem.totalSteps} •{' '}
                              {draftItem.completionPercent}%
                            </span>
                            <div className="w-full h-2 rounded-full bg-surface-subtle overflow-hidden">
                              <div
                                className={`h-full rounded-full ${progressBarColor}`}
                                style={{ width: `${draftItem.completionPercent}%` }}
                              />
                            </div>
                          </div>
                        </td>

                        <td className="px-sm py-sm">
                          <StatusBadge
                            variant={DRAFT_STATUS_BADGE_MAP[draftItem.status]}
                            label={draftItem.status}
                          />
                        </td>

                        <td className="px-sm py-sm">
                          <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
                            {draftItem.savedAgoLabel}
                          </span>
                        </td>

                        <td className="px-md py-sm text-right">
                          <div className="inline-flex items-center gap-xs">
                            <Button
                              variant={BUTTON_VARIANT.SECONDARY}
                              size={BUTTON_SIZE.SM}
                              disabled={!isResumeAllowed}
                              onClick={() => navigate(resumePath)}
                            >
                              Resume
                            </Button>

                            {isDeleteAllowed && (
                              <button
                                type="button"
                                onClick={() => setDeleteTarget(draftItem)}
                                aria-label={`Delete ${draftItem.displayName}`}
                                title="Admin Only: Delete draft record"
                                className="inline-flex items-center justify-center size-8 rounded-md border border-border-subtle bg-surface text-error hover:bg-error-subtle transition-colors duration-150"
                              >
                                <Trash2 className="size-4" aria-hidden="true" />
                              </button>
                            )}
                          </div>
                        </td>
                      </tr>
                    );
                  })
                )}
              </tbody>
            </table>
          </div>
        </div>

        {/* Right Card (4 cols): Recent Activity Audit Feed */}
        <aside className="lg:col-span-4 bg-surface border border-border-subtle rounded-lg p-lg flex flex-col justify-between gap-md">
          <div>
            <header className="pb-md border-b border-border-subtle flex items-center justify-between">
              <h2 className="font-headline text-headline-md text-on-surface">
                Recent Activity Audit Feed
              </h2>
              <History
                className="size-4.5 text-on-surface-muted"
                aria-hidden="true"
              />
            </header>

            {auditFeed.length === 0 ? (
              <p className="mt-md font-body text-body-sm text-on-surface-muted">
                {canViewAudit
                  ? isLoading
                    ? 'Loading recent events...'
                    : 'No activity audit events logged yet.'
                  : 'Audit log feed requires audit:view permission.'}
              </p>
            ) : (
              <ol className="mt-md flex flex-col gap-md">
                {auditFeed.map((auditEntry) => (
                  <li key={auditEntry.id} className="flex items-start gap-sm">
                    <span
                      className={`size-2 rounded-full shrink-0 mt-1.5 ${AUDIT_DOT_CLASS_MAP[auditEntry.dotTone]}`}
                      aria-hidden="true"
                    />
                    <div className="flex flex-col">
                      <p className="font-body text-body-sm text-on-surface">
                        {auditEntry.actorName && (
                          <span className="font-label text-on-surface">
                            {auditEntry.actorName}{' '}
                          </span>
                        )}
                        <span>{auditEntry.actionSummary} </span>
                        <span className="font-label text-on-surface">
                          {auditEntry.targetName}
                        </span>
                        {auditEntry.trailingSuffix && (
                          <span> {auditEntry.trailingSuffix}</span>
                        )}
                      </p>
                      <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
                        {auditEntry.timestampMeta}
                      </span>
                    </div>
                  </li>
                ))}
              </ol>
            )}
          </div>

          {canViewAudit && (
            <footer className="pt-md border-t border-border-subtle">
              <Link
                to={ROUTE_PATH.AUDIT}
                className="font-label text-label-md text-primary hover:text-primary-hover inline-flex items-center gap-xs"
              >
                <span>View Full Audit Log →</span>
              </Link>
            </footer>
          )}
        </aside>
      </section>

      <ConfirmDeleteModal
        isOpen={deleteTarget !== null}
        onClose={() => {
          if (!isDeleting) setDeleteTarget(null);
        }}
        onConfirm={(reason) => void handleConfirmDelete(reason)}
        entityLabel={deleteTarget?.displayName ?? ''}
        entityIdentifier={deleteTarget?.identifier}
        title="Delete Credentialing Draft"
        confirmButtonLabel={isDeleting ? 'Deleting...' : 'Delete Draft'}
      />
    </div>
  );
}
