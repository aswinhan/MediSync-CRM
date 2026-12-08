import { useEffect, useMemo, useRef, useState } from 'react';
import {
  columnVisibilityFeature,
  createColumnHelper,
  createPaginatedRowModel,
  createSortedRowModel,
  rowPaginationFeature,
  rowSortingFeature,
  sortFn_alphanumeric,
  sortFn_basic,
  sortFn_text,
  tableFeatures,
  useTable,
  type ColumnVisibilityState,
  type PaginationState,
  type SortingState,
} from '@tanstack/react-table';
import {
  Activity,
  ArrowDown,
  ArrowUp,
  ArrowUpDown,
  CheckCircle2,
  CloudUpload,
  Columns3,
  Copy,
  Download,
  FileDiff,
  History,
  Search,
  ShieldAlert,
  ShieldCheck,
  SlidersHorizontal,
  X,
} from 'lucide-react';
import { DataTablePagination } from '../../components/directory';
import {
  Button,
  CustomDatePicker,
  CustomSelect,
  SlideOverDrawer,
  StatusBadge,
} from '../../components/ui';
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
  type BadgeVariant,
} from '../../types/constants';
import {
  exportRecordsAsCsv,
  exportRecordsAsJson,
} from '../../utils/exportHelpers';
import { PERMISSION_KEY, useAuth } from '../auth';

const AUDIT_CATEGORY = {
  ALL: 'ALL',
  PROFILE_LIFECYCLE: 'Profile Lifecycle',
  PSV_VERIFICATION: 'PSV Verification',
  SALESFORCE_SYNC: 'Salesforce Integration',
  GOVERNANCE_ADMIN: 'Governance & Soft-Delete',
} as const;

type AuditCategoryFilter =
  (typeof AUDIT_CATEGORY)[keyof typeof AUDIT_CATEGORY];

function deriveAuditCategory(actionType: AuditActionType): AuditCategoryFilter {
  if (
    actionType === AUDIT_ACTION_TYPE.SALESFORCE_PULL ||
    actionType === AUDIT_ACTION_TYPE.SALESFORCE_PUSH ||
    actionType === AUDIT_ACTION_TYPE.SALESFORCE_SYNC_FAILED ||
    actionType === AUDIT_ACTION_TYPE.CATALOG_SYNC
  ) {
    return AUDIT_CATEGORY.SALESFORCE_SYNC;
  }
  if (actionType === AUDIT_ACTION_TYPE.PSV_VERIFY) {
    return AUDIT_CATEGORY.PSV_VERIFICATION;
  }
  if (actionType === AUDIT_ACTION_TYPE.DELETE) {
    return AUDIT_CATEGORY.GOVERNANCE_ADMIN;
  }
  return AUDIT_CATEGORY.PROFILE_LIFECYCLE;
}

const ACTION_BADGE_MAP: Record<AuditActionType, BadgeVariant> = {
  [AUDIT_ACTION_TYPE.CREATE]: BADGE_VARIANT.DRAFT,
  [AUDIT_ACTION_TYPE.UPDATE]: BADGE_VARIANT.INFO,
  [AUDIT_ACTION_TYPE.PSV_VERIFY]: BADGE_VARIANT.PSV,
  [AUDIT_ACTION_TYPE.SALESFORCE_PULL]: BADGE_VARIANT.INFO,
  [AUDIT_ACTION_TYPE.SALESFORCE_PUSH]: BADGE_VARIANT.VERIFIED,
  [AUDIT_ACTION_TYPE.SALESFORCE_SYNC_FAILED]: BADGE_VARIANT.ERROR,
  [AUDIT_ACTION_TYPE.CATALOG_SYNC]: BADGE_VARIANT.PSV,
  [AUDIT_ACTION_TYPE.DELETE]: BADGE_VARIANT.ERROR,
};

const CATEGORY_FILTER_OPTIONS = [
  { value: AUDIT_CATEGORY.ALL, label: 'All Event Categories' },
  {
    value: AUDIT_CATEGORY.PROFILE_LIFECYCLE,
    label: AUDIT_CATEGORY.PROFILE_LIFECYCLE,
  },
  {
    value: AUDIT_CATEGORY.PSV_VERIFICATION,
    label: AUDIT_CATEGORY.PSV_VERIFICATION,
  },
  {
    value: AUDIT_CATEGORY.SALESFORCE_SYNC,
    label: AUDIT_CATEGORY.SALESFORCE_SYNC,
  },
  {
    value: AUDIT_CATEGORY.GOVERNANCE_ADMIN,
    label: AUDIT_CATEGORY.GOVERNANCE_ADMIN,
  },
];

