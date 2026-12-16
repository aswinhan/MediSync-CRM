import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  columnVisibilityFeature,
  createColumnHelper,
  createPaginatedRowModel,
  createSortedRowModel,
  rowPaginationFeature,
  rowSelectionFeature,
  rowSortingFeature,
  sortFn_alphanumeric,
  sortFn_basic,
  sortFn_text,
  tableFeatures,
  useTable,
  type ColumnVisibilityState,
  type PaginationState,
  type RowSelectionState,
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
  Trash2,
  X,
} from 'lucide-react';
import { DataTablePagination } from '../../components/directory';
import {
  AnchoredPortalMenu,
  Button,
  ConfirmDeleteModal,
  CustomCheckbox,
  CustomDatePicker,
  CustomSelect,
  SlideOverDrawer,
  StatusBadge,
  TOAST_VARIANT,
  useToast,
} from '../../components/ui';
import {
  AUDIT_ACTION_TYPE,
  type AuditActionType,
  type AuditFieldDiff,
  type AuditTrailEventRecord,
} from '../../data/profileModels';
import { extractApiErrorMessage } from '../../services/apiClient';
import { moduleApi, type AuditEventDetailDto, type AuditEventSummaryDto, type AuditSummaryDto } from '../../services/moduleApi';
import { formatRelativeTimeFromUtc } from '../../services/credentialingApi';
import { formatUsDateTime } from '../../utils/dateFormat';
import {
  BADGE_VARIANT,
  BUTTON_SIZE,
  BUTTON_VARIANT,
  ENTITY_TYPE,
  type BadgeVariant,
  USER_ROLE,
} from '../../types/constants';
import { exportRecordsAsCsv, exportRecordsAsJson } from '../../utils/exportHelpers';
import { BACKEND_ROLE_NAME, PERMISSION_KEY, useAuth } from '../auth';

const AUDIT_CATEGORY = {
  ALL: 'ALL',
  PROFILE_LIFECYCLE: 'Profile Lifecycle',
  PSV_VERIFICATION: 'PSV Verification',
  SALESFORCE_SYNC: 'Salesforce Integration',
  GOVERNANCE_ADMIN: 'Governance & Soft-Delete',
  MASTER_DATA: 'Master Data',
  DATABASE_MAINTENANCE: 'Database Maintenance',
} as const;

type AuditCategoryFilter =
  (typeof AUDIT_CATEGORY)[keyof typeof AUDIT_CATEGORY];

function mapAuditCategoryLabel(
  category: string | number | undefined,
  actionType: AuditActionType,
): AuditCategoryFilter {
  const normalized = String(category ?? '').toLowerCase();
  if (normalized === '4' || normalized === 'masterdata') {
    return AUDIT_CATEGORY.MASTER_DATA;
  }
  if (normalized === '5' || normalized === 'databasemaintenance') {
    return AUDIT_CATEGORY.DATABASE_MAINTENANCE;
  }
  if (normalized === '2' || normalized === 'salesforceintegration') {
    return AUDIT_CATEGORY.SALESFORCE_SYNC;
  }
  if (normalized === '1' || normalized === 'documentcustody') {
    return AUDIT_CATEGORY.PSV_VERIFICATION;
  }
  if (normalized === '3' || normalized === 'securityrbac') {
    return AUDIT_CATEGORY.GOVERNANCE_ADMIN;
  }
  if (normalized === '0' || normalized === 'profilelifecycle') {
    return AUDIT_CATEGORY.PROFILE_LIFECYCLE;
  }
  return deriveAuditCategory(actionType);
}

function mapCategoryFilterToApiParam(filter: string): string | undefined {
  switch (filter) {
    case AUDIT_CATEGORY.PROFILE_LIFECYCLE:
      return 'ProfileLifecycle';
    case AUDIT_CATEGORY.PSV_VERIFICATION:
      return 'DocumentCustody';
    case AUDIT_CATEGORY.SALESFORCE_SYNC:
      return 'SalesforceIntegration';
    case AUDIT_CATEGORY.GOVERNANCE_ADMIN:
      return 'SecurityRbac';
    case AUDIT_CATEGORY.MASTER_DATA:
      return 'MasterData';
    case AUDIT_CATEGORY.DATABASE_MAINTENANCE:
      return 'DatabaseMaintenance';
    default:
      return undefined;
  }
}

function deriveAuditCategory(actionType: AuditActionType): AuditCategoryFilter {
  if (
    actionType === AUDIT_ACTION_TYPE.BACKUP_CREATED ||
    actionType === AUDIT_ACTION_TYPE.BACKUP_FAILED ||
    actionType === AUDIT_ACTION_TYPE.DATABASE_RESTORED ||
    actionType === AUDIT_ACTION_TYPE.RESTORE_FAILED
  ) {
    return AUDIT_CATEGORY.DATABASE_MAINTENANCE;
  }
  if (
    actionType === AUDIT_ACTION_TYPE.ACTIVATED ||
    actionType === AUDIT_ACTION_TYPE.DEACTIVATED
  ) {
    return AUDIT_CATEGORY.MASTER_DATA;
  }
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
  [AUDIT_ACTION_TYPE.ACTIVATED]: BADGE_VARIANT.VERIFIED,
  [AUDIT_ACTION_TYPE.DEACTIVATED]: BADGE_VARIANT.NEUTRAL,
  [AUDIT_ACTION_TYPE.PSV_VERIFY]: BADGE_VARIANT.PSV,
  [AUDIT_ACTION_TYPE.SALESFORCE_PULL]: BADGE_VARIANT.INFO,
  [AUDIT_ACTION_TYPE.SALESFORCE_PUSH]: BADGE_VARIANT.VERIFIED,
  [AUDIT_ACTION_TYPE.SALESFORCE_SYNC_FAILED]: BADGE_VARIANT.ERROR,
  [AUDIT_ACTION_TYPE.CATALOG_SYNC]: BADGE_VARIANT.PSV,
  [AUDIT_ACTION_TYPE.DELETE]: BADGE_VARIANT.ERROR,
  [AUDIT_ACTION_TYPE.BACKUP_CREATED]: BADGE_VARIANT.VERIFIED,
  [AUDIT_ACTION_TYPE.BACKUP_FAILED]: BADGE_VARIANT.ERROR,
  [AUDIT_ACTION_TYPE.DATABASE_RESTORED]: BADGE_VARIANT.PSV,
  [AUDIT_ACTION_TYPE.RESTORE_FAILED]: BADGE_VARIANT.ERROR,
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
  {
    value: AUDIT_CATEGORY.MASTER_DATA,
    label: AUDIT_CATEGORY.MASTER_DATA,
  },
  {
    value: AUDIT_CATEGORY.DATABASE_MAINTENANCE,
    label: AUDIT_CATEGORY.DATABASE_MAINTENANCE,
  },
];

