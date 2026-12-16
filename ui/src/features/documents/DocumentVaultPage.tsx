import { useCallback, useEffect, useMemo, useRef, useState, type ChangeEvent } from 'react';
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
  TOAST_VARIANT,
  formatPdfFileSize,
  useToast,
} from '../../components/ui';
import { formatIsoToUsDate } from '../../utils/dateFormat';
import {
  EXPIRATION_RISK,
  VAULT_DOC_CATEGORY,
  VAULT_SF_SYNC_STATE,
  type VaultDocCategory,
  type VaultDocumentRecord,
} from '../../data/profileModels';
import {
  BADGE_VARIANT,
  BUTTON_SIZE,
  BUTTON_VARIANT,
  ENTITY_TYPE,
  type EntityType,
} from '../../types/constants';
import { exportRecordsAsCsv, exportRecordsAsJson } from '../../utils/exportHelpers';
import { extractApiErrorMessage } from '../../services/apiClient';
import { credentialingApi, type PagedResponse } from '../../services/credentialingApi';
import { moduleApi, type DocumentVaultRowDto, type DocumentVaultSummaryDto } from '../../services/moduleApi';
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
  ucDocumentType: 'Document Type',
  ownerEntityName: 'Associated Entity',
  expirationDate: 'Expiration Date',
  statusLabel: 'Document Status',
  sfSyncState: 'Salesforce Sync',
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
  { value: 'Certification', label: 'Board / Professional Certification' },
  { value: 'Nursing Certification', label: 'Nursing Certification' },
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

function mapVaultRow(row: DocumentVaultRowDto): VaultDocumentRecord {
  const entityType = typeof row.ownerEntityType === 'number'
    ? row.ownerEntityType === 1 ? ENTITY_TYPE.ORGANIZATION : ENTITY_TYPE.PRACTITIONER
    : String(row.ownerEntityType).toLowerCase() === 'organization' ? ENTITY_TYPE.ORGANIZATION : ENTITY_TYPE.PRACTITIONER;
  const category = row.documentCategory === 2 || String(row.documentCategory).toLowerCase() === 'psvverification'
    ? VAULT_DOC_CATEGORY.PSV_VERIFICATION
    : VAULT_DOC_CATEGORY.CVO_APPLICATION;
  const syncValue = typeof row.syncStatus === 'number'
    ? row.syncStatus === 2 ? VAULT_SF_SYNC_STATE.SYNCED : row.syncStatus === 3 ? VAULT_SF_SYNC_STATE.SUPERSEDED : VAULT_SF_SYNC_STATE.PENDING
    : String(row.syncStatus).toLowerCase() === 'synced' ? VAULT_SF_SYNC_STATE.SYNCED : String(row.syncStatus).toLowerCase() === 'superseded' ? VAULT_SF_SYNC_STATE.SUPERSEDED : VAULT_SF_SYNC_STATE.PENDING;
  const expirationDate = row.expirationDate ?? '';
  const daysToExpiry = expirationDate ? Math.ceil((Date.parse(`${expirationDate}T00:00:00Z`) - Date.now()) / 86_400_000) : Number.POSITIVE_INFINITY;
  const expirationRisk = row.isSuperseded ? EXPIRATION_RISK.NONE : daysToExpiry < 0 || row.documentStatus === 1 || String(row.documentStatus).toLowerCase() === 'expired'
    ? EXPIRATION_RISK.EXPIRED
    : daysToExpiry <= 30 ? EXPIRATION_RISK.WITHIN_30D
      : daysToExpiry <= 60 ? EXPIRATION_RISK.WITHIN_60D
        : daysToExpiry <= 90 ? EXPIRATION_RISK.WITHIN_90D : EXPIRATION_RISK.NONE;
  const statusLabel = row.isSuperseded ? 'Superseded' : expirationRisk === EXPIRATION_RISK.EXPIRED ? 'Expired' : expirationRisk === EXPIRATION_RISK.NONE ? 'Active' : `Expiring in ${Math.max(0, daysToExpiry)}d`;
  return {
    id: row.documentId,
    fileName: row.fileName,
    sizeBytes: row.sizeBytes,
    sha256Short: row.sha256Hash.slice(0, 12),
    ucDocumentType: row.ucDocumentTypeApiName,
    category,
    ownerEntityType: entityType,
    ownerEntityId: row.ownerEntityId,
    ownerEntityName: row.ownerDisplayName,
    expirationDate,
    expirationRisk,
    statusLabel,
    sfSyncState: syncValue,
    sfContentVersionId: row.salesforceContentVersionId ?? undefined,
    isSuperseded: row.isSuperseded,
    supersededById: row.supersededById ?? undefined,
    base64Hydrated: false,
    uploadedAtIso: row.createdAtUtc ?? '',
  };
}

