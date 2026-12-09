import { useEffect, useMemo, useRef, useState, type ChangeEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import {
  columnVisibilityFeature,
  createColumnHelper,
  createPaginatedRowModel,
  createSortedRowModel,
  rowPaginationFeature,
  rowSelectionFeature,
  rowSortingFeature,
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
  Columns3,
  Download,
  ExternalLink,
  Eye,
  FileText,
  MoreVertical,
  RefreshCw,
  Search,
  SlidersHorizontal,
  Trash2,
  Upload,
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
  formatPdfFileSize,
} from '../../components/ui';
import {
  EXPIRATION_RISK,
  VAULT_DOC_CATEGORY,
  VAULT_SF_SYNC_STATE,
  type VaultDocCategory,
  type VaultDocumentRecord,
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
  type EntityType,
} from '../../types/constants';
import { exportRecordsAsCsv, exportRecordsAsJson } from '../../utils/exportHelpers';
import { PERMISSION_KEY, useAuth } from '../auth';
import { DocumentPreviewModal } from './DocumentPreviewModal';
import { DocumentRenewModal } from './DocumentRenewModal';

const vaultTableFeatures = tableFeatures({
  columnVisibilityFeature,
  rowSelectionFeature,
  rowSortingFeature,
  rowPaginationFeature,
  sortedRowModel: createSortedRowModel(),
  paginatedRowModel: createPaginatedRowModel(),
  sortFns: {
    text: sortFn_text,
    basic: sortFn_basic,
  },
});

const columnHelper = createColumnHelper<
  typeof vaultTableFeatures,
  VaultDocumentRecord
>();

const COLUMN_LABEL_MAP: Record<string, string> = {
  fileName: 'Document Name & File Info',
  ucDocumentType: 'UC Document Type',
  ownerEntityName: 'Associated Entity',
  expirationDate: 'Expiration Date',
  statusLabel: 'Document Status',
  sfSyncState: 'SF ContentVersion',
};

const ENTITY_TYPE_FILTER_OPTIONS = [
  { value: '', label: 'Entity Type: All' },
  { value: ENTITY_TYPE.PRACTITIONER, label: 'Practitioner' },
  { value: ENTITY_TYPE.ORGANIZATION, label: 'Organization' },
] as const;

const CATEGORY_FILTER_OPTIONS = [
  { value: '', label: 'Document Category: All' },
  { value: VAULT_DOC_CATEGORY.CVO_APPLICATION, label: 'CVO Application Docs' },
  { value: VAULT_DOC_CATEGORY.PSV_VERIFICATION, label: 'PSV Verification Docs' },
] as const;

const EXPIRATION_FILTER_OPTIONS = [
  { value: '', label: 'Expiration Status: All' },
  { value: 'active', label: 'Active' },
  { value: EXPIRATION_RISK.WITHIN_30D, label: 'Expiring <30d' },
  { value: EXPIRATION_RISK.WITHIN_60D, label: 'Expiring <60d' },
  { value: EXPIRATION_RISK.WITHIN_90D, label: 'Expiring <90d' },
  { value: EXPIRATION_RISK.EXPIRED, label: 'Expired' },
] as const;

const SYNC_FILTER_OPTIONS = [
  { value: '', label: 'Salesforce Sync: All' },
  { value: VAULT_SF_SYNC_STATE.SYNCED, label: 'Synced to ContentVersion' },
  { value: VAULT_SF_SYNC_STATE.PENDING, label: 'Pending Push' },
  { value: VAULT_SF_SYNC_STATE.SUPERSEDED, label: 'Superseded' },
] as const;

const UC_TYPE_UPLOAD_OPTIONS = [
  { value: 'LARA License', label: 'LARA License' },
  { value: 'Certificate of Liability', label: 'Certificate of Liability' },
  { value: 'Current Malpractice Insurance Coverage', label: 'Current Malpractice Insurance Coverage' },
  { value: 'W9', label: 'W9' },
  { value: 'Disclosure Form', label: 'Disclosure Form' },
  { value: 'SAM.gov Check', label: 'SAM.gov Check' },
  { value: 'Office of Inspector General Check', label: 'Office of Inspector General Check' },
  { value: 'MDHHS Sanctioned Provider Check', label: 'MDHHS Sanctioned Provider Check' },
] as const;

interface VaultOverflowMenuState {
  record: VaultDocumentRecord;
  anchorEl: HTMLButtonElement;
}

export function DocumentVaultPage() {
  const navigate = useNavigate();
  const { user, hasAnyPermission } = useAuth();
  const { documents, practitioners, organizations } = useProfileStore();

  const canUpload = hasAnyPermission([
    PERMISSION_KEY.PRACTITIONER_EDIT_CVO,
    PERMISSION_KEY.PRACTITIONER_EDIT_PSV,
    PERMISSION_KEY.ORGANIZATION_EDIT_CVO,
    PERMISSION_KEY.ORGANIZATION_EDIT_PSV,
  ]);
  const canArchive = hasAnyPermission([
    PERMISSION_KEY.PRACTITIONER_DELETE,
    PERMISSION_KEY.ORGANIZATION_DELETE,
  ]);

  const [searchQuery, setSearchQuery] = useState<string>('');
  const [showFiltersRow, setShowFiltersRow] = useState<boolean>(true);
  const [entityTypeFilter, setEntityTypeFilter] = useState<string>('');
  const [categoryFilter, setCategoryFilter] = useState<string>('');
  const [expirationFilter, setExpirationFilter] = useState<string>('');
  const [syncStateFilter, setSyncStateFilter] = useState<string>('');

  const [sorting, setSorting] = useState<SortingState>([
    { id: 'fileName', desc: false },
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
  const [previewDocId, setPreviewDocId] = useState<string | null>(null);
  const [renewDocId, setRenewDocId] = useState<string | null>(null);
  const [archiveTarget, setArchiveTarget] = useState<VaultDocumentRecord | null>(
    null,
  );
  const [overflowMenu, setOverflowMenu] = useState<VaultOverflowMenuState | null>(
    null,
  );
  const [isUploadDrawerOpen, setIsUploadDrawerOpen] = useState<boolean>(false);
  const [toastMessage, setToastMessage] = useState<string>('');

  // Upload drawer form state
  const [uploadOwnerType, setUploadOwnerType] = useState<EntityType>(
    ENTITY_TYPE.PRACTITIONER,
  );
  const [uploadOwnerId, setUploadOwnerId] = useState<string>(
    practitioners[0]?.id ?? '',
  );
  const [uploadUcType, setUploadUcType] = useState<string>('LARA License');
  const [uploadCategory, setUploadCategory] = useState<VaultDocCategory>(
    VAULT_DOC_CATEGORY.CVO_APPLICATION,
  );
  const [uploadExpirationDate, setUploadExpirationDate] = useState<string>('2028-12-31');
  const [uploadFileName, setUploadFileName] = useState<string>('');
  const [uploadFileSize, setUploadFileSize] = useState<number>(384_000);

  const columnsMenuRef = useRef<HTMLDivElement>(null);
  const exportMenuRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!toastMessage) {
      return;
    }
    const timer = window.setTimeout(() => setToastMessage(''), 3500);
    return () => window.clearTimeout(timer);
  }, [toastMessage]);

  const activeDocs = useMemo(
    () => documents.filter((doc) => !doc.isSuperseded),
    [documents],
  );
  const expiring30Count = useMemo(
    () =>
      activeDocs.filter(
        (doc) => doc.expirationRisk === EXPIRATION_RISK.WITHIN_30D,
      ).length,
    [activeDocs],
  );
  const expiring60To90Count = useMemo(
    () =>
      activeDocs.filter(
        (doc) =>
          doc.expirationRisk === EXPIRATION_RISK.WITHIN_60D ||
          doc.expirationRisk === EXPIRATION_RISK.WITHIN_90D,
      ).length,
    [activeDocs],
  );
  const expiredCount = useMemo(
    () =>
      activeDocs.filter(
        (doc) => doc.expirationRisk === EXPIRATION_RISK.EXPIRED,
      ).length,
    [activeDocs],
  );

  const filteredDocuments = useMemo(() => {
    const query = searchQuery.trim().toLowerCase();
    return documents.filter((doc) => {
      if (query) {
        const haystack = [
          doc.fileName,
          doc.ucDocumentType,
          doc.ownerEntityName,
          doc.sha256Short,
          doc.sfContentVersionId ?? '',
        ]
          .join(' ')
          .toLowerCase();
        if (!haystack.includes(query)) {
          return false;
        }
      }
      if (entityTypeFilter && doc.ownerEntityType !== entityTypeFilter) {
        return false;
      }
      if (categoryFilter && doc.category !== categoryFilter) {
        return false;
      }
      if (expirationFilter) {
        if (expirationFilter === 'active') {
          if (doc.expirationRisk !== EXPIRATION_RISK.NONE || doc.isSuperseded) {
            return false;
          }
        } else if (doc.expirationRisk !== expirationFilter) {
          return false;
        }
      }
      if (syncStateFilter && doc.sfSyncState !== syncStateFilter) {
        return false;
      }
      return true;
    });
  }, [
    documents,
    searchQuery,
    entityTypeFilter,
    categoryFilter,
    expirationFilter,
    syncStateFilter,
  ]);

  const previewDocument = useMemo(
    () => documents.find((doc) => doc.id === previewDocId) ?? null,
    [documents, previewDocId],
  );
  const renewDocument = useMemo(
    () => documents.find((doc) => doc.id === renewDocId) ?? null,
    [documents, renewDocId],
  );

  function handleDownloadRawPdf(doc: VaultDocumentRecord) {
    const pdfPayload = `%PDF-1.7\n% MediSync Enterprise CVO Vault Custody Copy\n% Document: ${doc.fileName}\n% Type: ${doc.ucDocumentType}\n% Owner: ${doc.ownerEntityName}\n% SHA256: ${doc.sha256Short}\n%%EOF\n`;
    const blob = new Blob([pdfPayload], { type: 'application/pdf' });
    const objectUrl = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = objectUrl;
    link.download = doc.fileName.toLowerCase().endsWith('.pdf')
      ? doc.fileName
      : `${doc.fileName}.pdf`;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    URL.revokeObjectURL(objectUrl);
    setToastMessage(`Downloading ${link.download}...`);
  }

  function handleClearAllFilters() {
    setSearchQuery('');
    setEntityTypeFilter('');
    setCategoryFilter('');
    setExpirationFilter('');
    setSyncStateFilter('');
    setPagination((prev) => ({ ...prev, pageIndex: 0 }));
  }

  function handleExportCsv() {
    exportRecordsAsCsv('medisync-document-vault.csv', filteredDocuments, [
      { key: 'fileName', header: 'File Name' },
      { key: 'ucDocumentType', header: 'UC_Document_Type__c' },
      { key: 'ownerEntityType', header: 'Entity Type' },
      { key: 'ownerEntityName', header: 'Associated Entity' },
      { key: 'expirationDate', header: 'Expiration Date' },
      { key: 'statusLabel', header: 'Document Status' },
      { key: 'sfSyncState', header: 'Salesforce Sync' },
      { key: 'sfContentVersionId', header: 'ContentVersion ID' },
      { key: 'sha256Short', header: 'SHA-256' },
    ]);
    setIsExportPopoverOpen(false);
    setToastMessage(`Exported ${filteredDocuments.length} documents to CSV.`);
  }

  function handleExportJson() {
    exportRecordsAsJson('medisync-document-vault.json', filteredDocuments);
    setIsExportPopoverOpen(false);
    setToastMessage(`Exported ${filteredDocuments.length} documents to JSON.`);
  }

  function handleUploadNewFileChange(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    if (file) {
      setUploadFileName(file.name);
      setUploadFileSize(file.size);
    }
  }

  function handleSubmitNewDocument() {
    const ownerList =
      uploadOwnerType === ENTITY_TYPE.PRACTITIONER
        ? practitioners.map((p) => ({ id: p.id, name: p.fullName }))
        : organizations.map((o) => ({ id: o.id, name: o.organizationName }));

    const resolvedOwner =
      ownerList.find((item) => item.id === uploadOwnerId) ?? ownerList[0];

    if (!resolvedOwner || !uploadFileName.trim()) {
      return;
    }

    profileStoreActions.uploadOrReplaceVaultDocument(
      {
        fileName: uploadFileName.trim(),
        sizeBytes: uploadFileSize,
        ucDocumentType: uploadUcType,
        category: uploadCategory,
        ownerEntityType: uploadOwnerType,
        ownerEntityId: resolvedOwner.id,
        ownerEntityName: resolvedOwner.name,
        expirationDate: uploadExpirationDate,
      },
      user?.fullName ?? 'Aswin Admin',
      user?.role ?? 'Super Admin',
    );

    setIsUploadDrawerOpen(false);
    setUploadFileName('');
    setToastMessage(`Uploaded ${uploadFileName} to encrypted Document Vault.`);
  }

  const columns = useMemo(
    () =>
      columnHelper.columns([
        columnHelper.display({
          id: 'select',
          enableHiding: false,
          header: ({ table }) => (
            <CustomCheckbox
              aria-label="Select all documents"
              checked={table.getIsAllRowsSelected()}
              indeterminate={
                table.getIsSomeRowsSelected() && !table.getIsAllRowsSelected()
              }
              onChange={table.getToggleAllRowsSelectedHandler()}
            />
          ),
          cell: ({ row }) => (
            <CustomCheckbox
              aria-label={`Select ${row.original.fileName}`}
              checked={row.getIsSelected()}
              onChange={row.getToggleSelectedHandler()}
            />
          ),
        }),
        columnHelper.accessor('fileName', {
          header: 'Document Name & File Info',
          cell: ({ row }) => {
            const doc = row.original;
            return (
              <div className="flex items-center gap-sm">
                <div className="w-[34px] h-[34px] rounded-md bg-error-subtle text-error flex items-center justify-center shrink-0">
                  <FileText className="h-4 w-4" aria-hidden="true" />
                </div>
                <div className="flex flex-col min-w-0">
                  <span className="font-label text-label-lg text-on-surface truncate">
                    {doc.fileName}
                  </span>
                  <span className="mono-id text-[11px] text-on-surface-muted tabular-nums">
                    {formatPdfFileSize(doc.sizeBytes)} • SHA-256: {doc.sha256Short}
                  </span>
                </div>
              </div>
            );
          },
        }),
        columnHelper.accessor('ucDocumentType', {
          header: 'UC Document Type',
          cell: ({ row }) => (
            <StatusBadge
              variant={BADGE_VARIANT.PSV}
              label={row.original.ucDocumentType}
            />
          ),
        }),
        columnHelper.accessor('ownerEntityName', {
          header: 'Associated Entity',
          cell: ({ row }) => {
            const doc = row.original;
            const editRoute =
              doc.ownerEntityType === ENTITY_TYPE.PRACTITIONER
                ? `/practitioners/${doc.ownerEntityId}/edit`
                : `/organizations/${doc.ownerEntityId}/edit`;
            return (
              <div className="flex flex-col">
                <Link
                  to={editRoute}
                  className="font-label text-label-lg text-primary hover:underline truncate max-w-[220px]"
                >
                  {doc.ownerEntityName}
                </Link>
                <span className="font-body text-body-sm text-on-surface-muted">
                  {doc.ownerEntityType}
                </span>
              </div>
            );
          },
        }),
        columnHelper.accessor('expirationDate', {
          header: 'Expiration Date',
          cell: ({ row }) => (
            <span className="font-body text-body-md text-on-surface tabular-nums">
              {row.original.expirationDate || 'No Expiration'}
            </span>
          ),
        }),
        columnHelper.accessor('statusLabel', {
          header: 'Document Status',
          cell: ({ row }) => {
            const doc = row.original;
            const variant = doc.isSuperseded
              ? BADGE_VARIANT.NEUTRAL
              : doc.expirationRisk === EXPIRATION_RISK.EXPIRED ||
                  doc.expirationRisk === EXPIRATION_RISK.WITHIN_30D
                ? BADGE_VARIANT.ERROR
                : doc.expirationRisk === EXPIRATION_RISK.WITHIN_60D ||
                    doc.expirationRisk === EXPIRATION_RISK.WITHIN_90D
                  ? BADGE_VARIANT.DRAFT
                  : BADGE_VARIANT.VERIFIED;

            return (
              <StatusBadge
                variant={variant}
                label={doc.isSuperseded ? 'Superseded' : doc.statusLabel}
              />
            );
          },
        }),
        columnHelper.accessor('sfSyncState', {
          header: 'SF ContentVersion',
          cell: ({ row }) => {
            const doc = row.original;
            if (doc.sfSyncState === VAULT_SF_SYNC_STATE.SYNCED) {
              return (
                <div className="flex flex-col">
                  <span className="inline-flex items-center gap-xs text-on-success-subtle font-label text-label-md">
                    <CheckCircle2 className="h-3.5 w-3.5" aria-hidden="true" />
                    <span>Synced</span>
                  </span>
                  {doc.sfContentVersionId && (
                    <span className="mono-id text-[11px] text-on-surface-muted">
                      {doc.sfContentVersionId}
                    </span>
                  )}
                </div>
              );
            }
            return (
              <StatusBadge
                variant={
                  doc.sfSyncState === VAULT_SF_SYNC_STATE.SUPERSEDED
                    ? BADGE_VARIANT.NEUTRAL
                    : BADGE_VARIANT.INFO
                }
                label={doc.sfSyncState}
              />
            );
          },
        }),
        columnHelper.display({
          id: 'actions',
          enableHiding: false,
          header: () => <span className="block text-right">Actions</span>,
          cell: ({ row }) => {
            const doc = row.original;
            return (
              <div className="flex items-center justify-end gap-xs">
                <Button
                  variant={BUTTON_VARIANT.SECONDARY}
                  size={BUTTON_SIZE.SM}
                  leftIcon={<Eye className="h-3.5 w-3.5" aria-hidden="true" />}
                  onClick={() => setPreviewDocId(doc.id)}
                >
                  Preview
                </Button>
                <Button
                  variant={BUTTON_VARIANT.SECONDARY}
                  size={BUTTON_SIZE.SM}
                  leftIcon={<RefreshCw className="h-3.5 w-3.5" aria-hidden="true" />}
                  disabled={!canUpload || doc.isSuperseded}
                  onClick={() => setRenewDocId(doc.id)}
                >
                  Renew / Replace
                </Button>
                <button
                  type="button"
                  aria-label={`More actions for ${doc.fileName}`}
                  onClick={(event) => {
                    event.stopPropagation();
                    const buttonEl = event.currentTarget;
                    setOverflowMenu((prev) =>
                      prev?.record.id === doc.id
                        ? null
                        : { record: doc, anchorEl: buttonEl },
                    );
                  }}
                  className="w-[32px] h-[32px] rounded-md border border-border bg-surface-input hover:bg-surface-subtle text-on-surface flex items-center justify-center transition-colors"
                >
                  <MoreVertical className="h-4 w-4" aria-hidden="true" />
                </button>
              </div>
            );
          },
        }),
      ]),
    [canUpload],
  );

  const table = useTable({
    features: vaultTableFeatures,
    columns,
    data: filteredDocuments,
    getRowId: (doc) => doc.id,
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

  const ownerEntityOptions =
    uploadOwnerType === ENTITY_TYPE.PRACTITIONER
      ? practitioners.map((p) => ({ value: p.id, label: p.fullName }))
      : organizations.map((o) => ({ value: o.id, label: o.organizationName }));

  return (
    <div className="flex flex-col gap-lg">
      {/* Header */}
      <div className="flex flex-wrap items-start justify-between gap-md">
        <div className="flex flex-col gap-xs">
          <div className="flex items-center gap-sm">
            <h1 className="font-headline text-headline-display text-on-surface">
              Document Vault
            </h1>
            <StatusBadge
              variant={BADGE_VARIANT.INFO}
              label={`${documents.length} files`}
              isTabular
            />
          </div>
          <p className="font-body text-body-md text-on-surface-muted">
            Centralized CVO &amp; PSV PDF repository, expiration tracking, and
            MDHHS ContentVersion custody.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-sm">
          <Button
            variant={BUTTON_VARIANT.SECONDARY}
            leftIcon={<Download className="h-4 w-4" aria-hidden="true" />}
            onClick={handleExportCsv}
          >
            Export Manifest
          </Button>
          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            disabled={!canUpload}
            leftIcon={<Upload className="h-4 w-4" aria-hidden="true" />}
            onClick={() => setIsUploadDrawerOpen(true)}
          >
            + Upload Document
          </Button>
        </div>
      </div>

      {/* Top 4 KPI Cards (Exact Dashboard Anatomy) */}
      <section
        aria-label="Document vault metrics"
        className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-md items-stretch"
      >
        <article className="h-full bg-surface border border-border-subtle border-t-[3px] border-t-success rounded-lg p-lg flex flex-col justify-between gap-sm">
          <h2 className="font-label text-label-md text-on-surface-muted">
            Total Active PDFs
          </h2>
          <div>
            <p className="font-headline text-headline-display text-on-surface tabular-nums">
              {activeDocs.length}
            </p>
            <p className="font-body text-body-sm mt-xs text-on-success-subtle tabular-nums">
              Base64 sync ready • SHA-256 verified
            </p>
          </div>
        </article>

        <article className="h-full bg-surface border border-border-subtle border-t-[3px] border-t-warning rounded-lg p-lg flex flex-col justify-between gap-sm">
          <h2 className="font-label text-label-md text-on-surface-muted">
            Expiring Within 30 Days
          </h2>
          <div>
            <p className="font-headline text-headline-display text-on-surface tabular-nums">
              {expiring30Count}
            </p>
            <p className="font-body text-body-sm mt-xs text-on-warning-subtle tabular-nums">
              Immediate renewal needed
            </p>
          </div>
        </article>

        <article className="h-full bg-surface border border-border-subtle border-t-[3px] border-t-tertiary rounded-lg p-lg flex flex-col justify-between gap-sm">
          <h2 className="font-label text-label-md text-on-surface-muted">
            Expiring in 60–90 Days
          </h2>
          <div>
            <p className="font-headline text-headline-display text-on-surface tabular-nums">
              {expiring60To90Count}
            </p>
            <p className="font-body text-body-sm mt-xs text-on-tertiary-subtle tabular-nums">
              Upcoming renewals scheduled
            </p>
          </div>
        </article>

        <article className="h-full bg-surface border border-border-subtle border-t-[3px] border-t-error rounded-lg p-lg flex flex-col justify-between gap-sm">
          <h2 className="font-label text-label-md text-on-surface-muted">
            Expired Documents
          </h2>
          <div>
            <p className="font-headline text-headline-display text-on-surface tabular-nums">
              {expiredCount}
            </p>
            <p className="font-body text-body-sm mt-xs text-on-error-subtle tabular-nums">
              Action required before push
            </p>
          </div>
        </article>
      </section>

      {/* Uniform Filter Toolbar */}
      <section className="bg-surface border border-border-subtle rounded-lg p-md flex flex-col gap-md">
        <div className="flex flex-wrap items-center justify-between gap-sm">
          <div className="relative flex-1 min-w-[280px]">
            <Search
              className="h-[18px] w-[18px] text-on-surface-muted absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none"
              aria-hidden="true"
            />
            <input
              type="search"
              aria-label="Search documents"
              value={searchQuery}
              onChange={(event) => {
                setSearchQuery(event.target.value);
                setPagination((prev) => ({ ...prev, pageIndex: 0 }));
              }}
              placeholder="Search Document name, UC_Document_Type__c, Owner, or ContentVersion ID..."
              className="w-full h-[38px] pl-9 pr-md rounded-md border border-border bg-surface-input text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            />
          </div>

          <div className="flex flex-wrap items-center gap-sm">
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              aria-expanded={showFiltersRow}
              leftIcon={<SlidersHorizontal className="h-4 w-4" aria-hidden="true" />}
              onClick={() => setShowFiltersRow((prev) => !prev)}
            >
              More Filters
            </Button>

            <Button variant={BUTTON_VARIANT.GHOST} onClick={handleClearAllFilters}>
              Clear Filters
            </Button>

            <div ref={columnsMenuRef} className="relative">
              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                aria-expanded={isColumnsPopoverOpen}
                leftIcon={<Columns3 className="h-4 w-4" aria-hidden="true" />}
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
                minWidth={240}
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

            <div ref={exportMenuRef} className="relative">
              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                aria-expanded={isExportPopoverOpen}
                leftIcon={<Download className="h-4 w-4" aria-hidden="true" />}
                onClick={() => {
                  setIsColumnsPopoverOpen(false);
                  setIsExportPopoverOpen((prev) => !prev);
                }}
              >
                Export
              </Button>

              <AnchoredPortalMenu
                isOpen={isExportPopoverOpen}
                onClose={() => setIsExportPopoverOpen(false)}
                anchorRef={exportMenuRef}
                minWidth={180}
                estimatedHeight={110}
                className="py-xs flex flex-col"
              >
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
              </AnchoredPortalMenu>
            </div>
          </div>
        </div>

        {showFiltersRow && (
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-sm pt-sm border-t border-border-subtle">
            <CustomSelect
              ariaLabel="Filter by Entity Type"
              searchable={false}
              options={ENTITY_TYPE_FILTER_OPTIONS}
              value={entityTypeFilter}
              onChange={(nextValue) => {
                setEntityTypeFilter(nextValue);
                setPagination((prev) => ({ ...prev, pageIndex: 0 }));
              }}
            />

            <CustomSelect
              ariaLabel="Filter by Document Category"
              searchable={false}
              options={CATEGORY_FILTER_OPTIONS}
              value={categoryFilter}
              onChange={(nextValue) => {
                setCategoryFilter(nextValue);
                setPagination((prev) => ({ ...prev, pageIndex: 0 }));
              }}
            />

            <CustomSelect
              ariaLabel="Filter by Expiration Status"
              searchable={false}
              options={EXPIRATION_FILTER_OPTIONS}
              value={expirationFilter}
              onChange={(nextValue) => {
                setExpirationFilter(nextValue);
                setPagination((prev) => ({ ...prev, pageIndex: 0 }));
              }}
            />

            <CustomSelect
              ariaLabel="Filter by Salesforce Sync"
              searchable={false}
              options={SYNC_FILTER_OPTIONS}
              value={syncStateFilter}
              onChange={(nextValue) => {
                setSyncStateFilter(nextValue);
                setPagination((prev) => ({ ...prev, pageIndex: 0 }));
              }}
            />
          </div>
        )}

        {(searchQuery ||
          entityTypeFilter ||
          categoryFilter ||
          expirationFilter ||
          syncStateFilter) && (
          <div className="flex flex-wrap items-center gap-sm pt-sm border-t border-border-subtle">
            <span className="font-body text-body-sm text-on-surface-muted">
              Active filters:
            </span>
            {entityTypeFilter && (
              <button
                type="button"
                onClick={() => setEntityTypeFilter('')}
                className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md"
              >
                <span>Entity: {entityTypeFilter}</span>
                <X className="h-3.5 w-3.5" aria-hidden="true" />
              </button>
            )}
            {categoryFilter && (
              <button
                type="button"
                onClick={() => setCategoryFilter('')}
                className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md"
              >
                <span>{categoryFilter}</span>
                <X className="h-3.5 w-3.5" aria-hidden="true" />
              </button>
            )}
            {expirationFilter && (
              <button
                type="button"
                onClick={() => setExpirationFilter('')}
                className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md"
              >
                <span>Expiry: {expirationFilter}</span>
                <X className="h-3.5 w-3.5" aria-hidden="true" />
              </button>
            )}
            {syncStateFilter && (
              <button
                type="button"
                onClick={() => setSyncStateFilter('')}
                className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md"
              >
                <span>Sync: {syncStateFilter}</span>
                <X className="h-3.5 w-3.5" aria-hidden="true" />
              </button>
            )}
          </div>
        )}
      </section>

      {/* DataTable */}
      <section className="bg-surface border border-border-subtle rounded-lg overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[1200px] border-collapse text-left">
            <thead className="bg-surface-subtle border-b border-border-subtle">
              {table.getHeaderGroups().map((headerGroup) => (
                <tr key={headerGroup.id} className="h-[44px]">
                  {headerGroup.headers.map((header) => {
                    const canSort = header.column.getCanSort();
                    const sortDir = header.column.getIsSorted();
                    return (
                      <th
                        key={header.id}
                        scope="col"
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
                            className="inline-flex items-center gap-xs hover:text-on-surface uppercase"
                          >
                            <table.FlexRender header={header} />
                            {sortDir === 'asc' ? (
                              <ArrowUp className="h-3.5 w-3.5" aria-hidden="true" />
                            ) : sortDir === 'desc' ? (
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
              {table.getRowModel().rows.length === 0 ? (
                <tr>
                  <td
                    colSpan={table.getVisibleLeafColumns().length}
                    className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted"
                  >
                    No credentialing documents match your active filters.
                  </td>
                </tr>
              ) : (
                table.getRowModel().rows.map((row) => (
                  <tr
                    key={row.id}
                    className="h-[56px] hover:bg-surface-subtle/50 transition-colors"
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
          pageIndex={table.state.pagination.pageIndex}
          pageSize={table.state.pagination.pageSize}
          totalFilteredCount={filteredDocuments.length}
          pageCount={table.getPageCount()}
          onPageIndexChange={(nextPage) => table.setPageIndex(nextPage)}
          onPageSizeChange={(nextSize) => {
            table.setPageSize(nextSize);
            table.setPageIndex(0);
          }}
        />
      </section>

      {/* Dedicated Read-Only PDF Preview Modal */}
      <DocumentPreviewModal
        documentRecord={previewDocument}
        isOpen={previewDocument !== null}
        onClose={() => setPreviewDocId(null)}
        onDownloadRawPdf={handleDownloadRawPdf}
      />

      {/* Dedicated Document Renewal / Replacement Modal */}
      <DocumentRenewModal
        documentRecord={renewDocument}
        isOpen={renewDocument !== null}
        canUpload={canUpload}
        onClose={() => setRenewDocId(null)}
        onConfirmReplace={(targetDoc, nextFile, expDate, statusLabel) => {
          const result = profileStoreActions.uploadOrReplaceVaultDocument(
            {
              replaceDocumentId: targetDoc.id,
              fileName: nextFile.name,
              sizeBytes: nextFile.size,
              ucDocumentType: targetDoc.ucDocumentType,
              category: targetDoc.category,
              ownerEntityType: targetDoc.ownerEntityType,
              ownerEntityId: targetDoc.ownerEntityId,
              ownerEntityName: targetDoc.ownerEntityName,
              expirationDate: expDate,
              statusLabel,
            },
            user?.fullName ?? 'Aswin Admin',
            user?.role ?? 'Super Admin',
          );
          setToastMessage(
            result.movedOwnerToAmendment
              ? `Uploaded ${nextFile.name}; prior revision marked Superseded and ${targetDoc.ownerEntityName} moved to Amendment Draft.`
              : `Uploaded ${nextFile.name}; prior revision marked Superseded.`,
          );
          setRenewDocId(null);
        }}
      />

      {/* Portaled 5-Action 3-Dot Row Overflow Menu */}
      <AnchoredPortalMenu
        isOpen={overflowMenu !== null}
        onClose={() => setOverflowMenu(null)}
        anchorEl={overflowMenu?.anchorEl ?? null}
        minWidth={280}
        estimatedHeight={235}
        className="py-xs"
      >
        {overflowMenu && (
          <div role="menu">
            <button
              type="button"
              role="menuitem"
              onClick={() => {
                setPreviewDocId(overflowMenu.record.id);
                setOverflowMenu(null);
              }}
              className="w-full px-md py-sm text-left text-body-md text-on-surface hover:bg-surface-subtle flex items-center gap-sm"
            >
              <Eye className="h-4 w-4 text-primary" aria-hidden="true" />
              <span>Preview Document</span>
            </button>

            <button
              type="button"
              role="menuitem"
              disabled={!canUpload || overflowMenu.record.isSuperseded}
              onClick={() => {
                setRenewDocId(overflowMenu.record.id);
                setOverflowMenu(null);
              }}
              className="w-full px-md py-sm text-left text-body-md text-on-surface hover:bg-surface-subtle flex items-center gap-sm disabled:opacity-50 disabled:cursor-not-allowed"
            >
              <RefreshCw className="h-4 w-4 text-primary" aria-hidden="true" />
              <span>Renew / Replace PDF</span>
            </button>

            <button
              type="button"
              role="menuitem"
              onClick={() => {
                handleDownloadRawPdf(overflowMenu.record);
                setOverflowMenu(null);
              }}
              className="w-full px-md py-sm text-left text-body-md text-on-surface hover:bg-surface-subtle flex items-center gap-sm"
            >
              <Download className="h-4 w-4 text-on-surface-muted" aria-hidden="true" />
              <span>Download Raw PDF</span>
            </button>

            <button
              type="button"
              role="menuitem"
              onClick={() => {
                const target = overflowMenu.record;
                setOverflowMenu(null);
                navigate(
                  target.ownerEntityType === ENTITY_TYPE.PRACTITIONER
                    ? `/practitioners/${target.ownerEntityId}/edit`
                    : `/organizations/${target.ownerEntityId}/edit`,
                );
              }}
              className="w-full px-md py-sm text-left text-body-md text-on-surface hover:bg-surface-subtle flex items-center gap-sm"
            >
              <ExternalLink className="h-4 w-4 text-on-surface-muted" aria-hidden="true" />
              <span>Open Owner Profile</span>
            </button>

            {canArchive && (
              <>
                <div className="my-xs border-t border-border-subtle" />
                <button
                  type="button"
                  role="menuitem"
                  onClick={() => {
                    setArchiveTarget(overflowMenu.record);
                    setOverflowMenu(null);
                  }}
                  className="w-full px-md py-sm text-left text-body-md text-error hover:bg-error-subtle flex items-center justify-between gap-sm"
                >
                  <span className="flex items-center gap-sm">
                    <Trash2 className="h-4 w-4" aria-hidden="true" />
                    <span>Archive Document</span>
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

      {/* Admin-Only Archive Document Modal */}
      <ConfirmDeleteModal
        isOpen={archiveTarget !== null}
        onClose={() => setArchiveTarget(null)}
        entityLabel={archiveTarget?.fileName ?? 'Document'}
        entityIdentifier={archiveTarget?.ucDocumentType}
        title="Confirm Document Archival"
        warningMessage="Archiving removes this PDF from active vault custody and logs a permanent audit entry."
        confirmButtonLabel="Archive Document"
        onConfirm={(reason) => {
          if (!archiveTarget) {
            return;
          }
          profileStoreActions.archiveVaultDocument(
            archiveTarget.id,
            reason,
            user?.fullName ?? 'Aswin Admin',
            user?.role ?? 'Super Admin',
          );
          setToastMessage(`Archived ${archiveTarget.fileName}.`);
          setArchiveTarget(null);
        }}
      />

      {/* Upload New Document Drawer */}
      <SlideOverDrawer
        isOpen={isUploadDrawerOpen}
        onClose={() => setIsUploadDrawerOpen(false)}
        title="Upload Credentialing Document"
        widthClassName="w-[460px]"
        footer={
          <div className="flex items-center justify-end gap-sm">
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              onClick={() => setIsUploadDrawerOpen(false)}
            >
              Cancel
            </Button>
            <Button
              variant={BUTTON_VARIANT.PRIMARY}
              disabled={!uploadFileName.trim()}
              onClick={handleSubmitNewDocument}
            >
              Upload to Vault
            </Button>
          </div>
        }
      >
        <div className="flex flex-col gap-md">
          <CustomSelect
            label="Owner Entity Type"
            searchable={false}
            options={[
              { value: ENTITY_TYPE.PRACTITIONER, label: 'Practitioner' },
              { value: ENTITY_TYPE.ORGANIZATION, label: 'Organization' },
            ]}
            value={uploadOwnerType}
            onChange={(nextVal) => {
              const nextType = nextVal as EntityType;
              setUploadOwnerType(nextType);
              setUploadOwnerId(
                nextType === ENTITY_TYPE.PRACTITIONER
                  ? (practitioners[0]?.id ?? '')
                  : (organizations[0]?.id ?? ''),
              );
            }}
          />

          <CustomSelect
            label="Associated Profile"
            options={ownerEntityOptions}
            value={uploadOwnerId}
            onChange={(nextId) => setUploadOwnerId(nextId)}
          />

          <CustomSelect
            label="UC_Document_Type__c"
            options={UC_TYPE_UPLOAD_OPTIONS}
            value={uploadUcType}
            onChange={(nextType) => setUploadUcType(nextType)}
          />

          <CustomSelect
            label="Document Category"
            searchable={false}
            options={[
              {
                value: VAULT_DOC_CATEGORY.CVO_APPLICATION,
                label: 'CVO Application Docs',
              },
              {
                value: VAULT_DOC_CATEGORY.PSV_VERIFICATION,
                label: 'PSV Verification Docs',
              },
            ]}
            value={uploadCategory}
            onChange={(nextCat) => setUploadCategory(nextCat as VaultDocCategory)}
          />

          <CustomDatePicker
            label="Expiration Date"
            value={uploadExpirationDate}
            onChange={(nextDate) => setUploadExpirationDate(nextDate)}
          />

          <div className="flex flex-col gap-xs">
            <span className="font-label text-label-lg text-on-surface">
              Select PDF File
            </span>
            <label className="rounded-lg border border-dashed border-border bg-surface-input p-md flex flex-col items-center justify-center gap-xs cursor-pointer hover:border-primary transition-colors">
              <input
                type="file"
                accept="application/pdf"
                onChange={handleUploadNewFileChange}
                className="sr-only"
              />
              <Upload className="h-5 w-5 text-primary" aria-hidden="true" />
              <span className="font-label text-label-md text-on-surface">
                {uploadFileName || 'Click to choose a PDF file (max 15 MB)'}
              </span>
            </label>
          </div>
        </div>
      </SlideOverDrawer>

      {toastMessage && (
        <div
          role="status"
          className="fixed bottom-lg right-lg z-50 rounded-md bg-surface-dark text-on-primary px-md py-sm font-body text-body-sm shadow-[var(--shadow-overlay)]"
        >
          {toastMessage}
        </div>
      )}
    </div>
  );
}