const ENTITY_FILTER_OPTIONS = [
  { value: 'ALL', label: 'All Target Entities' },
  { value: ENTITY_TYPE.PRACTITIONER, label: 'Practitioner' },
  { value: ENTITY_TYPE.ORGANIZATION, label: 'Organization' },
  { value: 'MasterPicklistItem', label: 'Master Picklist Item' },
  { value: 'DatabaseBackup', label: 'Database Backup' },
  { value: 'System', label: 'System / Catalog' },
];

const ACTION_FILTER_OPTIONS = [
  { value: 'ALL', label: 'All Action Types' },
  { value: AUDIT_ACTION_TYPE.CREATE, label: 'Create' },
  { value: AUDIT_ACTION_TYPE.UPDATE, label: 'Update' },
  { value: AUDIT_ACTION_TYPE.ACTIVATED, label: 'Activated' },
  { value: AUDIT_ACTION_TYPE.DEACTIVATED, label: 'Deactivated' },
  { value: AUDIT_ACTION_TYPE.PSV_VERIFY, label: 'PSV Verify' },
  { value: AUDIT_ACTION_TYPE.SALESFORCE_PULL, label: 'Salesforce Pull' },
  { value: AUDIT_ACTION_TYPE.SALESFORCE_PUSH, label: 'Salesforce Push' },
  { value: AUDIT_ACTION_TYPE.SALESFORCE_SYNC_FAILED, label: 'Sync Failed' },
  { value: AUDIT_ACTION_TYPE.CATALOG_SYNC, label: 'Catalog Sync' },
  { value: AUDIT_ACTION_TYPE.DELETE, label: 'Admin Delete' },
  { value: AUDIT_ACTION_TYPE.BACKUP_CREATED, label: 'Backup Created' },
  { value: AUDIT_ACTION_TYPE.BACKUP_FAILED, label: 'Backup Failed' },
  { value: AUDIT_ACTION_TYPE.DATABASE_RESTORED, label: 'Database Restored' },
  { value: AUDIT_ACTION_TYPE.RESTORE_FAILED, label: 'Restore Failed' },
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
  rowSelectionFeature,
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
  return eventItem.fieldDiffs ?? [];
}

function mapAuditAction(value: string | number): AuditActionType {
  const normalized = String(value).toLowerCase();
  if (normalized === '0' || normalized === 'created') return AUDIT_ACTION_TYPE.CREATE;
  if (normalized === '21' || normalized === 'activated') return AUDIT_ACTION_TYPE.ACTIVATED;
  if (normalized === '22' || normalized === 'deactivated') return AUDIT_ACTION_TYPE.DEACTIVATED;
  if (normalized === '23' || normalized === 'backupcreated') return AUDIT_ACTION_TYPE.BACKUP_CREATED;
  if (normalized === '24' || normalized === 'backupfailed') return AUDIT_ACTION_TYPE.BACKUP_FAILED;
  if (normalized === '25' || normalized === 'databaserestored') return AUDIT_ACTION_TYPE.DATABASE_RESTORED;
  if (normalized === '26' || normalized === 'restorefailed') return AUDIT_ACTION_TYPE.RESTORE_FAILED;
  if (normalized === '8' || normalized === 'pullexecuted' || normalized.includes('pull')) return AUDIT_ACTION_TYPE.SALESFORCE_PULL;
  if (normalized === '9' || normalized === '10' || normalized === 'pushqueued' || normalized === 'pushsucceeded' || normalized.includes('push')) return AUDIT_ACTION_TYPE.SALESFORCE_PUSH;
  if (normalized === '11' || normalized === 'pushfailed') return AUDIT_ACTION_TYPE.SALESFORCE_SYNC_FAILED;
  if (normalized === '20' || normalized === 'servicecatalogsynced') return AUDIT_ACTION_TYPE.CATALOG_SYNC;
  if (normalized === '4' || normalized === '18' || normalized === '27' || normalized === '28' || normalized === 'softdeleted' || normalized === 'documentarchived' || normalized === 'backupdeleted' || normalized === 'auditlogspurged') return AUDIT_ACTION_TYPE.DELETE;
  if (normalized === '5' || normalized === '6' || normalized === '7' || normalized.includes('document')) return AUDIT_ACTION_TYPE.PSV_VERIFY;
  return AUDIT_ACTION_TYPE.UPDATE;
}

function mapAuditEntityType(rawEntityType: string): AuditTrailEventRecord['entityType'] {
  const normalized = rawEntityType.trim().toLowerCase();
  if (normalized === 'practitioner') return ENTITY_TYPE.PRACTITIONER;
  if (normalized === 'organization') return ENTITY_TYPE.ORGANIZATION;
  if (normalized === 'masterpicklistitem') return 'MasterPicklistItem';
  if (normalized === 'databasebackup') return 'DatabaseBackup';
  return 'System';
}

