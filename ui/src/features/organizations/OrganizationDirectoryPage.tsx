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
  MapPin,
  MoreVertical,
  RefreshCw,
  Search,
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
  ACCREDITATION_BODY,
  EXPIRATION_RISK,
  type ExpirationRisk,
  type OrganizationProfileRecord,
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

const organizationTableFeatures = tableFeatures({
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
  typeof organizationTableFeatures,
  OrganizationProfileRecord
>();

interface ActiveFilterPill {
  key: string;
  label: string;
  onClear: () => void;
}

interface OverflowMenuState {
  record: OrganizationProfileRecord;
  topPx: number;
  leftPx: number;
}

const LICENSED_FILTER = {
  LICENSED: 'licensed',
  UNLICENSED: 'unlicensed',
} as const;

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
  organizationName: 'Organization & Primary Contact',
  orgNpi: 'Tax ID & Org NPI',
  siteCount: 'Sites & Services',
  accreditationBody: 'Accreditation',
  requiredDocsActiveCount: 'Required Docs',
  profileStatus: 'Profile & PSV Status',
  syncStatus: 'Salesforce Sync',
};

export function OrganizationDirectoryPage() {
  const navigate = useNavigate();
  const { user, hasPermission, hasAnyPermission } = useAuth();
  const { organizations, lastCatalogSyncLabel } = useProfileStore();

  const [searchQuery, setSearchQuery] = useState<string>('');
  const [profileStatusFilter, setProfileStatusFilter] = useState<string>('');
  const [psvStatusFilter, setPsvStatusFilter] = useState<string>('');
  const [accreditationFilter, setAccreditationFilter] = useState<string>('');
  const [facilityFilter, setFacilityFilter] = useState<string>('');
  const [docRiskFilter, setDocRiskFilter] = useState<string>('');
  const [syncStatusFilter, setSyncStatusFilter] = useState<string>('');

  const [revealedEins, setRevealedEins] = useState<Record<string, boolean>>({});
  const [sorting, setSorting] = useState<SortingState>([
    { id: 'organizationName', desc: false },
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
    useState<OrganizationProfileRecord | null>(null);
  const [overflowMenu, setOverflowMenu] = useState<OverflowMenuState | null>(
    null,
  );
  const [toastMessage, setToastMessage] = useState<string>('');

  const columnsMenuRef = useRef<HTMLDivElement>(null);
  const exportMenuRef = useRef<HTMLDivElement>(null);

  const canCreate = hasPermission(PERMISSION_KEY.ORGANIZATION_CREATE);
  const canEdit = hasAnyPermission([
    PERMISSION_KEY.ORGANIZATION_EDIT_CVO,
    PERMISSION_KEY.ORGANIZATION_EDIT_PSV,
  ]);
  const canDelete = hasPermission(PERMISSION_KEY.ORGANIZATION_DELETE);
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

  const filteredOrganizations = useMemo(() => {
    const normalizedSearch = searchQuery.trim().toLowerCase();

    return organizations.filter((recordItem) => {
      if (normalizedSearch) {
        const searchableFields = [
          recordItem.organizationName,
          recordItem.primaryContactName,
          recordItem.cityCounty,
          recordItem.einClear,
          recordItem.einMasked,
          recordItem.orgNpi,
          recordItem.salesforceProfileId ?? '',
          recordItem.siteNamesSummary,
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

      if (
        accreditationFilter &&
        recordItem.accreditationBody !== accreditationFilter
      ) {
        return false;
      }

      if (facilityFilter) {
        if (
          facilityFilter === LICENSED_FILTER.LICENSED &&
          !recordItem.isLicensedFacility
        ) {
          return false;
        }
        if (
          facilityFilter === LICENSED_FILTER.UNLICENSED &&
          recordItem.isLicensedFacility
        ) {
          return false;
        }
      }

      if (docRiskFilter) {
        const riskValue: ExpirationRisk = recordItem.expirationRisk;
        if (docRiskFilter === EXPIRATION_RISK.WITHIN_30D) {
          if (riskValue !== EXPIRATION_RISK.WITHIN_30D) {
            return false;
          }
        } else if (docRiskFilter === EXPIRATION_RISK.WITHIN_60D) {
          if (
            riskValue !== EXPIRATION_RISK.WITHIN_30D &&
            riskValue !== EXPIRATION_RISK.WITHIN_60D
          ) {
            return false;
          }
        } else if (docRiskFilter === EXPIRATION_RISK.WITHIN_90D) {
          if (
            riskValue !== EXPIRATION_RISK.WITHIN_30D &&
            riskValue !== EXPIRATION_RISK.WITHIN_60D &&
            riskValue !== EXPIRATION_RISK.WITHIN_90D
          ) {
            return false;
          }
        } else if (riskValue !== docRiskFilter) {
          return false;
        }
      }

      if (syncStatusFilter && recordItem.syncStatus !== syncStatusFilter) {
        return false;
      }

      return true;
    });
  }, [
    organizations,
    searchQuery,
    profileStatusFilter,
    psvStatusFilter,
    accreditationFilter,
    facilityFilter,
    docRiskFilter,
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
  if (accreditationFilter) {
    activeFilterPills.push({
      key: 'accreditation',
      label: `Accreditation: ${accreditationFilter}`,
      onClear: () => setAccreditationFilter(''),
    });
  }
  if (facilityFilter) {
    activeFilterPills.push({
      key: 'facility',
      label:
        facilityFilter === LICENSED_FILTER.LICENSED
          ? 'Facility: Licensed Only'
          : 'Facility: Unlicensed',
      onClear: () => setFacilityFilter(''),
    });
  }
  if (docRiskFilter) {
    activeFilterPills.push({
      key: 'docRisk',
      label: `Doc Risk: ${docRiskFilter}`,
      onClear: () => setDocRiskFilter(''),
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
    setAccreditationFilter('');
    setFacilityFilter('');
    setDocRiskFilter('');
    setSyncStatusFilter('');
    setPagination((previous) => ({ ...previous, pageIndex: 0 }));
  }

  function toggleRevealEin(organizationId: string) {
    setRevealedEins((previousMap) => ({
      ...previousMap,
      [organizationId]: !previousMap[organizationId],
    }));
  }

  function handleSyncServiceCatalog() {
    profileStoreActions.syncOrganizationServiceCatalog(
      user?.fullName ?? 'Aswin Admin',
      user?.role ?? 'Super Admin',
    );
    setToastMessage(
      'Refreshed MDHHS Service_Listing__c catalog (42 active services).',
    );
  }

  const handlePushToSalesforce = useCallback(
    (record: OrganizationProfileRecord) => {
      if (!canPushSalesforce) {
        return;
      }
      profileStoreActions.pushOrganizationToSalesforce(
        record.id,
        user?.fullName ?? 'Aswin Admin',
        user?.role ?? 'Super Admin',
      );
      setToastMessage(`Pushed ${record.organizationName} to MDHHS Salesforce.`);
    },
    [canPushSalesforce, user?.fullName, user?.role],
  );

  function handlePullFromSalesforce(salesforceId: string) {
    const result = profileStoreActions.pullFromSalesforceById(
      salesforceId,
      ENTITY_TYPE.ORGANIZATION,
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
    profileStoreActions.deleteOrganization(
      deleteTarget.id,
      deletionReason,
      user?.fullName ?? 'Aswin Admin',
      user?.role ?? 'Super Admin',
    );
    setToastMessage(
      `Deleted ${deleteTarget.organizationName} (logged to Activity Audit).`,
    );
    setDeleteTarget(null);
  }

  function handleExportCsv() {
    exportRecordsAsCsv('medisync-organizations.csv', filteredOrganizations, [
      { key: 'organizationName', header: 'Organization Name' },
      { key: 'primaryContactName', header: 'Primary Contact' },
      { key: 'cityCounty', header: 'City / County' },
      { key: 'orgNpi', header: 'Org NPI' },
      { key: 'siteCount', header: 'Sites' },
      { key: 'directServiceCount', header: 'Direct Services' },
      { key: 'accreditationBody', header: 'Accreditation' },
      { key: 'requiredDocsSummary', header: 'Required Docs' },
      { key: 'profileStatus', header: 'Profile Status' },
      { key: 'psvStatus', header: 'PSV Status' },
      { key: 'syncStatus', header: 'Salesforce Sync' },
      { key: 'salesforceProfileId', header: 'Salesforce Profile ID' },
    ]);
    setIsExportPopoverOpen(false);
    setToastMessage(
      `Exported ${filteredOrganizations.length} organization records to CSV.`,
    );
  }

  function handleExportJson() {
    exportRecordsAsJson('medisync-organizations.json', filteredOrganizations);
    setIsExportPopoverOpen(false);
    setToastMessage(
      `Exported ${filteredOrganizations.length} organization records to JSON.`,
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
            aria-label="Select all organizations"
            checked={table.getIsAllRowsSelected()}
            onChange={table.getToggleAllRowsSelectedHandler()}
            className="w-[16px] h-[16px] rounded-sm border-border text-primary focus:ring-primary"
          />
        ),
        cell: ({ row }) => (
          <input
            type="checkbox"
            aria-label={`Select ${row.original.organizationName}`}
            checked={row.getIsSelected()}
            onChange={row.getToggleSelectedHandler()}
            className="w-[16px] h-[16px] rounded-sm border-border text-primary focus:ring-primary"
          />
        ),
      }),
      columnHelper.accessor('organizationName', {
        header: 'Organization & Primary Contact',
        cell: ({ row }) => {
          const record = row.original;
          return (
            <div className="flex flex-col">
              <span className="font-label text-label-lg text-on-surface">
                {record.organizationName}
              </span>
              <span className="font-body text-body-sm text-on-surface-muted">
                Primary: {record.primaryContactName} • {record.primaryContactTitle}
              </span>
            </div>
          );
        },
      }),
      columnHelper.accessor('orgNpi', {
        header: 'Tax ID & Org NPI',
        cell: ({ row }) => {
          const record = row.original;
          const isRevealed = Boolean(revealedEins[record.id]);
          return (
            <div className="flex flex-col gap-xs tabular-nums">
              <div className="flex items-center gap-xs">
                <span className="mono-id text-label-sm text-on-surface-muted">
                  EIN: {isRevealed ? record.einClear : record.einMasked}
                </span>
                <button
                  type="button"
                  onClick={() => toggleRevealEin(record.id)}
                  aria-label={
                    isRevealed
                      ? `Hide EIN for ${record.organizationName}`
                      : `Reveal EIN for ${record.organizationName}`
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
              <span className="mono-id text-label-sm text-on-surface">
                NPI: {record.orgNpi}
              </span>
            </div>
          );
        },
      }),
      columnHelper.accessor('siteCount', {
        header: 'Sites & Services',
        cell: ({ row }) => {
          const record = row.original;
          const siteLabel = record.siteCount === 1 ? '1 Site' : `${record.siteCount} Sites`;
          return (
            <div className="flex flex-col gap-xs">
              <span
                title={`Sites: ${record.siteNamesSummary}`}
                className="inline-flex w-fit items-center px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md tabular-nums cursor-help"
              >
                {siteLabel} • {record.directServiceCount} Direct Services
              </span>
              {record.siteCount > 1 && (
                <span className="font-body text-body-sm text-tertiary">
                  Multi-Site Graph
                </span>
              )}
            </div>
          );
        },
      }),
      columnHelper.accessor('accreditationBody', {
        header: 'Accreditation',
        cell: ({ row }) => {
          const record = row.original;
          const isNotAccredited =
            record.accreditationBody === ACCREDITATION_BODY.NONE;
          const isExpiring =
            record.accreditationBadgeLabel.includes('Expiring');
          const badgeVariant = isNotAccredited
            ? BADGE_VARIANT.NEUTRAL
            : isExpiring
              ? BADGE_VARIANT.DRAFT
              : BADGE_VARIANT.VERIFIED;

          return (
            <div className="flex flex-col gap-xs">
              <StatusBadge
                variant={badgeVariant}
                label={record.accreditationBadgeLabel}
                isTabular
              />
              <span className="font-body text-body-sm text-on-surface-muted">
                {record.isLicensedFacility
                  ? 'Licensed Facility'
                  : 'Unlicensed Provider'}
              </span>
            </div>
          );
        },
      }),
      columnHelper.accessor('requiredDocsActiveCount', {
        header: 'Required Docs',
        cell: ({ row }) => {
          const record = row.original;
          const docsVariant =
            record.expirationRisk === EXPIRATION_RISK.EXPIRED
              ? BADGE_VARIANT.ERROR
              : record.requiredDocsActiveCount < record.requiredDocsTotalCount ||
                  record.expirationRisk === EXPIRATION_RISK.WITHIN_30D ||
                  record.expirationRisk === EXPIRATION_RISK.WITHIN_60D
                ? BADGE_VARIANT.DRAFT
                : BADGE_VARIANT.VERIFIED;

          return (
            <StatusBadge
              variant={docsVariant}
              label={record.requiredDocsSummary}
              isTabular
            />
          );
        },
      }),
      columnHelper.accessor('profileStatus', {
        header: 'Profile & PSV Status',
        cell: ({ row }) => {
          const record = row.original;
          const draftLabel =
            record.profileStatus === PROFILE_STATUS.DRAFT
              ? `Draft (${record.completedSteps}/${record.totalSteps})`
              : record.profileStatus;
          return (
            <div className="flex flex-wrap items-center gap-xs">
              <StatusBadge
                variant={PROFILE_STATUS_BADGE_MAP[record.profileStatus]}
                label={draftLabel}
              />
              <StatusBadge
                variant={PSV_STATUS_BADGE_MAP[record.psvStatus]}
                label={
                  record.psvStatus === PSV_STATUS.COMPLETE
                    ? 'PSV Complete'
                    : record.psvStatus
                }
              />
            </div>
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
                label="Pending Approval"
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
                Push to Salesforce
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
                onClick={() => navigate(`/organizations/${record.id}/edit`)}
              >
                Edit
              </Button>

              <button
                type="button"
                disabled={!isPushEligible}
                onClick={() => handlePushToSalesforce(record)}
                aria-label={`Send ${record.organizationName} to Salesforce`}
                title={
                  isPushEligible
                    ? 'Push to Salesforce'
                    : record.syncStatus === SYNC_STATUS.SYNCED
                      ? 'Already synced'
                      : record.editLocked
                        ? 'Edit locked during approval'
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
                aria-label={`More actions for ${record.organizationName}`}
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
    [canEdit, canPushSalesforce, handlePushToSalesforce, navigate, revealedEins],
  );

  const table = useTable({
    features: organizationTableFeatures,
    columns,
    data: filteredOrganizations,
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
              Organizations
            </h1>
            <StatusBadge
              variant={BADGE_VARIANT.PSV}
              label={`${organizations.length} records`}
              isTabular
            />
            {lastCatalogSyncLabel && (
              <StatusBadge
                variant={BADGE_VARIANT.VERIFIED}
                label={lastCatalogSyncLabel}
                isTabular
              />
            )}
          </div>
          <p className="font-body text-body-md text-on-surface-muted">
            Behavioral Health Organizations, Multi-Site Service Locations,
            Accreditation, and PSV records.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-sm">
          <Button
            variant={BUTTON_VARIANT.SECONDARY}
            disabled={!canPullSalesforce}
            leftIcon={
              <RefreshCw
                className="h-[18px] w-[18px] text-on-surface-muted"
                aria-hidden="true"
              />
            }
            title="Refresh Salesforce Service_Listing__c"
            onClick={handleSyncServiceCatalog}
          >
            Sync Service Catalog
          </Button>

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
            Pull Org by SF ID
          </Button>

          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            disabled={!canCreate}
            onClick={() => navigate(ROUTE_PATH.ORGANIZATION_NEW)}
          >
            + Add Organization
          </Button>
        </div>
      </div>

      {/* Advanced Search & Filter Toolbar */}
      <section
        aria-label="Search and filter organizations"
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
              aria-label="Search organizations"
              value={searchQuery}
              onChange={(event) => {
                setSearchQuery(event.target.value);
                setPagination((previous) => ({ ...previous, pageIndex: 0 }));
              }}
              placeholder="Search Organization name, Tax ID #, Org NPI #, Primary Contact, City/County, or SF Profile ID..."
              className="w-full h-[40px] pl-9 pr-md rounded-md border border-border bg-surface text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            />
          </div>

          <div className="flex flex-wrap items-center gap-sm">
            <Button variant={BUTTON_VARIANT.GHOST} onClick={handleClearAllFilters}>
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
                <div className="absolute right-0 mt-1 z-30 w-[240px] rounded-lg border border-border-subtle bg-surface p-sm shadow-[0_12px_32px_rgba(15,23,42,0.12)] flex flex-col gap-xs">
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

        {/* 6 Filter Dropdown Chips */}
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-6 gap-sm pt-sm border-t border-border-subtle">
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
            <option value={PSV_STATUS.EXPIRED}>Expired</option>
          </select>

          <select
            aria-label="Filter by Accreditation"
            value={accreditationFilter}
            onChange={(event) => {
              setAccreditationFilter(event.target.value);
              setPagination((previous) => ({ ...previous, pageIndex: 0 }));
            }}
            className="h-[40px] px-sm rounded-md border border-border bg-surface text-body-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
          >
            <option value="">Accreditation: All</option>
            <option value={ACCREDITATION_BODY.CARF}>CARF</option>
            <option value={ACCREDITATION_BODY.TJC}>TJC</option>
            <option value={ACCREDITATION_BODY.NCQA}>NCQA</option>
            <option value={ACCREDITATION_BODY.MDCH}>MDCH</option>
            <option value={ACCREDITATION_BODY.COA}>COA</option>
            <option value={ACCREDITATION_BODY.NONE}>Not Accredited</option>
          </select>

          <select
            aria-label="Filter by Licensed Facility"
            value={facilityFilter}
            onChange={(event) => {
              setFacilityFilter(event.target.value);
              setPagination((previous) => ({ ...previous, pageIndex: 0 }));
            }}
            className="h-[40px] px-sm rounded-md border border-border bg-surface text-body-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
          >
            <option value="">Facility: All</option>
            <option value={LICENSED_FILTER.LICENSED}>Licensed Only</option>
            <option value={LICENSED_FILTER.UNLICENSED}>Unlicensed</option>
          </select>

          <select
            aria-label="Filter by Doc Expiration Risk"
            value={docRiskFilter}
            onChange={(event) => {
              setDocRiskFilter(event.target.value);
              setPagination((previous) => ({ ...previous, pageIndex: 0 }));
            }}
            className="h-[40px] px-sm rounded-md border border-border bg-surface text-body-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
          >
            <option value="">Doc Risk: All</option>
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
            <option value="">SF Sync: All</option>
            <option value={SYNC_STATUS.NOT_SYNCED}>Not Synced</option>
            <option value={SYNC_STATUS.SYNCED}>Synced</option>
            <option value={SYNC_STATUS.FAILED}>Sync Failed</option>
            <option value={SYNC_STATUS.EDIT_LOCKED}>Edit Locked</option>
          </select>
        </div>

        {/* Active Filter Summary Strip */}
        <div className="flex flex-wrap items-center justify-between gap-sm pt-sm border-t border-border-subtle">
          <div className="flex flex-wrap items-center gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted">
              Active filters:
            </span>
            {activeFilterPills.length === 0 ? (
              <span className="font-body text-body-sm text-on-surface-muted">
                None
              </span>
            ) : (
              activeFilterPills.map((pillItem) => (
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
              ))
            )}
          </div>

          <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
            Showing {filteredOrganizations.length} of {organizations.length}{' '}
            matching organizations
          </span>
        </div>
      </section>

      {/* Enterprise DataTable Card */}
      <section className="bg-surface border border-border-subtle rounded-lg overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[1380px] border-collapse text-left">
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
                    No organizations match your active search or filters.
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
          totalFilteredCount={filteredOrganizations.length}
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
              navigate(`/organizations/${overflowMenu.record.id}/edit`);
              setOverflowMenu(null);
            }}
            className="w-full px-md py-sm text-left text-body-md text-on-surface hover:bg-surface-subtle flex items-center gap-sm disabled:opacity-50"
          >
            <Edit3 className="h-4 w-4 text-on-surface-muted" aria-hidden="true" />
            <span>Edit Organization</span>
          </button>

          <button
            type="button"
            role="menuitem"
            disabled={!canEdit}
            onClick={() => {
              navigate(`/organizations/${overflowMenu.record.id}/edit?step=2`);
              setOverflowMenu(null);
            }}
            className="w-full px-md py-sm text-left text-body-md text-on-surface hover:bg-surface-subtle flex items-center gap-sm disabled:opacity-50"
          >
            <MapPin className="h-4 w-4 text-primary" aria-hidden="true" />
            <span>Manage Service Locations</span>
          </button>

          <button
            type="button"
            role="menuitem"
            disabled={!canEdit}
            onClick={() => {
              navigate(`/organizations/${overflowMenu.record.id}/edit?step=5`);
              setOverflowMenu(null);
            }}
            className="w-full px-md py-sm text-left text-body-md text-on-surface hover:bg-surface-subtle flex items-center gap-sm disabled:opacity-50"
          >
            <FileCheck2 className="h-4 w-4 text-tertiary" aria-hidden="true" />
            <span>Open Org PSV</span>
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
              <span>Activity Audit</span>
            </button>
          )}

          {canDelete && (
            <>
              <div className="my-xs border-t border-border-subtle" />
              <button
                type="button"
                role="menuitem"
                title="RBAC Permission: organization:delete"
                onClick={() => {
                  setDeleteTarget(overflowMenu.record);
                  setOverflowMenu(null);
                }}
                className="w-full px-md py-sm text-left text-body-md text-error hover:bg-error-subtle flex items-center justify-between gap-sm"
              >
                <span className="flex items-center gap-sm">
                  <Trash2 className="h-4 w-4" aria-hidden="true" />
                  <span>Delete Organization</span>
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
        entityType={ENTITY_TYPE.ORGANIZATION}
        onClose={() => setIsPullModalOpen(false)}
        onPullSubmit={handlePullFromSalesforce}
      />

      <ConfirmDeleteModal
        isOpen={deleteTarget !== null}
        onClose={() => setDeleteTarget(null)}
        onConfirm={handleConfirmDelete}
        entityLabel={deleteTarget?.organizationName ?? ''}
        entityIdentifier={
          deleteTarget ? `Org NPI ${deleteTarget.orgNpi}` : undefined
        }
        title="Delete Organization Profile"
        confirmButtonLabel="Delete Organization"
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
