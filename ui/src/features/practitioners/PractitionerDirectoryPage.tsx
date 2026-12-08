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
  ArrowDown,
  ArrowUp,
  ArrowUpDown,
  CheckCircle2,
  CloudDownload,
  CloudUpload,
  Columns3,
  Download,
  Edit3,
  Eye,
  EyeOff,
  FileCheck2,
  History,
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
  Button,
  ConfirmDeleteModal,
  StatusBadge,
} from '../../components/ui';
import {
  EXPIRATION_RISK,
  type ExpirationRisk,
  type PractitionerProfileRecord,
} from '../../data/mockProfiles';
import {
  profileStoreActions,
  useProfileStore,
} from '../../services/profileStore';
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

const practitionerTableFeatures = tableFeatures({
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
  typeof practitionerTableFeatures,
  PractitionerProfileRecord
>();

interface ActiveFilterPill {
  key: string;
  label: string;
  onClear: () => void;
}

interface OverflowMenuState {
  record: PractitionerProfileRecord;
  topPx: number;
  leftPx: number;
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

const SPECIALTY_FILTER_OPTIONS: readonly string[] = [
  'Social Worker',
  'Adult Psych',
  'Child Psych',
  'Clinical Psych',
  'SUD Detox',
  'Co-occurring',
];

const COLUMN_LABEL_MAP: Record<string, string> = {
  fullName: 'Practitioner',
  npi: 'NPI & Tax ID',
  specialty: 'Specialty & LARA',
  completedSteps: 'Progress',
  profileStatus: 'Profile Status',
  psvStatus: 'PSV Status',
  syncStatus: 'Salesforce Sync',
};

export function PractitionerDirectoryPage() {
  const navigate = useNavigate();
  const { user, hasPermission, hasAnyPermission } = useAuth();
  const { practitioners } = useProfileStore();

  const [searchQuery, setSearchQuery] = useState<string>('');
  const [showFiltersRow, setShowFiltersRow] = useState<boolean>(true);
  const [profileStatusFilter, setProfileStatusFilter] = useState<string>('');
  const [psvStatusFilter, setPsvStatusFilter] = useState<string>('');
  const [specialtyFilter, setSpecialtyFilter] = useState<string>('');
  const [expiryRiskFilter, setExpiryRiskFilter] = useState<string>('');
  const [syncStatusFilter, setSyncStatusFilter] = useState<string>('');

  const [revealedTaxIds, setRevealedTaxIds] = useState<Record<string, boolean>>({});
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
    useState<PractitionerProfileRecord | null>(null);
  const [overflowMenu, setOverflowMenu] = useState<OverflowMenuState | null>(
    null,
  );
  const [toastMessage, setToastMessage] = useState<string>('');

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
    function handleDocumentClick(event: MouseEvent) {
      setOverflowMenu(null);
      if (
        columnsMenuRef.current &&
        event.target instanceof Node &&
        !columnsMenuRef.current.contains(event.target)
      ) {
        setIsColumnsPopoverOpen(false);
      }
      if (
        exportMenuRef.current &&
        event.target instanceof Node &&
        !exportMenuRef.current.contains(event.target)
      ) {
        setIsExportPopoverOpen(false);
      }
    }

    document.addEventListener('click', handleDocumentClick);
    return () => {
      document.removeEventListener('click', handleDocumentClick);
    };
  }, []);

  useEffect(() => {
    if (!toastMessage) {
      return;
    }
    const timerId = window.setTimeout(() => {
      setToastMessage('');
    }, 3500);
    return () => {
      window.clearTimeout(timerId);
    };
  }, [toastMessage]);

  const filteredPractitioners = useMemo(() => {
    const normalizedSearch = searchQuery.trim().toLowerCase();

    return practitioners.filter((recordItem) => {
      if (normalizedSearch) {
        const searchableFields = [
          recordItem.fullName,
          recordItem.email,
          recordItem.npi,
          recordItem.taxIdClear,
          recordItem.taxIdMasked,
          recordItem.laraLicenseNumber,
          recordItem.salesforceProfileId ?? '',
          recordItem.specialty,
        ];
        const matchesSearch = searchableFields.some((fieldText) =>
          fieldText.toLowerCase().includes(normalizedSearch),
        );
        if (!matchesSearch) {
          return false;
        }
      }

      if (
        profileStatusFilter &&
        recordItem.profileStatus !== profileStatusFilter
      ) {
        return false;
      }

      if (psvStatusFilter && recordItem.psvStatus !== psvStatusFilter) {
        return false;
      }

      if (specialtyFilter && recordItem.specialty !== specialtyFilter) {
        return false;
      }

      if (expiryRiskFilter) {
        const riskValue: ExpirationRisk = recordItem.expirationRisk;
        if (expiryRiskFilter === EXPIRATION_RISK.WITHIN_30D) {
          if (riskValue !== EXPIRATION_RISK.WITHIN_30D) {
            return false;
          }
        } else if (expiryRiskFilter === EXPIRATION_RISK.WITHIN_60D) {
          if (
            riskValue !== EXPIRATION_RISK.WITHIN_30D &&
            riskValue !== EXPIRATION_RISK.WITHIN_60D
          ) {
            return false;
          }
        } else if (expiryRiskFilter === EXPIRATION_RISK.WITHIN_90D) {
          if (
            riskValue !== EXPIRATION_RISK.WITHIN_30D &&
            riskValue !== EXPIRATION_RISK.WITHIN_60D &&
            riskValue !== EXPIRATION_RISK.WITHIN_90D
          ) {
            return false;
          }
        } else if (riskValue !== expiryRiskFilter) {
          return false;
        }
      }

      if (syncStatusFilter && recordItem.syncStatus !== syncStatusFilter) {
        return false;
      }

      return true;
    });
  }, [
    practitioners,
    searchQuery,
    profileStatusFilter,
    psvStatusFilter,
    specialtyFilter,
    expiryRiskFilter,
    syncStatusFilter,
  ]);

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
  if (specialtyFilter) {
    activeFilterPills.push({
      key: 'specialty',
      label: `Specialty: ${specialtyFilter}`,
      onClear: () => setSpecialtyFilter(''),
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
    setProfileStatusFilter('');
    setPsvStatusFilter('');
    setSpecialtyFilter('');
    setExpiryRiskFilter('');
    setSyncStatusFilter('');
    setPagination((previous) => ({ ...previous, pageIndex: 0 }));
  }

  function toggleRevealTaxId(practitionerId: string) {
    setRevealedTaxIds((previousMap) => ({
      ...previousMap,
      [practitionerId]: !previousMap[practitionerId],
    }));
  }

  const handlePushToSalesforce = useCallback(
    (record: PractitionerProfileRecord) => {
      if (!canPushSalesforce) {
        return;
      }
      profileStoreActions.pushPractitionerToSalesforce(
        record.id,
        user?.fullName ?? 'Aswin Admin',
        user?.role ?? 'Super Admin',
      );
      setToastMessage(`Pushed ${record.fullName} to MDHHS Salesforce.`);
    },
    [canPushSalesforce, user?.fullName, user?.role],
  );

  function handlePullFromSalesforce(salesforceId: string) {
    const result = profileStoreActions.pullFromSalesforceById(
      salesforceId,
      ENTITY_TYPE.PRACTITIONER,
      user?.fullName ?? 'Aswin Admin',
      user?.role ?? 'Super Admin',
    );
    setToastMessage(
      result.alreadyExisted
        ? `Refreshed ${result.displayName} from Salesforce.`
        : `Imported ${result.displayName} from Salesforce.`,
    );
  }

  function handleConfirmDelete(deletionReason: string) {
    if (!deleteTarget) {
      return;
    }
    profileStoreActions.deletePractitioner(
      deleteTarget.id,
      deletionReason,
      user?.fullName ?? 'Aswin Admin',
      user?.role ?? 'Super Admin',
    );
    setToastMessage(`Deleted ${deleteTarget.fullName} (logged to Activity Audit).`);
    setDeleteTarget(null);
  }

  function handleExportCsv() {
    exportRecordsAsCsv('medisync-practitioners.csv', filteredPractitioners, [
      { key: 'fullName', header: 'Practitioner Name' },
      { key: 'email', header: 'Email' },
      { key: 'npi', header: 'NPI' },
      { key: 'specialty', header: 'Specialty' },
      { key: 'credentialTitle', header: 'Credential' },
      { key: 'laraLicenseNumber', header: 'LARA License' },
      { key: 'laraExpirationDate', header: 'LARA Expiration' },
      { key: 'profileStatus', header: 'Profile Status' },
      { key: 'psvStatus', header: 'PSV Status' },
      { key: 'syncStatus', header: 'Salesforce Sync' },
      { key: 'salesforceProfileId', header: 'Salesforce Profile ID' },
    ]);
    setIsExportPopoverOpen(false);
    setToastMessage(
      `Exported ${filteredPractitioners.length} practitioner records to CSV.`,
    );
  }

  function handleExportJson() {
    exportRecordsAsJson('medisync-practitioners.json', filteredPractitioners);
    setIsExportPopoverOpen(false);
    setToastMessage(
      `Exported ${filteredPractitioners.length} practitioner records to JSON.`,
    );
  }

  const columns = useMemo(
    () =>
      columnHelper.columns([
      columnHelper.display({
        id: 'select',
        enableHiding: false,
        header: ({ table }) => (
          <input
            type="checkbox"
            aria-label="Select all practitioners"
            checked={table.getIsAllRowsSelected()}
            onChange={table.getToggleAllRowsSelectedHandler()}
            className="w-[16px] h-[16px] rounded-sm border-border text-primary focus:ring-primary"
          />
        ),
        cell: ({ row }) => (
          <input
            type="checkbox"
            aria-label={`Select ${row.original.fullName}`}
            checked={row.getIsSelected()}
            onChange={row.getToggleSelectedHandler()}
            className="w-[16px] h-[16px] rounded-sm border-border text-primary focus:ring-primary"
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
                    className="w-[8px] h-[8px] rounded-full bg-warning shrink-0"
                  />
                )}
              </div>
              <span className="font-body text-body-sm text-on-surface-muted">
                {record.email}
              </span>
            </div>
          );
        },
      }),
      columnHelper.accessor('npi', {
        header: 'NPI & Tax ID',
        cell: ({ row }) => {
          const record = row.original;
          const isRevealed = Boolean(revealedTaxIds[record.id]);
          return (
            <div className="flex flex-col gap-xs tabular-nums">
              <span className="mono-id text-label-sm text-on-surface">
                NPI: {record.npi}
              </span>
              <div className="flex items-center gap-xs">
                <span className="mono-id text-label-sm text-on-surface-muted">
                  {isRevealed ? record.taxIdClear : record.taxIdMasked}
                </span>
                <button
                  type="button"
                  onClick={() => toggleRevealTaxId(record.id)}
                  aria-label={
                    isRevealed
                      ? `Hide Tax ID for ${record.fullName}`
                      : `Reveal Tax ID for ${record.fullName}`
                  }
                  className="text-on-surface-muted hover:text-on-surface flex items-center"
                >
                  {isRevealed ? (
                    <EyeOff className="h-3.5 w-3.5" aria-hidden="true" />
                  ) : (
                    <Eye className="h-3.5 w-3.5" aria-hidden="true" />
                  )}
                </button>
              </div>
            </div>
          );
        },
      }),
      columnHelper.accessor('specialty', {
        header: 'Specialty & LARA',
        cell: ({ row }) => {
          const record = row.original;
          return (
            <div className="flex flex-col tabular-nums">
              <span className="font-body text-body-md text-on-surface">
                {record.specialty} • {record.credentialTitle}
              </span>
              {record.expirationRisk === EXPIRATION_RISK.WITHIN_30D ? (
                <StatusBadge
                  variant={BADGE_VARIANT.ERROR}
                  label="Expiring <30d"
                  className="mt-xs"
                />
              ) : record.expirationRisk === EXPIRATION_RISK.EXPIRED ? (
                <StatusBadge
                  variant={BADGE_VARIANT.ERROR}
                  label={`Expired ${record.laraExpirationDate}`}
                  className="mt-xs"
                />
              ) : (
                <span className="font-body text-body-sm text-on-surface-muted">
                  LARA Exp. {record.laraExpirationDate}
                </span>
              )}
            </div>
          );
        },
      }),
      columnHelper.accessor('completedSteps', {
        header: 'Progress',
        cell: ({ row }) => {
          const record = row.original;
          const percentage = Math.round(
            (record.completedSteps / record.totalSteps) * 100,
          );
          const barColor =
            record.syncStatus === SYNC_STATUS.FAILED
              ? 'bg-error'
              : record.completedSteps === record.totalSteps
                ? 'bg-success'
                : 'bg-primary';
          return (
            <div className="flex flex-col gap-xs w-[92px]">
              <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
                {record.completedSteps}/{record.totalSteps}
                {record.profileStatus === PROFILE_STATUS.DRAFT ? ' Draft' : ''}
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
        cell: ({ row }) => {
          const record = row.original;
          if (record.psvWindowDaysLeft !== undefined) {
            return (
              <StatusBadge
                variant={BADGE_VARIANT.DRAFT}
                label={`180d Window: ${record.psvWindowDaysLeft}d left`}
                isTabular
              />
            );
          }
          return (
            <StatusBadge
              variant={PSV_STATUS_BADGE_MAP[record.psvStatus]}
              label={record.psvStatus}
            />
          );
        },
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
                  <CheckCircle2 className="h-3.5 w-3.5" aria-hidden="true" />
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
                disabled={!canPushSalesforce}
                onClick={() => handlePushToSalesforce(record)}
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
                icon={<Lock className="h-3.5 w-3.5" aria-hidden="true" />}
              />
            );
          }

          if (
            record.completedSteps === record.totalSteps &&
            record.psvStatus === PSV_STATUS.COMPLETE &&
            canPushSalesforce
          ) {
            return (
              <button
                type="button"
                onClick={() => handlePushToSalesforce(record)}
                className="h-[32px] px-sm rounded-md bg-primary-subtle hover:bg-primary hover:text-on-primary text-on-primary-subtle font-label text-label-md transition-colors duration-150"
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
          const isPushEligible =
            canPushSalesforce &&
            !record.editLocked &&
            record.completedSteps === record.totalSteps &&
            record.syncStatus !== SYNC_STATUS.SYNCED;

          return (
            <div className="flex items-center justify-end gap-xs">
              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                size={BUTTON_SIZE.SM}
                disabled={!canEdit}
                onClick={() => navigate(`/practitioners/${record.id}/edit`)}
              >
                Edit
              </Button>

              <button
                type="button"
                disabled={!isPushEligible}
                onClick={() => handlePushToSalesforce(record)}
                aria-label={`Send ${record.fullName} to Salesforce`}
                title={
                  isPushEligible
                    ? 'Push to Salesforce'
                    : record.syncStatus === SYNC_STATUS.SYNCED
                      ? 'Already synced'
                      : record.editLocked
                        ? 'Edit locked during provider amendment'
                        : !canPushSalesforce
                          ? 'Requires salesforce:push permission'
                          : 'Complete all 6 steps first'
                }
                className={
                  isPushEligible
                    ? 'w-[32px] h-[32px] rounded-md border border-primary bg-primary-subtle text-on-primary-subtle hover:bg-primary hover:text-on-primary flex items-center justify-center transition-colors duration-150'
                    : 'w-[32px] h-[32px] rounded-md border border-border-subtle bg-surface-subtle text-on-surface-muted flex items-center justify-center cursor-not-allowed'
                }
              >
                <CloudUpload className="h-4 w-4" aria-hidden="true" />
              </button>

              <button
                type="button"
                aria-label={`More actions for ${record.fullName}`}
                onClick={(event) => {
                  event.stopPropagation();
                  const rect = event.currentTarget.getBoundingClientRect();
                  setOverflowMenu({
                    record,
                    topPx: rect.bottom + 4,
                    leftPx: Math.max(16, rect.right - 290),
                  });
                }}
                className="w-[32px] h-[32px] rounded-md border border-border bg-surface hover:bg-surface-subtle text-on-surface flex items-center justify-center transition-colors duration-150"
              >
                <MoreVertical className="h-4 w-4" aria-hidden="true" />
              </button>
            </div>
          );
        },
      }),
    ]),
    [canEdit, canPushSalesforce, handlePushToSalesforce, navigate, revealedTaxIds],
  );

  const table = useTable({
    features: practitionerTableFeatures,
    columns,
    data: filteredPractitioners,
    getRowId: (recordItem) => recordItem.id,
    state: {
      sorting,
      pagination,
      columnVisibility,
      rowSelection,
    },
    onSortingChange: setSorting,
    onPaginationChange: setPagination,
    onColumnVisibilityChange: setColumnVisibility,
    onRowSelectionChange: setRowSelection,
  });

  const currentPageIndex = table.state.pagination.pageIndex;
  const currentPageSize = table.state.pagination.pageSize;
  const totalPageCount = table.getPageCount();
  const paginatedRows = table.getRowModel().rows;

  return (
    <div className="flex flex-col gap-lg">
      {/* Page Header Row */}
      <div className="flex flex-wrap items-start justify-between gap-md">
        <div className="flex flex-col gap-xs">
          <div className="flex items-center gap-sm">
            <h1 className="font-headline text-headline-display text-on-surface">
              Practitioners
            </h1>
            <StatusBadge
              variant={BADGE_VARIANT.INFO}
              label={`${practitioners.length} records`}
              isTabular
            />
          </div>
          <p className="font-body text-body-md text-on-surface-muted">
            Individual Practitioner CVO profiles, Primary Source Verifications,
            and MDHHS Salesforce sync status.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-sm">
          <Button
            variant={BUTTON_VARIANT.SECONDARY}
            disabled={!canPullSalesforce}
            leftIcon={
              <CloudDownload
                className="h-[18px] w-[18px] text-tertiary"
                aria-hidden="true"
              />
            }
            onClick={() => setIsPullModalOpen(true)}
          >
            Pull from Salesforce (by ID)
          </Button>

          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            disabled={!canCreate}
            onClick={() => navigate(ROUTE_PATH.PRACTITIONER_NEW)}
          >
            + Add Practitioner
          </Button>
        </div>
      </div>

      {/* Advanced Search & Filter Toolbar */}
      <section
        aria-label="Search and filter practitioners"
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
              aria-label="Search practitioners"
              value={searchQuery}
              onChange={(event) => {
                setSearchQuery(event.target.value);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
              placeholder="Search Practitioner name, NPI #, Tax ID, License #, or Salesforce Profile ID..."
              className="w-full h-[40px] pl-9 pr-md rounded-md border border-border bg-surface text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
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
                <div className="absolute right-0 mt-1 z-30 w-[220px] rounded-lg border border-border-subtle bg-surface p-sm shadow-[0_12px_32px_rgba(15,23,42,0.12)] flex flex-col gap-xs">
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
                <div className="absolute right-0 mt-1 z-30 w-[180px] rounded-lg border border-border-subtle bg-surface py-xs shadow-[0_12px_32px_rgba(15,23,42,0.12)] flex flex-col">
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
            <select
              aria-label="Filter by Profile Status"
              value={profileStatusFilter}
              onChange={(event) => {
                setProfileStatusFilter(event.target.value);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
              className="h-[40px] px-sm rounded-md border border-border bg-surface text-body-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            >
              <option value="">Profile Status: All</option>
              <option value={PROFILE_STATUS.DRAFT}>Draft</option>
              <option value={PROFILE_STATUS.IN_REVIEW}>In Review</option>
              <option value={PROFILE_STATUS.COMPLETED}>Completed</option>
              <option value={PROFILE_STATUS.PUBLISHED}>Published</option>
              <option value={PROFILE_STATUS.AMENDMENT_DRAFT}>
                Amendment Draft
              </option>
            </select>

            <select
              aria-label="Filter by PSV Status"
              value={psvStatusFilter}
              onChange={(event) => {
                setPsvStatusFilter(event.target.value);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
              className="h-[40px] px-sm rounded-md border border-border bg-surface text-body-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            >
              <option value="">PSV Status: All</option>
              <option value={PSV_STATUS.NOT_STARTED}>Not Started</option>
              <option value={PSV_STATUS.IN_PROGRESS}>In-Progress</option>
              <option value={PSV_STATUS.COMPLETE}>Complete</option>
              <option value={PSV_STATUS.EXPIRED_LICENSURE}>
                Expired Licensure/Cert
              </option>
              <option value={PSV_STATUS.EXPIRED}>Expired</option>
            </select>

            <select
              aria-label="Filter by Specialty"
              value={specialtyFilter}
              onChange={(event) => {
                setSpecialtyFilter(event.target.value);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
              className="h-[40px] px-sm rounded-md border border-border bg-surface text-body-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            >
              <option value="">Specialty: All</option>
              {SPECIALTY_FILTER_OPTIONS.map((specialtyOption) => (
                <option key={specialtyOption} value={specialtyOption}>
                  {specialtyOption}
                </option>
              ))}
            </select>

            <select
              aria-label="Filter by Document Expiry"
              value={expiryRiskFilter}
              onChange={(event) => {
                setExpiryRiskFilter(event.target.value);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
              className="h-[40px] px-sm rounded-md border border-border bg-surface text-body-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            >
              <option value="">Document Expiry: All</option>
              <option value={EXPIRATION_RISK.WITHIN_30D}>Expiring &lt;30d</option>
              <option value={EXPIRATION_RISK.WITHIN_60D}>Expiring &lt;60d</option>
              <option value={EXPIRATION_RISK.WITHIN_90D}>Expiring &lt;90d</option>
              <option value={EXPIRATION_RISK.EXPIRED}>Expired</option>
            </select>

            <select
              aria-label="Filter by Salesforce Sync"
              value={syncStatusFilter}
              onChange={(event) => {
                setSyncStatusFilter(event.target.value);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
              className="h-[40px] px-sm rounded-md border border-border bg-surface text-body-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            >
              <option value="">Salesforce Sync: All</option>
              <option value={SYNC_STATUS.NOT_SYNCED}>Not Synced</option>
              <option value={SYNC_STATUS.SYNCED}>Synced</option>
              <option value={SYNC_STATUS.FAILED}>Sync Failed</option>
              <option value={SYNC_STATUS.EDIT_LOCKED}>Edit Locked</option>
            </select>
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
                  <X className="h-3.5 w-3.5" aria-hidden="true" />
                </button>
              </span>
            ))}
          </div>

          <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
            Showing {filteredPractitioners.length} of {practitioners.length}{' '}
            matching profiles
          </span>
        </div>
      </section>

      {/* Enterprise DataTable Card */}
      <section className="bg-surface border border-border-subtle rounded-lg overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[1260px] border-collapse text-left">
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
                          header.id === 'select'
                            ? 'w-[44px] px-md'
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
                              <ArrowUp className="h-3.5 w-3.5" aria-hidden="true" />
                            ) : sortDirection === 'desc' ? (
                              <ArrowDown className="h-3.5 w-3.5" aria-hidden="true" />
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
                    No practitioners match your active search or filters.
                  </td>
                </tr>
              ) : (
                paginatedRows.map((row) => (
                  <tr
                    key={row.id}
                    className="h-[56px] hover:bg-surface-subtle/60 transition-colors duration-150"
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
          totalFilteredCount={filteredPractitioners.length}
          pageCount={totalPageCount}
          onPageIndexChange={(nextPageIndex) => table.setPageIndex(nextPageIndex)}
          onPageSizeChange={(nextPageSize) => {
            table.setPageSize(nextPageSize);
            table.setPageIndex(0);
          }}
        />
      </section>

      {/* 3-Dot Row Overflow Menu */}
      {overflowMenu && (
        <div
          role="menu"
          style={{ top: overflowMenu.topPx, left: overflowMenu.leftPx }}
          className="fixed z-40 w-[290px] bg-surface border border-border-subtle rounded-lg shadow-[0_12px_32px_rgba(15,23,42,0.12)] py-xs"
        >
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
            <Edit3 className="h-4 w-4 text-on-surface-muted" aria-hidden="true" />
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
            <FileCheck2 className="h-4 w-4 text-tertiary" aria-hidden="true" />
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
                className="h-4 w-4 text-on-surface-muted"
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
                  <Trash2 className="h-4 w-4" aria-hidden="true" />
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

      <PullFromSalesforceModal
        isOpen={isPullModalOpen}
        entityType={ENTITY_TYPE.PRACTITIONER}
        onClose={() => setIsPullModalOpen(false)}
        onPullSubmit={handlePullFromSalesforce}
      />

      <ConfirmDeleteModal
        isOpen={deleteTarget !== null}
        onClose={() => setDeleteTarget(null)}
        onConfirm={handleConfirmDelete}
        entityLabel={deleteTarget?.fullName ?? ''}
        entityIdentifier={
          deleteTarget ? `NPI ${deleteTarget.npi}` : undefined
        }
        title="Delete Practitioner Profile"
        confirmButtonLabel="Delete Practitioner"
      />

      {toastMessage && (
        <div
          role="status"
          className="fixed bottom-lg right-lg z-50 rounded-md bg-surface-dark text-on-primary px-md py-sm font-body text-body-sm shadow-[0_12px_32px_rgba(15,23,42,0.12)]"
        >
          {toastMessage}
        </div>
      )}
    </div>
  );
}