function mapAuditEvent(row: AuditEventSummaryDto | AuditEventDetailDto): AuditTrailEventRecord {
  const actionType = mapAuditAction(row.action);
  const categoryLabel = mapAuditCategoryLabel(row.category, actionType);
  const actorRoleName = row.actorRoleSnapshot.split(',')[0]?.trim() ?? '';
  const validRoles: readonly string[] = Object.values(USER_ROLE);
  const actorRole = (validRoles.includes(actorRoleName) ? actorRoleName : USER_ROLE.READ_ONLY_VIEWER) as AuditTrailEventRecord['actorRole'];
  const detail = 'beforeAfterDiff' in row ? row : null;
  const isErrorAction =
    actionType === AUDIT_ACTION_TYPE.SALESFORCE_SYNC_FAILED ||
    actionType === AUDIT_ACTION_TYPE.DELETE ||
    actionType === AUDIT_ACTION_TYPE.BACKUP_FAILED ||
    actionType === AUDIT_ACTION_TYPE.RESTORE_FAILED;
  const isSuccessAction =
    actionType === AUDIT_ACTION_TYPE.SALESFORCE_PUSH ||
    actionType === AUDIT_ACTION_TYPE.BACKUP_CREATED ||
    actionType === AUDIT_ACTION_TYPE.ACTIVATED;

  return {
    id: row.eventId,
    timestampIso: row.timestampUtc,
    timestampRelative: formatRelativeTimeFromUtc(row.timestampUtc),
    actorName: row.actorEmail,
    actorRole,
    actionType,
    categoryLabel,
    entityType: mapAuditEntityType(row.entityType),
    entityId: row.entityId,
    entityLabel: row.entityDisplayName,
    summary: row.reason ?? `${actionType} — ${row.entityDisplayName}`,
    reason: row.reason ?? undefined,
    correlationId: row.correlationId,
    sha256Hash: row.currentRowHash,
    fieldDiffs: detail?.beforeAfterDiff.map((diff) => ({ fieldApiName: diff.fieldPath || diff.fieldLabel, beforeValue: diff.beforeValue, afterValue: diff.afterValue })),
    changeLogLines: detail?.completeChangeLogPreview.split(/\r?\n/),
    dotTone: isErrorAction ? 'error' : isSuccessAction ? 'success' : 'primary',
  };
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

const AUDIT_ACTION_TO_API_MAP: Record<string, string> = {
  [AUDIT_ACTION_TYPE.CREATE]: 'Created',
  [AUDIT_ACTION_TYPE.UPDATE]: 'Updated',
  [AUDIT_ACTION_TYPE.ACTIVATED]: 'Activated',
  [AUDIT_ACTION_TYPE.DEACTIVATED]: 'Deactivated',
  [AUDIT_ACTION_TYPE.PSV_VERIFY]: 'DocumentUploaded',
  [AUDIT_ACTION_TYPE.SALESFORCE_PULL]: 'PullExecuted',
  [AUDIT_ACTION_TYPE.SALESFORCE_PUSH]: 'PushSucceeded',
  [AUDIT_ACTION_TYPE.SALESFORCE_SYNC_FAILED]: 'PushFailed',
  [AUDIT_ACTION_TYPE.CATALOG_SYNC]: 'ServiceCatalogSynced',
  [AUDIT_ACTION_TYPE.DELETE]: 'SoftDeleted',
  [AUDIT_ACTION_TYPE.BACKUP_CREATED]: 'BackupCreated',
  [AUDIT_ACTION_TYPE.BACKUP_FAILED]: 'BackupFailed',
  [AUDIT_ACTION_TYPE.DATABASE_RESTORED]: 'DatabaseRestored',
  [AUDIT_ACTION_TYPE.RESTORE_FAILED]: 'RestoreFailed',
};

export function AuditLogPage() {
  const { user, hasPermission } = useAuth();
  const canExportAudit = hasPermission(PERMISSION_KEY.AUDIT_EXPORT);
  const isSuperAdmin = user?.roles.includes(BACKEND_ROLE_NAME.SUPER_ADMIN) ?? false;
  const { showToast } = useToast();
  const [searchParams, setSearchParams] = useSearchParams();
  const eventIdParam = searchParams.get('eventId')?.trim() || '';

  const [searchQuery, setSearchQuery] = useState<string>('');
  const [categoryFilter, setCategoryFilter] = useState<string>(() => {
    const rawCat = searchParams.get('category')?.trim();
    if (rawCat && Object.values(AUDIT_CATEGORY).includes(rawCat as AuditCategoryFilter)) {
      return rawCat;
    }
    return AUDIT_CATEGORY.ALL;
  });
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
  const [rowSelection, setRowSelection] = useState<RowSelectionState>({});
  const [isDeleteSelectedOpen, setIsDeleteSelectedOpen] = useState<boolean>(false);
  const [isPruneModalOpen, setIsPruneModalOpen] = useState<boolean>(false);
  const [pruneCutoffDate, setPruneCutoffDate] = useState<string>(() => {
    const d = new Date(Date.now() - 30 * 86_400_000);
    return d.toISOString().slice(0, 10);
  });
  const [pruneReason, setPruneReason] = useState<string>('');
  const [pruneValidationError, setPruneValidationError] = useState<string>('');
  const [isPurgingLogs, setIsPurgingLogs] = useState<boolean>(false);

  const [selectedEvent, setSelectedEvent] =
    useState<AuditTrailEventRecord | null>(null);
  const [auditEvents, setAuditEvents] = useState<AuditTrailEventRecord[]>([]);
  const [totalCount, setTotalCount] = useState<number>(0);
  const [auditSummary, setAuditSummary] = useState<AuditSummaryDto>({ totalLoggedEvents30d: 0, profilesCreatedAndPublished: 0, salesforceDispatchesCount: 0, salesforceSuccessRatePercent: 0, adminDeletesAndRbacChangesCount: 0 });
  const [isLoadingAudit, setIsLoadingAudit] = useState<boolean>(true);
  const [auditError, setAuditError] = useState<string>('');
  const [chainValid, setChainValid] = useState<boolean | null>(null);
  const [chainVerifiedCount, setChainVerifiedCount] = useState<number>(0);
  const [isVerifyingChain, setIsVerifyingChain] = useState<boolean>(false);
  const [isLoadingDetail, setIsLoadingDetail] = useState<boolean>(false);
  const [copiedNotice, setCopiedNotice] = useState<boolean>(false);

  const columnsMenuRef = useRef<HTMLDivElement | null>(null);
  const exportMenuRef = useRef<HTMLDivElement | null>(null);

  const filteredEvents = auditEvents;

  const loadAudit = useCallback(async () => {
    setIsLoadingAudit(true);
    setAuditError('');
    const category = mapCategoryFilterToApiParam(categoryFilter);
    try {
      const [summaryResponse, pageResponse] = await Promise.all([
        moduleApi.getAuditSummary(),
        moduleApi.getAuditEvents({
          search: searchQuery.trim() || undefined,
          category,
          entityType: entityFilter === 'ALL' ? undefined : entityFilter,
          eventId: eventIdParam || undefined,
          action: actionFilter === 'ALL' ? undefined : AUDIT_ACTION_TO_API_MAP[actionFilter],
          fromUtc: dateFrom ? `${dateFrom}T00:00:00Z` : undefined,
          toUtc: dateTo ? `${dateTo}T23:59:59Z` : undefined,
          sortBy: sorting[0]?.id === 'actorName' ? 'actorEmail' : sorting[0]?.id === 'entityLabel' ? 'entityDisplayName' : sorting[0]?.id === 'actionType' ? 'action' : 'timestampUtc',
          sortDir: sorting[0] ? sorting[0].desc ? 'desc' : 'asc' : 'desc',
          page: pagination.pageIndex + 1,
          pageSize: pagination.pageSize,
        }),
      ]);
      setAuditSummary(summaryResponse.data);
      const mappedEvents = pageResponse.data.items.map(mapAuditEvent);
      setAuditEvents(mappedEvents);
      setTotalCount(pageResponse.data.totalCount);
    } catch (error) {
      setAuditError(extractApiErrorMessage(error, 'Could not load the activity audit log.'));
    } finally {
      setIsLoadingAudit(false);
    }
  }, [actionFilter, categoryFilter, dateFrom, dateTo, entityFilter, eventIdParam, pagination.pageIndex, pagination.pageSize, searchQuery, sorting]);

  useEffect(() => { void loadAudit(); }, [loadAudit]);

  const syncCount = auditSummary.salesforceDispatchesCount;
  const psvAndUpdateCount = auditSummary.profilesCreatedAndPublished;
  const deleteCount = auditSummary.adminDeletesAndRbacChangesCount;

  function handleClearAllFilters() {
    setSearchQuery('');
    setCategoryFilter(AUDIT_CATEGORY.ALL);
    setEntityFilter('ALL');
    setActionFilter('ALL');
    setDateFrom('');
    setDateTo('');
    if (eventIdParam || searchParams.has('category')) {
      setSearchParams({}, { replace: true });
    }
    setPagination((previous) => ({ ...previous, pageIndex: 0 }));
  }

  const selectedEvents = useMemo(
    () => filteredEvents.filter((eventItem) => Boolean(rowSelection[eventItem.id])),
    [filteredEvents, rowSelection],
  );

  function buildExportRows(source: readonly AuditTrailEventRecord[] = filteredEvents) {
    return source.map((eventItem) => ({
      id: eventItem.id,
      timestamp: eventItem.timestampIso,
      actor: eventItem.actorName,
      role: eventItem.actorRole,
      category: eventItem.categoryLabel ?? deriveAuditCategory(eventItem.actionType),
      actionType: eventItem.actionType,
      entityType: eventItem.entityType,
      entityLabel: eventItem.entityLabel,
      summary: eventItem.summary,
      correlationId: eventItem.correlationId ?? `corr-${eventItem.id}`,
      sha256Hash: eventItem.sha256Hash ?? 'sha256:9f82...c41b',
      reason: eventItem.reason ?? '',
    }));
  }

  async function handleExportCsv(isSelectedOnly = false) {
    if (!canExportAudit) return;
    if (isSelectedOnly && selectedEvents.length === 0) {
      showToast('Select one or more audit events to export selected records.', TOAST_VARIANT.WARNING);
      setIsExportPopoverOpen(false);
      return;
    }
    if (selectedEvents.length > 0) {
      exportRecordsAsCsv(
        `medisync-audit-trail-selected-${new Date().toISOString().slice(0, 10)}.csv`,
        buildExportRows(selectedEvents),
        [
          { key: 'id', header: 'Event ID' },
          { key: 'timestamp', header: 'Timestamp (UTC)' },
          { key: 'actor', header: 'Actor' },
          { key: 'role', header: 'Role' },
          { key: 'category', header: 'Category' },
          { key: 'actionType', header: 'Action' },
          { key: 'entityType', header: 'Entity Type' },
          { key: 'entityLabel', header: 'Target Entity' },
          { key: 'summary', header: 'Summary' },
          { key: 'correlationId', header: 'Correlation ID' },
          { key: 'sha256Hash', header: 'SHA-256 Hash' },
          { key: 'reason', header: 'Reason' },
        ],
      );
      setIsExportPopoverOpen(false);
      showToast(`Exported ${selectedEvents.length} selected audit event(s) to CSV.`, TOAST_VARIANT.SUCCESS);
      return;
    }
    const category = mapCategoryFilterToApiParam(categoryFilter);
    try {
      const blob = await moduleApi.exportAudit({
        search: searchQuery.trim() || undefined,
        category,
        entityType: entityFilter === 'ALL' ? undefined : entityFilter,
        eventId: eventIdParam || undefined,
        action: actionFilter === 'ALL' ? undefined : AUDIT_ACTION_TO_API_MAP[actionFilter],
        fromUtc: dateFrom ? `${dateFrom}T00:00:00Z` : undefined,
        toUtc: dateTo ? `${dateTo}T23:59:59Z` : undefined,
      });
      const objectUrl = URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = objectUrl;
      link.download = `medisync-audit-trail-${new Date().toISOString().slice(0, 10)}.csv`;
      link.click();
      window.setTimeout(() => URL.revokeObjectURL(objectUrl), 1000);
      setIsExportPopoverOpen(false);
      showToast('Exported filtered audit trail to CSV.', TOAST_VARIANT.SUCCESS);
    } catch (error) {
      setAuditError(extractApiErrorMessage(error, 'Audit CSV export failed.'));
    }
  }

  async function handleVerifyChain() {
    setIsVerifyingChain(true);
    setAuditError('');
    try {
      const result = (await moduleApi.verifyAuditChain()).data;
      setChainValid(result.isValid);
      setChainVerifiedCount(result.verifiedCount);
      if (!result.isValid) setAuditError(`Audit hash chain verification failed at sequence ${result.brokenAtSequenceNumber ?? 'unknown'}.`);
    } catch (error) {
      setAuditError(extractApiErrorMessage(error, 'Audit chain verification failed.'));
    } finally {
      setIsVerifyingChain(false);
    }
  }

  async function handleInspectEvent(eventItem: AuditTrailEventRecord) {
    setSelectedEvent(eventItem);
    setIsLoadingDetail(true);
    setAuditError('');
    try {
      const detail = (await moduleApi.getAuditEvent(eventItem.id)).data;
      setSelectedEvent(mapAuditEvent(detail));
    } catch (error) {
      setAuditError(extractApiErrorMessage(error, 'Could not load audit event details.'));
    } finally {
      setIsLoadingDetail(false);
    }
  }

  function handleExportJson(isSelectedOnly = false) {
    if (!canExportAudit) {
      return;
    }
    const source = isSelectedOnly || selectedEvents.length > 0 ? selectedEvents : filteredEvents;
    if (isSelectedOnly && source.length === 0) {
      showToast('Select one or more audit events to export selected records.', TOAST_VARIANT.WARNING);
      setIsExportPopoverOpen(false);
      return;
    }
    exportRecordsAsJson(
      `medisync-audit-trail-${new Date().toISOString().slice(0, 10)}.json`,
      buildExportRows(source),
    );
    setIsExportPopoverOpen(false);
    showToast(
      `Exported ${source.length} ${selectedEvents.length > 0 ? 'selected ' : ''}audit event(s) to JSON.`,
      TOAST_VARIANT.SUCCESS,
    );
  }

  async function handleConfirmDeleteSelected(reason: string) {
    if (!isSuperAdmin || selectedEvents.length === 0) return;
    setIsPurgingLogs(true);
    try {
      const response = await moduleApi.purgeAuditLogs({
        eventIds: selectedEvents.map((e) => e.id),
        reason,
      });
      setIsDeleteSelectedOpen(false);
      setRowSelection({});
      showToast(
        `Purged ${response.data.deletedCount} audit event(s). Immutable purge record created.`,
        TOAST_VARIANT.SUCCESS,
      );
      await loadAudit();
    } catch (error) {
      showToast(extractApiErrorMessage(error, 'Failed to purge selected audit events.'), TOAST_VARIANT.ERROR);
    } finally {
      setIsPurgingLogs(false);
    }
  }

  async function handleConfirmPruneByDate() {
    if (!isSuperAdmin) return;
    const trimmedReason = pruneReason.trim();
    if (!pruneCutoffDate) {
      setPruneValidationError('Choose a cutoff date before pruning older activity logs.');
      return;
    }
    if (trimmedReason.length < 10) {
      setPruneValidationError('Please enter a purge reason of at least 10 characters for audit compliance.');
      return;
    }
    setPruneValidationError('');
    setIsPurgingLogs(true);
    try {
      const response = await moduleApi.purgeAuditLogs({
        olderThanUtc: `${pruneCutoffDate}T00:00:00Z`,
        reason: trimmedReason,
      });
      setIsPruneModalOpen(false);
      setPruneReason('');
      setRowSelection({});
      showToast(
        `Pruned ${response.data.deletedCount} activity log(s) older than ${pruneCutoffDate}.`,
        TOAST_VARIANT.SUCCESS,
      );
      await loadAudit();
    } catch (error) {
      const msg = extractApiErrorMessage(error, 'Failed to prune activity logs.');
      setPruneValidationError(msg);
      showToast(msg, TOAST_VARIANT.ERROR);
    } finally {
      setIsPurgingLogs(false);
    }
  }

  function handleCopyChangeLog(textContent: string) {
    void navigator.clipboard?.writeText(textContent);
    setCopiedNotice(true);
    window.setTimeout(() => setCopiedNotice(false), 2000);
  }

  const columns = useMemo(
    () =>
      columnHelper.columns([
        columnHelper.display({
          id: 'select',
          enableHiding: false,
          header: ({ table }) => (
            <CustomCheckbox
              aria-label="Select all audit events"
              checked={table.getIsAllRowsSelected()}
              indeterminate={table.getIsSomeRowsSelected() && !table.getIsAllRowsSelected()}
              onChange={table.getToggleAllRowsSelectedHandler()}
            />
          ),
          cell: ({ row }) => (
            <CustomCheckbox
              aria-label={`Select audit event ${row.original.entityLabel}`}
              checked={row.getIsSelected()}
              onChange={row.getToggleSelectedHandler()}
            />
          ),
        }),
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
                  {formatUsDateTime(eventItem.timestampIso)}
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
              <div className="flex flex-col gap-1 max-w-95">
                <div className="flex flex-wrap items-center gap-1.5">
                  <StatusBadge
                    variant={ACTION_BADGE_MAP[eventItem.actionType]}
                    label={eventItem.actionType}
                  />
                  <span className="font-label text-label-sm text-on-surface-muted">
                    {eventItem.categoryLabel ?? deriveAuditCategory(eventItem.actionType)}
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
                leftIcon={<FileDiff className="size-3.5" aria-hidden="true" />}
                onClick={() => void handleInspectEvent(row.original)}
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
    manualSorting: true,
    state: {
      sorting,
      pagination: { pageIndex: 0, pageSize: 200 },
      columnVisibility,
      rowSelection,
    },
    onSortingChange: (updater) => {
      setSorting(updater);
      setPagination((previous) => ({ ...previous, pageIndex: 0 }));
    },
    onColumnVisibilityChange: setColumnVisibility,
    onRowSelectionChange: setRowSelection,
  });

  const currentPageIndex = pagination.pageIndex;
  const currentPageSize = pagination.pageSize;
  const totalPageCount = Math.max(1, Math.ceil(totalCount / currentPageSize));
  const paginatedRows = table.getRowModel().rows;

  const activeFilterPills: { key: string; label: string; onClear: () => void }[] =
    [];
  if (eventIdParam) {
    activeFilterPills.push({
      key: 'eventId',
      label: `Event ID: ${eventIdParam}`,
      onClear: () => {
        const next = new URLSearchParams(searchParams);
        next.delete('eventId');
        setSearchParams(next, { replace: true });
      },
    });
  }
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
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-md">
        <div className="flex flex-col gap-xs min-w-0">
          <div className="flex flex-wrap items-center gap-sm">
            <h1 className="font-headline text-headline-display text-on-surface">
              Activity Audit Trail
            </h1>
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              isLoading={isVerifyingChain}
              leftIcon={<ShieldCheck className="size-3.5" aria-hidden="true" />}
              onClick={() => void handleVerifyChain()}
            >
              {chainValid === null ? 'Verify Hash Chain' : chainValid ? `Chain Verified (${chainVerifiedCount})` : 'Chain Invalid'}
            </Button>
          </div>
          <p className="font-body text-body-md text-on-surface-muted">
            Immutable HIPAA credentialing audit log tracking draft edits, PSV
            updates, Salesforce pushes, Admin soft-deletes, and{' '}
            <span className="mono-id text-label-md">Complete_ChangeLog__c</span>{' '}
            field diffs.
          </p>
        </div>

        {isSuperAdmin && (
          <div className="flex flex-wrap items-center gap-sm w-full sm:w-auto shrink-0">
            {selectedEvents.length > 0 && (
              <Button
                variant={BUTTON_VARIANT.DESTRUCTIVE}
                leftIcon={<Trash2 className="size-4" aria-hidden="true" />}
                onClick={() => setIsDeleteSelectedOpen(true)}
              >
                Delete Selected ({selectedEvents.length})
              </Button>
            )}
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              leftIcon={<Trash2 className="size-4 text-error" aria-hidden="true" />}
              onClick={() => {
                setPruneValidationError('');
                setIsPruneModalOpen(true);
              }}
            >
              Prune Old Logs...
            </Button>
          </div>
        )}
      </div>

      {/* Telemetry KPI Row matching DashboardPage anatomy */}
      <section
        aria-label="Audit telemetry summary"
        className="grid grid-cols-1 gap-3.5 sm:grid-cols-2 xl:grid-cols-4"
      >
        <article className="bg-surface border border-border-subtle border-t-3 border-t-primary rounded-lg p-4 sm:p-lg flex flex-col justify-between gap-sm kpi-card-interactive">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Recorded Immutable Events
            </span>
            <span className="size-8 rounded-md bg-primary-subtle text-on-primary-subtle flex items-center justify-center shrink-0">
              <History className="size-4" aria-hidden="true" />
            </span>
          </div>
          <div className="font-headline text-kpi-display leading-tight font-bold text-on-surface tabular-nums">
            {auditSummary.totalLoggedEvents30d}
          </div>
          <p className="font-body text-body-sm text-on-surface-muted">
            Append-only SHA-256 chained log
          </p>
        </article>

        <article className="bg-surface border border-border-subtle border-t-3 border-t-success rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Salesforce Sync Events
            </span>
            <span className="size-8 rounded-md bg-success-subtle text-on-success-subtle flex items-center justify-center shrink-0">
              <CloudUpload className="size-4" aria-hidden="true" />
            </span>
          </div>
          <div className="font-headline text-kpi-display leading-tight font-bold text-on-surface tabular-nums">
            {syncCount}
          </div>
          <p className="font-body text-body-sm text-on-surface-muted">
            {auditSummary.salesforceSuccessRatePercent}% Salesforce success rate
          </p>
        </article>

        <article className="bg-surface border border-border-subtle border-t-3 border-t-tertiary rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              CVO &amp; PSV Lifecycle Actions
            </span>
            <span className="size-8 rounded-md bg-psv-subtle text-on-psv-subtle flex items-center justify-center shrink-0">
              <Activity className="size-4" aria-hidden="true" />
            </span>
          </div>
          <div className="font-headline text-kpi-display leading-tight font-bold text-on-surface tabular-nums">
            {psvAndUpdateCount}
          </div>
          <p className="font-body text-body-sm text-on-surface-muted">
            Draft saves, attestations &amp; PSV
          </p>
        </article>

        <article className="bg-surface border border-border-subtle border-t-3 border-t-error rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Admin Soft-Delete Events
            </span>
            <span className="size-8 rounded-md bg-error-subtle text-on-error-subtle flex items-center justify-center shrink-0">
              <ShieldAlert className="size-4" aria-hidden="true" />
            </span>
          </div>
          <div className="font-headline text-kpi-display leading-tight font-bold text-on-surface tabular-nums">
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
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-sm">
          <div className="relative w-full sm:flex-1 min-w-0">
            <Search
              className="size-4.5 text-on-surface-muted absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none"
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
              className="w-full h-9.5 pl-9 pr-md rounded-md border border-border bg-surface-input text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            />
          </div>

          <div className="flex flex-wrap items-center gap-sm">
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              aria-expanded={showFiltersRow}
              leftIcon={<SlidersHorizontal className="size-4" aria-hidden="true" />}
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
                leftIcon={<Columns3 className="size-4" aria-hidden="true" />}
                onClick={() => {
                  setIsExportPopoverOpen(false);
                  setIsColumnsPopoverOpen((previous) => !previous);
                }}
              >
                Columns
              </Button>

              <AnchoredPortalMenu
                isOpen={isColumnsPopoverOpen}
                onClose={() => setIsColumnsPopoverOpen(false)}
                anchorRef={columnsMenuRef}
                minWidth={220}
                className="p-sm flex flex-col gap-xs"
              >
                <span className="px-xs py-xs font-label text-label-md text-on-surface-muted uppercase">
                  Visible Columns
                </span>
                {table
                  .getAllLeafColumns()
                  .filter((columnItem) => columnItem.getCanHide())
                  .map((columnItem) => (
                    <label
                      key={columnItem.id}
                      className="px-xs py-xs rounded-sm hover:bg-surface-subtle flex items-center gap-sm cursor-pointer font-body text-body-sm text-on-surface select-none"
                    >
                      <CustomCheckbox
                        checked={columnItem.getIsVisible()}
                        onChange={columnItem.getToggleVisibilityHandler()}
                      />
                      <span>
                        {COLUMN_LABEL_MAP[columnItem.id] ?? columnItem.id}
                      </span>
                    </label>
                  ))}
              </AnchoredPortalMenu>
            </div>

            {/* Export CSV/JSON Popover */}
            <div ref={exportMenuRef} className="relative">
              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                disabled={!canExportAudit}
                aria-expanded={isExportPopoverOpen}
                leftIcon={<Download className="size-4" aria-hidden="true" />}
                onClick={() => {
                  setIsColumnsPopoverOpen(false);
                  setIsExportPopoverOpen((previous) => !previous);
                }}
              >
                {selectedEvents.length > 0
                  ? `Export (${selectedEvents.length} selected)`
                  : 'Export CSV/JSON'}
              </Button>

              <AnchoredPortalMenu
                isOpen={isExportPopoverOpen}
                onClose={() => setIsExportPopoverOpen(false)}
                anchorRef={exportMenuRef}
                minWidth={220}
                estimatedHeight={150}
                className="py-xs flex flex-col"
              >
                <button
                  type="button"
                  onClick={() => void handleExportCsv(false)}
                  className="px-md py-sm text-left text-body-sm text-on-surface hover:bg-surface-subtle"
                >
                  {selectedEvents.length > 0
                    ? `Export Selected CSV (${selectedEvents.length})`
                    : `Export Filtered CSV (${totalCount})`}
                </button>
                <button
                  type="button"
                  onClick={() => handleExportJson(false)}
                  className="px-md py-sm text-left text-body-sm text-on-surface hover:bg-surface-subtle"
                >
                  {selectedEvents.length > 0
                    ? `Export Selected JSON (${selectedEvents.length})`
                    : `Export Filtered JSON (${filteredEvents.length})`}
                </button>
                {selectedEvents.length === 0 && (
                  <>
                    <div className="my-xs border-t border-border-subtle" />
                    <button
                      type="button"
                      onClick={() => void handleExportCsv(true)}
                      className="px-md py-sm text-left text-body-sm text-on-surface-muted hover:bg-surface-subtle"
                    >
                      Export Selected Only (0 selected)
                    </button>
                  </>
                )}
              </AnchoredPortalMenu>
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
              placeholder="From: MM/DD/YYYY"
              value={dateFrom}
              onChange={(nextDate) => {
                setDateFrom(nextDate);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
            />

            <CustomDatePicker
              ariaLabel="Filter audit events to date"
              placeholder="To: MM/DD/YYYY"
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
                  <X className="size-3.5" aria-hidden="true" />
                </button>
              </span>
            ))}
          </div>

          <div className="flex items-center gap-sm">
            {selectedEvents.length > 0 && (
              <button
                type="button"
                onClick={() => setRowSelection({})}
                className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md hover:opacity-90"
              >
                <span>{selectedEvents.length} selected</span>
                <X className="size-3.5" aria-hidden="true" />
              </button>
            )}
            <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
              Showing {filteredEvents.length} of {totalCount} matching events
            </span>
          </div>
        </div>
      </section>

      {auditError && <p role="alert" className="rounded-md border border-error/30 bg-error-subtle px-md py-sm text-body-sm text-on-error-subtle">{auditError}</p>}

      {/* Enterprise Audit DataTable Card */}
      <section className="bg-surface border border-border-subtle rounded-lg overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full min-w-260 border-collapse text-left">
            <thead className="bg-surface-subtle border-b border-border-subtle">
              {table.getHeaderGroups().map((headerGroup) => (
                <tr key={headerGroup.id} className="h-11">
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
                              <ArrowUp className="size-3.5" aria-hidden="true" />
                            ) : sortDirection === 'desc' ? (
                              <ArrowDown
                                className="size-3.5"
                                aria-hidden="true"
                              />
                            ) : (
                              <ArrowUpDown
                                className="size-3.5 opacity-60"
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
              {isLoadingAudit ? (
                <tr><td colSpan={table.getVisibleLeafColumns().length} className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted">Loading audit events…</td></tr>
              ) : paginatedRows.length === 0 ? (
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
                    className={[
                      'hover:bg-surface-subtle/60 table-row-interactive',
                      eventIdParam && row.original.id.toLowerCase() === eventIdParam.toLowerCase()
                        ? 'bg-primary-subtle/35 ring-1 ring-inset ring-primary/40'
                        : '',
                    ].filter(Boolean).join(' ')}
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
          totalFilteredCount={totalCount}
          pageCount={totalPageCount}
          onPageIndexChange={(nextPageIndex) => setPagination((previous) => ({ ...previous, pageIndex: nextPageIndex }))}
          onPageSizeChange={(nextPageSize) => setPagination({ pageIndex: 0, pageSize: nextPageSize })}
        />
      </section>

      {/* Centered Diff & Complete_ChangeLog__c Inspector Modal */}
      <SlideOverDrawer
        isOpen={selectedEvent !== null}
        onClose={() => setSelectedEvent(null)}
        title="Audit Event Diff Inspector"
        widthClassName="max-w-5xl"
        headerBadge={
          selectedEvent ? (
            <StatusBadge
              variant={ACTION_BADGE_MAP[selectedEvent.actionType]}
              label={selectedEvent.actionType}
            />
          ) : null
        }
        footer={
          <div className="flex w-full justify-end">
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
            {isLoadingDetail && <p role="status" className="text-body-sm text-on-surface-muted">Loading event details…</p>}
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
                    {formatUsDateTime(selectedEvent.timestampIso)}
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
                    {resolveFieldDiffs(selectedEvent).length === 0 ? (
                      <tr><td colSpan={3} className="px-3 py-4 text-center text-body-sm text-on-surface-muted">No field-level changes were recorded for this event.</td></tr>
                    ) : resolveFieldDiffs(selectedEvent).map((diffItem, index) => (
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
                        className="size-3.5 text-success"
                        aria-hidden="true"
                      />
                      <span>Copied</span>
                    </>
                  ) : (
                    <>
                      <Copy className="size-3.5" aria-hidden="true" />
                      <span>Copy Log</span>
                    </>
                  )}
                </button>
              </div>
              <pre className="max-h-56 overflow-auto rounded-lg border border-border-subtle bg-secondary p-md font-mono text-micro/relaxed text-slate-200">
                {resolveChangeLogText(selectedEvent)}
              </pre>
            </div>
          </div>
        ) : null}
      </SlideOverDrawer>

      {isSuperAdmin && (
        <>
          <ConfirmDeleteModal
            isOpen={isDeleteSelectedOpen}
            onClose={() => {
              if (!isPurgingLogs) {
                setIsDeleteSelectedOpen(false);
              }
            }}
            onConfirm={handleConfirmDeleteSelected}
            entityLabel={`${selectedEvents.length} selected audit event(s)`}
            title="Purge Selected Audit Log Entries"
            warningMessage="Super Admin Only: Permanently deletes the selected activity log entries to keep the database lightweight and appends an immutable AuditLogsPurged entry to preserve chain verifiability."
            confirmButtonLabel={`Purge ${selectedEvents.length} Event(s)`}
            isSubmitting={isPurgingLogs}
          />

          <SlideOverDrawer
            isOpen={isPruneModalOpen}
            onClose={() => {
              if (!isPurgingLogs) {
                setIsPruneModalOpen(false);
              }
            }}
            title="Prune Old Activity Logs"
            widthClassName="w-[min(42rem,calc(100vw-2rem))]"
            headerBadge={<StatusBadge variant={BADGE_VARIANT.ERROR} label="Super Admin Only" />}
            footer={
              <div className="flex w-full items-center justify-end gap-sm">
                <Button
                  type="button"
                  variant={BUTTON_VARIANT.SECONDARY}
                  disabled={isPurgingLogs}
                  onClick={() => setIsPruneModalOpen(false)}
                >
                  Cancel
                </Button>
                <Button
                  type="button"
                  variant={BUTTON_VARIANT.DESTRUCTIVE}
                  isLoading={isPurgingLogs}
                  onClick={() => void handleConfirmPruneByDate()}
                >
                  Prune Logs Before Cutoff
                </Button>
              </div>
            }
          >
            <div className="flex flex-col gap-md">
              <div className="rounded-md bg-error-subtle border border-border-subtle border-l-3 border-l-error p-md text-body-sm text-on-error-subtle">
                All activity events recorded strictly before the selected UTC date (00:00:00Z) will be permanently purged. An immutable <code className="mono-id">AuditLogsPurged</code> record will be appended so hash-chain verification remains valid.
              </div>

              <CustomDatePicker
                label="Purge Events Older Than (UTC Date)"
                value={pruneCutoffDate}
                onChange={(nextDate) => {
                  setPruneCutoffDate(nextDate);
                  if (pruneValidationError) setPruneValidationError('');
                }}
              />

              <div className="flex flex-col gap-xs">
                <label
                  htmlFor="audit-prune-reason"
                  className="font-label text-label-lg text-on-surface"
                >
                  Mandatory Purge Reason <span className="text-error">*</span>
                </label>
                <textarea
                  id="audit-prune-reason"
                  rows={3}
                  disabled={isPurgingLogs}
                  value={pruneReason}
                  onChange={(event) => {
                    setPruneReason(event.target.value);
                    if (pruneValidationError) setPruneValidationError('');
                  }}
                  placeholder="Document retention policy or storage maintenance reason (min 10 characters)..."
                  className="w-full p-md rounded-md border border-border bg-surface text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                />
                {pruneValidationError && (
                  <p role="alert" className="font-body text-body-sm text-error">
                    {pruneValidationError}
                  </p>
                )}
              </div>
            </div>
          </SlideOverDrawer>
        </>
      )}
    </div>
  );
}
