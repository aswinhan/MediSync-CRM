import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  columnVisibilityFeature,
  createColumnHelper,
  rowSelectionFeature,
  rowSortingFeature,
  tableFeatures,
  useTable,
  type ColumnVisibilityState,
  type PaginationState,
  type RowSelectionState,
  type SortingState,
} from '@tanstack/react-table';
import {
  ArrowDown,
  ArrowUp,
  ArrowUpDown,
  CheckCircle2,
  CloudDownload,
  Columns3,
  Download,
  Edit3,
  FileCheck2,
  History,
  Loader2,
  Lock,
  MoreVertical,
  Search,
  SlidersHorizontal,
  Trash2,
  X,
} from 'lucide-react';
import {
  DataTablePagination,
  PullFromSalesforceModal,
} from '../../components/directory';
import {
  AnchoredPortalMenu,
  Button,
  ConfirmDeleteModal,
  CustomCheckbox,
  CustomSelect,
  StatusBadge,
  TOAST_VARIANT,
  useToast,
} from '../../components/ui';
import { EXPIRATION_RISK } from '../../data/profileModels';
import { extractApiErrorMessage } from '../../services/apiClient';
import {
  credentialingApi,
  formatRelativeTimeFromUtc,
  formatSalesforcePushError,
  formatSalesforcePushSuccess,
  isSalesforcePushFailure,
  normalizeProfileStatusLabel,
  normalizePsvStatusLabel,
  normalizeSyncStatusLabel,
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
  type PsvStatus,
  type SyncStatus,
} from '../../types/constants';
import { exportRecordsAsCsv, exportRecordsAsJson } from '../../utils/exportHelpers';
import { PERMISSION_KEY, useAuth } from '../auth';
import { mapFormValuesToBackendPractitionerDoc } from './wizard/practitionerApiMapper';
import { createEmptyPractitionerDraft } from './wizard/practitionerSchema';

interface PractitionerDirectoryRow {
  id: string;
  fullName: string;
  npi: string;
  taxIdLast4: string;
  completionPercentage: number;
  completedSteps: number;
  totalSteps: number;
  profileStatus: ProfileStatus;
  psvStatus: PsvStatus;
  syncStatus: SyncStatus;
  editLocked: boolean;
  salesforceProfileId: string | null;
  lastSyncedLabel: string | undefined;
  nearestDocumentExpiryUtc: string | null;
}

const practitionerTableFeatures = tableFeatures({
  columnVisibilityFeature,
  rowSelectionFeature,
  rowSortingFeature,
});

const columnHelper = createColumnHelper<
  typeof practitionerTableFeatures,
  PractitionerDirectoryRow
>();

interface ActiveFilterPill {
  key: string;
  label: string;
  onClear: () => void;
}

interface OverflowMenuState {
  record: PractitionerDirectoryRow;
  anchorEl: HTMLButtonElement;
}

const PROFILE_STATUS_BADGE_MAP: Record<ProfileStatus, BadgeVariant> = {
  [PROFILE_STATUS.DRAFT]: BADGE_VARIANT.DRAFT,
  [PROFILE_STATUS.IN_REVIEW]: BADGE_VARIANT.INFO,
  [PROFILE_STATUS.COMPLETED]: BADGE_VARIANT.INFO,
  [PROFILE_STATUS.PUBLISHED]: BADGE_VARIANT.VERIFIED,
  [PROFILE_STATUS.AMENDMENT_DRAFT]: BADGE_VARIANT.INFO,
  [PROFILE_STATUS.READY_TO_SYNC]: BADGE_VARIANT.VERIFIED,
  [PROFILE_STATUS.SYNC_FAILED]: BADGE_VARIANT.ERROR,
};

const PSV_STATUS_BADGE_MAP: Record<PsvStatus, BadgeVariant> = {
  [PSV_STATUS.NOT_STARTED]: BADGE_VARIANT.NEUTRAL,
  [PSV_STATUS.IN_PROGRESS]: BADGE_VARIANT.DRAFT,
  [PSV_STATUS.COMPLETE]: BADGE_VARIANT.PSV,
  [PSV_STATUS.EXPIRED_LICENSURE]: BADGE_VARIANT.ERROR,
  [PSV_STATUS.EXPIRED]: BADGE_VARIANT.ERROR,
};

const COLUMN_LABEL_MAP: Record<string, string> = {
  fullName: 'Practitioner',
  npi: 'NPI & Tax ID',
  completedSteps: 'Progress',
  profileStatus: 'Profile Status',
  psvStatus: 'PSV Status',
  syncStatus: 'Salesforce Sync',
};