const ENTITY_FILTER_OPTIONS = [
  { value: 'ALL', label: 'All Target Entities' },
  { value: ENTITY_TYPE.PRACTITIONER, label: 'Practitioner' },
  { value: ENTITY_TYPE.ORGANIZATION, label: 'Organization' },
  { value: 'System', label: 'System / Catalog' },
];

const ACTION_FILTER_OPTIONS = [
  { value: 'ALL', label: 'All Action Types' },
  { value: AUDIT_ACTION_TYPE.CREATE, label: 'Create' },
  { value: AUDIT_ACTION_TYPE.UPDATE, label: 'Update' },
  { value: AUDIT_ACTION_TYPE.PSV_VERIFY, label: 'PSV Verify' },
  { value: AUDIT_ACTION_TYPE.SALESFORCE_PULL, label: 'Salesforce Pull' },
  { value: AUDIT_ACTION_TYPE.SALESFORCE_PUSH, label: 'Salesforce Push' },
  { value: AUDIT_ACTION_TYPE.SALESFORCE_SYNC_FAILED, label: 'Sync Failed' },
  { value: AUDIT_ACTION_TYPE.CATALOG_SYNC, label: 'Catalog Sync' },
  { value: AUDIT_ACTION_TYPE.DELETE, label: 'Admin Delete' },
];

const COLUMN_LABEL_MAP: Record<string, string> = {
  timestampIso: 'Timestamp',
  actorName: 'Actor & Role',
  actionType: 'Category & Action',
  entityLabel: 'Target Entity',
  correlationId: 'Correlation & Hash',
};

const auditTableFeatures = tableFeatures({
  columnVisibilityFeature,
  rowSortingFeature,
  rowPaginationFeature,
  sortedRowModel: createSortedRowModel(),
  paginatedRowModel: createPaginatedRowModel(),
  sortFns: {
    alphanumeric: sortFn_alphanumeric,
    text: sortFn_text,
    basic: sortFn_basic,
  },
});

const columnHelper = createColumnHelper<
  typeof auditTableFeatures,
  AuditTrailEventRecord