function mapUploadDocumentType(value: string): string {
  const types: Record<string, string> = {
    'LARA License': 'LaraLicense',
    Certification: 'Certification',
    'Nursing Certification': 'NursingCertification',
    'Certificate of Liability': 'CertificateOfLiability',
    'Current Malpractice Insurance Coverage': 'CurrentMalpracticeInsuranceCoverage',
    W9: 'W9',
    'Disclosure Form': 'DisclosureForm',
    'SAM.gov Check': 'SamGovCheck',
    'Office of Inspector General Check': 'OfficeOfInspectorGeneralCheck',
    'MDHHS Sanctioned Provider Check': 'MdhhsSanctionedProviderCheck',
  };
  return types[value] ?? value;
}

interface VaultOwnerOption {
  id: string;
  name: string;
}

async function loadAllDirectoryPages<T>(
  loadPage: (page: number) => Promise<PagedResponse<T>>,
): Promise<T[]> {
  const records: T[] = [];
  let page = 1;
  let totalCount = 0;
  do {
    const response = await loadPage(page);
    records.push(...response.items);
    totalCount = response.totalCount;
    if (response.items.length === 0) break;
    page += 1;
  } while (records.length < totalCount);
  return records;
}

export function DocumentVaultPage() {
  const navigate = useNavigate();
  const { hasAnyPermission } = useAuth();

  const canUploadPractitioner = hasAnyPermission([
    PERMISSION_KEY.PRACTITIONER_EDIT_CVO,
    PERMISSION_KEY.PRACTITIONER_EDIT_PSV,
  ]);
  const canUploadOrganization = hasAnyPermission([
    PERMISSION_KEY.ORGANIZATION_EDIT_CVO,
    PERMISSION_KEY.ORGANIZATION_EDIT_PSV,
  ]);
  const canUpload = canUploadPractitioner || canUploadOrganization;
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
  const { showToast } = useToast();
  const [documents, setDocuments] = useState<VaultDocumentRecord[]>([]);
  const [totalCount, setTotalCount] = useState<number>(0);
  const [vaultSummary, setVaultSummary] = useState<DocumentVaultSummaryDto>({
    totalActivePdfs: 0,
    totalStoredBytes: 0,
    expiringWithin30Days: 0,
    expiringIn60To90Days: 0,
    expiredCount: 0,
  });
  const [isLoadingVault, setIsLoadingVault] = useState<boolean>(true);
  const [vaultError, setVaultError] = useState<string>('');
  const [practitioners, setPractitioners] = useState<VaultOwnerOption[]>([]);
  const [organizations, setOrganizations] = useState<VaultOwnerOption[]>([]);
  const [isLoadingOwners, setIsLoadingOwners] = useState<boolean>(false);
  const [ownerError, setOwnerError] = useState<string>('');

  // Upload drawer form state
  const [uploadOwnerType, setUploadOwnerType] = useState<EntityType>(
    canUploadPractitioner ? ENTITY_TYPE.PRACTITIONER : ENTITY_TYPE.ORGANIZATION,
  );
  const [uploadOwnerId, setUploadOwnerId] = useState<string>('');
  const [uploadUcType, setUploadUcType] = useState<string>('LARA License');
  const [uploadCategory, setUploadCategory] = useState<VaultDocCategory>(
    VAULT_DOC_CATEGORY.CVO_APPLICATION,
  );
  const [uploadExpirationDate, setUploadExpirationDate] = useState<string>('2028-12-31');
  const [uploadFileName, setUploadFileName] = useState<string>('');
  const [uploadFile, setUploadFile] = useState<File | null>(null);

  const columnsMenuRef = useRef<HTMLDivElement>(null);
  const exportMenuRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!canUpload) return;
    let active = true;
    setIsLoadingOwners(true);
    setOwnerError('');
    void Promise.all([
      canUploadPractitioner
        ? loadAllDirectoryPages((page) => credentialingApi.listPractitioners({ page, pageSize: 100 }))
        : Promise.resolve([]),
      canUploadOrganization
        ? loadAllDirectoryPages((page) => credentialingApi.listOrganizations({ page, pageSize: 100 }))
        : Promise.resolve([]),
    ])
      .then(([practitionerRows, organizationRows]) => {
        if (!active) return;
        const practitionerOptions = practitionerRows.map((row) => ({ id: row.id, name: row.displayName }));
        const organizationOptions = organizationRows.map((row) => ({ id: row.id, name: row.legalOrganizationName }));
        setPractitioners(practitionerOptions);
        setOrganizations(organizationOptions);
        setUploadOwnerId((current) => current || (canUploadPractitioner ? practitionerOptions[0]?.id : organizationOptions[0]?.id) || '');
      })
      .catch((error: unknown) => {
        if (active) setOwnerError(extractApiErrorMessage(error, 'Could not load upload owners.'));
      })
      .finally(() => {
        if (active) setIsLoadingOwners(false);
      });
    return () => { active = false; };
  }, [canUpload, canUploadOrganization, canUploadPractitioner]);

  const loadVault = useCallback(async () => {
    setIsLoadingVault(true);
    setVaultError('');
    try {
      const category = categoryFilter === VAULT_DOC_CATEGORY.CVO_APPLICATION
        ? 'CvoApplication' : categoryFilter === VAULT_DOC_CATEGORY.PSV_VERIFICATION ? 'PsvVerification' : undefined;
      const syncStatus = syncStateFilter === VAULT_SF_SYNC_STATE.SYNCED
        ? 'Synced' : syncStateFilter === VAULT_SF_SYNC_STATE.PENDING ? 'PendingSync' : syncStateFilter === VAULT_SF_SYNC_STATE.SUPERSEDED ? 'Superseded' : undefined;
      const [summaryResponse, pageResponse] = await Promise.all([
        moduleApi.getDocumentSummary(),
        moduleApi.getDocuments({
          search: searchQuery.trim() || undefined,
          entityType: entityTypeFilter || undefined,
          documentCategory: category,
          expirationStatus: expirationFilter || undefined,
          syncStatus,
          sortBy: sorting[0]?.id ?? 'createdAtUtc',
          sortDir: sorting[0] ? sorting[0].desc ? 'desc' : 'asc' : 'desc',
          page: pagination.pageIndex + 1,
          pageSize: pagination.pageSize,
        }),
      ]);
      setVaultSummary(summaryResponse.data);
      setDocuments(pageResponse.data.items.map(mapVaultRow));
      setTotalCount(pageResponse.data.totalCount);
    } catch (error) {
      setVaultError(extractApiErrorMessage(error, 'Could not load the Document Vault.'));
    } finally {
      setIsLoadingVault(false);
    }
  }, [categoryFilter, entityTypeFilter, expirationFilter, pagination.pageIndex, pagination.pageSize, searchQuery, sorting, syncStateFilter]);

  useEffect(() => {
    void loadVault();
  }, [loadVault]);

  const filteredDocuments = documents;
  const activeDocsCount = vaultSummary.totalActivePdfs;
  const expiring30Count = vaultSummary.expiringWithin30Days;
  const expiring60To90Count = vaultSummary.expiringIn60To90Days;
  const expiredCount = vaultSummary.expiredCount;

  const previewDocument = useMemo(
    () => documents.find((doc) => doc.id === previewDocId) ?? null,
    [documents, previewDocId],
  );
  const renewDocument = useMemo(
    () => documents.find((doc) => doc.id === renewDocId) ?? null,
    [documents, renewDocId],
  );

  async function handleDownloadRawPdf(doc: VaultDocumentRecord) {
    try {
      const blob = await moduleApi.streamDocument(doc.id);
      const objectUrl = URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = objectUrl;
      link.download = doc.fileName.toLowerCase().endsWith('.pdf') ? doc.fileName : `${doc.fileName}.pdf`;
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.setTimeout(() => URL.revokeObjectURL(objectUrl), 1000);
      showToast(`Downloaded ${link.download}.`, TOAST_VARIANT.SUCCESS);
    } catch (error) {
      setVaultError(extractApiErrorMessage(error, 'Could not download this PDF.'));
    }
  }

  function handleClearAllFilters() {
    setSearchQuery('');
    setEntityTypeFilter('');
    setCategoryFilter('');
    setExpirationFilter('');
    setSyncStateFilter('');
    setPagination((prev) => ({ ...prev, pageIndex: 0 }));
  }

  const selectedDocuments = useMemo(
    () => filteredDocuments.filter((doc) => Boolean(rowSelection[doc.id])),
    [filteredDocuments, rowSelection],
  );

  function exportDocumentsCsv(records: readonly VaultDocumentRecord[], isSelectedOnly = false) {
    if (isSelectedOnly && records.length === 0) {
      showToast('Select one or more documents to export selected records.', TOAST_VARIANT.WARNING);
      setIsExportPopoverOpen(false);
      return;
    }
    exportRecordsAsCsv('medisync-document-vault.csv', records, [
      { key: 'fileName', header: 'File Name' },
      { key: 'ucDocumentType', header: 'Document Type' },
      { key: 'ownerEntityType', header: 'Entity Type' },
      { key: 'ownerEntityName', header: 'Associated Entity' },
      { key: 'expirationDate', header: 'Expiration Date' },
      { key: 'statusLabel', header: 'Document Status' },
      { key: 'sfSyncState', header: 'Salesforce Sync' },
      { key: 'sfContentVersionId', header: 'Salesforce Document ID' },
      { key: 'sha256Short', header: 'SHA-256' },
    ]);
    setIsExportPopoverOpen(false);
    showToast(
      `Exported ${records.length} ${selectedDocuments.length > 0 ? 'selected ' : ''}document(s) to CSV.`,
      TOAST_VARIANT.SUCCESS,
    );
  }

  function exportDocumentsJson(records: readonly VaultDocumentRecord[], isSelectedOnly = false) {
    if (isSelectedOnly && records.length === 0) {
      showToast('Select one or more documents to export selected records.', TOAST_VARIANT.WARNING);
      setIsExportPopoverOpen(false);
      return;
    }
    exportRecordsAsJson('medisync-document-vault.json', records);
    setIsExportPopoverOpen(false);
    showToast(
      `Exported ${records.length} ${selectedDocuments.length > 0 ? 'selected ' : ''}document(s) to JSON.`,
      TOAST_VARIANT.SUCCESS,
    );
  }

  function handleExportCsv() {
    exportDocumentsCsv(selectedDocuments.length > 0 ? selectedDocuments : filteredDocuments);
  }

  function handleExportJson() {
    exportDocumentsJson(selectedDocuments.length > 0 ? selectedDocuments : filteredDocuments);
  }

  function handleUploadNewFileChange(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    event.target.value = '';
    if (!file) return;
    if (!file.name.toLowerCase().endsWith('.pdf') || (file.type && file.type !== 'application/pdf')) {
      setVaultError('Only valid PDF files can be uploaded.');
      return;
    }
    setVaultError('');
    setUploadFile(file);
    setUploadFileName(file.name);
  }

  async function handleSubmitNewDocument() {
    const ownerList = uploadOwnerType === ENTITY_TYPE.PRACTITIONER
      ? practitioners
      : organizations;

    const resolvedOwner =
      ownerList.find((item) => item.id === uploadOwnerId) ?? ownerList[0];

    if (!resolvedOwner || !uploadFile) {
      return;
    }

    const formData = new FormData();
    formData.append('file', uploadFile);
    formData.append('ownerEntityType', uploadOwnerType);
    formData.append('ownerEntityId', resolvedOwner.id);
    formData.append('ucDocumentType', mapUploadDocumentType(uploadUcType));
    formData.append('documentCategory', uploadCategory === VAULT_DOC_CATEGORY.PSV_VERIFICATION ? 'PsvVerification' : 'CvoApplication');
    if (uploadExpirationDate) formData.append('expirationDate', uploadExpirationDate);
    try {
      await moduleApi.uploadDocument(formData);
      await loadVault();
      setIsUploadDrawerOpen(false);
      setUploadFile(null);
      setUploadFileName('');
      showToast('Document uploaded successfully.', TOAST_VARIANT.SUCCESS);
    } catch (error) {
      setVaultError(extractApiErrorMessage(error, 'Document upload failed.'));
    }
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
                <div className="size-8.5 rounded-md bg-error-subtle text-error flex items-center justify-center shrink-0">
                  <FileText className="size-4" aria-hidden="true" />
                </div>
                <div className="flex flex-col min-w-0">
                  <span className="font-label text-label-lg text-on-surface truncate">
                    {doc.fileName}
                  </span>
                  <span className="mono-id text-micro text-on-surface-muted tabular-nums">
                    {formatPdfFileSize(doc.sizeBytes)} • SHA-256: {doc.sha256Short}
                  </span>
                </div>
              </div>
            );
          },
        }),
        columnHelper.accessor('ucDocumentType', {
          header: 'Document Type',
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
                  className="font-label text-label-lg text-primary hover:underline truncate max-w-55"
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
              {formatIsoToUsDate(row.original.expirationDate) || 'No Expiration'}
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
          header: 'Salesforce Sync',
          cell: ({ row }) => {
            const doc = row.original;
            if (doc.sfSyncState === VAULT_SF_SYNC_STATE.SYNCED) {
              return (
                <div className="flex flex-col">
                  <span className="inline-flex items-center gap-xs text-on-success-subtle font-label text-label-md">
                    <CheckCircle2 className="size-3.5" aria-hidden="true" />
                    <span>Synced</span>
                  </span>
                  {doc.sfContentVersionId && (
                    <span className="mono-id text-micro text-on-surface-muted">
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
                  onClick={() => setPreviewDocId(doc.id)}
                >
                  <Eye className="size-3.5" aria-hidden="true" />
                </Button>
                <Button
                  variant={BUTTON_VARIANT.SECONDARY}
                  size={BUTTON_SIZE.SM}
                  disabled={!canUpload || doc.isSuperseded}
                  onClick={() => setRenewDocId(doc.id)}
                >
                  <RefreshCw className="size-3.5" aria-hidden="true" />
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
                  className="size-8 rounded-md border border-border bg-surface-input hover:bg-surface-subtle text-on-surface flex items-center justify-center transition-colors"
                >
                  <MoreVertical className="size-4" aria-hidden="true" />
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
    manualSorting: true,
    state: {
      sorting,
      pagination: { pageIndex: 0, pageSize: 200 },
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

  const ownerEntityOptions =
    uploadOwnerType === ENTITY_TYPE.PRACTITIONER
      ? practitioners.map((person) => ({ value: person.id, label: person.name }))
      : organizations.map((organization) => ({ value: organization.id, label: organization.name }));

  return (
    <div className="flex flex-col gap-lg">
      {/* Header */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-md">
        <div className="flex flex-col gap-xs min-w-0">
          <div className="flex flex-wrap items-center gap-sm">
            <h1 className="font-headline text-headline-display text-on-surface">
              Document Vault
            </h1>
            <StatusBadge
              variant={BADGE_VARIANT.INFO}
              label={`${totalCount} ${totalCount === 1 ? 'file' : 'files'}`}
              isTabular
            />
          </div>
          <p className="font-body text-body-md text-on-surface-muted">
            Centralized CVO &amp; PSV PDF repository, expiration tracking, and
            MDHHS document custody.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-sm w-full sm:w-auto shrink-0">
          <Button
            variant={BUTTON_VARIANT.SECONDARY}
            leftIcon={<Download className="size-4" aria-hidden="true" />}
            onClick={handleExportCsv}
          >
            {selectedDocuments.length > 0
              ? `Export Manifest (${selectedDocuments.length} selected)`
              : 'Export Manifest'}
          </Button>
          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            disabled={!canUpload}
            leftIcon={<Upload className="size-4" aria-hidden="true" />}
            onClick={() => setIsUploadDrawerOpen(true)}
          >
            + Upload Document
          </Button>
        </div>
      </div>

      {/* Top 4 KPI Cards (Exact Dashboard Anatomy) */}
      <section
        aria-label="Document vault metrics"
        className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3.5 items-stretch"
      >
        <article className="h-full bg-surface border border-border-subtle border-t-3 border-t-success rounded-lg p-4 sm:p-lg flex flex-col justify-between gap-sm kpi-card-interactive">
          <h2 className="font-label text-label-md text-on-surface-muted">
            Total Active PDFs
          </h2>
          <div>
            <p className="font-headline text-headline-display text-on-surface tabular-nums">
              {activeDocsCount}
            </p>
            <p className="font-body text-body-sm mt-xs text-on-success-subtle tabular-nums">
              Sync ready • Integrity verified
            </p>
          </div>
        </article>

        <article className="h-full bg-surface border border-border-subtle border-t-3 border-t-warning rounded-lg p-4 sm:p-lg flex flex-col justify-between gap-sm kpi-card-interactive">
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

        <article className="h-full bg-surface border border-border-subtle border-t-3 border-t-tertiary rounded-lg p-4 sm:p-lg flex flex-col justify-between gap-sm kpi-card-interactive">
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

        <article className="h-full bg-surface border border-border-subtle border-t-3 border-t-error rounded-lg p-4 sm:p-lg flex flex-col justify-between gap-sm kpi-card-interactive">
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
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-sm">
          <div className="relative w-full sm:flex-1 min-w-0">
            <Search
              className="size-4.5 text-on-surface-muted absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none"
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
                leftIcon={<Download className="size-4" aria-hidden="true" />}
                onClick={() => {
                  setIsColumnsPopoverOpen(false);
                  setIsExportPopoverOpen((prev) => !prev);
                }}
              >
                {selectedDocuments.length > 0 ? `Export (${selectedDocuments.length} selected)` : 'Export'}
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
                  {selectedDocuments.length > 0
                    ? `Export Selected CSV (${selectedDocuments.length})`
                    : `Export Filtered CSV (${filteredDocuments.length})`}
                </button>
                <button
                  type="button"
                  onClick={handleExportJson}
                  className="px-md py-sm text-left text-body-sm text-on-surface hover:bg-surface-subtle"
                >
                  {selectedDocuments.length > 0
                    ? `Export Selected JSON (${selectedDocuments.length})`
                    : `Export Filtered JSON (${filteredDocuments.length})`}
                </button>
                {selectedDocuments.length === 0 && (
                  <>
                    <div className="my-xs border-t border-border-subtle" />
                    <button
                      type="button"
                      onClick={() => exportDocumentsCsv(selectedDocuments, true)}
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
                <X className="size-3.5" aria-hidden="true" />
              </button>
            )}
            {categoryFilter && (
              <button
                type="button"
                onClick={() => setCategoryFilter('')}
                className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md"
              >
                <span>{categoryFilter}</span>
                <X className="size-3.5" aria-hidden="true" />
              </button>
            )}
            {expirationFilter && (
              <button
                type="button"
                onClick={() => setExpirationFilter('')}
                className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md"
              >
                <span>Expiry: {expirationFilter}</span>
                <X className="size-3.5" aria-hidden="true" />
              </button>
            )}
            {syncStateFilter && (
              <button
                type="button"
                onClick={() => setSyncStateFilter('')}
                className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md"
              >
                <span>Sync: {syncStateFilter}</span>
                <X className="size-3.5" aria-hidden="true" />
              </button>
            )}
          </div>
        )}
      </section>

      {(vaultError || ownerError) && (
        <p role="alert" className="rounded-md border border-error/30 bg-error-subtle px-md py-sm text-body-sm text-on-error-subtle">{vaultError || ownerError}</p>
      )}

      {/* DataTable */}
      <section className="bg-surface border border-border-subtle rounded-lg overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full min-w-300 border-collapse text-left">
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
              {isLoadingVault ? (
                <tr><td colSpan={table.getVisibleLeafColumns().length} className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted">Loading Document Vault…</td></tr>
              ) : table.getRowModel().rows.length === 0 ? (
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
                    className="h-14 hover:bg-surface-subtle/50 transition-colors"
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
          void (async () => {
            if (!nextFile.rawFile) {
              setVaultError('Choose a valid replacement PDF before submitting.');
              return;
            }
            const formData = new FormData();
            formData.append('file', nextFile.rawFile);
            if (expDate) formData.append('expirationDate', expDate);
            formData.append('documentStatus', statusLabel);
            try {
              await moduleApi.replaceDocument(targetDoc.id, formData);
              await loadVault();
              showToast(`Replaced ${targetDoc.fileName} with ${nextFile.fileName}.`, TOAST_VARIANT.SUCCESS);
              setRenewDocId(null);
            } catch (error) {
              setVaultError(extractApiErrorMessage(error, 'Document replacement failed.'));
            }
          })();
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
              <Eye className="size-4 text-primary" aria-hidden="true" />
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
              <RefreshCw className="size-4 text-primary" aria-hidden="true" />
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
              <Download className="size-4 text-on-surface-muted" aria-hidden="true" />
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
              <ExternalLink className="size-4 text-on-surface-muted" aria-hidden="true" />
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
                    <Trash2 className="size-4" aria-hidden="true" />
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
          void moduleApi.archiveDocument(archiveTarget.id, reason)
            .then(async () => {
              await loadVault();
              showToast(`Archived ${archiveTarget.fileName}.`, TOAST_VARIANT.SUCCESS);
              setArchiveTarget(null);
            })
            .catch((error: unknown) => setVaultError(extractApiErrorMessage(error, 'Document archival failed.')));
        }}
      />

      {/* Upload New Document Modal */}
      <SlideOverDrawer
        isOpen={isUploadDrawerOpen}
        onClose={() => setIsUploadDrawerOpen(false)}
        title="Upload Credentialing Document"
        widthClassName="max-w-4xl"
        footer={
          <div className="flex w-full items-center justify-end gap-sm">
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              onClick={() => setIsUploadDrawerOpen(false)}
            >
              Cancel
            </Button>
            <Button
              variant={BUTTON_VARIANT.PRIMARY}
              disabled={!uploadFile}
              onClick={() => void handleSubmitNewDocument()}
            >
              Upload to Vault
            </Button>
          </div>
        }
      >
        <div className="grid grid-cols-1 md:grid-cols-2 gap-md">
          <CustomSelect
            label="Owner Entity Type"
            searchable={false}
            options={[
              ...(canUploadPractitioner ? [{ value: ENTITY_TYPE.PRACTITIONER, label: 'Practitioner' }] : []),
              ...(canUploadOrganization ? [{ value: ENTITY_TYPE.ORGANIZATION, label: 'Organization' }] : []),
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
          {isLoadingOwners && <p role="status" className="text-body-sm text-on-surface-muted">Loading profiles…</p>}

          <CustomSelect
            label="Document Type"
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

          <div className="flex flex-col gap-xs md:col-span-2">
            <span className="font-label text-label-lg text-on-surface">
              Select PDF File
            </span>
            <label className="rounded-lg border border-dashed border-border bg-surface-input p-md flex flex-col items-center justify-center gap-xs cursor-pointer hover:border-primary transition-colors">
              <input
                type="file"
                accept=".pdf,application/pdf"
                onChange={handleUploadNewFileChange}
                className="sr-only"
              />
              <Upload className="size-5 text-primary" aria-hidden="true" />
              <span className="font-label text-label-md text-on-surface">
                {uploadFileName || 'Click to choose a PDF file (max 15 MB)'}
              </span>
            </label>
          </div>
        </div>
      </SlideOverDrawer>
    </div>
  );
}
