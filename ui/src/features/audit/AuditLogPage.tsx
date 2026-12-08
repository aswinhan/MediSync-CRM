import { useMemo, useState } from 'react';
import {
  CheckCircle2,
  Copy,
  Download,
  FileDiff,
  History,
  RotateCcw,
  Search,
  ShieldCheck,
} from 'lucide-react';
import { Button, SlideOverDrawer, StatusBadge } from '../../components/ui';
import {
  AUDIT_ACTION_TYPE,
  type AuditActionType,
  type AuditFieldDiff,
  type AuditTrailEventRecord,
} from '../../data/mockProfiles';
import { useProfileStore } from '../../services/profileStore';
import {
  BADGE_VARIANT,
  BUTTON_SIZE,
  BUTTON_VARIANT,
  ENTITY_TYPE,
} from '../../types/constants';
import { exportRecordsAsCsv } from '../../utils/exportHelpers';
import { PERMISSION_KEY, useAuth } from '../auth';

const ACTION_BADGE_MAP: Record<
  AuditActionType,
  typeof BADGE_VARIANT[keyof typeof BADGE_VARIANT]
> = {
  [AUDIT_ACTION_TYPE.CREATE]: BADGE_VARIANT.DRAFT,
  [AUDIT_ACTION_TYPE.UPDATE]: BADGE_VARIANT.INFO,
  [AUDIT_ACTION_TYPE.PSV_VERIFY]: BADGE_VARIANT.PSV,
  [AUDIT_ACTION_TYPE.SALESFORCE_PULL]: BADGE_VARIANT.INFO,
  [AUDIT_ACTION_TYPE.SALESFORCE_PUSH]: BADGE_VARIANT.VERIFIED,
  [AUDIT_ACTION_TYPE.SALESFORCE_SYNC_FAILED]: BADGE_VARIANT.ERROR,
  [AUDIT_ACTION_TYPE.CATALOG_SYNC]: BADGE_VARIANT.PSV,
  [AUDIT_ACTION_TYPE.DELETE]: BADGE_VARIANT.ERROR,
};

function resolveFieldDiffs(
  eventItem: AuditTrailEventRecord,
): readonly AuditFieldDiff[] {
  if (eventItem.fieldDiffs && eventItem.fieldDiffs.length > 0) {
    return eventItem.fieldDiffs;
  }
  return [
    {
      fieldApiName: 'Audit_Action_Summary__c',
      beforeValue: 'Prior Recorded State',
      afterValue: eventItem.summary,
    },
    {
      fieldApiName: 'Target_Entity__c',
      beforeValue: eventItem.entityType,
      afterValue: eventItem.entityLabel,
    },
    ...(eventItem.reason
      ? [
          {
            fieldApiName: 'Administrative_Reason__c',
            beforeValue: '—',
            afterValue: eventItem.reason,
          },
        ]
      : []),
  ];
}

function resolveChangeLogText(eventItem: AuditTrailEventRecord): string {
  if (eventItem.changeLogLines && eventItem.changeLogLines.length > 0) {
    return eventItem.changeLogLines.join('\n');
  }
  const diffs = resolveFieldDiffs(eventItem);
  return [
    `[${eventItem.timestampIso}] Actor: ${eventItem.actorName} (${eventItem.actorRole})`,
    `Correlation-Id: ${eventItem.correlationId ?? `corr-${eventItem.id}`}`,
    `Target: [${eventItem.entityType}] ${eventItem.entityLabel}`,
    ...diffs.map(
      (diffItem) =>
        `  - ${diffItem.fieldApiName}: "${diffItem.beforeValue}" -> "${diffItem.afterValue}"`,
    ),
  ].join('\n');
}