const SORT_FIELD_MAP: Record<string, string> = {
  fullName: 'displayname',
  npi: 'npinumber',
  completedSteps: 'completionpercentage',
  profileStatus: 'profilestatus',
  psvStatus: 'psvstatus',
  syncStatus: 'syncstatus',
};

const PROFILE_STATUS_FILTER_OPTIONS = [
  { value: '', label: 'Profile Status: All' },
  { value: PROFILE_STATUS.DRAFT, label: 'Draft' },
  { value: PROFILE_STATUS.IN_REVIEW, label: 'In Review' },
  { value: PROFILE_STATUS.COMPLETED, label: 'Completed' },
  { value: PROFILE_STATUS.PUBLISHED, label: 'Published' },
  { value: PROFILE_STATUS.AMENDMENT_DRAFT, label: 'Amendment Draft' },
] as const;

const PSV_STATUS_FILTER_OPTIONS = [
  { value: '', label: 'PSV Status: All' },
  { value: PSV_STATUS.NOT_STARTED, label: 'Not Started' },
  { value: PSV_STATUS.IN_PROGRESS, label: 'In-Progress' },
  { value: PSV_STATUS.COMPLETE, label: 'Complete' },
  { value: PSV_STATUS.EXPIRED_LICENSURE, label: 'Expired Licensure/Cert' },
  { value: PSV_STATUS.EXPIRED, label: 'Expired' },
] as const;

const EXPIRY_FILTER_OPTIONS = [
  { value: '', label: 'Document Expiry: All' },
  { value: EXPIRATION_RISK.WITHIN_30D, label: 'Expiring <30d' },
  { value: EXPIRATION_RISK.WITHIN_60D, label: 'Expiring <60d' },
  { value: EXPIRATION_RISK.WITHIN_90D, label: 'Expiring <90d' },
  { value: EXPIRATION_RISK.EXPIRED, label: 'Expired' },
] as const;

const SYNC_FILTER_OPTIONS = [
  { value: '', label: 'Salesforce Sync: All' },
  { value: SYNC_STATUS.NOT_SYNCED, label: 'Not Synced' },
  { value: SYNC_STATUS.SYNCED, label: 'Synced' },
  { value: SYNC_STATUS.FAILED, label: 'Sync Failed' },
  { value: SYNC_STATUS.EDIT_LOCKED, label: 'Edit Locked' },
] as const;

function mapSummaryDtoToRow(
  dto: BackendPractitionerSummaryDto,
): PractitionerDirectoryRow {
  const pct = Math.min(100, Math.max(0, dto.completionPercentage));
  const completedSteps = Math.max(1, Math.min(6, Math.round((pct / 100) * 6) || 1));
  const syncStatus = normalizeSyncStatusLabel(dto.syncStatus);
  return {
    id: dto.id,
    fullName: dto.displayName || 'Untitled Practitioner Draft',
    npi: dto.npiNumber || 'Pending',
    taxIdLast4: dto.taxIdLast4 || '0000',
    completionPercentage: pct,
    completedSteps,
    totalSteps: 6,
    profileStatus: normalizeProfileStatusLabel(dto.profileStatus),
    psvStatus: normalizePsvStatusLabel(dto.psvStatus),
    syncStatus,
    editLocked: syncStatus === SYNC_STATUS.EDIT_LOCKED,
    salesforceProfileId: dto.salesforceProfileId,
    lastSyncedLabel: dto.lastSyncedAtUtc
      ? `Synced • ${formatRelativeTimeFromUtc(dto.lastSyncedAtUtc)}`
      : undefined,
    nearestDocumentExpiryUtc: dto.nearestDocumentExpiryUtc,
  };
}

