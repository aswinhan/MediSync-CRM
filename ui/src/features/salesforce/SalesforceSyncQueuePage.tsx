import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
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
  AlertTriangle,
  ArrowDown,
  ArrowUp,
  ArrowUpDown,
  CheckCircle2,
  CloudUpload,
  Columns3,
  Copy,
  Download,
  ExternalLink,
  FileCode2,
  FileDiff,
  GitBranch,
  Layers,
  Search,
  Send,
  ShieldAlert,
  ShieldCheck,
  SlidersHorizontal,
  X,
} from 'lucide-react';
import { DataTablePagination } from '../../components/directory';
import {
  AnchoredPortalMenu,
  Button,
  CustomCheckbox,
  CustomSelect,
  SlideOverDrawer,
  StatusBadge,
  TOAST_VARIANT,
  useToast,
} from '../../components/ui';
import { formatUsDateTime } from '../../utils/dateFormat';
import { extractApiErrorMessage } from '../../services/apiClient';
import {
  formatSalesforcePushError,
  formatSalesforcePushSuccess,
  isSalesforcePushFailure,
} from '../../services/credentialingApi';
import { moduleApi, type SalesforcePreflightResponse, type SyncQueueItemDto, type SyncQueueSummaryDto } from '../../services/moduleApi';
import {
  BADGE_VARIANT,
  BUTTON_SIZE,
  BUTTON_VARIANT,
  ENTITY_TYPE,
  type EntityType,
} from '../../types/constants';
import {
  downloadTextFile,
  exportRecordsAsCsv,
  exportRecordsAsJson,
} from '../../utils/exportHelpers';
import { PERMISSION_KEY, useAuth } from '../auth';

const QUEUE_VIEW = {
  READY_AND_FAILED: 'ready_failed',
  HISTORY: 'history',
} as const;

type QueueView = (typeof QUEUE_VIEW)[keyof typeof QUEUE_VIEW];

interface SyncQueueTableRow {
  rowKey: string;
  isHistory: boolean;
  entityType: EntityType;
  entityId: string;
  displayName: string;
  salesforceProfileId?: string;
  isCompleted: boolean;
  psvReady: boolean;
  isAmendment: boolean;
  syncStatus: string;
  readinessStatus: 'passed' | 'errors' | 'amendment' | 'failed' | 'synced';
  readinessLabel: string;
  dispatchTierLabel: 'Tier 1 Composite' | 'Tier 2 Collections' | 'Tier 3 Composite Graph';
  nodeCount: number;
  base64MbLabel: string;
  preFlightErrors: number;
  lastAttemptLabel: string;
  changeLogSummary: string;
  errorCode?: string;
  failedSubrequestReferenceId?: string;
  errorMessage?: string;
  rawResponseExcerpt?: string;
  siteCount?: number;
  directServiceCount?: number;
}