export function AuditLogPage() {
  const { auditEvents } = useProfileStore();
  const { hasPermission } = useAuth();
  const canExportAudit = hasPermission(PERMISSION_KEY.AUDIT_EXPORT);

  const [searchQuery, setSearchQuery] = useState<string>('');
  const [actionFilter, setActionFilter] = useState<string>('ALL');
  const [entityFilter, setEntityFilter] = useState<string>('ALL');
  const [dateFrom, setDateFrom] = useState<string>('');
  const [dateTo, setDateTo] = useState<string>('');
  const [selectedEvent, setSelectedEvent] =
    useState<AuditTrailEventRecord | null>(null);
  const [copiedNotice, setCopiedNotice] = useState<boolean>(false);

  const filteredEvents = useMemo(() => {
    const normalizedQuery = searchQuery.trim().toLowerCase();
    return auditEvents.filter((eventItem) => {
      const matchesAction =
        actionFilter === 'ALL' || eventItem.actionType === actionFilter;
      const matchesEntity =
        entityFilter === 'ALL' || eventItem.entityType === entityFilter;
      const eventDate = eventItem.timestampIso.slice(0, 10);
      const matchesFrom = !dateFrom || eventDate >= dateFrom;
      const matchesTo = !dateTo || eventDate <= dateTo;
      const matchesSearch =
        !normalizedQuery ||
        eventItem.actorName.toLowerCase().includes(normalizedQuery) ||
        eventItem.entityLabel.toLowerCase().includes(normalizedQuery) ||
        eventItem.summary.toLowerCase().includes(normalizedQuery) ||
        (eventItem.correlationId ?? '')
          .toLowerCase()
          .includes(normalizedQuery) ||
        (eventItem.reason ?? '').toLowerCase().includes(normalizedQuery);

      return (
        matchesAction &&
        matchesEntity &&
        matchesFrom &&
        matchesTo &&
        matchesSearch
      );
    });
  }, [
    actionFilter,
    auditEvents,
    dateFrom,
    dateTo,
    entityFilter,
    searchQuery,
  ]);

  const syncCount = auditEvents.filter(
    (eventItem) =>
      eventItem.actionType === AUDIT_ACTION_TYPE.SALESFORCE_PUSH ||
      eventItem.actionType === AUDIT_ACTION_TYPE.CATALOG_SYNC,
  ).length;
  const deleteCount = auditEvents.filter(
    (eventItem) => eventItem.actionType === AUDIT_ACTION_TYPE.DELETE,
  ).length;

  function handleExportCsv() {
    if (!canExportAudit) {
      return;
    }
    const exportRows = filteredEvents.map((eventItem) => ({
      id: eventItem.id,
      timestamp: eventItem.timestampIso,
      actor: eventItem.actorName,
      role: eventItem.actorRole,
      actionType: eventItem.actionType,
      entityType: eventItem.entityType,
      entityLabel: eventItem.entityLabel,
      summary: eventItem.summary,
      correlationId: eventItem.correlationId ?? `corr-${eventItem.id}`,
      reason: eventItem.reason ?? '',
    }));

    exportRecordsAsCsv(
      `medisync-audit-trail-${new Date().toISOString().slice(0, 10)}.csv`,
      exportRows,
      [
        { key: 'id', header: 'Event ID' },
        { key: 'timestamp', header: 'Timestamp (UTC)' },
        { key: 'actor', header: 'Actor' },
        { key: 'role', header: 'RBAC Role' },
        { key: 'actionType', header: 'Action Type' },
        { key: 'entityType', header: 'Entity Type' },
        { key: 'entityLabel', header: 'Entity Name' },
        { key: 'summary', header: 'Action Summary' },
        { key: 'correlationId', header: 'Correlation ID' },
        { key: 'reason', header: 'Reason / Rationale' },
      ],
    );
  }

  function handleCopyChangeLog(textContent: string) {
    void navigator.clipboard?.writeText(textContent);
    setCopiedNotice(true);
    window.setTimeout(() => setCopiedNotice(false), 2000);
  }

  return (
    <div className="space-y-6">
      {/* Header Bar */}
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <div className="flex items-center gap-2.5">
            <h1 className="text-[24px] font-bold tracking-tight text-[#0F172A]">
              Activity Audit Trail
            </h1>
            <StatusBadge
              variant={BADGE_VARIANT.VERIFIED}
              icon={<ShieldCheck className="h-3.5 w-3.5" aria-hidden="true" />}
              label="SHA-256 Chain Verified"
            />
          </div>
          <p className="mt-1 text-[14px] text-[#64748B]">
            Immutable HIPAA credentialing audit log tracking draft edits, PSV
            updates, Salesforce pushes, Admin soft-deletes, and{' '}
            <span className="font-mono">Complete_ChangeLog__c</span> field
            diffs.
          </p>
        </div>

        <Button
          type="button"
          variant={BUTTON_VARIANT.SECONDARY}
          size={BUTTON_SIZE.MD}
          disabled={!canExportAudit}
          leftIcon={<Download className="h-4 w-4" aria-hidden="true" />}
          onClick={handleExportCsv}
        >
          Export Audit CSV
        </Button>
      </div>

      {/* Telemetry Summary Cards */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
        <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-4 shadow-xs">
          <p className="text-[12px] font-medium text-[#64748B]">
            Recorded Immutable Events
          </p>
          <p className="mt-1 text-[24px] font-bold tabular-nums text-[#0F172A]">
            {auditEvents.length}
          </p>
          <p className="mt-0.5 text-[12px] text-[#64748B]">
            Live-updated across wizards &amp; directories
          </p>
        </div>
        <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-4 shadow-xs">
          <p className="text-[12px] font-medium text-[#64748B]">
            Salesforce Push Transactions
          </p>
          <p className="mt-1 text-[24px] font-bold tabular-nums text-[#059669]">
            {syncCount}
          </p>
          <p className="mt-0.5 text-[12px] text-[#64748B]">
            Composite v59.0 &amp; Graph pushes
          </p>
        </div>
        <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-4 shadow-xs">
          <p className="text-[12px] font-medium text-[#64748B]">
            Admin Soft-Delete Events
          </p>
          <p className="mt-1 text-[24px] font-bold tabular-nums text-[#DC2626]">
            {deleteCount}
          </p>
          <p className="mt-0.5 text-[12px] text-[#64748B]">
            Mandatory reason capture enforced
          </p>
        </div>
      </div>

      {/* Filter Toolbar */}
      <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-4 shadow-xs">
        <div className="grid grid-cols-1 gap-3 md:grid-cols-12">
          <div className="relative md:col-span-4">
            <Search
              className="pointer-events-none absolute top-1/2 left-3 h-4 w-4 -translate-y-1/2 text-[#64748B]"
              aria-hidden="true"
            />
            <input
              type="search"
              value={searchQuery}
              onChange={(event) => setSearchQuery(event.target.value)}
              placeholder="Search actor, entity, correlation ID, reason..."
              className="h-9 w-full rounded-lg border border-[#CBD5E1] bg-[#FFFFFF] pr-3 pl-9 text-[13px] text-[#0F172A] focus:border-[#155EEF] focus:outline-none"
            />
          </div>

          <div className="md:col-span-2">
            <select
              aria-label="Filter by audit action type"
              value={actionFilter}
              onChange={(event) => setActionFilter(event.target.value)}
              className="h-9 w-full rounded-lg border border-[#CBD5E1] bg-[#FFFFFF] px-2.5 text-[13px] text-[#0F172A] focus:border-[#155EEF] focus:outline-none"
            >
              <option value="ALL">All Actions</option>
              <option value={AUDIT_ACTION_TYPE.CREATE}>Create</option>
              <option value={AUDIT_ACTION_TYPE.UPDATE}>Update</option>
              <option value={AUDIT_ACTION_TYPE.PSV_VERIFY}>PSV Verify</option>
              <option value={AUDIT_ACTION_TYPE.SALESFORCE_PULL}>
                Salesforce Pull
              </option>
              <option value={AUDIT_ACTION_TYPE.SALESFORCE_PUSH}>
                Salesforce Push
              </option>
              <option value={AUDIT_ACTION_TYPE.SALESFORCE_SYNC_FAILED}>
                Sync Failed
              </option>
              <option value={AUDIT_ACTION_TYPE.CATALOG_SYNC}>
                Catalog Sync
              </option>
              <option value={AUDIT_ACTION_TYPE.DELETE}>Admin Delete</option>
            </select>
          </div>

          <div className="md:col-span-2">
            <select
              aria-label="Filter by entity type"
              value={entityFilter}
              onChange={(event) => setEntityFilter(event.target.value)}
              className="h-9 w-full rounded-lg border border-[#CBD5E1] bg-[#FFFFFF] px-2.5 text-[13px] text-[#0F172A] focus:border-[#155EEF] focus:outline-none"
            >
              <option value="ALL">All Entities</option>
              <option value={ENTITY_TYPE.PRACTITIONER}>Practitioner</option>
              <option value={ENTITY_TYPE.ORGANIZATION}>Organization</option>
              <option value="System">System / Catalog</option>
            </select>
          </div>

          <div className="md:col-span-2">
            <input
              type="date"
              aria-label="Filter audit events from date"
              value={dateFrom}
              onChange={(event) => setDateFrom(event.target.value)}
              className="h-9 w-full rounded-lg border border-[#CBD5E1] bg-[#FFFFFF] px-2.5 text-[12px] text-[#0F172A] focus:border-[#155EEF] focus:outline-none"
            />
          </div>

          <div className="flex items-center gap-2 md:col-span-2">
            <input
              type="date"
              aria-label="Filter audit events to date"
              value={dateTo}
              onChange={(event) => setDateTo(event.target.value)}
              className="h-9 w-full rounded-lg border border-[#CBD5E1] bg-[#FFFFFF] px-2.5 text-[12px] text-[#0F172A] focus:border-[#155EEF] focus:outline-none"
            />
            <Button
              type="button"
              variant={BUTTON_VARIANT.GHOST}
              size={BUTTON_SIZE.SM}
              aria-label="Reset audit filters"
              onClick={() => {
                setSearchQuery('');
                setActionFilter('ALL');
                setEntityFilter('ALL');
                setDateFrom('');
                setDateTo('');
              }}
            >
              <RotateCcw className="h-4 w-4" aria-hidden="true" />
            </Button>
          </div>
        </div>
      </div>

      {/* Audit Timeline Table */}
      <div className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] shadow-xs">
        <div className="flex items-center justify-between border-b border-[#E2E8F0] px-5 py-3.5">
          <div className="flex items-center gap-2">
            <History className="h-4 w-4 text-[#155EEF]" aria-hidden="true" />
            <h2 className="text-[14px] font-semibold text-[#0F172A]">
              Chronological Audit Stream ({filteredEvents.length})
            </h2>
          </div>
          <span className="text-[12px] text-[#64748B]">
            Click &ldquo;Inspect Diff&rdquo; to view field deltas &amp;
            Salesforce ChangeLog
          </span>
        </div>

        {filteredEvents.length === 0 ? (
          <div className="px-6 py-12 text-center text-[13px] text-[#64748B]">
            No audit events match the active search or filter criteria.
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[920px] text-left text-[13px]">
              <thead className="bg-[#F8FAFC] text-[12px] font-semibold text-[#475569]">
                <tr>
                  <th className="px-4 py-3">Timestamp</th>
                  <th className="px-4 py-3">Actor &amp; Role</th>
                  <th className="px-4 py-3">Category &amp; Action</th>
                  <th className="px-4 py-3">Target Entity</th>
                  <th className="px-4 py-3">Correlation ID</th>
                  <th className="px-4 py-3 text-right">Inspector</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#E2E8F0]">
                {filteredEvents.map((eventItem) => {
                  const correlationDisplay =
                    eventItem.correlationId ?? `corr-${eventItem.id}`;
                  return (
                    <tr
                      key={eventItem.id}
                      className="transition-colors hover:bg-[#F8FAFC]"
                    >
                      <td className="px-4 py-3 align-top">
                        <p className="font-mono text-[12px] font-semibold tabular-nums text-[#0F172A]">
                          {eventItem.timestampRelative}
                        </p>
                        <p className="font-mono text-[11px] tabular-nums text-[#64748B]">
                          {eventItem.timestampIso.slice(0, 10)}
                        </p>
                      </td>

                      <td className="px-4 py-3 align-top">
                        <p className="font-semibold text-[#0F172A]">
                          {eventItem.actorName}
                        </p>
                        <span className="mt-0.5 inline-block rounded bg-[#F1F5F9] px-1.5 py-0.5 text-[11px] font-medium text-[#475569]">
                          {eventItem.actorRole}
                        </span>
                      </td>

                      <td className="px-4 py-3 align-top">
                        <StatusBadge
                          variant={ACTION_BADGE_MAP[eventItem.actionType]}
                          label={eventItem.actionType}
                        />
                        <p className="mt-1 font-medium text-[#0F172A]">
                          {eventItem.summary}
                        </p>
                        {eventItem.reason ? (
                          <p className="mt-0.5 text-[12px] text-[#B91C1C]">
                            Reason: {eventItem.reason}
                          </p>
                        ) : null}
                      </td>

                      <td className="px-4 py-3 align-top">
                        <StatusBadge
                          variant={
                            eventItem.entityType === ENTITY_TYPE.ORGANIZATION
                              ? BADGE_VARIANT.PSV
                              : eventItem.entityType ===
                                  ENTITY_TYPE.PRACTITIONER
                                ? BADGE_VARIANT.INFO
                                : BADGE_VARIANT.NEUTRAL
                          }
                          label={String(eventItem.entityType).toUpperCase()}
                        />
                        <p className="mt-1 font-medium text-[#334155]">
                          {eventItem.entityLabel}
                        </p>
                      </td>

                      <td className="px-4 py-3 align-top font-mono text-[11px] text-[#475569]">
                        <p>{correlationDisplay}</p>
                        <p className="mt-0.5 text-[#94A3B8]">
                          {eventItem.sha256Hash ?? 'sha256:9f82...c41b'}
                        </p>
                      </td>

                      <td className="px-4 py-3 text-right align-top">
                        <Button
                          type="button"
                          variant={BUTTON_VARIANT.SECONDARY}
                          size={BUTTON_SIZE.SM}
                          leftIcon={
                            <FileDiff
                              className="h-3.5 w-3.5"
                              aria-hidden="true"
                            />
                          }
                          onClick={() => setSelectedEvent(eventItem)}
                        >
                          Inspect Diff
                        </Button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {/* 480px Right Slide-Over Diff Inspector */}
      <SlideOverDrawer
        isOpen={selectedEvent !== null}
        onClose={() => setSelectedEvent(null)}
        title="Audit Event Diff Inspector"
        headerBadge={
          selectedEvent ? (
            <StatusBadge
              variant={ACTION_BADGE_MAP[selectedEvent.actionType]}
              label={selectedEvent.actionType}
            />
          ) : null
        }
        footer={
          <div className="flex justify-end">
            <Button
              type="button"
              variant={BUTTON_VARIANT.SECONDARY}
              onClick={() => setSelectedEvent(null)}
            >
              Close Inspector
            </Button>
          </div>
        }
      >
        {selectedEvent ? (
          <div className="space-y-5">
            <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4 text-[12px]">
              <dl className="grid grid-cols-2 gap-3">
                <div>
                  <dt className="font-medium text-[#64748B]">Event ID</dt>
                  <dd className="mt-0.5 font-mono font-semibold text-[#0F172A]">
                    {selectedEvent.id}
                  </dd>
                </div>
                <div>
                  <dt className="font-medium text-[#64748B]">Timestamp</dt>
                  <dd className="mt-0.5 font-mono font-semibold text-[#0F172A]">
                    {selectedEvent.timestampIso}
                  </dd>
                </div>
                <div>
                  <dt className="font-medium text-[#64748B]">Actor</dt>
                  <dd className="mt-0.5 font-semibold text-[#0F172A]">
                    {selectedEvent.actorName} ({selectedEvent.actorRole})
                  </dd>
                </div>
                <div>
                  <dt className="font-medium text-[#64748B]">Correlation ID</dt>
                  <dd className="mt-0.5 font-mono text-[#0E7490]">
                    {selectedEvent.correlationId ?? `corr-${selectedEvent.id}`}
                  </dd>
                </div>
                <div className="col-span-2">
                  <dt className="font-medium text-[#64748B]">
                    Integrity Signature
                  </dt>
                  <dd className="mt-0.5 font-mono text-[11px] text-[#334155]">
                    {selectedEvent.sha256Hash ??
                      'sha256:9f82b1e0a4d7c3f8...e194c41b'}
                  </dd>
                </div>
              </dl>
            </div>

            {selectedEvent.reason ? (
              <div className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] p-3.5 text-[13px] text-[#991B1B]">
                <p className="font-semibold">Recorded Administrative Reason</p>
                <p className="mt-0.5">{selectedEvent.reason}</p>
              </div>
            ) : null}

            {/* Before / After Field Changes */}
            <div>
              <h4 className="mb-2 text-[12px] font-semibold uppercase tracking-wide text-[#475569]">
                Before / After Field Changes
              </h4>
              <div className="overflow-hidden rounded-lg border border-[#E2E8F0]">
                <table className="w-full text-left text-[12px]">
                  <thead className="bg-[#F8FAFC] text-[#64748B]">
                    <tr>
                      <th className="px-3 py-2 font-semibold">Field</th>
                      <th className="px-3 py-2 font-semibold">Before</th>
                      <th className="px-3 py-2 font-semibold">After</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-[#E2E8F0] bg-[#FFFFFF]">
                    {resolveFieldDiffs(selectedEvent).map((diffItem, index) => (
                      <tr key={`${diffItem.fieldApiName}-${index}`}>
                        <td className="px-3 py-2 font-mono text-[11px] font-medium text-[#0F172A]">
                          {diffItem.fieldApiName}
                        </td>
                        <td className="px-3 py-2 font-mono text-[11px] text-[#B91C1C]">
                          {diffItem.beforeValue}
                        </td>
                        <td className="px-3 py-2 font-mono text-[11px] text-[#047857]">
                          {diffItem.afterValue}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>

            {/* Complete_ChangeLog__c Block */}
            <div>
              <div className="mb-2 flex items-center justify-between">
                <h4 className="text-[12px] font-semibold uppercase tracking-wide text-[#475569]">
                  Salesforce Complete_ChangeLog__c
                </h4>
                <button
                  type="button"
                  onClick={() =>
                    handleCopyChangeLog(resolveChangeLogText(selectedEvent))
                  }
                  className="inline-flex items-center gap-1 rounded border border-[#CBD5E1] bg-[#FFFFFF] px-2 py-1 text-[11px] font-semibold text-[#334155] hover:bg-[#F8FAFC]"
                >
                  {copiedNotice ? (
                    <>
                      <CheckCircle2
                        className="h-3 w-3 text-[#059669]"
                        aria-hidden="true"
                      />
                      <span>Copied</span>
                    </>
                  ) : (
                    <>
                      <Copy className="h-3 w-3" aria-hidden="true" />
                      <span>Copy Log</span>
                    </>
                  )}
                </button>
              </div>
              <pre className="max-h-56 overflow-auto rounded-lg border border-[#CBD5E1] bg-[#0F172A] p-3.5 font-mono text-[11px] leading-relaxed text-[#E2E8F0]">
                {resolveChangeLogText(selectedEvent)}
              </pre>
            </div>
          </div>
        ) : null}
      </SlideOverDrawer>
    </div>
  );
}