export function PractitionerDirectoryPage() {
  const navigate = useNavigate();
  const { user, hasPermission, hasAnyPermission } = useAuth();

  const [rowsData, setRowsData] = useState<PractitionerDirectoryRow[]>([]);
  const [totalCount, setTotalCount] = useState<number>(0);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [isCreating, setIsCreating] = useState<boolean>(false);
  const [errorBanner, setErrorBanner] = useState<string>('');

  const [searchQuery, setSearchQuery] = useState<string>('');
  const [debouncedSearch, setDebouncedSearch] = useState<string>('');
  const [showFiltersRow, setShowFiltersRow] = useState<boolean>(true);
  const [profileStatusFilter, setProfileStatusFilter] = useState<string>('');
  const [psvStatusFilter, setPsvStatusFilter] = useState<string>('');
  const [expiryRiskFilter, setExpiryRiskFilter] = useState<string>('');
  const [syncStatusFilter, setSyncStatusFilter] = useState<string>('');

  const [sorting, setSorting] = useState<SortingState>([
    { id: 'fullName', desc: false },
  ]);
  const [pagination, setPagination] = useState<PaginationState>({
    pageIndex: 0,
    pageSize: 10,
  });
  const [columnVisibility, setColumnVisibility] =
    useState<ColumnVisibilityState>({});
  const [rowSelection, setRowSelection] = useState<RowSelectionState>({});

  const [isColumnsPopoverOpen, setIsColumnsPopoverOpen] = useState<boolean>(false);
  const [isExportPopoverOpen, setIsExportPopoverOpen] = useState<boolean>(false);
  const [isPullModalOpen, setIsPullModalOpen] = useState<boolean>(false);
  const [deleteTarget, setDeleteTarget] =
    useState<PractitionerDirectoryRow | null>(null);
  const [overflowMenu, setOverflowMenu] = useState<OverflowMenuState | null>(
    null,
  );
  const { showToast } = useToast();

  const columnsMenuRef = useRef<HTMLDivElement>(null);
  const exportMenuRef = useRef<HTMLDivElement>(null);

  const canCreate = hasPermission(PERMISSION_KEY.PRACTITIONER_CREATE);
  const canEdit = hasAnyPermission([
    PERMISSION_KEY.PRACTITIONER_EDIT_CVO,
    PERMISSION_KEY.PRACTITIONER_EDIT_PSV,
  ]);
  const canDelete = hasPermission(PERMISSION_KEY.PRACTITIONER_DELETE);
  const canPullSalesforce = hasPermission(PERMISSION_KEY.SALESFORCE_PULL);
  const canPushSalesforce = hasPermission(PERMISSION_KEY.SALESFORCE_PUSH);
  const canViewAudit = hasPermission(PERMISSION_KEY.AUDIT_VIEW);

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setDebouncedSearch(searchQuery);
    }, 250);
    return () => window.clearTimeout(timer);
  }, [searchQuery]);

  const fetchPractitioners = useCallback(async () => {
    setIsLoading(true);
    setErrorBanner('');
    try {
      const primarySort = sorting[0];
      const sortBy = primarySort
        ? (SORT_FIELD_MAP[primarySort.id] ?? 'displayname')
        : 'displayname';
      const sortDir: 'asc' | 'desc' = primarySort?.desc ? 'desc' : 'asc';

      const response = await credentialingApi.listPractitioners({
        search: debouncedSearch,
        profileStatus: profileStatusFilter,
        psvStatus: psvStatusFilter,
        expiryWindowDays: expiryRiskFilter,
        syncStatus: syncStatusFilter,
        sortBy,
        sortDir,
        page: pagination.pageIndex + 1,
        pageSize: pagination.pageSize,
      });

      setRowsData(response.items.map(mapSummaryDtoToRow));
      setTotalCount(response.totalCount);
    } catch (error) {
      setErrorBanner(
        extractApiErrorMessage(error, 'Unable to load practitioners.'),
      );
    } finally {
      setIsLoading(false);
    }
  }, [
    debouncedSearch,
    profileStatusFilter,
    psvStatusFilter,
    expiryRiskFilter,
    syncStatusFilter,
    sorting,
    pagination.pageIndex,
    pagination.pageSize,
  ]);

  useEffect(() => {
    void fetchPractitioners();
  }, [fetchPractitioners]);

  const activeFilterPills: ActiveFilterPill[] = [];
  if (searchQuery.trim()) {
    activeFilterPills.push({
      key: 'search',
      label: `Search: "${searchQuery.trim()}"`,
      onClear: () => setSearchQuery(''),
    });
  }
  if (profileStatusFilter) {
    activeFilterPills.push({
      key: 'profileStatus',
      label: `Profile: ${profileStatusFilter}`,
      onClear: () => setProfileStatusFilter(''),
    });
  }
  if (psvStatusFilter) {
    activeFilterPills.push({
      key: 'psvStatus',
      label: `PSV: ${psvStatusFilter}`,
      onClear: () => setPsvStatusFilter(''),
    });
  }
  if (expiryRiskFilter) {
    activeFilterPills.push({
      key: 'expiryRisk',
      label: `Doc Expiry: ${expiryRiskFilter}`,
      onClear: () => setExpiryRiskFilter(''),
    });
  }
  if (syncStatusFilter) {
    activeFilterPills.push({
      key: 'syncStatus',
      label: `Sync: ${syncStatusFilter}`,
      onClear: () => setSyncStatusFilter(''),
    });
  }

  function handleClearAllFilters() {
    setSearchQuery('');
    setDebouncedSearch('');
    setProfileStatusFilter('');
    setPsvStatusFilter('');
    setExpiryRiskFilter('');
    setSyncStatusFilter('');
    setPagination((previous) => ({ ...previous, pageIndex: 0 }));
  }

  const handlePushToSalesforce = useCallback(
    async (record: PractitionerDirectoryRow) => {
      if (!canPushSalesforce) {
        return;
      }
      try {
        const result = await credentialingApi.pushToSalesforce(
          'Practitioner',
          record.id,
        );
        if (isSalesforcePushFailure(result)) {
          const formattedError = formatSalesforcePushError(result);
          showToast(
            `Salesforce sync failed: ${formattedError}`,
            TOAST_VARIANT.ERROR,
          );
        } else {
          showToast(formatSalesforcePushSuccess(record.fullName, result), {
            variant: TOAST_VARIANT.SUCCESS,
            durationMs: 6000,
          });
        }
        await fetchPractitioners();
      } catch (error) {
        showToast(
          extractApiErrorMessage(error, `Salesforce sync failed for ${record.fullName}.`),
          TOAST_VARIANT.ERROR,
        );
      }
    },
    [canPushSalesforce, fetchPractitioners, showToast],
  );

  async function handlePullFromSalesforce(salesforceId: string) {
    try {
      const response = await credentialingApi.pullFromSalesforce(
        'Practitioner',
        salesforceId,
      );
      showToast(
        `Imported ${response.providerName ?? response.salesforceProfileId} from Salesforce.`,
        TOAST_VARIANT.SUCCESS,
      );
      await fetchPractitioners();
    } catch (error) {
      setErrorBanner(
        extractApiErrorMessage(
          error,
          'Could not import profile from Salesforce.',
        ),
      );
    }
  }

  async function handleCreateNewPractitioner() {
    if (isCreating) return;
    setIsCreating(true);
    setErrorBanner('');
    try {
      const initialForm = createEmptyPractitionerDraft();
      initialForm.psvOwner = user?.fullName ?? '';
      const created = await credentialingApi.createPractitioner(
        mapFormValuesToBackendPractitionerDoc(initialForm),
      );
      navigate(`/practitioners/${created.data.id}/edit`);
    } catch (error) {
      setErrorBanner(
        extractApiErrorMessage(error, 'Failed to create practitioner draft.'),
      );
      setIsCreating(false);
    }
  }

  async function handleConfirmDelete(deletionReason: string) {
    if (!deleteTarget) {
      return;
    }
    const targetName = deleteTarget.fullName;
    try {
      await credentialingApi.deletePractitioner(deleteTarget.id, deletionReason);
      setDeleteTarget(null);
      showToast(`Removed ${targetName}.`, TOAST_VARIANT.SUCCESS);
      await fetchPractitioners();
    } catch (error) {
      setErrorBanner(
        extractApiErrorMessage(error, `Unable to delete ${targetName}.`),
      );
      setDeleteTarget(null);
    }
  }

  const selectedRows = useMemo(
    () => rowsData.filter((row) => Boolean(rowSelection[row.id])),
    [rowsData, rowSelection],
  );

  function exportPractitionerCsv(records: readonly PractitionerDirectoryRow[], isSelectedOnly = false) {
    if (isSelectedOnly && records.length === 0) {
      showToast('Select one or more practitioner rows to export selected records.', TOAST_VARIANT.WARNING);
      setIsExportPopoverOpen(false);
      return;
    }
    exportRecordsAsCsv('medisync-practitioners.csv', records, [
      { key: 'fullName', header: 'Practitioner Name' },
      { key: 'npi', header: 'NPI' },
      { key: 'taxIdLast4', header: 'Tax ID Last 4' },
      { key: 'completionPercentage', header: 'Completion %' },
      { key: 'profileStatus', header: 'Profile Status' },
      { key: 'psvStatus', header: 'PSV Status' },
      { key: 'syncStatus', header: 'Salesforce Sync' },
      { key: 'salesforceProfileId', header: 'Salesforce Profile ID' },
    ]);
    setIsExportPopoverOpen(false);
    showToast(
      `Exported ${records.length} ${selectedRows.length > 0 ? 'selected ' : ''}practitioner record(s) to CSV.`,
      TOAST_VARIANT.SUCCESS,
    );
  }

  function exportPractitionerJson(records: readonly PractitionerDirectoryRow[], isSelectedOnly = false) {
    if (isSelectedOnly && records.length === 0) {
      showToast('Select one or more practitioner rows to export selected records.', TOAST_VARIANT.WARNING);
      setIsExportPopoverOpen(false);
      return;
    }
    exportRecordsAsJson('medisync-practitioners.json', records);
    setIsExportPopoverOpen(false);
    showToast(
      `Exported ${records.length} ${selectedRows.length > 0 ? 'selected ' : ''}practitioner record(s) to JSON.`,
      TOAST_VARIANT.SUCCESS,
    );
  }

  function handleExportCsv() {
    exportPractitionerCsv(selectedRows.length > 0 ? selectedRows : rowsData);
  }

  function handleExportJson() {
    exportPractitionerJson(selectedRows.length > 0 ? selectedRows : rowsData);
  }

  const columns = useMemo(
    () =>
      columnHelper.columns([
        columnHelper.display({
          id: 'select',
          enableHiding: false,
          header: ({ table }) => (
            <CustomCheckbox
              aria-label="Select all practitioners"
              checked={table.getIsAllRowsSelected()}
              indeterminate={
                table.getIsSomeRowsSelected() && !table.getIsAllRowsSelected()
              }
              onChange={table.getToggleAllRowsSelectedHandler()}
            />
          ),
          cell: ({ row }) => (
            <CustomCheckbox
              aria-label={`Select ${row.original.fullName}`}
              checked={row.getIsSelected()}
              onChange={row.getToggleSelectedHandler()}
            />
          ),
        }),
        columnHelper.accessor('fullName', {
          header: 'Practitioner',
          cell: ({ row }) => {
            const record = row.original;
            return (
              <div className="flex flex-col">
                <div className="flex items-center gap-xs">
                  <span className="font-label text-label-lg text-on-surface">
                    {record.fullName}
                  </span>
                  {record.editLocked && (
                    <span
                      title="MDHHS Edit-Locked: Pending Provider Edits"
                      className="size-2 rounded-full bg-warning shrink-0"
                    />
                  )}
                </div>
              </div>
            );
          },
        }),
        columnHelper.accessor('npi', {
          header: 'NPI & Tax ID',
          cell: ({ row }) => {
            const record = row.original;
            return (
              <div className="flex flex-col gap-xs tabular-nums">
                <span className="mono-id text-label-sm text-on-surface">
                  NPI: {record.npi}
                </span>
                <span className="mono-id text-label-sm text-on-surface-muted">
                  •••-••-{record.taxIdLast4}
                </span>
              </div>
            );
          },
        }),
        columnHelper.accessor('completedSteps', {
          header: 'Progress',
          cell: ({ row }) => {
            const record = row.original;
            const percentage = record.completionPercentage;
            const barColor =
              record.syncStatus === SYNC_STATUS.FAILED
                ? 'bg-error'
                : percentage === 100
                  ? 'bg-success'
                  : 'bg-primary';
            return (
              <div className="flex flex-col gap-xs w-23">
                <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
                  {record.completedSteps}/{record.totalSteps} • {percentage}%
                </span>
                <div className="w-full h-2 rounded-full bg-surface-subtle overflow-hidden">
                  <div
                    className={`h-full rounded-full ${barColor}`}
                    style={{ width: `${percentage}%` }}
                  />
                </div>
              </div>
            );
          },
        }),
        columnHelper.accessor('profileStatus', {
          header: 'Profile Status',
          cell: ({ row }) => (
            <StatusBadge
              variant={PROFILE_STATUS_BADGE_MAP[row.original.profileStatus]}
              label={row.original.profileStatus}
            />
          ),
        }),
        columnHelper.accessor('psvStatus', {
          header: 'PSV Status',
          cell: ({ row }) => (
            <StatusBadge
              variant={PSV_STATUS_BADGE_MAP[row.original.psvStatus]}
              label={row.original.psvStatus}
            />
          ),
        }),
        columnHelper.accessor('syncStatus', {
          header: 'Salesforce Sync',
          cell: ({ row }) => {
            const record = row.original;
            const syncStatus: SyncStatus = record.syncStatus;

            if (syncStatus === SYNC_STATUS.SYNCED) {
              return (
                <div className="flex flex-col">
                  <span className="inline-flex items-center gap-xs text-on-success-subtle font-label text-label-md">
                    <CheckCircle2 className="size-3.5" aria-hidden="true" />
                    <span>{record.lastSyncedLabel ?? 'Synced'}</span>
                  </span>
                  {record.salesforceProfileId && (
                    <span className="mono-id text-label-sm text-on-surface-muted">
                      {record.salesforceProfileId}
                    </span>
                  )}
                </div>
              );
            }

            if (syncStatus === SYNC_STATUS.FAILED) {
              return (
                <button
                  type="button"
                  disabled={!canPushSalesforce || record.profileStatus !== PROFILE_STATUS.COMPLETED || record.psvStatus !== PSV_STATUS.COMPLETE}
                  title="Complete all required CVO & PSV details and mark profile Completed before pushing to Salesforce"
                  onClick={() => void handlePushToSalesforce(record)}
                  className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-error-subtle text-on-error-subtle font-label text-label-md hover:opacity-90 disabled:opacity-60"
                >
                  <span>Failed — Retry</span>
                </button>
              );
            }

            if (syncStatus === SYNC_STATUS.EDIT_LOCKED) {
              return (
                <StatusBadge
                  variant={BADGE_VARIANT.NEUTRAL}
                  label="Edit Locked"
                  icon={<Lock className="size-3.5" aria-hidden="true" />}
                />
              );
            }

            if (
              record.profileStatus === PROFILE_STATUS.COMPLETED &&
              record.psvStatus === PSV_STATUS.COMPLETE &&
              canPushSalesforce
            ) {
              return (
                <button
                  type="button"
                  onClick={() => void handlePushToSalesforce(record)}
                  className="h-8 px-sm rounded-md bg-primary-subtle hover:bg-primary hover:text-on-primary text-on-primary-subtle font-label text-label-md transition-colors duration-150"
                >
                  Ready to Push
                </button>
              );
            }

            return (
              <span className="font-body text-body-sm text-on-surface-muted">
                Not Synced
              </span>
            );
          },
        }),
        columnHelper.display({
          id: 'actions',
          enableHiding: false,
          header: () => <span className="block text-right">Actions</span>,
          cell: ({ row }) => {
            const record = row.original;

            return (
              <div className="flex items-center justify-end gap-xs">
                <Button
                  variant={BUTTON_VARIANT.SECONDARY}
                  size={BUTTON_SIZE.SM}
                  disabled={!canEdit}
                  onClick={() => navigate(`/practitioners/${record.id}/edit`)}
                >
                <Edit3 className="size-4 text-on-surface-muted" aria-hidden="true" />
                </Button>

                <button
                  type="button"
                  aria-label={`More actions for ${record.fullName}`}
                  onClick={(event) => {
                    event.stopPropagation();
                    const buttonEl = event.currentTarget;
                    setOverflowMenu((prev) =>
                      prev?.record.id === record.id
                        ? null
                        : { record, anchorEl: buttonEl },
                    );
                  }}
                  className="size-8 rounded-md border border-border bg-surface-input hover:bg-surface-subtle text-on-surface flex items-center justify-center transition-colors duration-150"
                >
                  <MoreVertical className="size-4" aria-hidden="true" />
                </button>
              </div>
            );
          },
        }),
      ]),
    [canEdit, handlePushToSalesforce, canPushSalesforce, navigate],
  );

  const table = useTable({
    features: practitionerTableFeatures,
    columns,
    data: rowsData,
    getRowId: (recordItem) => recordItem.id,
    manualSorting: true,
    state: {
      sorting,
      columnVisibility,
      rowSelection,
    },
    onSortingChange: (updater) => {
      setSorting(updater);
      setPagination((prev) => ({ ...prev, pageIndex: 0 }));
    },
    onColumnVisibilityChange: setColumnVisibility,
    onRowSelectionChange: setRowSelection,
  });

  const currentPageIndex = pagination.pageIndex;
  const currentPageSize = pagination.pageSize;
  const totalPageCount = Math.max(1, Math.ceil(totalCount / currentPageSize));
  const paginatedRows = table.getRowModel().rows;

  return (
    <div className="flex flex-col gap-lg">
      {/* Page Header Row */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-md">
        <div className="flex flex-col gap-xs min-w-0">
          <div className="flex flex-wrap items-center gap-sm">
            <h1 className="font-headline text-headline-display text-on-surface">
              Practitioners
            </h1>
            <StatusBadge
              variant={BADGE_VARIANT.INFO}
              label={`${totalCount} records`}
              isTabular
            />
          </div>
          <p className="font-body text-body-md text-on-surface-muted">
            Individual Practitioner CVO profiles, Primary Source Verifications,
            and MDHHS Salesforce sync status.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-sm w-full sm:w-auto shrink-0">
          <Button
            variant={BUTTON_VARIANT.SECONDARY}
            disabled={!canPullSalesforce}
            leftIcon={
              <CloudDownload
                className="size-4.5 text-tertiary"
                aria-hidden="true"
              />
            }
            onClick={() => setIsPullModalOpen(true)}
          >
            Pull from Salesforce
          </Button>

          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            disabled={!canCreate || isCreating}
            leftIcon={
              isCreating ? (
                <Loader2 className="size-4 animate-spin" aria-hidden="true" />
              ) : undefined
            }
            onClick={() => void handleCreateNewPractitioner()}
          >
            {isCreating ? 'Creating...' : '+ Add Practitioner'}
          </Button>
        </div>
      </div>

      {errorBanner ? (
        <div
          role="alert"
          className="rounded-lg border border-error/40 bg-error-subtle px-md py-sm font-body text-body-sm text-on-error-subtle"
        >
          {errorBanner}
        </div>
      ) : null}

      {/* Advanced Search & Filter Toolbar */}
      <section
        aria-label="Search and filter practitioners"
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
              aria-label="Search practitioners"
              value={searchQuery}
              onChange={(event) => {
                setSearchQuery(event.target.value);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
              placeholder="Search Practitioner name, NPI #, Tax ID, or Salesforce Profile ID..."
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
                aria-expanded={isExportPopoverOpen}
                leftIcon={<Download className="size-4" aria-hidden="true" />}
                onClick={() => {
                  setIsColumnsPopoverOpen(false);
                  setIsExportPopoverOpen((previous) => !previous);
                }}
              >
                {selectedRows.length > 0 ? `Export (${selectedRows.length} selected)` : 'Export CSV/JSON'}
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
                  onClick={handleExportCsv}
                  className="px-md py-sm text-left text-body-sm text-on-surface hover:bg-surface-subtle"
                >
                  {selectedRows.length > 0
                    ? `Export Selected CSV (${selectedRows.length})`
                    : `Export Current Page CSV (${rowsData.length})`}
                </button>
                <button
                  type="button"
                  onClick={handleExportJson}
                  className="px-md py-sm text-left text-body-sm text-on-surface hover:bg-surface-subtle"
                >
                  {selectedRows.length > 0
                    ? `Export Selected JSON (${selectedRows.length})`
                    : `Export Current Page JSON (${rowsData.length})`}
                </button>
                {selectedRows.length === 0 && (
                  <>
                    <div className="my-xs border-t border-border-subtle" />
                    <button
                      type="button"
                      onClick={() => exportPractitionerCsv(selectedRows, true)}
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
              ariaLabel="Filter by Profile Status"
              searchable={false}
              options={PROFILE_STATUS_FILTER_OPTIONS}
              value={profileStatusFilter}
              onChange={(nextValue) => {
                setProfileStatusFilter(nextValue);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
            />

            <CustomSelect
              ariaLabel="Filter by PSV Status"
              searchable={false}
              options={PSV_STATUS_FILTER_OPTIONS}
              value={psvStatusFilter}
              onChange={(nextValue) => {
                setPsvStatusFilter(nextValue);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
            />

            <CustomSelect
              ariaLabel="Filter by Document Expiry"
              searchable={false}
              options={EXPIRY_FILTER_OPTIONS}
              value={expiryRiskFilter}
              onChange={(nextValue) => {
                setExpiryRiskFilter(nextValue);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
            />

            <CustomSelect
              ariaLabel="Filter by Salesforce Sync"
              searchable={false}
              options={SYNC_FILTER_OPTIONS}
              value={syncStatusFilter}
              onChange={(nextValue) => {
                setSyncStatusFilter(nextValue);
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
            <StatusBadge variant={BADGE_VARIANT.PSV} label="MDHHS Window: 180-Day Active" />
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
              Showing {rowsData.length} of {totalCount} matching profiles
            </span>
          </div>
        </div>
      </section>

      {/* Enterprise DataTable Card */}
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
                            className="inline-flex items-center gap-xs hover:text-on-surface transition-colors uppercase"
                          >
                            <table.FlexRender header={header} />
                            {sortDirection === 'asc' ? (
                              <ArrowUp className="size-3.5" aria-hidden="true" />
                            ) : sortDirection === 'desc' ? (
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
              {isLoading ? (
                <tr>
                  <td
                    colSpan={table.getVisibleLeafColumns().length}
                    className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted"
                  >
                    Loading practitioners...
                  </td>
                </tr>
              ) : paginatedRows.length === 0 ? (
                <tr>
                  <td
                    colSpan={table.getVisibleLeafColumns().length}
                    className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted"
                  >
                    No practitioners match your active search or filters.
                  </td>
                </tr>
              ) : (
                paginatedRows.map((row) => (
                  <tr
                    key={row.id}
                    className="h-14 hover:bg-surface-subtle/60 table-row-interactive"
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
          pageIndex={currentPageIndex}
          pageSize={currentPageSize}
          totalFilteredCount={totalCount}
          pageCount={totalPageCount}
          onPageIndexChange={(nextPageIndex) =>
            setPagination((prev) => ({ ...prev, pageIndex: nextPageIndex }))
          }
          onPageSizeChange={(nextPageSize) =>
            setPagination({ pageIndex: 0, pageSize: nextPageSize })
          }
        />
      </section>

      {/* 3-Dot Row Overflow Menu */}
      <AnchoredPortalMenu
        isOpen={overflowMenu !== null}
        onClose={() => setOverflowMenu(null)}
        anchorEl={overflowMenu?.anchorEl ?? null}
        minWidth={290}
        estimatedHeight={220}
        className="py-xs"
      >
        {overflowMenu && (
          <div role="menu">
            <button
              type="button"
              role="menuitem"
              disabled={!canEdit}
              onClick={() => {
                navigate(`/practitioners/${overflowMenu.record.id}/edit`);
                setOverflowMenu(null);
              }}
              className="w-full px-md py-sm text-left text-body-md text-on-surface hover:bg-surface-subtle flex items-center gap-sm disabled:opacity-50"
            >
              <Edit3 className="size-4 text-on-surface-muted" aria-hidden="true" />
              <span>Edit Practitioner Profile</span>
            </button>

            <button
              type="button"
              role="menuitem"
              disabled={!canEdit}
              onClick={() => {
                navigate(`/practitioners/${overflowMenu.record.id}/edit?step=5`);
                setOverflowMenu(null);
              }}
              className="w-full px-md py-sm text-left text-body-md text-on-surface hover:bg-surface-subtle flex items-center gap-sm disabled:opacity-50"
            >
              <FileCheck2 className="size-4 text-tertiary" aria-hidden="true" />
              <span>Open PSV Workbench</span>
            </button>

            {canViewAudit && (
              <button
                type="button"
                role="menuitem"
                onClick={() => {
                  navigate(ROUTE_PATH.AUDIT);
                  setOverflowMenu(null);
                }}
                className="w-full px-md py-sm text-left text-body-md text-on-surface hover:bg-surface-subtle flex items-center gap-sm"
              >
                <History
                  className="size-4 text-on-surface-muted"
                  aria-hidden="true"
                />
                <span>View Activity Audit History</span>
              </button>
            )}

            {canDelete && (
              <>
                <div className="my-xs border-t border-border-subtle" />
                <button
                  type="button"
                  role="menuitem"
                  title="RBAC Permission: practitioner:delete"
                  onClick={() => {
                    setDeleteTarget(overflowMenu.record);
                    setOverflowMenu(null);
                  }}
                  className="w-full px-md py-sm text-left text-body-md text-error hover:bg-error-subtle flex items-center justify-between gap-sm"
                >
                  <span className="flex items-center gap-sm">
                    <Trash2 className="size-4" aria-hidden="true" />
                    <span>Delete Practitioner</span>
                  </span>
                  <span className="mono-id text-label-sm px-xs py-0.5 rounded-sm bg-error-subtle text-on-error-subtle">
                    Admin Only
                  </span>
                </button>
              </>
            )}
          </div>
        )}
      </AnchoredPortalMenu>

      <PullFromSalesforceModal
        isOpen={isPullModalOpen}
        entityType={ENTITY_TYPE.PRACTITIONER}
        onClose={() => setIsPullModalOpen(false)}
        onPullSubmit={(salesforceId) => void handlePullFromSalesforce(salesforceId)}
      />

      <ConfirmDeleteModal
        isOpen={deleteTarget !== null}
        onClose={() => setDeleteTarget(null)}
        onConfirm={(reason) => void handleConfirmDelete(reason)}
        entityLabel={deleteTarget?.fullName ?? ''}
        entityIdentifier={
          deleteTarget ? `NPI ${deleteTarget.npi}` : undefined
        }
        title="Delete Practitioner Profile"
        confirmButtonLabel="Delete Practitioner"
      />
    </div>
  );
}