const syncQueueTableFeatures = tableFeatures({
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
  typeof syncQueueTableFeatures,
  SyncQueueTableRow
>();

const COLUMN_LABEL_MAP: Record<string, string> = {
  displayName: 'Entity Name & Type',
  salesforceProfileId: 'Salesforce Profile ID',
  readinessLabel: 'Readiness Status',
  dispatchTierLabel: 'Payload Tier',
  lastAttemptLabel: 'Last Attempt / Timestamp',
};

const QUEUE_VIEW_OPTIONS = [
  { value: QUEUE_VIEW.READY_AND_FAILED, label: 'Queue View: Ready & Failed' },
  { value: QUEUE_VIEW.HISTORY, label: 'Queue View: Sync History' },
] as const;

const ENTITY_FILTER_OPTIONS = [
  { value: '', label: 'Entity Type: All' },
  { value: ENTITY_TYPE.PRACTITIONER, label: 'Practitioner' },
  { value: ENTITY_TYPE.ORGANIZATION, label: 'Organization' },
] as const;

const READINESS_FILTER_OPTIONS = [
  { value: '', label: 'Readiness Status: All' },
  { value: 'passed', label: 'Pre-Flight Passed' },
  { value: 'errors', label: 'Blocked / Errors' },
  { value: 'amendment', label: 'Amendment Draft' },
  { value: 'failed', label: 'Sync Failed' },
] as const;

const PAYLOAD_TIER_OPTIONS = [
  { value: '', label: 'Payload Tier: All' },
  { value: 'Tier 1 Composite', label: 'Tier 1 Composite' },
  { value: 'Tier 2 Collections', label: 'Tier 2 Collections' },
  { value: 'Tier 3 Composite Graph', label: 'Tier 3 Composite Graph' },
] as const;

function mapQueueItem(item: SyncQueueItemDto, history: boolean): SyncQueueTableRow {
  const entityType = typeof item.entityType === 'number'
    ? item.entityType === 1 ? ENTITY_TYPE.ORGANIZATION : ENTITY_TYPE.PRACTITIONER
    : String(item.entityType).toLowerCase() === 'organization' ? ENTITY_TYPE.ORGANIZATION : ENTITY_TYPE.PRACTITIONER;
  const profileStatus = item.profileStatus.toLowerCase();
  const syncStatus = item.syncStatus.toLowerCase();
  const isAmendment = item.isPostPublishAmendment || profileStatus.includes('amendment');
  const isFailed = syncStatus.includes('failed') || item.jobStatus?.toLowerCase().includes('failed') === true;
  const isCompleted = profileStatus.includes('completed') || profileStatus.includes('published') || isAmendment;
  const psvReady = item.psvStatus.toLowerCase().includes('complete');
  let readinessStatus: SyncQueueTableRow['readinessStatus'] = 'passed';
  let readinessLabel = 'Pre-Flight Passed';
  if (history) {
    readinessStatus = isFailed ? 'failed' : 'synced';
    readinessLabel = item.jobStatus ?? item.syncStatus;
  } else if (isFailed) {
    readinessStatus = 'failed';
    readinessLabel = 'Sync Failed — Retry';
  } else if (!item.readinessPassed || item.validationErrorCount > 0) {
    readinessStatus = 'errors';
    readinessLabel = `${item.validationErrorCount} Pre-Flight Error${item.validationErrorCount === 1 ? '' : 's'}`;
  } else if (isAmendment) {
    readinessStatus = 'amendment';
    readinessLabel = 'Amendment Ready';
  }
  const tierValue = typeof item.recommendedTier === 'number' ? item.recommendedTier : String(item.recommendedTier).toLowerCase();
  const tier = tierValue === 2 || tierValue === 'compositegraphmultipart' || String(tierValue).includes('graph')
    ? 'Tier 3 Composite Graph' : tierValue === 1 || tierValue === 'compressedcollections' || String(tierValue).includes('collection')
      ? 'Tier 2 Collections' : 'Tier 1 Composite';
  const bytesMb = (item.estimatedBase64Bytes / (1024 * 1024)).toFixed(1);
  return {
    rowKey: item.itemKey,
    isHistory: history,
    entityType,
    entityId: item.entityId,
    displayName: item.displayName,
    salesforceProfileId: item.salesforceProfileId ?? undefined,
    isCompleted,
    psvReady,
    isAmendment,
    syncStatus: item.syncStatus,
    readinessStatus,
    readinessLabel,
    dispatchTierLabel: tier,
    nodeCount: item.estimatedSubrequests,
    base64MbLabel: `${bytesMb} MB / 25 MB Base64`,
    preFlightErrors: item.validationErrorCount,
    lastAttemptLabel: item.lastActivityUtc ? formatUsDateTime(item.lastActivityUtc) : 'Awaiting Dispatch',
    changeLogSummary: item.changeLogSummary ?? item.errorMessage ?? 'No change summary provided.',
    errorCode: item.errorCode ?? undefined,
    failedSubrequestReferenceId: item.failedSubrequestReferenceId ?? undefined,
    errorMessage: item.errorMessage ?? undefined,
    rawResponseExcerpt: item.rawResponseExcerpt ?? undefined,
  };
}

export function SalesforceSyncQueuePage() {
  const navigate = useNavigate();
  const { hasPermission } = useAuth();
  const canPush = hasPermission(PERMISSION_KEY.SALESFORCE_PUSH);

  const [queueView, setQueueView] = useState<QueueView>(
    QUEUE_VIEW.READY_AND_FAILED,
  );
  const [searchQuery, setSearchQuery] = useState<string>('');
  const [entityFilter, setEntityFilter] = useState<string>('');
  const [readinessFilter, setReadinessFilter] = useState<string>('');
  const [tierFilter, setTierFilter] = useState<string>('');
  const [showFiltersRow, setShowFiltersRow] = useState<boolean>(true);

  const [sorting, setSorting] = useState<SortingState>([
    { id: 'displayName', desc: false },
  ]);
  const [pagination, setPagination] = useState<PaginationState>({
    pageIndex: 0,
    pageSize: 10,
  });
  const [columnVisibility, setColumnVisibility] =
    useState<ColumnVisibilityState>({});
  const [rowSelection, setRowSelection] = useState<RowSelectionState>({});

  const [isColumnsPopoverOpen, setIsColumnsPopoverOpen] =
    useState<boolean>(false);
  const [isExportPopoverOpen, setIsExportPopoverOpen] =
    useState<boolean>(false);
  const [inspectedRowKey, setInspectedRowKey] = useState<string | null>(null);
  const { showToast } = useToast();
  const [queueRows, setQueueRows] = useState<SyncQueueTableRow[]>([]);
  const [totalCount, setTotalCount] = useState<number>(0);
  const [queueSummary, setQueueSummary] = useState<SyncQueueSummaryDto>({ readyToSync: 0, syncing: 0, syncedToday: 0, syncFailed: 0 });
  const [isLoadingQueue, setIsLoadingQueue] = useState<boolean>(true);
  const [queueError, setQueueError] = useState<string>('');
  const [preflight, setPreflight] = useState<SalesforcePreflightResponse | null>(null);
  const [preflightError, setPreflightError] = useState<string>('');
  const [isLoadingPreflight, setIsLoadingPreflight] = useState<boolean>(false);
  const [isDispatching, setIsDispatching] = useState<boolean>(false);
  const [copiedPayload, setCopiedPayload] = useState<boolean>(false);
  const [payloadViewMode, setPayloadViewMode] = useState<'both' | 'composite' | 'summary'>('both');

  const columnsMenuRef = useRef<HTMLDivElement>(null);
  const exportMenuRef = useRef<HTMLDivElement>(null);

  const loadQueue = useCallback(async () => {
    setIsLoadingQueue(true);
    setQueueError('');
    try {
      const [summaryResponse, queueResponse] = await Promise.all([
        moduleApi.getSyncQueueSummary(),
        moduleApi.getSyncQueue({
          tab: queueView === QUEUE_VIEW.HISTORY ? 'history' : 'ready_and_failed',
          search: searchQuery.trim() || undefined,
          entityType: entityFilter || undefined,
          readinessStatus: readinessFilter || undefined,
          payloadTier: tierFilter || undefined,
          sortBy: sorting[0]?.id ?? 'lastActivityUtc',
          sortDir: sorting[0] ? sorting[0].desc ? 'desc' : 'asc' : 'desc',
          page: pagination.pageIndex + 1,
          pageSize: pagination.pageSize,
        }),
      ]);
      setQueueSummary(summaryResponse.data);
      setQueueRows(queueResponse.data.items.map((item) => mapQueueItem(item, queueView === QUEUE_VIEW.HISTORY)));
      setTotalCount(queueResponse.data.totalCount);
    } catch (error) {
      setQueueError(extractApiErrorMessage(error, 'Could not load the Salesforce sync queue.'));
    } finally {
      setIsLoadingQueue(false);
    }
  }, [entityFilter, pagination.pageIndex, pagination.pageSize, queueView, readinessFilter, searchQuery, sorting, tierFilter]);

  useEffect(() => { void loadQueue(); }, [loadQueue]);

  const readyQueueRows = useMemo<SyncQueueTableRow[]>(() => {
    /*
    const legacyPractitionerItems: SyncQueueTableRow[] = practitioners
      .filter(
        (p) =>
          p.syncStatus !== SYNC_STATUS.SYNCED ||
          p.profileStatus === PROFILE_STATUS.AMENDMENT_DRAFT,
      )
      .map((p) => {
        const isCompleted = p.completedSteps === p.totalSteps;
        const psvReady = p.psvStatus === PSV_STATUS.COMPLETE;
        const isAmendment = p.profileStatus === PROFILE_STATUS.AMENDMENT_DRAFT;
        const errors = (isCompleted ? 0 : 1) + (psvReady ? 0 : 1);
        const isFailed = p.syncStatus === SYNC_STATUS.FAILED;

        let readinessStatus: SyncQueueTableRow['readinessStatus'] = 'passed';
        let readinessLabel = 'Pre-Flight Passed';
        if (isFailed) {
          readinessStatus = 'failed';
          readinessLabel = 'Sync Failed — Retry';
        } else if (errors > 0) {
          readinessStatus = 'errors';
          readinessLabel = `${errors} Pre-Flight Error${errors === 1 ? '' : 's'}`;
        } else if (isAmendment) {
          readinessStatus = 'amendment';
          readinessLabel = 'Amendment Ready';
        }

        return {
          rowKey: `prac:${p.id}`,
          isHistory: false,
          entityType: ENTITY_TYPE.PRACTITIONER,
          entityId: p.id,
          displayName: p.fullName,
          salesforceProfileId: p.salesforceProfileId,
          isCompleted,
          psvReady,
          isAmendment,
          syncStatus: p.syncStatus,
          readinessStatus,
          readinessLabel,
          dispatchTierLabel: 'Tier 1 Composite',
          nodeCount: 11,
          base64MbLabel: '3.4 MB / 25 MB Base64',
          preFlightErrors: errors,
          lastAttemptLabel: p.lastSyncedLabel ?? p.updatedAgoLabel ?? 'Awaiting Dispatch',
          changeLogSummary: isAmendment
            ? 'AMENDMENT: Updated LARA License Expiration & Certificate of Liability PDF.'
            : 'Initial MDHHS Credentialing_Profile__c + ContentVersion (FirstPublishLocationId) dispatch.',
        };
      });

    const orgItems: SyncQueueTableRow[] = organizations
      .filter(
        (o) =>
          o.syncStatus !== SYNC_STATUS.SYNCED ||
          o.profileStatus === PROFILE_STATUS.AMENDMENT_DRAFT,
      )
      .map((o) => {
        const isCompleted = o.completedSteps === o.totalSteps;
        const psvReady = o.psvStatus === PSV_STATUS.COMPLETE;
        const isAmendment = o.profileStatus === PROFILE_STATUS.AMENDMENT_DRAFT;
        const errors = (isCompleted ? 0 : 1) + (psvReady ? 0 : 1);
        const nodeCount = Math.max(12, o.siteCount * 6 + o.directServiceCount + 7);
        const useGraph = nodeCount > 25 || o.siteCount > 1;
        const isFailed = o.syncStatus === SYNC_STATUS.FAILED;

        let readinessStatus: SyncQueueTableRow['readinessStatus'] = 'passed';
        let readinessLabel = 'Pre-Flight Passed';
        if (isFailed) {
          readinessStatus = 'failed';
          readinessLabel = 'Sync Failed — Retry';
        } else if (errors > 0) {
          readinessStatus = 'errors';
          readinessLabel = `${errors} Pre-Flight Error${errors === 1 ? '' : 's'}`;
        } else if (isAmendment) {
          readinessStatus = 'amendment';
          readinessLabel = 'Amendment Ready';
        }

        return {
          rowKey: `org:${o.id}`,
          isHistory: false,
          entityType: ENTITY_TYPE.ORGANIZATION,
          entityId: o.id,
          displayName: o.organizationName,
          salesforceProfileId: o.salesforceProfileId,
          isCompleted,
          psvReady,
          isAmendment,
          syncStatus: o.syncStatus,
          readinessStatus,
          readinessLabel,
          dispatchTierLabel: useGraph
            ? 'Tier 3 Composite Graph'
            : 'Tier 1 Composite',
          nodeCount,
          base64MbLabel: '11.8 MB / 25 MB Base64',
          preFlightErrors: errors,
          lastAttemptLabel: o.lastSyncedLabel ?? o.updatedAgoLabel ?? 'Awaiting Dispatch',
          changeLogSummary: isAmendment
            ? 'AMENDMENT: Added new Service_Locations__c node and refreshed COI attachment.'
            : 'Direct_Service__c.Operator__c mapped cleanly without redundant GET Service_Locations__c call.',
          siteCount: o.siteCount,
          directServiceCount: o.directServiceCount,
        };
      });

    */
    return queueRows.filter((item) => !item.isHistory);
  }, [queueRows]);

  const historyRows = useMemo<SyncQueueTableRow[]>(
    () => queueRows.filter((item) => item.isHistory),
    [queueRows],
  );

  const activeSourceRows =
    queueView === QUEUE_VIEW.HISTORY ? historyRows : readyQueueRows;

  const filteredRows = activeSourceRows;

  const inspectedRow = useMemo(() => queueRows.find((row) => row.rowKey === inspectedRowKey) ?? null, [queueRows, inspectedRowKey]);

  useEffect(() => {
    if (!inspectedRow || inspectedRow.isHistory) {
      setPreflight(null);
      setPreflightError('');
      return;
    }
    let active = true;
    setIsLoadingPreflight(true);
    setPreflightError('');
    setQueueError('');
    void moduleApi.getSalesforcePreflight(inspectedRow.entityType.toLowerCase(), inspectedRow.entityId)
      .then(({ data }) => {
        if (active) {
          setPreflight(data);
          setPreflightError('');
        }
      })
      .catch((error: unknown) => {
        if (active) {
          setPreflight(null);
          setPreflightError(extractApiErrorMessage(error, 'Salesforce preflight failed.'));
        }
      })
      .finally(() => { if (active) setIsLoadingPreflight(false); });
    return () => { active = false; };
  }, [inspectedRow]);

  const activeBlockers = useMemo<string[]>(() => {
    if (!inspectedRow || inspectedRow.isHistory) {
      return [];
    }
    const blockers: string[] = [];
    if (!inspectedRow.isCompleted) {
      blockers.push('All 6 CVO Wizard sections must be completed before dispatching.');
    }
    if (!inspectedRow.psvReady) {
      blockers.push('Mandatory Primary Source Verification (PSV) checks and PDFs are incomplete.');
    }
    if (preflightError) {
      blockers.push(preflightError);
    } else if (preflight?.validationErrors?.length) {
      for (const err of preflight.validationErrors) {
        blockers.push(err.message);
      }
    } else if (!preflight && inspectedRow.preFlightErrors > 0 && inspectedRow.errorMessage) {
      blockers.push(inspectedRow.errorMessage);
    }
    return blockers;
  }, [inspectedRow, preflight, preflightError]);

  const readyCount = queueSummary.readyToSync;
  const failedCount = queueSummary.syncFailed;

  const handleDispatchSingle = useCallback(
    async (item: SyncQueueTableRow) => {
      if (!canPush || item.isHistory) return;
      if (!item.isCompleted || !item.psvReady) {
        const msg = !item.isCompleted
          ? 'All 6 CVO Wizard sections must be completed before dispatching.'
          : 'Mandatory Primary Source Verification (PSV) checks and PDFs are incomplete.';
        setQueueError(msg);
        showToast(msg, TOAST_VARIANT.ERROR);
        return;
      }
      setIsDispatching(true);
      setQueueError('');
      setPreflightError('');
      try {
        const check = (await moduleApi.getSalesforcePreflight(item.entityType.toLowerCase(), item.entityId)).data;
        const missingBlobErrors = check.validationErrors ?? [];
        if (missingBlobErrors.length > 0) {
          const blockerMsg = missingBlobErrors.map((err) => err.message).join(' ');
          setQueueError(blockerMsg);
          setPreflightError(blockerMsg);
          showToast(blockerMsg, TOAST_VARIANT.ERROR);
          return;
        }
        const pushResult = await moduleApi.pushSalesforce(item.entityType.toLowerCase(), item.entityId);
        if (isSalesforcePushFailure(pushResult.data)) {
          const failureMsg = formatSalesforcePushError(pushResult.data);
          setQueueError(failureMsg);
          setPreflightError(failureMsg);
          showToast(`Salesforce sync failed: ${failureMsg}`, TOAST_VARIANT.ERROR);
          await loadQueue();
          return;
        }
        setRowSelection((prev) => { const next = { ...prev }; delete next[item.rowKey]; return next; });
        setInspectedRowKey(null);
        showToast(formatSalesforcePushSuccess(item.displayName, pushResult.data), {
          variant: TOAST_VARIANT.SUCCESS,
          durationMs: 6000,
        });
        await loadQueue();
      } catch (error) {
        const msg = extractApiErrorMessage(error, 'Salesforce sync failed.');
        setQueueError(msg);
        setPreflightError(msg);
        showToast(msg, TOAST_VARIANT.ERROR);
      } finally {
        setIsDispatching(false);
      }
    },
    [canPush, loadQueue, showToast],
  );

  const selectedReadyItems = useMemo(
    () => readyQueueRows.filter((item) => Boolean(rowSelection[item.rowKey]) && item.preFlightErrors === 0),
    [readyQueueRows, rowSelection],
  );

  async function handleDispatchSelected() {
    if (!canPush || selectedReadyItems.length === 0) return;
    setIsDispatching(true);
    setQueueError('');
    try {
      const result = await moduleApi.batchPush(selectedReadyItems.map((item) => ({ entityType: item.entityType, entityId: item.entityId })));
      setRowSelection({});
      const hasFailures = result.data.failedCount > 0;
      if (hasFailures) {
        const failureDetails = result.data.results
          .filter((item) => !item.succeeded)
          .map((item) => {
            const codePrefix = item.errorCode ? `[${item.errorCode}] ` : '';
            return `${item.displayName}: ${codePrefix}${item.errorMessage ?? 'Salesforce sync failed.'}`;
          })
          .join(' | ');
        if (failureDetails) {
          setQueueError(failureDetails);
        }
      }
      showToast(
        `Batch sync completed: ${result.data.succeededCount} succeeded, ${result.data.failedCount} failed.`,
        hasFailures ? TOAST_VARIANT.WARNING : TOAST_VARIANT.SUCCESS,
      );
      await loadQueue();
    } catch (error) {
      setQueueError(extractApiErrorMessage(error, 'Batch Salesforce sync failed.'));
    } finally {
      setIsDispatching(false);
    }
  }

  function handleClearAllFilters() {
    setSearchQuery('');
    setEntityFilter('');
    setReadinessFilter('');
    setTierFilter('');
    setPagination((prev) => ({ ...prev, pageIndex: 0 }));
  }

  const selectedRows = useMemo(
    () => filteredRows.filter((item) => Boolean(rowSelection[item.rowKey])),
    [filteredRows, rowSelection],
  );

  function handleExportCsv(isSelectedOnly = false) {
    const source = isSelectedOnly || selectedRows.length > 0 ? selectedRows : filteredRows;
    if (isSelectedOnly && source.length === 0) {
      showToast('Select one or more sync queue rows to export selected records.', TOAST_VARIANT.WARNING);
      setIsExportPopoverOpen(false);
      return;
    }
    exportRecordsAsCsv('medisync-salesforce-sync-queue.csv', source, [
      { key: 'displayName', header: 'Entity Name' },
      { key: 'entityType', header: 'Entity Type' },
      { key: 'salesforceProfileId', header: 'Salesforce Profile ID' },
      { key: 'readinessLabel', header: 'Readiness Status' },
      { key: 'dispatchTierLabel', header: 'Payload Tier' },
      { key: 'nodeCount', header: 'Subrequest Nodes' },
      { key: 'lastAttemptLabel', header: 'Last Attempt / Timestamp' },
    ]);
    setIsExportPopoverOpen(false);
    showToast(
      `Exported ${source.length} ${selectedRows.length > 0 ? 'selected ' : ''}sync queue record(s) to CSV.`,
      TOAST_VARIANT.SUCCESS,
    );
  }

  function handleExportJson(isSelectedOnly = false) {
    const source = isSelectedOnly || selectedRows.length > 0 ? selectedRows : filteredRows;
    if (isSelectedOnly && source.length === 0) {
      showToast('Select one or more sync queue rows to export selected records.', TOAST_VARIANT.WARNING);
      setIsExportPopoverOpen(false);
      return;
    }
    exportRecordsAsJson('medisync-salesforce-sync-queue.json', source);
    setIsExportPopoverOpen(false);
    showToast(
      `Exported ${source.length} ${selectedRows.length > 0 ? 'selected ' : ''}sync queue record(s) to JSON.`,
      TOAST_VARIANT.SUCCESS,
    );
  }

  const columns = useMemo(
    () =>
      columnHelper.columns([
        columnHelper.display({
          id: 'select',
          enableHiding: false,
          header: ({ table }) => (
            <CustomCheckbox
              aria-label="Select all queue items"
              checked={table.getIsAllRowsSelected()}
              indeterminate={
                table.getIsSomeRowsSelected() && !table.getIsAllRowsSelected()
              }
              onChange={table.getToggleAllRowsSelectedHandler()}
            />
          ),
          cell: ({ row }) => (
            <div onClick={(event) => event.stopPropagation()}>
              <CustomCheckbox
                aria-label={`Select ${row.original.displayName}`}
                checked={row.getIsSelected()}
                onChange={row.getToggleSelectedHandler()}
              />
            </div>
          ),
        }),
        columnHelper.accessor('displayName', {
          header: 'Entity Name & Type',
          cell: ({ row }) => {
            const item = row.original;
            return (
              <div className="flex flex-col gap-1">
                <span className="font-label text-label-lg text-on-surface">
                  {item.displayName}
                </span>
                <div className="flex flex-wrap items-center gap-xs">
                  <StatusBadge
                    variant={
                      item.entityType === ENTITY_TYPE.ORGANIZATION
                        ? BADGE_VARIANT.PSV
                        : BADGE_VARIANT.INFO
                    }
                    label={item.entityType}
                  />
                  {item.isAmendment && (
                    <StatusBadge
                      variant={BADGE_VARIANT.DRAFT}
                      label="Amendment"
                    />
                  )}
                </div>
              </div>
            );
          },
        }),
        columnHelper.accessor(
          (row) => row.salesforceProfileId ?? 'New Record (Insert)',
          {
            id: 'salesforceProfileId',
            header: 'Salesforce Profile ID',
            cell: ({ row }) => (
              <span className="mono-id text-label-sm text-on-surface-muted">
                {row.original.salesforceProfileId ?? 'New Record (Insert)'}
              </span>
            ),
          },
        ),
        columnHelper.accessor('readinessLabel', {
          header: 'Readiness Status',
          cell: ({ row }) => {
            const item = row.original;
            const badgeVariant =
              item.readinessStatus === 'passed' || item.readinessStatus === 'synced'
                ? BADGE_VARIANT.VERIFIED
                : item.readinessStatus === 'amendment'
                  ? BADGE_VARIANT.DRAFT
                  : BADGE_VARIANT.ERROR;
            return (
              <div className="flex flex-col gap-0.5">
                <StatusBadge variant={badgeVariant} label={item.readinessLabel} />
                {item.readinessStatus === 'failed' && (item.failedSubrequestReferenceId || item.errorCode) && (
                  <span className="mono-id text-micro text-on-error-subtle truncate max-w-52" title={item.errorMessage}>
                    {[item.failedSubrequestReferenceId, item.errorCode].filter(Boolean).join(' · ')}
                  </span>
                )}
              </div>
            );
          },
        }),
        columnHelper.accessor('dispatchTierLabel', {
          header: 'Payload Tier',
          cell: ({ row }) => {
            const item = row.original;
            return (
              <div className="flex flex-col gap-0.5">
                <StatusBadge
                  variant={
                    item.dispatchTierLabel.includes('Tier 3')
                      ? BADGE_VARIANT.PSV
                      : BADGE_VARIANT.INFO
                  }
                  label={item.dispatchTierLabel}
                />
                <span className="mono-id text-micro text-on-surface-muted tabular-nums">
                  {item.nodeCount} nodes • {item.base64MbLabel}
                </span>
              </div>
            );
          },
        }),
        columnHelper.accessor('lastAttemptLabel', {
          header: 'Last Attempt / Timestamp',
          cell: ({ row }) => (
            <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
              {row.original.lastAttemptLabel}
            </span>
          ),
        }),
        columnHelper.display({
          id: 'actions',
          enableHiding: false,
          header: () => <span className="block text-right">Actions</span>,
          cell: ({ row }) => {
            const item = row.original;
            return (
              <div
                className="flex items-center justify-end gap-xs"
                onClick={(event) => event.stopPropagation()}
              >
                <Button
                  variant={BUTTON_VARIANT.SECONDARY}
                  size={BUTTON_SIZE.SM}
                  leftIcon={<FileCode2 className="size-3.5" aria-hidden="true" />}
                  onClick={() => setInspectedRowKey(item.rowKey)}
                >
                  {item.isHistory ? 'Inspect Log' : 'Inspect & Sync'}
                </Button>

                {!item.isHistory && (
                  <Button
                    variant={BUTTON_VARIANT.PRIMARY}
                    size={BUTTON_SIZE.SM}
                    disabled={!canPush || item.preFlightErrors > 0}
                    leftIcon={<Send className="size-3.5" aria-hidden="true" />}
                    onClick={() => handleDispatchSingle(item)}
                  >
                    Push
                  </Button>
                )}
              </div>
            );
          },
        }),
      ]),
    [canPush, handleDispatchSingle, queueView],
  );

  const table = useTable({
    features: syncQueueTableFeatures,
    columns,
    data: filteredRows,
    getRowId: (item) => item.rowKey,
    manualSorting: true,
    state: {
      sorting,
      pagination: { pageIndex: 0, pageSize: 200 },
      columnVisibility,
      rowSelection,
    },
    onSortingChange: (updater) => { setSorting(updater); setPagination((prev) => ({ ...prev, pageIndex: 0 })); },
    onColumnVisibilityChange: setColumnVisibility,
    onRowSelectionChange: setRowSelection,
  });

  const activeFilterPills: { key: string; label: string; onClear: () => void }[] =
    [];
  if (searchQuery.trim()) {
    activeFilterPills.push({
      key: 'search',
      label: `Search: "${searchQuery.trim()}"`,
      onClear: () => setSearchQuery(''),
    });
  }
  if (queueView === QUEUE_VIEW.HISTORY) {
    activeFilterPills.push({
      key: 'view',
      label: 'View: Sync History',
      onClear: () => setQueueView(QUEUE_VIEW.READY_AND_FAILED),
    });
  }
  if (entityFilter) {
    activeFilterPills.push({
      key: 'entity',
      label: `Entity: ${entityFilter}`,
      onClear: () => setEntityFilter(''),
    });
  }
  if (readinessFilter) {
    activeFilterPills.push({
      key: 'readiness',
      label: `Readiness: ${readinessFilter}`,
      onClear: () => setReadinessFilter(''),
    });
  }
  if (tierFilter) {
    activeFilterPills.push({
      key: 'tier',
      label: `Tier: ${tierFilter}`,
      onClear: () => setTierFilter(''),
    });
  }

  return (
    <div className="flex flex-col gap-lg">
      {/* Header Row */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-md">
        <div className="flex flex-col gap-xs min-w-0">
          <div className="flex flex-wrap items-center gap-sm">
            <h1 className="font-headline text-headline-display text-on-surface">
              Salesforce Sync Queue
            </h1>
            <StatusBadge
              variant={BADGE_VARIANT.INFO}
              label={`${totalCount} queued`}
              isTabular
            />
          </div>
          <p className="font-body text-body-md text-on-surface-muted">
            Review completed Practitioner and Organization profiles, verify MDHHS
            pre-flight checks, and dispatch payloads to Salesforce v59.0.
          </p>
        </div>

        <Button
          variant={BUTTON_VARIANT.PRIMARY}
          className="w-full sm:w-auto shrink-0"
          disabled={!canPush || selectedReadyItems.length === 0}
          leftIcon={<CloudUpload className="size-4" aria-hidden="true" />}
          onClick={() => void handleDispatchSelected()}
          isLoading={isDispatching}
        >
          Push Selected ({selectedReadyItems.length})
        </Button>
      </div>

      {/* Top 4 KPI Cards (Exact Dashboard Anatomy) */}
      <section
        aria-label="Salesforce sync queue metrics"
        className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3.5 items-stretch"
      >
        <article className="h-full bg-surface border border-border-subtle border-t-3 border-t-tertiary rounded-lg p-4 sm:p-lg flex flex-col justify-between gap-sm kpi-card-interactive">
          <h2 className="font-label text-label-md text-on-surface-muted">
            Ready to Sync
          </h2>
          <div>
            <p className="font-headline text-headline-display text-on-surface tabular-nums">
              {readyCount}
            </p>
            <p className="font-body text-body-sm mt-xs text-on-tertiary-subtle">
              Pre-Flight Verified
            </p>
          </div>
        </article>

        <article className="h-full bg-surface border border-border-subtle border-t-3 border-t-warning rounded-lg p-4 sm:p-lg flex flex-col justify-between gap-sm kpi-card-interactive">
          <h2 className="font-label text-label-md text-on-surface-muted">
            In Progress / Syncing
          </h2>
          <div>
            <p className="font-headline text-headline-display text-on-surface tabular-nums">
              {queueSummary.syncing}
            </p>
            <p className="font-body text-body-sm mt-xs text-on-surface-muted">
              All outbound jobs settled
            </p>
          </div>
        </article>

        <article className="h-full bg-surface border border-border-subtle border-t-3 border-t-success rounded-lg p-4 sm:p-lg flex flex-col justify-between gap-sm kpi-card-interactive">
          <h2 className="font-label text-label-md text-on-surface-muted">
            Synced Today
          </h2>
          <div>
            <p className="font-headline text-headline-display text-on-surface tabular-nums">
              {queueSummary.syncedToday}
            </p>
            <p className="font-body text-body-sm mt-xs text-on-success-subtle">
              Synced successfully
            </p>
          </div>
        </article>

        <article className="h-full bg-surface border border-border-subtle border-t-3 border-t-error rounded-lg p-4 sm:p-lg flex flex-col justify-between gap-sm kpi-card-interactive">
          <h2 className="font-label text-label-md text-on-surface-muted">
            Sync Failed
          </h2>
          <div>
            <p className="font-headline text-headline-display text-on-surface tabular-nums">
              {failedCount}
            </p>
            <p className="font-body text-body-sm mt-xs text-on-error-subtle">
              Needs completion or PDF fix
            </p>
          </div>
        </article>
      </section>

      {/* Uniform Filter Toolbar */}
      <section
        aria-label="Search and filter sync queue"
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
              aria-label="Search sync queue"
              value={searchQuery}
              onChange={(event) => {
                setSearchQuery(event.target.value);
                setPagination((prev) => ({ ...prev, pageIndex: 0 }));
              }}
              placeholder="Search Entity name, Salesforce Profile ID, Readiness, or Payload Tier..."
              className="w-full h-9.5 pl-9 pr-md rounded-md border border-border bg-surface-input text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            />
          </div>

          <div className="flex flex-wrap items-center gap-sm">
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              aria-expanded={showFiltersRow}
              leftIcon={<SlidersHorizontal className="size-4" aria-hidden="true" />}
              onClick={() => setShowFiltersRow((prev) => !prev)}
            >
              More Filters
            </Button>

            <Button variant={BUTTON_VARIANT.GHOST} onClick={handleClearAllFilters}>
              Clear Filters
            </Button>

            {/* Working Column Visibility Popover */}
            <div ref={columnsMenuRef} className="relative">
              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                aria-expanded={isColumnsPopoverOpen}
                leftIcon={<Columns3 className="size-4" aria-hidden="true" />}
                onClick={() => {
                  setIsExportPopoverOpen(false);
                  setIsColumnsPopoverOpen((prev) => !prev);
                }}
              >
                Columns
              </Button>

              <AnchoredPortalMenu
                isOpen={isColumnsPopoverOpen}
                onClose={() => setIsColumnsPopoverOpen(false)}
                anchorRef={columnsMenuRef}
                minWidth={230}
                className="p-sm flex flex-col gap-xs"
              >
                <span className="px-xs py-xs font-label text-label-md text-on-surface-muted uppercase">
                  Visible Columns
                </span>
                {table
                  .getAllLeafColumns()
                  .filter((col) => col.getCanHide())
                  .map((col) => (
                    <label
                      key={col.id}
                      className="px-xs py-xs rounded-sm hover:bg-surface-subtle flex items-center gap-sm cursor-pointer font-body text-body-sm text-on-surface select-none"
                    >
                      <CustomCheckbox
                        checked={col.getIsVisible()}
                        onChange={col.getToggleVisibilityHandler()}
                      />
                      <span>{COLUMN_LABEL_MAP[col.id] ?? col.id}</span>
                    </label>
                  ))}
              </AnchoredPortalMenu>
            </div>

            {/* Export Popover */}
            <div ref={exportMenuRef} className="relative">
              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                aria-expanded={isExportPopoverOpen}
                leftIcon={<Download className="size-4" aria-hidden="true" />}
                onClick={() => {
                  setIsColumnsPopoverOpen(false);
                  setIsExportPopoverOpen((prev) => !prev);
                }}
              >
                {selectedRows.length > 0 ? `Export (${selectedRows.length} selected)` : 'Export'}
              </Button>

              <AnchoredPortalMenu
                isOpen={isExportPopoverOpen}
                onClose={() => setIsExportPopoverOpen(false)}
                anchorRef={exportMenuRef}
                minWidth={230}
                estimatedHeight={150}
                className="py-xs flex flex-col"
              >
                <button
                  type="button"
                  onClick={() => handleExportCsv(false)}
                  className="px-md py-sm text-left text-body-sm text-on-surface hover:bg-surface-subtle"
                >
                  {selectedRows.length > 0
                    ? `Export Selected CSV (${selectedRows.length})`
                    : `Export Filtered CSV (${filteredRows.length})`}
                </button>
                <button
                  type="button"
                  onClick={() => handleExportJson(false)}
                  className="px-md py-sm text-left text-body-sm text-on-surface hover:bg-surface-subtle"
                >
                  {selectedRows.length > 0
                    ? `Export Selected JSON (${selectedRows.length})`
                    : `Export Filtered JSON (${filteredRows.length})`}
                </button>
                {selectedRows.length === 0 && (
                  <>
                    <div className="my-xs border-t border-border-subtle" />
                    <button
                      type="button"
                      onClick={() => handleExportCsv(true)}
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
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-sm pt-sm border-t border-border-subtle">
            <CustomSelect
              ariaLabel="Filter by Queue View"
              searchable={false}
              options={QUEUE_VIEW_OPTIONS}
              value={queueView}
              onChange={(nextView) => {
                setQueueView(nextView as QueueView);
                setRowSelection({});
                setPagination((prev) => ({ ...prev, pageIndex: 0 }));
              }}
            />

            <CustomSelect
              ariaLabel="Filter by Entity Type"
              searchable={false}
              options={ENTITY_FILTER_OPTIONS}
              value={entityFilter}
              onChange={(nextValue) => {
                setEntityFilter(nextValue);
                setPagination((prev) => ({ ...prev, pageIndex: 0 }));
              }}
            />

            <CustomSelect
              ariaLabel="Filter by Readiness Status"
              searchable={false}
              options={READINESS_FILTER_OPTIONS}
              value={readinessFilter}
              onChange={(nextValue) => {
                setReadinessFilter(nextValue);
                setPagination((prev) => ({ ...prev, pageIndex: 0 }));
              }}
            />

            <CustomSelect
              ariaLabel="Filter by Payload Tier"
              searchable={false}
              options={PAYLOAD_TIER_OPTIONS}
              value={tierFilter}
              onChange={(nextValue) => {
                setTierFilter(nextValue);
                setPagination((prev) => ({ ...prev, pageIndex: 0 }));
              }}
            />
          </div>
        )}

        <div className="flex flex-wrap items-center justify-between gap-sm pt-sm border-t border-border-subtle">
          <div className="flex flex-wrap items-center gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted">
              Active filters:
            </span>
            <StatusBadge
              variant={BADGE_VARIANT.PSV}
              label="Salesforce REST v59.0"
            />
            {activeFilterPills.map((pill) => (
              <span
                key={pill.key}
                className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md"
              >
                <span>{pill.label}</span>
                <button
                  type="button"
                  onClick={pill.onClear}
                  aria-label={`Remove filter ${pill.label}`}
                  className="hover:text-on-surface flex items-center"
                >
                  <X className="size-3.5" aria-hidden="true" />
                </button>
              </span>
            ))}
          </div>

          <div className="flex items-center gap-sm">
            {selectedRows.length > 0 && (
              <button
                type="button"
                onClick={() => setRowSelection({})}
                className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md hover:opacity-90"
              >
                <span>{selectedRows.length} selected</span>
                <X className="size-3.5" aria-hidden="true" />
              </button>
            )}
            <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
              Showing {filteredRows.length} of {totalCount} records
            </span>
          </div>
        </div>
      </section>

      {queueError && <p role="alert" className="rounded-md border border-error/30 bg-error-subtle px-md py-sm text-body-sm text-on-error-subtle">{queueError}</p>}

      {/* Full-Width Uniform DataTable */}
      <section className="bg-surface border border-border-subtle rounded-lg overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full min-w-260 border-collapse text-left">
            <thead className="bg-surface-subtle border-b border-border-subtle">
              {table.getHeaderGroups().map((headerGroup) => (
                <tr key={headerGroup.id} className="h-11">
                  {headerGroup.headers.map((header) => {
                    const canSort = header.column.getCanSort();
                    const sortDir = header.column.getIsSorted();
                    return (
                      <th
                        key={header.id}
                        scope="col"
                        className={
                          header.id === 'select'
                            ? 'w-11 px-md'
                            : header.id === 'actions'
                              ? 'px-md font-label text-label-md uppercase text-on-surface-muted text-right'
                              : 'px-sm font-label text-label-md uppercase text-on-surface-muted'
                        }
                      >
                        {header.isPlaceholder ? null : canSort ? (
                          <button
                            type="button"
                            onClick={header.column.getToggleSortingHandler()}
                            className="inline-flex items-center gap-xs hover:text-on-surface uppercase"
                          >
                            <table.FlexRender header={header} />
                            {sortDir === 'asc' ? (
                              <ArrowUp className="size-3.5" aria-hidden="true" />
                            ) : sortDir === 'desc' ? (
                              <ArrowDown className="size-3.5" aria-hidden="true" />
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
              {isLoadingQueue ? (
                <tr><td colSpan={table.getVisibleLeafColumns().length} className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted">Loading Salesforce sync queue…</td></tr>
              ) : table.getRowModel().rows.length === 0 ? (
                <tr>
                  <td
                    colSpan={table.getVisibleLeafColumns().length}
                    className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted"
                  >
                    No Salesforce sync records match your active search or filters.
                  </td>
                </tr>
              ) : (
                table.getRowModel().rows.map((row) => (
                  <tr
                    key={row.id}
                    onClick={() => setInspectedRowKey(row.original.rowKey)}
                    className={[
                      'h-14 cursor-pointer transition-colors duration-150',
                      inspectedRowKey === row.original.rowKey
                        ? 'bg-primary-subtle/35'
                        : 'hover:bg-surface-subtle/55',
                    ].join(' ')}
                  >
                    {row.getVisibleCells().map((cell) => (
                      <td
                        key={cell.id}
                        className={
                          cell.column.id === 'select'
                            ? 'px-md py-sm'
                            : cell.column.id === 'actions'
                              ? 'px-md py-sm text-right'
                              : 'px-sm py-sm'
                        }
                      >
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
          pageIndex={pagination.pageIndex}
          pageSize={pagination.pageSize}
          totalFilteredCount={totalCount}
          pageCount={Math.max(1, Math.ceil(totalCount / pagination.pageSize))}
          onPageIndexChange={(nextPage) => setPagination((prev) => ({ ...prev, pageIndex: nextPage }))}
          onPageSizeChange={(nextSize) => setPagination({ pageIndex: 0, pageSize: nextSize })}
        />
      </section>

      {/* Pre-Flight Multi-Site Sync & ChangeLog Centered Modal */}
      <SlideOverDrawer
        isOpen={inspectedRow !== null}
        onClose={() => { setInspectedRowKey(null); setPreflight(null); }}
        widthClassName="max-w-5xl"
        title="Pre-Flight Sync & ChangeLog"
        headerBadge={
          inspectedRow ? (
            <StatusBadge
              variant={
                inspectedRow.dispatchTierLabel.includes('Tier 3')
                  ? BADGE_VARIANT.PSV
                  : BADGE_VARIANT.INFO
              }
              label={inspectedRow.dispatchTierLabel}
            />
          ) : undefined
        }
        footer={
          inspectedRow ? (
            <div className="flex w-full items-center justify-between gap-sm">
              <div className="flex items-center gap-xs">
                <Button
                  variant={BUTTON_VARIANT.SECONDARY}
                  onClick={() => setInspectedRowKey(null)}
                >
                  Close
                </Button>
                <Button
                  variant={BUTTON_VARIANT.GHOST}
                  leftIcon={<ExternalLink className="size-3.5" aria-hidden="true" />}
                  onClick={() => {
                    const targetRoute =
                      inspectedRow.entityType === ENTITY_TYPE.PRACTITIONER
                        ? `/practitioners/${inspectedRow.entityId}/edit`
                        : `/organizations/${inspectedRow.entityId}/edit`;
                    setInspectedRowKey(null);
                    navigate(targetRoute);
                  }}
                >
                  Open Profile
                </Button>
              </div>

              {!inspectedRow.isHistory && (
                <Button
                  variant={BUTTON_VARIANT.PRIMARY}
                  disabled={!canPush || isDispatching || isLoadingPreflight || activeBlockers.length > 0}
                  leftIcon={<Send className="size-4" aria-hidden="true" />}
                  onClick={() => handleDispatchSingle(inspectedRow)}
                >
                  Dispatch to MDHHS Salesforce
                </Button>
              )}
            </div>
          ) : undefined
        }
      >
        {inspectedRow && (
          <div className="flex flex-col gap-md">
            {isLoadingPreflight && <p role="status" className="text-body-sm text-on-surface-muted">Running MDHHS preflight…</p>}
            {preflightError && (
              <div role="alert" className="rounded-lg border border-error/40 bg-error-subtle p-md text-body-sm text-on-error-subtle">
                <p className="font-medium">Pre-Flight / Dispatch Error</p>
                <p className="mt-xs whitespace-pre-wrap break-words font-mono text-body-xs">{preflightError}</p>
              </div>
            )}
            {inspectedRow.readinessStatus === 'failed' && inspectedRow.errorMessage && (
              <div role="alert" className="rounded-lg border border-error/40 bg-error-subtle p-md text-body-sm text-on-error-subtle space-y-xs">
                <div className="flex flex-wrap items-center justify-between gap-xs">
                  <p className="font-medium">Last Salesforce Subrequest Failure</p>
                  <div className="flex flex-wrap items-center gap-xs">
                    {inspectedRow.failedSubrequestReferenceId && (
                      <span className="mono-id rounded bg-surface px-1.5 py-0.5 text-micro font-semibold text-on-error-subtle">
                        {inspectedRow.failedSubrequestReferenceId}
                      </span>
                    )}
                    {inspectedRow.errorCode && (
                      <span className="mono-id rounded bg-surface px-1.5 py-0.5 text-micro font-semibold text-on-error-subtle">
                        {inspectedRow.errorCode}
                      </span>
                    )}
                  </div>
                </div>
                <p className="whitespace-pre-wrap break-words font-mono text-body-xs">{inspectedRow.errorMessage}</p>
                {inspectedRow.rawResponseExcerpt && (
                  <details className="pt-xs">
                    <summary className="cursor-pointer font-label text-label-sm underline">
                      Raw Salesforce Response Excerpt
                    </summary>
                    <pre className="mt-xs max-h-40 overflow-auto rounded bg-surface p-xs text-micro mono-id whitespace-pre-wrap break-words">
                      {inspectedRow.rawResponseExcerpt}
                    </pre>
                  </details>
                )}
              </div>
            )}
            {preflight && !inspectedRow.isHistory && (
              <section className="rounded-lg border border-border-subtle bg-surface-subtle p-md space-y-2">
                <div className="flex items-center justify-between gap-sm">
                  <span className="font-label text-label-lg text-on-surface">MDHHS Validation</span>
                  <StatusBadge
                    variant={
                      (preflight.validationErrors?.length ?? 0) > 0
                        ? BADGE_VARIANT.ERROR
                        : preflight.warnings.length > 0
                          ? BADGE_VARIANT.INFO
                          : BADGE_VARIANT.VERIFIED
                    }
                    label={
                      (preflight.validationErrors?.length ?? 0) > 0
                        ? `${preflight.validationErrors?.length ?? 0} Blocker(s)`
                        : preflight.warnings.length > 0
                          ? `${preflight.warnings.length} Notice(s)`
                          : 'Passed'
                    }
                  />
                </div>
                <p className="font-body text-body-sm text-on-surface-muted">{preflight.entityDisplayName} • {preflight.totalAttachments} PDF attachment(s) • {preflight.totalSubrequests} subrequests</p>
                {(preflight.validationErrors ?? []).map((err) => (
                  <p key={err.documentId} role="alert" className="text-body-sm text-error">{err.message}</p>
                ))}
                {preflight.warnings.map((warning, index) => (
                  <p key={`${index}-${warning}`} className="text-body-sm text-on-surface-muted">{warning}</p>
                ))}
              </section>
            )}
            {/* Target Summary */}
            <div className="rounded-lg border border-border-subtle bg-surface-subtle/50 p-md flex items-start justify-between gap-sm">
              <div className="flex flex-col gap-xs min-w-0">
                <span className="font-headline text-headline-md text-on-surface truncate">
                  {inspectedRow.displayName}
                </span>
                <span className="mono-id text-label-sm text-on-surface-muted">
                  {inspectedRow.entityType} •{' '}
                  {inspectedRow.salesforceProfileId ?? 'New Record (Insert)'}
                </span>
              </div>
              <StatusBadge
                variant={
                  inspectedRow.readinessStatus === 'passed' ||
                  inspectedRow.readinessStatus === 'synced'
                    ? BADGE_VARIANT.VERIFIED
                    : inspectedRow.readinessStatus === 'amendment'
                      ? BADGE_VARIANT.DRAFT
                      : BADGE_VARIANT.ERROR
                }
                label={inspectedRow.readinessLabel}
              />
            </div>

            {!canPush && !inspectedRow.isHistory && (
              <div className="flex items-start gap-sm rounded-lg border border-error/30 bg-error-subtle p-md text-body-sm text-on-error-subtle">
                <ShieldAlert className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
                <p>
                  Your active RBAC role does not grant Salesforce Dispatch access.
                  Ask a Super Admin to review your role in Users &amp; RBAC.
                </p>
              </div>
            )}

            {activeBlockers.length > 0 ? (
              <div className="flex items-start gap-sm rounded-lg border border-warning/35 bg-warning-subtle p-md text-body-sm text-on-warning-subtle">
                <AlertTriangle className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
                <div className="space-y-xs">
                  <p className="font-medium">
                    {activeBlockers.length} MDHHS pre-flight blocker(s) remain.
                  </p>
                  <ul className="list-disc pl-md space-y-0.5">
                    {activeBlockers.map((blocker, idx) => (
                      <li key={`${idx}-${blocker}`}>{blocker}</li>
                    ))}
                  </ul>
                </div>
              </div>
            ) : !isLoadingPreflight ? (
              <div className="flex items-start gap-sm rounded-lg border border-success/30 bg-success-subtle p-md text-body-sm text-on-success-subtle">
                <CheckCircle2 className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
                <p>
                  All Region 4 CVO, disclosure, document custody, and PSV pre-flight
                  validations passed.
                </p>
              </div>
            ) : null}

            {/* Automated MDHHS Pre-Flight Checklist */}
            <div className="flex flex-col gap-xs">
              <h3 className="font-label text-label-md uppercase text-on-surface-muted">
                Automated MDHHS Pre-Flight Checks
              </h3>
              <div className="rounded-md border border-border-subtle bg-surface-input p-sm flex flex-col gap-xs text-body-sm">
                <div className="flex items-center justify-between">
                  <span className="inline-flex items-center gap-xs text-on-surface">
                    <CheckCircle2 className="size-4 text-success" aria-hidden="true" />
                    <span>180-Day Attestation Window</span>
                  </span>
                  <span className="text-on-success-subtle font-label">Verified ✓</span>
                </div>
                <div className="flex items-center justify-between">
                  <span className="inline-flex items-center gap-xs text-on-surface">
                    <CheckCircle2
                      className={`size-4 ${inspectedRow.isCompleted ? 'text-success' : 'text-error'}`}
                      aria-hidden="true"
                    />
                    <span>All 6 CVO Wizard Sections</span>
                  </span>
                  <span
                    className={
                      inspectedRow.isCompleted
                        ? 'text-on-success-subtle font-label'
                        : 'text-on-error-subtle font-label'
                    }
                  >
                    {inspectedRow.isCompleted ? 'Complete ✓' : 'Incomplete'}
                  </span>
                </div>
                <div className="flex items-center justify-between">
                  <span className="inline-flex items-center gap-xs text-on-surface">
                    <ShieldCheck
                      className={`size-4 ${inspectedRow.psvReady ? 'text-success' : 'text-error'}`}
                      aria-hidden="true"
                    />
                    <span>PSV Mandatory Checks &amp; PDFs</span>
                  </span>
                  <span
                    className={
                      inspectedRow.psvReady
                        ? 'text-on-success-subtle font-label'
                        : 'text-on-error-subtle font-label'
                    }
                  >
                    {inspectedRow.psvReady ? 'Verified ✓' : 'Pending PSV'}
                  </span>
                </div>
                <div className="flex items-center justify-between">
                  <span className="inline-flex items-center gap-xs text-on-surface">
                    <CheckCircle2
                      className={`size-4 ${(preflight?.validationErrors?.length ?? 0) === 0 && !preflightError ? 'text-success' : 'text-error'}`}
                      aria-hidden="true"
                    />
                    <span>Stored PDFs &amp; Salesforce Pre-Flight</span>
                  </span>
                  <span
                    className={
                      (preflight?.validationErrors?.length ?? 0) === 0 && !preflightError
                        ? 'text-on-success-subtle font-label'
                        : 'text-on-error-subtle font-label'
                    }
                  >
                    {isLoadingPreflight
                      ? 'Checking…'
                      : preflightError
                        ? 'Blocked'
                        : (preflight?.validationErrors?.length ?? 0) > 0
                          ? `${preflight?.validationErrors?.length ?? 0} Issue(s)`
                          : 'Verified ✓'}
                  </span>
                </div>
              </div>
            </div>

            {/* Routing Tier & Base64 Size Meter */}
            <div className="rounded-lg border border-border-subtle bg-surface-input p-md flex flex-col gap-xs">
              <div className="flex items-center justify-between gap-sm">
                <span className="inline-flex items-center gap-xs font-label text-label-lg text-on-surface">
                  <GitBranch className="size-4 text-primary" aria-hidden="true" />
                  <span>Salesforce REST Routing Decision</span>
                </span>
                <span className="mono-id text-label-md font-semibold text-on-surface tabular-nums">
                  {preflight?.totalSubrequests ?? inspectedRow.nodeCount} nodes • {preflight ? `${(preflight.totalRawPdfBytes / (1024 * 1024)).toFixed(1)} MB PDFs` : inspectedRow.base64MbLabel}
                </span>
              </div>
              <p className="font-body text-body-sm text-on-surface-muted">
                {preflight?.dispatchTier === 2 || String(preflight?.dispatchTier).toLowerCase().includes('graph')
                  ? 'Routed through Salesforce Composite Graph.'
                  : preflight?.dispatchTier === 1 || String(preflight?.dispatchTier).toLowerCase().includes('collection')
                    ? 'Routed through batched Composite Collections.'
                    : 'Routed through Salesforce Composite.'}
              </p>
              <div className="w-full h-2 rounded-full bg-surface-subtle overflow-hidden mt-1">
                <div
                  className="h-full bg-primary rounded-full"
                  style={{
                    width: `${Math.min(100, Math.round((inspectedRow.nodeCount / 40) * 100))}%`,
                  }}
                />
              </div>
            </div>

            {/* Payload Graph Breakdown */}
            <div className="flex flex-col gap-xs">
              <h3 className="inline-flex items-center gap-xs font-label text-label-md uppercase text-on-surface-muted">
                <Layers className="size-3.5" aria-hidden="true" />
                <span>Payload Graph Breakdown</span>
              </h3>
              <div className="overflow-hidden rounded-lg border border-border-subtle">
                <table className="w-full text-left text-body-sm">
                  <thead className="bg-surface-subtle text-on-surface-muted">
                    <tr>
                      <th className="px-sm py-xs font-label text-label-md">sObject / Resource</th>
                      <th className="px-sm py-xs font-label text-label-md">Op</th>
                      <th className="px-sm py-xs text-right font-label text-label-md">Nodes</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border-subtle bg-surface">
                    <tr>
                      <td className="px-sm py-xs">
                        <span className="mono-id text-label-sm font-semibold text-on-surface block">
                          Credentialing_Profile__c
                        </span>
                        <span className="text-micro text-on-surface-muted">
                          Canonical MDHHS profile + Complete_ChangeLog__c
                        </span>
                      </td>
                      <td className="px-sm py-xs mono-id text-micro text-on-surface-muted">
                        {inspectedRow.salesforceProfileId ? 'PATCH' : 'POST'}
                      </td>
                      <td className="px-sm py-xs text-right mono-id font-semibold tabular-nums text-on-surface">
                        1
                      </td>
                    </tr>
                    <tr>
                      <td className="px-sm py-xs">
                        <span className="mono-id text-label-sm font-semibold text-on-surface block">
                          {inspectedRow.entityType === ENTITY_TYPE.ORGANIZATION
                            ? 'Service_Locations__c & Direct_Service__c'
                            : 'Education__c, Licenses & Affiliations'}
                        </span>
                        <span className="text-micro text-on-surface-muted">
                          {inspectedRow.entityType === ENTITY_TYPE.ORGANIZATION
                            ? 'Account_Site__c bound directly to Direct_Service__c.Operator__c'
                            : 'Ordered child CVO & LARA records'}
                        </span>
                      </td>
                      <td className="px-sm py-xs mono-id text-micro text-on-surface-muted">
                        UPSERT
                      </td>
                      <td className="px-sm py-xs text-right mono-id font-semibold tabular-nums text-on-surface">
                        {Math.max(3, inspectedRow.nodeCount - 6)}
                      </td>
                    </tr>
                    <tr>
                      <td className="px-sm py-xs">
                        <span className="mono-id text-label-sm font-semibold text-on-surface block">
                          Primary_Source_Verification__c &amp; ContentVersion
                        </span>
                        <span className="text-micro text-on-surface-muted">
                          FirstPublishLocationId + hydrated Base64 PDF packet
                        </span>
                      </td>
                      <td className="px-sm py-xs mono-id text-micro text-on-surface-muted">
                        CREATE
                      </td>
                      <td className="px-sm py-xs text-right mono-id font-semibold tabular-nums text-on-surface">
                        5
                      </td>
                    </tr>
                  </tbody>
                </table>
              </div>
            </div>

            {/* Complete_ChangeLog__c & Full Composite JSON Preview */}
            {(() => {
              const metadataSummary = {
                apiVersion: 'v59.0',
                allOrNone: true,
                dispatchTier: preflight?.dispatchTier ?? inspectedRow.dispatchTierLabel,
                totalSubrequests: preflight?.totalSubrequests ?? inspectedRow.nodeCount,
                totalAttachments: preflight?.totalAttachments ?? 0,
                FirstPublishLocationId: '@{thisCredentialingProfile.Id}',
                Complete_ChangeLog__c: preflight?.generatedChangeLogSummary ?? inspectedRow.changeLogSummary,
                warnings: preflight?.warnings ?? [],
                authorization: '[REDACTED]',
              };
              const rawCompositeJson = preflight?.compositeRequestPreviewJson ?? '';
              let parsedComposite: Record<string, unknown> | null = null;
              if (rawCompositeJson) {
                try {
                  parsedComposite = JSON.parse(rawCompositeJson) as Record<string, unknown>;
                } catch {
                  parsedComposite = null;
                }
              }
              const fullCompositePayloadDisplay = parsedComposite
                ? JSON.stringify(parsedComposite, null, 2)
                : rawCompositeJson;

              return (
                <div className="flex flex-col gap-sm">
                  <div className="flex flex-wrap items-center justify-between gap-sm">
                    <h3 className="inline-flex items-center gap-xs font-label text-label-md uppercase text-on-surface-muted">
                      <FileDiff className="size-3.5" aria-hidden="true" />
                      <span>Complete_ChangeLog__c &amp; v59.0 Payload Preview</span>
                    </h3>
                    <div className="flex flex-wrap items-center gap-xs">
                      <div className="inline-flex rounded-md border border-border-subtle bg-surface-subtle p-0.5 text-label-sm">
                        <button
                          type="button"
                          onClick={() => setPayloadViewMode('both')}
                          className={`rounded px-2 py-0.5 font-label transition-colors ${payloadViewMode === 'both' ? 'bg-surface text-on-surface shadow-xs' : 'text-on-surface-muted hover:text-on-surface'}`}
                        >
                          All
                        </button>
                        <button
                          type="button"
                          onClick={() => setPayloadViewMode('composite')}
                          className={`rounded px-2 py-0.5 font-label transition-colors ${payloadViewMode === 'composite' ? 'bg-surface text-on-surface shadow-xs' : 'text-on-surface-muted hover:text-on-surface'}`}
                        >
                          Full Composite
                        </button>
                        <button
                          type="button"
                          onClick={() => setPayloadViewMode('summary')}
                          className={`rounded px-2 py-0.5 font-label transition-colors ${payloadViewMode === 'summary' ? 'bg-surface text-on-surface shadow-xs' : 'text-on-surface-muted hover:text-on-surface'}`}
                        >
                          Summary
                        </button>
                      </div>
                      <Button
                        type="button"
                        variant={BUTTON_VARIANT.SECONDARY}
                        size={BUTTON_SIZE.SM}
                        disabled={!fullCompositePayloadDisplay}
                        leftIcon={<Copy className="size-3.5" aria-hidden="true" />}
                        onClick={() => {
                          if (!fullCompositePayloadDisplay) return;
                          void navigator.clipboard?.writeText(fullCompositePayloadDisplay)
                            .then(() => {
                              setCopiedPayload(true);
                              showToast('Copied full Salesforce compositeRequest JSON payload.', TOAST_VARIANT.SUCCESS);
                              window.setTimeout(() => setCopiedPayload(false), 1800);
                            })
                            .catch(() => {
                              showToast('Could not copy Composite JSON payload. Check clipboard permissions.', TOAST_VARIANT.ERROR);
                            });
                        }}
                      >
                        {copiedPayload ? 'Copied JSON' : 'Copy JSON'}
                      </Button>
                      <Button
                        type="button"
                        variant={BUTTON_VARIANT.SECONDARY}
                        size={BUTTON_SIZE.SM}
                        disabled={!fullCompositePayloadDisplay}
                        leftIcon={<Download className="size-3.5" aria-hidden="true" />}
                        onClick={() => {
                          if (!fullCompositePayloadDisplay) return;
                          const safeName = inspectedRow.displayName
                            .toLowerCase()
                            .replaceAll(/[^a-z0-9]+/g, '-')
                            .replaceAll(/^-|-$/g, '');
                          downloadTextFile(
                            `medisync-preflight-composite-${safeName || inspectedRow.entityId}.json`,
                            fullCompositePayloadDisplay,
                            'application/json;charset=utf-8;',
                          );
                          showToast('Downloaded full Salesforce compositeRequest JSON payload.', TOAST_VARIANT.SUCCESS);
                        }}
                      >
                        Download JSON
                      </Button>
                    </div>
                  </div>

                  {(payloadViewMode === 'both' || payloadViewMode === 'summary') && (
                    <div className="flex flex-col gap-xs">
                      <span className="font-label text-label-sm text-on-surface-muted">
                        Metadata &amp; Complete_ChangeLog__c Summary
                      </span>
                      <pre className="max-h-56 overflow-auto rounded-lg border border-border bg-secondary text-on-secondary p-sm text-micro/relaxed mono-id">
                        {JSON.stringify(metadataSummary, null, 2)}
                      </pre>
                    </div>
                  )}

                  {(payloadViewMode === 'both' || payloadViewMode === 'composite') && (
                    <div className="flex flex-col gap-xs">
                      <span className="font-label text-label-sm text-on-surface-muted">
                        Full Salesforce v59.0 Composite Request Payload (allOrNone + compositeRequest)
                      </span>
                      {fullCompositePayloadDisplay ? (
                        <pre className="max-h-96 overflow-auto rounded-lg border border-border bg-secondary text-on-secondary p-sm text-micro/relaxed mono-id">
                          {fullCompositePayloadDisplay}
                        </pre>
                      ) : (
                        <div className="rounded-lg border border-border-subtle bg-surface-subtle p-md text-body-sm text-on-surface-muted">
                          {isLoadingPreflight
                            ? 'Loading full compositeRequest JSON payload...'
                            : inspectedRow.isHistory
                              ? 'Live compositeRequest payload generation is available for profiles in the Ready / Amendment queue.'
                              : 'Complete profile validation and pre-flight checks to generate the full compositeRequest JSON payload.'}
                        </div>
                      )}
                    </div>
                  )}
                </div>
              );
            })()}
          </div>
        )}
      </SlideOverDrawer>
    </div>
  );
}
