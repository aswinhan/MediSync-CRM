import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Building2, History, Stethoscope, Trash2 } from 'lucide-react';
import {
  Button,
  ConfirmDeleteModal,
  StatusBadge,
} from '../../components/ui';
import {
  BADGE_VARIANT,
  BUTTON_SIZE,
  BUTTON_VARIANT,
  ENTITY_TYPE,
  PROFILE_STATUS,
  ROUTE_PATH,
  type BadgeVariant,
  type ProfileStatus,
} from '../../types/constants';
import { PERMISSION_KEY, useAuth } from '../auth';
import {
  AUDIT_DOT_TONE,
  DASHBOARD_KPI_METRICS,
  INITIAL_INCOMPLETE_DRAFTS,
  KPI_ACCENT_TONE,
  RECENT_ACTIVITY_FEED,
  type AuditDotTone,
  type IncompleteDraftItem,
  type KpiAccentTone,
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

export function DashboardPage() {
  const navigate = useNavigate();
  const { hasPermission, hasAnyPermission } = useAuth();

  const [draftRecords, setDraftRecords] = useState<IncompleteDraftItem[]>([
    ...INITIAL_INCOMPLETE_DRAFTS,
  ]);
  const [deleteTarget, setDeleteTarget] = useState<IncompleteDraftItem | null>(
    null,
  );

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

  function handleConfirmDelete(_deletionReason: string) {
    if (!deleteTarget) {
      return;
    }
    setDraftRecords((previousDrafts) =>
      previousDrafts.filter((item) => item.id !== deleteTarget.id),
    );
    setDeleteTarget(null);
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

      {/* Two Prominent Side-by-Side Quick Action Cards */}
      <section
        aria-label="Create new credentialing record"
        className="grid grid-cols-1 lg:grid-cols-2 gap-md items-stretch"
      >
        <article className="h-full bg-surface border border-border-subtle rounded-lg p-lg flex items-center justify-between gap-md">
          <div className="flex items-start gap-md min-w-0">
            <div className="w-[48px] h-[48px] rounded-full bg-primary-subtle text-primary flex items-center justify-center shrink-0">
              <Stethoscope className="h-6 w-6" aria-hidden="true" />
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
            disabled={!canCreatePractitioner}
            title={
              canCreatePractitioner
                ? 'Start a new practitioner profile'
                : 'Requires practitioner:create permission'
            }
            onClick={() => navigate(ROUTE_PATH.PRACTITIONER_NEW)}
          >
            + New Practitioner
          </Button>
        </article>

        <article className="h-full bg-surface border border-border-subtle rounded-lg p-lg flex items-center justify-between gap-md">
          <div className="flex items-start gap-md min-w-0">
            <div className="w-[48px] h-[48px] rounded-full bg-tertiary-subtle text-tertiary flex items-center justify-center shrink-0">
              <Building2 className="h-6 w-6" aria-hidden="true" />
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
            disabled={!canCreateOrganization}
            title={
              canCreateOrganization
                ? 'Start a new organization profile'
                : 'Requires organization:create permission'
            }
            onClick={() => navigate(ROUTE_PATH.ORGANIZATION_NEW)}
          >
            + New Organization
          </Button>
        </article>
      </section>

      {/* 4 Compact KPI Metric Cards */}
      <section
        aria-label="Operational metrics"
        className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-md items-stretch"
      >
        {DASHBOARD_KPI_METRICS.map((kpiItem) => (
          <article
            key={kpiItem.id}
            className={`h-full bg-surface border border-border-subtle border-t-[3px] ${KPI_BORDER_CLASS_MAP[kpiItem.accentTone]} rounded-lg p-lg flex flex-col justify-between gap-sm`}
          >
            <h2 className="font-label text-label-md text-on-surface-muted">
              {kpiItem.label}
            </h2>
            <div>
              <p className="font-headline text-headline-display text-on-surface tabular-nums">
                {kpiItem.value}
              </p>
              <p
                className={`font-body text-body-sm mt-xs tabular-nums ${KPI_SUBLABEL_CLASS_MAP[kpiItem.accentTone]}`}
              >
                {kpiItem.sublabel}
              </p>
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
                <tr className="h-[44px]">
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
                {draftRecords.length === 0 ? (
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
                        className="h-[56px] hover:bg-surface-subtle/60 transition-colors duration-150"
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
                          <div className="flex flex-col gap-xs w-[116px]">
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
                                className="inline-flex items-center justify-center w-[32px] h-[32px] rounded-md border border-border-subtle bg-surface text-error hover:bg-error-subtle transition-colors duration-150"
                              >
                                <Trash2 className="h-4 w-4" aria-hidden="true" />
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
                className="h-[18px] w-[18px] text-on-surface-muted"
                aria-hidden="true"
              />
            </header>

            <ol className="mt-md flex flex-col gap-md">
              {RECENT_ACTIVITY_FEED.map((auditEntry) => (
                <li key={auditEntry.id} className="flex items-start gap-sm">
                  <span
                    className={`w-[8px] h-[8px] rounded-full shrink-0 mt-1.5 ${AUDIT_DOT_CLASS_MAP[auditEntry.dotTone]}`}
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
        onClose={() => setDeleteTarget(null)}
        onConfirm={handleConfirmDelete}
        entityLabel={deleteTarget?.displayName ?? ''}
        entityIdentifier={deleteTarget?.identifier}
        title="Delete Credentialing Draft"
        confirmButtonLabel="Delete Draft"
      />
    </div>
  );
}