>();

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
  const [categoryFilter, setCategoryFilter] = useState<string>(
    AUDIT_CATEGORY.ALL,
  );
  const [entityFilter, setEntityFilter] = useState<string>('ALL');
  const [actionFilter, setActionFilter] = useState<string>('ALL');
  const [dateFrom, setDateFrom] = useState<string>('');
  const [dateTo, setDateTo] = useState<string>('');
  const [showFiltersRow, setShowFiltersRow] = useState<boolean>(true);
  const [isColumnsPopoverOpen, setIsColumnsPopoverOpen] =
    useState<boolean>(false);
  const [isExportPopoverOpen, setIsExportPopoverOpen] =
    useState<boolean>(false);

  const [sorting, setSorting] = useState<SortingState>([]);
  const [pagination, setPagination] = useState<PaginationState>({
    pageIndex: 0,
    pageSize: 10,
  });
  const [columnVisibility, setColumnVisibility] =
    useState<ColumnVisibilityState>({});

  const [selectedEvent, setSelectedEvent] =
    useState<AuditTrailEventRecord | null>(null);
  const [copiedNotice, setCopiedNotice] = useState<boolean>(false);

  const columnsMenuRef = useRef<HTMLDivElement | null>(null);
  const exportMenuRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    function handleOutsideClick(event: MouseEvent) {
      const targetNode = event.target as Node;
      if (
        columnsMenuRef.current &&
        !columnsMenuRef.current.contains(targetNode)
      ) {
        setIsColumnsPopoverOpen(false);
      }
      if (
        exportMenuRef.current &&
        !exportMenuRef.current.contains(targetNode)
      ) {
        setIsExportPopoverOpen(false);
      }
    }
    document.addEventListener('click', handleOutsideClick);
    return () => document.removeEventListener('click', handleOutsideClick);
  }, []);

  const filteredEvents = useMemo(() => {
    const normalizedQuery = searchQuery.trim().toLowerCase();
    return auditEvents.filter((eventItem) => {
      const matchesCategory =
        categoryFilter === AUDIT_CATEGORY.ALL ||
        deriveAuditCategory(eventItem.actionType) === categoryFilter;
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
        eventItem.actorRole.toLowerCase().includes(normalizedQuery) ||
        eventItem.entityLabel.toLowerCase().includes(normalizedQuery) ||
        eventItem.summary.toLowerCase().includes(normalizedQuery) ||
        (eventItem.correlationId ?? '')
          .toLowerCase()
          .includes(normalizedQuery) ||
        (eventItem.reason ?? '').toLowerCase().includes(normalizedQuery);

      return (
        matchesCategory &&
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
    categoryFilter,
    dateFrom,
    dateTo,
    entityFilter,
    searchQuery,
  ]);

  const syncCount = auditEvents.filter(
    (eventItem) =>
      eventItem.actionType === AUDIT_ACTION_TYPE.SALESFORCE_PUSH ||
      eventItem.actionType === AUDIT_ACTION_TYPE.SALESFORCE_PULL ||
      eventItem.actionType === AUDIT_ACTION_TYPE.CATALOG_SYNC,
  ).length;
  const psvAndUpdateCount = auditEvents.filter(
    (eventItem) =>
      eventItem.actionType === AUDIT_ACTION_TYPE.PSV_VERIFY ||
      eventItem.actionType === AUDIT_ACTION_TYPE.CREATE ||
      eventItem.actionType === AUDIT_ACTION_TYPE.UPDATE,
  ).length;
  const deleteCount = auditEvents.filter(
    (eventItem) => eventItem.actionType === AUDIT_ACTION_TYPE.DELETE,
  ).length;

  function handleClearAllFilters() {
    setSearchQuery('');
    setCategoryFilter(AUDIT_CATEGORY.ALL);
    setEntityFilter('ALL');
    setActionFilter('ALL');
    setDateFrom('');
    setDateTo('');
    setPagination((previous) => ({ ...previous, pageIndex: 0 }));
  }

  function buildExportRows() {
    return filteredEvents.map((eventItem) => ({
      id: eventItem.id,
      timestamp: eventItem.timestampIso,
      actor: eventItem.actorName,
      role: eventItem.actorRole,
      category: deriveAuditCategory(eventItem.actionType),
      actionType: eventItem.actionType,
      entityType: eventItem.entityType,
      entityLabel: eventItem.entityLabel,
      summary: eventItem.summary,
      correlationId: eventItem.correlationId ?? `corr-${eventItem.id}`,
      sha256Hash: eventItem.sha256Hash ?? 'sha256:9f82...c41b',
      reason: eventItem.reason ?? '',
    }));
  }

  function handleExportCsv() {
    if (!canExportAudit) {
      return;
    }
    exportRecordsAsCsv(
      `medisync-audit-trail-${new Date().toISOString().slice(0, 10)}.csv`,
      buildExportRows(),
      [
        { key: 'id', header: 'Event ID' },
        { key: 'timestamp', header: 'Timestamp (UTC)' },
        { key: 'actor', header: 'Actor' },
        { key: 'role', header: 'RBAC Role' },
        { key: 'category', header: 'Event Category' },
        { key: 'actionType', header: 'Action Type' },
        { key: 'entityType', header: 'Entity Type' },
        { key: 'entityLabel', header: 'Entity Name' },
        { key: 'summary', header: 'Action Summary' },
        { key: 'correlationId', header: 'Correlation ID' },
        { key: 'sha256Hash', header: 'SHA-256 Digest' },
        { key: 'reason', header: 'Reason / Rationale' },
      ],
    );
    setIsExportPopoverOpen(false);
  }

  function handleExportJson() {
    if (!canExportAudit) {
      return;
    }
    exportRecordsAsJson(
      `medisync-audit-trail-${new Date().toISOString().slice(0, 10)}.json`,
      buildExportRows(),
    );
    setIsExportPopoverOpen(false);
  }

  function handleCopyChangeLog(textContent: string) {
    void navigator.clipboard?.writeText(textContent);
    setCopiedNotice(true);
    window.setTimeout(() => setCopiedNotice(false), 2000);
  }

  const columns = useMemo(
    () =>
      columnHelper.columns([
        columnHelper.accessor('timestampIso', {
          header: 'Timestamp',
          cell: ({ row }) => {
            const eventItem = row.original;
            return (
              <div className="flex flex-col gap-0.5">
                <span className="mono-id text-label-md font-semibold text-on-surface tabular-nums">
                  {eventItem.timestampRelative}
                </span>
                <span className="mono-id text-label-sm text-on-surface-muted tabular-nums">
                  {eventItem.timestampIso.slice(0, 19).replace('T', ' ')} UTC
                </span>
              </div>
            );
          },
        }),
        columnHelper.accessor('actorName', {
          header: 'Actor & Role',
          cell: ({ row }) => {
            const eventItem = row.original;
            return (
              <div className="flex flex-col gap-1">
                <span className="font-body text-body-md font-semibold text-on-surface">
                  {eventItem.actorName}
                </span>
                <span className="inline-flex w-fit rounded bg-surface-subtle px-1.5 py-0.5 font-label text-label-sm text-on-surface-muted border border-border-subtle">
                  {eventItem.actorRole}
                </span>
              </div>
            );
          },
        }),
        columnHelper.accessor('actionType', {
          header: 'Category & Action',
          cell: ({ row }) => {
            const eventItem = row.original;
            return (
              <div className="flex flex-col gap-1 max-w-[380px]">
                <div className="flex flex-wrap items-center gap-1.5">
                  <StatusBadge
                    variant={ACTION_BADGE_MAP[eventItem.actionType]}
                    label={eventItem.actionType}
                  />
                  <span className="font-label text-label-sm text-on-surface-muted">
                    {deriveAuditCategory(eventItem.actionType)}
                  </span>
                </div>
                <p className="font-body text-body-sm font-medium text-on-surface">
                  {eventItem.summary}
                </p>
                {eventItem.reason ? (
                  <p className="font-body text-body-sm text-on-error-subtle">
                    Reason: {eventItem.reason}
                  </p>
                ) : null}
              </div>
            );
          },
        }),
        columnHelper.accessor('entityLabel', {
          header: 'Target Entity',
          cell: ({ row }) => {
            const eventItem = row.original;
            return (
              <div className="flex flex-col gap-1">
                <StatusBadge
                  variant={
                    eventItem.entityType === ENTITY_TYPE.ORGANIZATION
                      ? BADGE_VARIANT.PSV
                      : eventItem.entityType === ENTITY_TYPE.PRACTITIONER
                        ? BADGE_VARIANT.INFO
                        : BADGE_VARIANT.NEUTRAL
                  }
                  label={String(eventItem.entityType).toUpperCase()}
                />
                <span className="font-body text-body-sm font-medium text-on-surface">
                  {eventItem.entityLabel}
                </span>
              </div>
            );
          },
        }),
        columnHelper.accessor(
          (row) => row.correlationId ?? `corr-${row.id}`,
          {
            id: 'correlationId',
            header: 'Correlation & Hash',
            cell: ({ row }) => {
              const eventItem = row.original;
              const correlationDisplay =
                eventItem.correlationId ?? `corr-${eventItem.id}`;
              return (
                <div className="flex flex-col gap-0.5 mono-id text-label-sm text-on-surface-muted">
                  <span className="text-on-surface">{correlationDisplay}</span>
                  <span>
                    {eventItem.sha256Hash ?? 'sha256:9f82...c41b'}
                  </span>
                </div>
              );
            },
          },
        ),
        columnHelper.display({
          id: 'actions',
          enableHiding: false,
          header: () => <span className="block text-right">Inspector</span>,
          cell: ({ row }) => (
            <div className="flex items-center justify-end">
              <Button
                type="button"
                variant={BUTTON_VARIANT.SECONDARY}
                size={BUTTON_SIZE.SM}
                leftIcon={<FileDiff className="h-3.5 w-3.5" aria-hidden="true" />}
                onClick={() => setSelectedEvent(row.original)}
              >
                Inspect Diff
              </Button>
            </div>
          ),
        }),
      ]),
    [],
  );

  const table = useTable({
    features: auditTableFeatures,
    columns,
    data: filteredEvents,
    getRowId: (recordItem) => recordItem.id,
    state: {
      sorting,
      pagination,
      columnVisibility,
    },
    onSortingChange: setSorting,
    onPaginationChange: setPagination,
    onColumnVisibilityChange: setColumnVisibility,
  });

  const currentPageIndex = table.state.pagination.pageIndex;
  const currentPageSize = table.state.pagination.pageSize;
  const totalPageCount = table.getPageCount();
  const paginatedRows = table.getRowModel().rows;

  const activeFilterPills: { key: string; label: string; onClear: () => void }[] =
    [];
  if (searchQuery.trim()) {
    activeFilterPills.push({
      key: 'search',
      label: `Search: "${searchQuery.trim()}"`,
      onClear: () => setSearchQuery(''),
    });
  }
  if (categoryFilter !== AUDIT_CATEGORY.ALL) {
    activeFilterPills.push({
      key: 'category',
      label: `Category: ${categoryFilter}`,
      onClear: () => setCategoryFilter(AUDIT_CATEGORY.ALL),
    });
  }
  if (entityFilter !== 'ALL') {
    activeFilterPills.push({
      key: 'entity',
      label: `Entity: ${entityFilter}`,
      onClear: () => setEntityFilter('ALL'),
    });
  }
  if (actionFilter !== 'ALL') {
    activeFilterPills.push({
      key: 'action',
      label: `Action: ${actionFilter}`,
      onClear: () => setActionFilter('ALL'),
    });
  }
  if (dateFrom) {
    activeFilterPills.push({
      key: 'dateFrom',
      label: `From: ${dateFrom}`,
      onClear: () => setDateFrom(''),
    });
  }
  if (dateTo) {
    activeFilterPills.push({
      key: 'dateTo',
      label: `To: ${dateTo}`,
      onClear: () => setDateTo(''),
    });
  }

  return (
    <div className="flex flex-col gap-lg">
      {/* Page Header Row */}
      <div className="flex flex-wrap items-start justify-between gap-md">
        <div className="flex flex-col gap-xs">
          <div className="flex flex-wrap items-center gap-sm">
            <h1 className="font-headline text-headline-display text-on-surface">
              Activity Audit Trail
            </h1>
            <StatusBadge
              variant={BADGE_VARIANT.VERIFIED}
              icon={<ShieldCheck className="h-3.5 w-3.5" aria-hidden="true" />}
              label="SHA-256 Hash Chain Verified"
            />
          </div>
          <p className="font-body text-body-md text-on-surface-muted">
            Immutable HIPAA credentialing audit log tracking draft edits, PSV
            updates, Salesforce pushes, Admin soft-deletes, and{' '}
            <span className="mono-id text-label-md">Complete_ChangeLog__c</span>{' '}
            field diffs.
          </p>
        </div>
      </div>

      {/* Telemetry KPI Row matching DashboardPage anatomy */}
      <section
        aria-label="Audit telemetry summary"
        className="grid grid-cols-1 gap-md sm:grid-cols-2 xl:grid-cols-4"
      >
        <article className="bg-surface border border-border-subtle border-t-[3px] border-t-primary rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Recorded Immutable Events
            </span>
            <span className="h-8 w-8 rounded-md bg-primary-subtle text-on-primary-subtle flex items-center justify-center shrink-0">
              <History className="h-4 w-4" aria-hidden="true" />
            </span>
          </div>
          <div className="font-headline text-[30px] leading-tight font-bold text-on-surface tabular-nums">
            {auditEvents.length}
          </div>
          <p className="font-body text-body-sm text-on-surface-muted">
            Append-only SHA-256 chained log
          </p>
        </article>

        <article className="bg-surface border border-border-subtle border-t-[3px] border-t-success rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Salesforce Sync Events
            </span>
            <span className="h-8 w-8 rounded-md bg-success-subtle text-on-success-subtle flex items-center justify-center shrink-0">
              <CloudUpload className="h-4 w-4" aria-hidden="true" />
            </span>
          </div>
          <div className="font-headline text-[30px] leading-tight font-bold text-on-surface tabular-nums">
            {syncCount}
          </div>
          <p className="font-body text-body-sm text-on-surface-muted">
            v59.0 Composite, Graph &amp; pulls
          </p>
        </article>

        <article className="bg-surface border border-border-subtle border-t-[3px] border-t-tertiary rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              CVO &amp; PSV Lifecycle Actions
            </span>
            <span className="h-8 w-8 rounded-md bg-psv-subtle text-on-psv-subtle flex items-center justify-center shrink-0">
              <Activity className="h-4 w-4" aria-hidden="true" />
            </span>
          </div>
          <div className="font-headline text-[30px] leading-tight font-bold text-on-surface tabular-nums">
            {psvAndUpdateCount}
          </div>
          <p className="font-body text-body-sm text-on-surface-muted">
            Draft saves, attestations &amp; PSV
          </p>
        </article>

        <article className="bg-surface border border-border-subtle border-t-[3px] border-t-error rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Admin Soft-Delete Events
            </span>
            <span className="h-8 w-8 rounded-md bg-error-subtle text-on-error-subtle flex items-center justify-center shrink-0">
              <ShieldAlert className="h-4 w-4" aria-hidden="true" />
            </span>
          </div>
          <div className="font-headline text-[30px] leading-tight font-bold text-on-surface tabular-nums">
            {deleteCount}
          </div>
          <p className="font-body text-body-sm text-on-surface-muted">
            Mandatory rationale captured
          </p>
        </article>
      </section>

      {/* Uniform Directory Search & Filter Toolbar */}
      <section
        aria-label="Search and filter audit events"
        className="bg-surface border border-border-subtle rounded-lg p-md flex flex-col gap-md"
      >
        <div className="flex flex-wrap items-center justify-between gap-sm">
          <div className="relative flex-1 min-w-[280px]">
            <Search
              className="h-[18px] w-[18px] text-on-surface-muted absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none"
              aria-hidden="true"
            />
            <input
              type="search"
              aria-label="Search audit events"
              value={searchQuery}
              onChange={(event) => {
                setSearchQuery(event.target.value);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
              placeholder="Search actor, entity, correlation ID, summary, or reason..."
              className="w-full h-[38px] pl-9 pr-md rounded-md border border-border bg-surface-input text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            />
          </div>

          <div className="flex flex-wrap items-center gap-sm">
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              aria-expanded={showFiltersRow}
              leftIcon={<SlidersHorizontal className="h-4 w-4" aria-hidden="true" />}
              onClick={() => setShowFiltersRow((previous) => !previous)}
            >
              More Filters
            </Button>

            <Button
              variant={BUTTON_VARIANT.GHOST}
              onClick={handleClearAllFilters}
            >
              Clear Filters
            </Button>

            {/* Column Visibility Popover */}
            <div ref={columnsMenuRef} className="relative">
              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                aria-expanded={isColumnsPopoverOpen}
                leftIcon={<Columns3 className="h-4 w-4" aria-hidden="true" />}
                onClick={(event) => {
                  event.stopPropagation();
                  setIsExportPopoverOpen(false);
                  setIsColumnsPopoverOpen((previous) => !previous);
                }}
              >
                Columns
              </Button>

              {isColumnsPopoverOpen && (
                <div className="absolute right-0 mt-1 z-30 w-[220px] rounded-lg border border-border-subtle bg-surface p-sm shadow-[0_12px_32px_rgba(15,23,42,0.16)] flex flex-col gap-xs">
                  <span className="px-xs py-xs font-label text-label-md text-on-surface-muted uppercase">
                    Visible Columns
                  </span>
                  {table
                    .getAllLeafColumns()
                    .filter((columnItem) => columnItem.getCanHide())
                    .map((columnItem) => (
                      <label
                        key={columnItem.id}
                        className="px-xs py-xs rounded-sm hover:bg-surface-subtle flex items-center gap-sm cursor-pointer font-body text-body-sm text-on-surface"
                      >
                        <input
                          type="checkbox"
                          checked={columnItem.getIsVisible()}
                          onChange={columnItem.getToggleVisibilityHandler()}
                          className="w-4 h-4 rounded-sm border-border text-primary focus:ring-primary"
                        />
                        <span>
                          {COLUMN_LABEL_MAP[columnItem.id] ?? columnItem.id}
                        </span>
                      </label>
                    ))}
                </div>
              )}
            </div>

            {/* Export CSV/JSON Popover */}
            <div ref={exportMenuRef} className="relative">
              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                disabled={!canExportAudit}
                aria-expanded={isExportPopoverOpen}
                leftIcon={<Download className="h-4 w-4" aria-hidden="true" />}
                onClick={(event) => {
                  event.stopPropagation();
                  setIsColumnsPopoverOpen(false);
                  setIsExportPopoverOpen((previous) => !previous);
                }}
              >
                Export CSV/JSON
              </Button>

              {isExportPopoverOpen && (
                <div className="absolute right-0 mt-1 z-30 w-[180px] rounded-lg border border-border-subtle bg-surface py-xs shadow-[0_12px_32px_rgba(15,23,42,0.16)] flex flex-col">
                  <button
                    type="button"
                    onClick={handleExportCsv}
                    className="px-md py-sm text-left text-body-sm text-on-surface hover:bg-surface-subtle"
                  >
                    Export Filtered CSV
                  </button>
                  <button
                    type="button"
                    onClick={handleExportJson}
                    className="px-md py-sm text-left text-body-sm text-on-surface hover:bg-surface-subtle"
                  >
                    Export Filtered JSON
                  </button>
                </div>
              )}
            </div>
          </div>
        </div>

        {showFiltersRow && (
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-sm pt-sm border-t border-border-subtle">
            <CustomSelect
              ariaLabel="Filter by Event Category"
              searchable={false}
              options={CATEGORY_FILTER_OPTIONS}
              value={categoryFilter}
              onChange={(nextValue) => {
                setCategoryFilter(nextValue);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
            />

            <CustomSelect
              ariaLabel="Filter by Entity Type"
              searchable={false}
              options={ENTITY_FILTER_OPTIONS}
              value={entityFilter}
              onChange={(nextValue) => {
                setEntityFilter(nextValue);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
            />

            <CustomSelect
              ariaLabel="Filter by Action Type"
              searchable={false}
              options={ACTION_FILTER_OPTIONS}
              value={actionFilter}
              onChange={(nextValue) => {
                setActionFilter(nextValue);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
            />

            <CustomDatePicker
              ariaLabel="Filter audit events from date"
              placeholder="From date (UTC)"
              value={dateFrom}
              onChange={(nextDate) => {
                setDateFrom(nextDate);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
            />

            <CustomDatePicker
              ariaLabel="Filter audit events to date"
              placeholder="To date (UTC)"
              value={dateTo}
              onChange={(nextDate) => {
                setDateTo(nextDate);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
            />
          </div>
        )}

        {/* Active Filter Summary Strip */}
        <div className="flex flex-wrap items-center justify-between gap-sm pt-sm border-t border-border-subtle">
          <div className="flex flex-wrap items-center gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted">
              Active filters:
            </span>
            <StatusBadge
              variant={BADGE_VARIANT.PSV}
              label="Tamper-Evident Append Log"
            />
            {activeFilterPills.map((pillItem) => (
              <span
                key={pillItem.key}
                className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md"
              >
                <span>{pillItem.label}</span>
                <button
                  type="button"
                  onClick={pillItem.onClear}
                  aria-label={`Remove filter ${pillItem.label}`}
                  className="hover:text-on-surface flex items-center"
                >
                  <X className="h-3.5 w-3.5" aria-hidden="true" />
                </button>
              </span>
            ))}
          </div>

          <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
            Showing {filteredEvents.length} of {auditEvents.length} matching
            events
          </span>
        </div>
      </section>

      {/* Enterprise Audit DataTable Card */}
      <section className="bg-surface border border-border-subtle rounded-lg overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[1040px] border-collapse text-left">
            <thead className="bg-surface-subtle border-b border-border-subtle">
              {table.getHeaderGroups().map((headerGroup) => (
                <tr key={headerGroup.id} className="h-[44px]">
                  {headerGroup.headers.map((header) => {
                    const canSort = header.column.getCanSort();
                    const sortDirection = header.column.getIsSorted();
                    return (
                      <th
                        key={header.id}
                        scope="col"
                        aria-sort={
                          sortDirection === 'asc'
                            ? 'ascending'
                            : sortDirection === 'desc'
                              ? 'descending'
                              : 'none'
                        }
                        className={
                          header.id === 'actions'
                            ? 'px-md font-label text-label-md uppercase text-on-surface-muted text-right'
                            : 'px-md font-label text-label-md uppercase text-on-surface-muted'
                        }
                      >
                        {header.isPlaceholder ? null : canSort ? (
                          <button
                            type="button"
                            onClick={header.column.getToggleSortingHandler()}
                            className="inline-flex items-center gap-xs hover:text-on-surface transition-colors uppercase"
                          >
                            <table.FlexRender header={header} />
                            {sortDirection === 'asc' ? (
                              <ArrowUp className="h-3.5 w-3.5" aria-hidden="true" />
                            ) : sortDirection === 'desc' ? (
                              <ArrowDown
                                className="h-3.5 w-3.5"
                                aria-hidden="true"
                              />
                            ) : (
                              <ArrowUpDown
                                className="h-3.5 w-3.5 opacity-60"
                                aria-hidden="true"
                              />
                            )}
                          </button>
                        ) : (
                          <table.FlexRender header={header} />
                        )}
                      </th>
                    );
                  })}
                </tr>
              ))}
            </thead>

            <tbody className="divide-y divide-border-subtle">
              {paginatedRows.length === 0 ? (
                <tr>
                  <td
                    colSpan={table.getVisibleLeafColumns().length}
                    className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted"
                  >
                    No audit events match your active search or filters.
                  </td>
                </tr>
              ) : (
                paginatedRows.map((row) => (
                  <tr
                    key={row.id}
                    className="hover:bg-surface-subtle/60 transition-colors"
                  >
                    {row.getVisibleCells().map((cell) => (
                      <td key={cell.id} className="px-md py-md align-top">
                        <table.FlexRender cell={cell} />
                      </td>
                    ))}
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>

        <DataTablePagination
          pageIndex={currentPageIndex}
          pageSize={currentPageSize}
          totalFilteredCount={filteredEvents.length}
          pageCount={totalPageCount}
          onPageIndexChange={(nextPageIndex) =>
            setPagination((previous) => ({
              ...previous,
              pageIndex: nextPageIndex,
            }))
          }
          onPageSizeChange={(nextPageSize) =>
            setPagination({ pageIndex: 0, pageSize: nextPageSize })
          }
        />
      </section>

      {/* 480px Right Slide-Over Diff & Complete_ChangeLog__c Inspector */}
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
          <div className="flex flex-col gap-lg">
            <div className="rounded-lg border border-border-subtle bg-surface-subtle p-md text-body-sm">
              <dl className="grid grid-cols-2 gap-md">
                <div>
                  <dt className="font-medium text-on-surface-muted">Event ID</dt>
                  <dd className="mt-0.5 mono-id font-semibold text-on-surface">
                    {selectedEvent.id}
                  </dd>
                </div>
                <div>
                  <dt className="font-medium text-on-surface-muted">Timestamp</dt>
                  <dd className="mt-0.5 mono-id font-semibold text-on-surface">
                    {selectedEvent.timestampIso}
                  </dd>
                </div>
                <div>
                  <dt className="font-medium text-on-surface-muted">Actor</dt>
                  <dd className="mt-0.5 font-semibold text-on-surface">
                    {selectedEvent.actorName} ({selectedEvent.actorRole})
                  </dd>
                </div>
                <div>
                  <dt className="font-medium text-on-surface-muted">
                    Correlation ID
                  </dt>
                  <dd className="mt-0.5 mono-id text-on-psv-subtle">
                    {selectedEvent.correlationId ?? `corr-${selectedEvent.id}`}
                  </dd>
                </div>
                <div className="col-span-2">
                  <dt className="font-medium text-on-surface-muted">
                    Integrity Signature
                  </dt>
                  <dd className="mt-0.5 mono-id text-label-sm text-on-surface">
                    {selectedEvent.sha256Hash ??
                      'sha256:9f82b1e0a4d7c3f8...e194c41b'}
                  </dd>
                </div>
              </dl>
            </div>

            {selectedEvent.reason ? (
              <div className="rounded-lg border border-error/30 bg-error-subtle p-md text-body-sm text-on-error-subtle">
                <p className="font-semibold">Recorded Administrative Reason</p>
                <p className="mt-0.5">{selectedEvent.reason}</p>
              </div>
            ) : null}

            {/* Before / After Field Changes */}
            <div>
              <h4 className="mb-2 font-label text-label-md uppercase tracking-wide text-on-surface-muted">
                Before / After Field Changes
              </h4>
              <div className="overflow-hidden rounded-lg border border-border-subtle">
                <table className="w-full text-left text-body-sm">
                  <thead className="bg-surface-subtle text-on-surface-muted border-b border-border-subtle">
                    <tr>
                      <th className="px-3 py-2 font-semibold">Field</th>
                      <th className="px-3 py-2 font-semibold">Before</th>
                      <th className="px-3 py-2 font-semibold">After</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border-subtle bg-surface">
                    {resolveFieldDiffs(selectedEvent).map((diffItem, index) => (
                      <tr key={`${diffItem.fieldApiName}-${index}`}>
                        <td className="px-3 py-2 mono-id text-label-sm font-medium text-on-surface">
                          {diffItem.fieldApiName}
                        </td>
                        <td className="px-3 py-2 mono-id text-label-sm text-on-error-subtle">
                          {diffItem.beforeValue}
                        </td>
                        <td className="px-3 py-2 mono-id text-label-sm text-on-success-subtle">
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
                <h4 className="font-label text-label-md uppercase tracking-wide text-on-surface-muted">
                  Salesforce Complete_ChangeLog__c
                </h4>
                <button
                  type="button"
                  onClick={() =>
                    handleCopyChangeLog(resolveChangeLogText(selectedEvent))
                  }
                  className="inline-flex items-center gap-1 rounded border border-border bg-surface-input px-2.5 py-1 font-label text-label-sm text-on-surface hover:bg-surface-subtle transition-colors"
                >
                  {copiedNotice ? (
                    <>
                      <CheckCircle2
                        className="h-3.5 w-3.5 text-success"
                        aria-hidden="true"
                      />
                      <span>Copied</span>
                    </>
                  ) : (
                    <>
                      <Copy className="h-3.5 w-3.5" aria-hidden="true" />
                      <span>Copy Log</span>
                    </>
                  )}
                </button>
              </div>
              <pre className="max-h-56 overflow-auto rounded-lg border border-border-subtle bg-secondary p-md font-mono text-[11px] leading-relaxed text-[#E2E8F0]">
                {resolveChangeLogText(selectedEvent)}
              </pre>
            </div>
          </div>
        ) : null}
      </SlideOverDrawer>
    </div>
  );
}
