import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ChangeEvent,
  type DragEvent,
} from 'react';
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
  AlertTriangle,
  ArrowDown,
  ArrowUp,
  ArrowUpDown,
  Columns3,
  Database,
  Download,
  ExternalLink,
  FileArchive,
  FolderOpen,
  HardDrive,
  History,
  RefreshCw,
  RotateCcw,
  Search,
  ShieldAlert,
  Trash2,
  UploadCloud,
  X,
} from 'lucide-react';
import { DataTablePagination } from '../../components/directory';
import {
  AnchoredPortalMenu,
  Button,
  ConfirmDeleteModal,
  CustomCheckbox,
  CustomSelect,
  FormInput,
  StatusBadge,
  TOAST_VARIANT,
  useToast,
} from '../../components/ui';
import { BACKEND_ROLE_NAME, useAuth } from '../auth';
import { ApiError, extractApiErrorMessage } from '../../services/apiClient';
import {
  moduleApi,
  type BackupFileItemDto,
  type DatabaseBackupHistoryDto,
  type DatabaseBackupSummaryDto,
} from '../../services/moduleApi';
import { formatRelativeTimeFromUtc } from '../../services/credentialingApi';
import {
  BADGE_VARIANT,
  BUTTON_SIZE,
  BUTTON_VARIANT,
  ROUTE_PATH,
} from '../../types/constants';
import { formatUsDateTime } from '../../utils/dateFormat';
import { exportRecordsAsCsv, exportRecordsAsJson } from '../../utils/exportHelpers';

import { RestoreConfirmModal } from './RestoreConfirmModal';

type RestoreSourceMode = 'existing' | 'upload';

const OPERATION_FILTER_OPTIONS = [
  { value: 'ALL', label: 'All Operations' },
  { value: 'Backup', label: 'Backup' },
  { value: 'Restore', label: 'Restore' },
] as const;

const STATUS_FILTER_OPTIONS = [
  { value: 'ALL', label: 'All Statuses' },
  { value: 'Succeeded', label: 'Succeeded' },
  { value: 'Failed', label: 'Failed' },
] as const;

const COLUMN_LABEL_MAP: Record<string, string> = {
  timestampUtc: 'Timestamp',
  operation: 'Operation',
  fileName: 'Snapshot File',
  fileSizeBytes: 'Size',
  initiatedBy: 'Initiated By',
  reason: 'Notes / Reason',
  status: 'Status',
};

const backupTableFeatures = tableFeatures({
  columnVisibilityFeature,
  rowSelectionFeature,
  rowSortingFeature,
});

const columnHelper = createColumnHelper<
  typeof backupTableFeatures,
  DatabaseBackupHistoryDto
>();

function normalizeOperation(value: string | number): 'Backup' | 'Restore' {
  const normalized = String(value).trim().toLowerCase();
  return normalized === '1' || normalized === 'restore' ? 'Restore' : 'Backup';
}

function normalizeStatus(value: string | number): 'Succeeded' | 'Failed' {
  const normalized = String(value).trim().toLowerCase();
  return normalized === '1' || normalized === 'failed' ? 'Failed' : 'Succeeded';
}

function formatByteSize(bytes: number | null | undefined): string {
  if (bytes === null || bytes === undefined || Number.isNaN(bytes)) {
    return '—';
  }
  if (bytes === 0) {
    return '0 B';
  }
  const units = ['B', 'KB', 'MB', 'GB', 'TB'];
  const exponent = Math.min(Math.floor(Math.log(bytes) / Math.log(1024)), units.length - 1);
  const value = bytes / 1024 ** exponent;
  return `${value >= 100 || exponent === 0 ? value.toFixed(0) : value.toFixed(1)} ${units[exponent]}`;
}

function ShimmerBar({ className = '' }: { className?: string }) {
  return (
    <div
      aria-hidden="true"
      className={`animate-pulse rounded bg-surface-subtle ${className}`.trim()}
    />
  );
}

export function DatabaseBackupPage() {
  const navigate = useNavigate();
  const { user } = useAuth();
  const isSuperAdmin = user?.roles.includes(BACKEND_ROLE_NAME.SUPER_ADMIN) ?? false;
  const { showToast } = useToast();

  const [summary, setSummary] = useState<DatabaseBackupSummaryDto | null>(null);
  const [isLoadingSummary, setIsLoadingSummary] = useState<boolean>(true);
  const [serverFiles, setServerFiles] = useState<BackupFileItemDto[]>([]);
  const [isLoadingFiles, setIsLoadingFiles] = useState<boolean>(true);

  const [historyRows, setHistoryRows] = useState<DatabaseBackupHistoryDto[]>([]);
  const [totalHistoryCount, setTotalHistoryCount] = useState<number>(0);
  const [isLoadingHistory, setIsLoadingHistory] = useState<boolean>(true);
  const [errorBanner, setErrorBanner] = useState<string>('');

  // Create backup form state
  const [targetDirectory, setTargetDirectory] = useState<string>('');
  const [customFileName, setCustomFileName] = useState<string>('');
  const [backupNotes, setBackupNotes] = useState<string>('');
  const [useCompression, setUseCompression] = useState<boolean>(true);
  const [isCreatingBackup, setIsCreatingBackup] = useState<boolean>(false);

  // Restore form state
  const [restoreMode, setRestoreMode] = useState<RestoreSourceMode>('existing');
  const [selectedServerPath, setSelectedServerPath] = useState<string>('');
  const [uploadedFile, setUploadedFile] = useState<File | null>(null);
  const [isDraggingBak, setIsDraggingBak] = useState<boolean>(false);
  const [restoreReason, setRestoreReason] = useState<string>('');
  const [isConfirmModalOpen, setIsConfirmModalOpen] = useState<boolean>(false);
  const [isRestoring, setIsRestoring] = useState<boolean>(false);
  const [downloadingId, setDownloadingId] = useState<string | null>(null);

  // History DataTable state
  const [searchQuery, setSearchQuery] = useState<string>('');
  const [operationFilter, setOperationFilter] = useState<string>('ALL');
  const [statusFilter, setStatusFilter] = useState<string>('ALL');
  const [sorting, setSorting] = useState<SortingState>([
    { id: 'timestampUtc', desc: true },
  ]);
  const [pagination, setPagination] = useState<PaginationState>({
    pageIndex: 0,
    pageSize: 10,
  });
  const [columnVisibility, setColumnVisibility] =
    useState<ColumnVisibilityState>({});
  const [rowSelection, setRowSelection] = useState<RowSelectionState>({});
  const [deleteTarget, setDeleteTarget] = useState<DatabaseBackupHistoryDto | null>(null);
  const [isBulkDeleteOpen, setIsBulkDeleteOpen] = useState<boolean>(false);
  const [isDeletingBackup, setIsDeletingBackup] = useState<boolean>(false);
  const [isColumnsMenuOpen, setIsColumnsMenuOpen] = useState<boolean>(false);
  const [isExportMenuOpen, setIsExportMenuOpen] = useState<boolean>(false);

  const restoreCardRef = useRef<HTMLElement | null>(null);
  const restoreFileInputRef = useRef<HTMLInputElement | null>(null);
  const columnsMenuRef = useRef<HTMLDivElement | null>(null);
  const exportMenuRef = useRef<HTMLDivElement | null>(null);

  const loadSummaryAndFiles = useCallback(async () => {
    setIsLoadingSummary(true);
    setIsLoadingFiles(true);
    try {
      const [summaryResponse, filesResponse] = await Promise.all([
        moduleApi.getDatabaseBackupSummary(),
        moduleApi.getDatabaseBackupFiles(),
      ]);
      setSummary(summaryResponse.data);
      setTargetDirectory((prev) =>
        prev.trim() ? prev : summaryResponse.data.targetBackupPath,
      );
      const files = filesResponse.data.files ?? [];
      setServerFiles(files);
      setSelectedServerPath((prev) => {
        if (prev && files.some((file) => file.fullPath === prev)) {
          return prev;
        }
        return files[0]?.fullPath ?? '';
      });
    } catch (error) {
      setErrorBanner(
        extractApiErrorMessage(error, 'Failed to load database backup summary and files.'),
      );
    } finally {
      setIsLoadingSummary(false);
      setIsLoadingFiles(false);
    }
  }, []);

  const loadHistory = useCallback(async () => {
    setIsLoadingHistory(true);
    try {
      const activeSort = sorting[0];
      const response = await moduleApi.getDatabaseBackupHistory({
        search: searchQuery.trim() || undefined,
        operation: operationFilter === 'ALL' ? undefined : operationFilter,
        status: statusFilter === 'ALL' ? undefined : statusFilter,
        sortBy: activeSort?.id ?? 'timestampUtc',
        sortDir: activeSort ? (activeSort.desc ? 'desc' : 'asc') : 'desc',
        page: pagination.pageIndex + 1,
        pageSize: pagination.pageSize,
      });
      setHistoryRows(response.data.items ?? []);
      setTotalHistoryCount(response.data.totalCount ?? 0);
    } catch (error) {
      setErrorBanner(
        extractApiErrorMessage(error, 'Failed to load backup and restore history.'),
      );
    } finally {
      setIsLoadingHistory(false);
    }
  }, [
    operationFilter,
    pagination.pageIndex,
    pagination.pageSize,
    searchQuery,
    sorting,
    statusFilter,
  ]);

  useEffect(() => {
    void loadSummaryAndFiles();
  }, [loadSummaryAndFiles]);

  useEffect(() => {
    void loadHistory();
  }, [loadHistory]);

  async function handleCreateBackup() {
    setErrorBanner('');
    setIsCreatingBackup(true);
    try {
      const response = await moduleApi.createDatabaseBackup({
        targetDirectory: targetDirectory.trim() || null,
        fileName: customFileName.trim() || null,
        notes: backupNotes.trim() || null,
        useCompression,
      });
      setCustomFileName('');
      setBackupNotes('');
      showToast(
        `Created backup ${response.data.fileName} (${formatByteSize(response.data.fileSizeBytes)}).`,
        TOAST_VARIANT.SUCCESS,
      );
      await Promise.all([loadSummaryAndFiles(), loadHistory()]);
    } catch (error) {
      const msg = extractApiErrorMessage(error, 'Failed to create database backup.');
      setErrorBanner(msg);
      showToast(msg, TOAST_VARIANT.ERROR);
      await loadHistory();
    } finally {
      setIsCreatingBackup(false);
    }
  }

  function handleRestoreFileSelect(candidateFile: File) {
    if (!candidateFile.name.toLowerCase().endsWith('.bak')) {
      showToast('Only SQL Server .bak files are supported for restore.', TOAST_VARIANT.WARNING);
      return;
    }
    setUploadedFile(candidateFile);
  }

  function handleFileInputChange(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    if (file) {
      handleRestoreFileSelect(file);
    }
    event.target.value = '';
  }

  function handleRestoreDrop(event: DragEvent<HTMLButtonElement>) {
    event.preventDefault();
    setIsDraggingBak(false);
    const file = event.dataTransfer.files?.[0];
    if (file) {
      handleRestoreFileSelect(file);
    }
  }

  function handleOpenRestoreConfirm() {
    setErrorBanner('');
    if (!restoreReason.trim()) {
      showToast('Please enter a mandatory restore reason for audit compliance.', TOAST_VARIANT.WARNING);
      return;
    }
    if (restoreMode === 'upload' && !uploadedFile) {
      showToast('Please select or drop a .bak file to upload and restore.', TOAST_VARIANT.WARNING);
      return;
    }
    if (restoreMode === 'existing' && !selectedServerPath.trim()) {
      showToast('Please choose an existing server .bak snapshot to restore.', TOAST_VARIANT.WARNING);
      return;
    }
    setIsConfirmModalOpen(true);
  }

  async function handleExecuteRestore() {
    setIsRestoring(true);
    setErrorBanner('');
    try {
      let result: DatabaseBackupHistoryDto;
      if (restoreMode === 'upload' && uploadedFile) {
        const formData = new FormData();
        formData.append('file', uploadedFile);
        formData.append('reason', restoreReason.trim());
        result = (await moduleApi.restoreDatabaseBackupFromFile(formData)).data;
      } else {
        result = (
          await moduleApi.restoreDatabaseBackupFromPath({
            existingFilePath: selectedServerPath,
            reason: restoreReason.trim(),
          })
        ).data;
      }

      setIsConfirmModalOpen(false);
      setRestoreReason('');
      setUploadedFile(null);
      showToast(
        `Database restored successfully from ${result.fileName}.`,
        TOAST_VARIANT.SUCCESS,
      );
      await Promise.all([loadSummaryAndFiles(), loadHistory()]);
    } catch (error) {
      const msg =
        error instanceof ApiError && error.status === 404
          ? 'The selected .bak backup file was not found on the server. It may have been moved or deleted.'
          : extractApiErrorMessage(error, 'Database restore failed.');
      setErrorBanner(msg);
      showToast(msg, TOAST_VARIANT.ERROR);
      setIsConfirmModalOpen(false);
      await Promise.all([loadSummaryAndFiles(), loadHistory()]);
    } finally {
      setIsRestoring(false);
    }
  }

  const handleDownloadSnapshot = useCallback(
    async (row: DatabaseBackupHistoryDto) => {
      setDownloadingId(row.id);
      try {
        const blob = await moduleApi.downloadDatabaseBackup(row.id);
        const objectUrl = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = objectUrl;
        link.download = row.fileName;
        link.click();
        window.setTimeout(() => URL.revokeObjectURL(objectUrl), 1000);
        showToast(`Downloaded ${row.fileName}.`, TOAST_VARIANT.INFO);
      } catch (error) {
        const msg =
          error instanceof ApiError && error.status === 404
            ? `Backup file '${row.fileName}' was not found on the server. It may have been moved or deleted.`
            : extractApiErrorMessage(error, 'Could not download the selected backup file.');
        setErrorBanner(msg);
        showToast(msg, TOAST_VARIANT.ERROR);
        if (error instanceof ApiError && error.status === 404) {
          await loadSummaryAndFiles();
        }
      } finally {
        setDownloadingId(null);
      }
    },
    [loadSummaryAndFiles, showToast],
  );

  const handlePreselectSnapshot = useCallback(
    (row: DatabaseBackupHistoryDto) => {
      setRestoreMode('existing');
      setServerFiles((prev) => {
        if (prev.some((file) => file.fullPath === row.filePath)) {
          return prev;
        }
        return [
          {
            fileName: row.fileName,
            fullPath: row.filePath,
            sizeBytes: row.fileSizeBytes,
            lastModifiedUtc: row.timestampUtc,
          },
          ...prev,
        ];
      });
      setSelectedServerPath(row.filePath);
      showToast(
        `Pre-selected snapshot ${row.fileName} in Restore card.`,
        TOAST_VARIANT.INFO,
      );
      restoreCardRef.current?.scrollIntoView({ behavior: 'smooth', block: 'center' });
    },
    [showToast],
  );

  function handleClearFilters() {
    setSearchQuery('');
    setOperationFilter('ALL');
    setStatusFilter('ALL');
    setPagination((prev) => ({ ...prev, pageIndex: 0 }));
  }

  const selectedHistoryRows = useMemo(
    () => historyRows.filter((row) => Boolean(rowSelection[row.id])),
    [historyRows, rowSelection],
  );

  function buildExportRows(source: readonly DatabaseBackupHistoryDto[]) {
    return source.map((row) => ({
      id: row.id,
      timestampUtc: row.timestampUtc,
      operation: normalizeOperation(row.operation),
      fileName: row.fileName,
      filePath: row.filePath,
      fileSizeBytes: row.fileSizeBytes,
      initiatedBy: row.initiatedBy,
      reason: row.reason ?? '',
      status: normalizeStatus(row.status),
      errorMessage: row.errorMessage ?? '',
      auditEventId: row.auditEventId ?? '',
    }));
  }

  function handleExportCsv(isSelectedOnly = false) {
    const source = isSelectedOnly || selectedHistoryRows.length > 0 ? selectedHistoryRows : historyRows;
    if (isSelectedOnly && source.length === 0) {
      showToast('Select one or more backup history rows to export selected records.', TOAST_VARIANT.WARNING);
      setIsExportMenuOpen(false);
      return;
    }
    exportRecordsAsCsv(
      `medisync-database-backup-history-${new Date().toISOString().slice(0, 10)}.csv`,
      buildExportRows(source),
      [
        { key: 'timestampUtc', header: 'Timestamp (UTC)' },
        { key: 'operation', header: 'Operation' },
        { key: 'fileName', header: 'File Name' },
        { key: 'filePath', header: 'File Path' },
        { key: 'fileSizeBytes', header: 'Size (Bytes)' },
        { key: 'initiatedBy', header: 'Initiated By' },
        { key: 'reason', header: 'Reason / Notes' },
        { key: 'status', header: 'Status' },
        { key: 'errorMessage', header: 'Error Message' },
        { key: 'auditEventId', header: 'Audit Event ID' },
      ],
    );
    setIsExportMenuOpen(false);
    showToast(
      `Exported ${source.length} ${selectedHistoryRows.length > 0 ? 'selected ' : ''}backup history record(s) to CSV.`,
      TOAST_VARIANT.SUCCESS,
    );
  }

  function handleExportJson(isSelectedOnly = false) {
    const source = isSelectedOnly || selectedHistoryRows.length > 0 ? selectedHistoryRows : historyRows;
    if (isSelectedOnly && source.length === 0) {
      showToast('Select one or more backup history rows to export selected records.', TOAST_VARIANT.WARNING);
      setIsExportMenuOpen(false);
      return;
    }
    exportRecordsAsJson(
      `medisync-database-backup-history-${new Date().toISOString().slice(0, 10)}.json`,
      buildExportRows(source),
    );
    setIsExportMenuOpen(false);
    showToast(
      `Exported ${source.length} ${selectedHistoryRows.length > 0 ? 'selected ' : ''}backup history record(s) to JSON.`,
      TOAST_VARIANT.SUCCESS,
    );
  }

  async function handleConfirmSingleDelete(reason: string) {
    if (!deleteTarget || !isSuperAdmin) return;
    setIsDeletingBackup(true);
    try {
      const response = await moduleApi.deleteDatabaseBackup(deleteTarget.id, {
        reason,
        deleteFile: true,
      });
      setDeleteTarget(null);
      setRowSelection((prev) => {
        const next = { ...prev };
        delete next[response.data.deletedId];
        return next;
      });
      showToast(
        response.data.fileDeleted
          ? `Deleted backup record and .bak file '${response.data.fileName}'.`
          : `Deleted backup history record '${response.data.fileName}'.`,
        TOAST_VARIANT.SUCCESS,
      );
      await Promise.all([loadSummaryAndFiles(), loadHistory()]);
    } catch (error) {
      showToast(
        extractApiErrorMessage(error, 'Failed to delete database backup record.'),
        TOAST_VARIANT.ERROR,
      );
    } finally {
      setIsDeletingBackup(false);
    }
  }

  async function handleConfirmBulkDelete(reason: string) {
    if (!isSuperAdmin || selectedHistoryRows.length === 0) return;
    setIsDeletingBackup(true);
    try {
      const response = await moduleApi.bulkDeleteDatabaseBackups({
        ids: selectedHistoryRows.map((row) => row.id),
        reason,
        deleteFiles: true,
      });
      setIsBulkDeleteOpen(false);
      setRowSelection({});
      showToast(
        `Deleted ${response.data.deletedCount} backup record(s) and ${response.data.filesDeletedCount} .bak file(s).`,
        TOAST_VARIANT.SUCCESS,
      );
      await Promise.all([loadSummaryAndFiles(), loadHistory()]);
    } catch (error) {
      showToast(
        extractApiErrorMessage(error, 'Failed to delete selected database backup records.'),
        TOAST_VARIANT.ERROR,
      );
    } finally {
      setIsDeletingBackup(false);
    }
  }

  const serverFileOptions = useMemo(
    () =>
      serverFiles.map((file) => ({
        value: file.fullPath,
        label: `${file.fileName} (${formatByteSize(file.sizeBytes)})`,
      })),
    [serverFiles],
  );

  const columns = useMemo(
    () =>
      columnHelper.columns([
        columnHelper.display({
          id: 'select',
          enableHiding: false,
          header: ({ table }) => (
            <CustomCheckbox
              aria-label="Select all backup history records"
              checked={table.getIsAllRowsSelected()}
              indeterminate={table.getIsSomeRowsSelected() && !table.getIsAllRowsSelected()}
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
        columnHelper.accessor('timestampUtc', {
          header: 'Timestamp',
          cell: ({ row }) => (
            <div className="flex flex-col gap-0.5">
              <span className="mono-id text-label-md font-semibold text-on-surface tabular-nums">
                {formatRelativeTimeFromUtc(row.original.timestampUtc)}
              </span>
              <span className="mono-id text-label-sm text-on-surface-muted tabular-nums">
                {formatUsDateTime(row.original.timestampUtc)}
              </span>
            </div>
          ),
        }),
        columnHelper.accessor('operation', {
          header: 'Operation',
          cell: ({ row }) => {
            const op = normalizeOperation(row.original.operation);
            return (
              <StatusBadge
                variant={op === 'Restore' ? BADGE_VARIANT.PSV : BADGE_VARIANT.INFO}
                label={op}
              />
            );
          },
        }),
        columnHelper.accessor('fileName', {
          header: 'Snapshot File',
          cell: ({ row }) => (
            <div className="flex flex-col gap-0.5 max-w-80">
              <span className="mono-id text-label-sm font-semibold text-on-surface truncate">
                {row.original.fileName}
              </span>
              <span
                title={row.original.filePath}
                className="mono-id text-label-xs text-on-surface-muted truncate"
              >
                {row.original.filePath}
              </span>
            </div>
          ),
        }),
        columnHelper.accessor('fileSizeBytes', {
          header: 'Size',
          cell: ({ row }) => (
            <span className="mono-id text-label-md text-on-surface tabular-nums">
              {formatByteSize(row.original.fileSizeBytes)}
            </span>
          ),
        }),
        columnHelper.accessor('initiatedBy', {
          header: 'Initiated By',
          cell: ({ row }) => (
            <span className="font-body text-body-sm font-medium text-on-surface">
              {row.original.initiatedBy}
            </span>
          ),
        }),
        columnHelper.accessor('reason', {
          header: 'Notes / Reason',
          cell: ({ row }) => (
            <div className="flex flex-col gap-0.5 max-w-68">
              <span className="font-body text-body-sm text-on-surface">
                {row.original.reason || '—'}
              </span>
              {row.original.errorMessage ? (
                <span className="font-body text-body-sm text-error">
                  {row.original.errorMessage}
                </span>
              ) : null}
            </div>
          ),
        }),
        columnHelper.accessor('status', {
          header: 'Status',
          cell: ({ row }) => {
            const status = normalizeStatus(row.original.status);
            return (
              <StatusBadge
                variant={
                  status === 'Succeeded'
                    ? BADGE_VARIANT.VERIFIED
                    : BADGE_VARIANT.ERROR
                }
                label={status}
                showDot
              />
            );
          },
        }),
        columnHelper.display({
          id: 'actions',
          enableHiding: false,
          header: () => <span className="block text-right">Actions</span>,
          cell: ({ row }) => {
            const item = row.original;
            const op = normalizeOperation(item.operation);
            const status = normalizeStatus(item.status);
            const canDownloadAndRestore = op === 'Backup' && status === 'Succeeded';

            return (
              <div className="flex flex-wrap items-center justify-end gap-xs">
                {canDownloadAndRestore && (
                  <>
                    <Button
                      variant={BUTTON_VARIANT.SECONDARY}
                      size={BUTTON_SIZE.SM}
                      isLoading={downloadingId === item.id}
                      leftIcon={<Download className="size-3.5" aria-hidden="true" />}
                      onClick={() => void handleDownloadSnapshot(item)}
                    >
                      Download .bak
                    </Button>
                    <Button
                      variant={BUTTON_VARIANT.GHOST}
                      size={BUTTON_SIZE.SM}
                      leftIcon={<RotateCcw className="size-3.5" aria-hidden="true" />}
                      onClick={() => handlePreselectSnapshot(item)}
                    >
                      Restore This Snapshot
                    </Button>
                  </>
                )}
                {item.auditEventId ? (
                  <Button
                    variant={BUTTON_VARIANT.GHOST}
                    size={BUTTON_SIZE.SM}
                    leftIcon={<ExternalLink className="size-3.5" aria-hidden="true" />}
                    onClick={() =>
                      navigate(
                        `${ROUTE_PATH.AUDIT}?eventId=${encodeURIComponent(item.auditEventId!)}`,
                      )
                    }
                  >
                    View Audit Entry
                  </Button>
                ) : null}
                {isSuperAdmin && (
                  <Button
                    variant={BUTTON_VARIANT.DESTRUCTIVE}
                    size={BUTTON_SIZE.SM}
                    leftIcon={<Trash2 className="size-3.5" aria-hidden="true" />}
                    onClick={() => setDeleteTarget(item)}
                  >
                    Delete
                  </Button>
                )}
              </div>
            );
          },
        }),
      ]),
    [downloadingId, handleDownloadSnapshot, handlePreselectSnapshot, isSuperAdmin, navigate],
  );

  const table = useTable({
    features: backupTableFeatures,
    columns,
    data: historyRows,
    getRowId: (record) => record.id,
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

  const totalPageCount = Math.max(
    1,
    Math.ceil(totalHistoryCount / pagination.pageSize),
  );
  const tableRows = table.getRowModel().rows;
  const activeDatabaseName = summary?.databaseName ?? 'MediSyncDb';
  const confirmationPhrase =
    summary?.confirmationPhrase ?? `RESTORE ${activeDatabaseName.toUpperCase()}`;
  const restoreSourceLabel =
    restoreMode === 'upload'
      ? uploadedFile
        ? `${uploadedFile.name} (${formatByteSize(uploadedFile.size)})`
        : 'Uploaded .bak file'
      : selectedServerPath;

  return (
    <div className="flex flex-col gap-lg">
      {/* Page Header */}
      <header className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-md">
        <div className="flex flex-col gap-xs min-w-0">
          <div className="flex flex-wrap items-center gap-sm">
            <h1 className="font-headline text-headline-display text-on-surface">
              SQL Server Database Backup &amp; Restore
            </h1>
            <StatusBadge
              variant={BADGE_VARIANT.PSV}
              label="Admin & Super Admin Only"
            />
          </div>
          <p className="font-body text-body-md text-on-surface-muted">
            Create verified <span className="mono-id text-label-sm">.bak</span> snapshots,
            download recovery archives, and execute audited SQL Server restores for{' '}
            <span className="mono-id text-label-sm font-semibold text-on-surface">
              {activeDatabaseName}
            </span>
            .
          </p>
        </div>

        <Button
          variant={BUTTON_VARIANT.SECONDARY}
          className="w-full sm:w-auto shrink-0"
          disabled={isLoadingSummary || isLoadingHistory}
          leftIcon={<RefreshCw className="size-4" aria-hidden="true" />}
          onClick={() => {
            void Promise.all([loadSummaryAndFiles(), loadHistory()]);
            showToast('Backup summary and history refreshed.', TOAST_VARIANT.INFO);
          }}
        >
          Refresh
        </Button>
      </header>

      {errorBanner ? (
        <div
          role="alert"
          className="flex items-center justify-between gap-md rounded-lg border border-error/30 bg-error-subtle px-md py-sm text-body-sm font-medium text-on-error-subtle"
        >
          <div className="flex items-center gap-sm">
            <ShieldAlert className="size-4 shrink-0" aria-hidden="true" />
            <span>{errorBanner}</span>
          </div>
          <button
            type="button"
            onClick={() => setErrorBanner('')}
            className="text-label-md font-semibold underline"
          >
            Dismiss
          </button>
        </div>
      ) : null}

      {/* 4 KPI Cards */}
      <section
        aria-label="Database backup telemetry"
        className="grid grid-cols-1 gap-3.5 sm:grid-cols-2 xl:grid-cols-4"
      >
        <article className="bg-surface border border-border-subtle border-t-3 border-t-primary rounded-lg p-4 sm:p-lg flex flex-col justify-between gap-sm kpi-card-interactive">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Last Successful Backup
            </span>
            <span className="size-8 rounded-md bg-primary-subtle text-on-primary-subtle flex items-center justify-center shrink-0">
              <History className="size-4" aria-hidden="true" />
            </span>
          </div>
          {isLoadingSummary ? (
            <>
              <ShimmerBar className="h-7 w-40" />
              <ShimmerBar className="h-4 w-48" />
            </>
          ) : (
            <>
              <div className="font-headline text-headline-lg text-on-surface tabular-nums">
                {summary?.lastSuccessfulBackupUtc
                  ? formatUsDateTime(summary.lastSuccessfulBackupUtc)
                  : 'Never'}
              </div>
              <p className="mono-id text-label-sm text-on-surface-muted truncate">
                {summary?.latestBackupFileName ?? 'No successful snapshot yet'}
              </p>
            </>
          )}
        </article>

        <article className="bg-surface border border-border-subtle border-t-3 border-t-success rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Latest Backup Size
            </span>
            <span className="size-8 rounded-md bg-success-subtle text-on-success-subtle flex items-center justify-center shrink-0">
              <FileArchive className="size-4" aria-hidden="true" />
            </span>
          </div>
          {isLoadingSummary ? (
            <>
              <ShimmerBar className="h-8 w-28" />
              <ShimmerBar className="h-4 w-36" />
            </>
          ) : (
            <>
              <div className="font-headline text-kpi-display text-on-surface tabular-nums">
                {formatByteSize(summary?.latestBackupSizeBytes)}
              </div>
              <p className="font-body text-body-sm text-on-surface-muted">
                Verified on server storage
              </p>
            </>
          )}
        </article>

        <article className="bg-surface border border-border-subtle border-t-3 border-t-tertiary rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Target Backup Path
            </span>
            <span className="size-8 rounded-md bg-tertiary-subtle text-on-tertiary-subtle flex items-center justify-center shrink-0">
              <FolderOpen className="size-4" aria-hidden="true" />
            </span>
          </div>
          {isLoadingSummary ? (
            <>
              <ShimmerBar className="h-5 w-full" />
              <ShimmerBar className="h-4 w-32" />
            </>
          ) : (
            <>
              <div
                title={summary?.targetBackupPath}
                className="mono-id text-label-sm font-semibold text-on-surface break-all line-clamp-2"
              >
                {summary?.targetBackupPath || '—'}
              </div>
              <p className="font-body text-body-sm text-on-surface-muted">
                Active DB: <span className="mono-id">{activeDatabaseName}</span>
              </p>
            </>
          )}
        </article>

        <article className="bg-surface border border-border-subtle border-t-3 border-t-warning rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Total Recorded Backups
            </span>
            <span className="size-8 rounded-md bg-warning-subtle text-on-warning-subtle flex items-center justify-center shrink-0">
              <HardDrive className="size-4" aria-hidden="true" />
            </span>
          </div>
          {isLoadingSummary ? (
            <>
              <ShimmerBar className="h-8 w-20" />
              <ShimmerBar className="h-4 w-36" />
            </>
          ) : (
            <>
              <div className="font-headline text-kpi-display text-on-surface tabular-nums">
                {summary?.totalRecordedBackups ?? 0}
              </div>
              <p className="font-body text-body-sm text-on-surface-muted">
                Immutable audit trail linked
              </p>
            </>
          )}
        </article>
      </section>

      {/* 2-Column Operations Layout */}
      <div className="grid grid-cols-1 gap-lg lg:grid-cols-2">
        {/* Create .bak Backup Card */}
        <section className="rounded-lg border border-border-subtle bg-surface p-lg flex flex-col gap-md">
          <div className="flex items-start justify-between gap-sm border-b border-border-subtle pb-md">
            <div className="flex items-center gap-sm">
              <span className="size-9 rounded-md bg-primary-subtle text-on-primary-subtle flex items-center justify-center shrink-0">
                <Database className="size-4.5" aria-hidden="true" />
              </span>
              <div>
                <h2 className="font-headline text-headline-sm text-on-surface">
                  Create .bak Backup
                </h2>
                <p className="font-body text-body-sm text-on-surface-muted">
                  Generates a full SQL Server snapshot with <span className="mono-id">FORMAT, INIT</span>.
                </p>
              </div>
            </div>
          </div>

          <div className="flex flex-col gap-md">
            <FormInput
              label="Target Backup Directory"
              isMonospace
              value={targetDirectory}
              onChange={(event) => setTargetDirectory(event.target.value)}
              placeholder={summary?.targetBackupPath || 'Server backup directory'}
              helperText="Must reside within an allowed SQL Server backup root."
            />

            <FormInput
              label="Custom File Name (Optional)"
              isMonospace
              value={customFileName}
              onChange={(event) => setCustomFileName(event.target.value)}
              placeholder={`${activeDatabaseName}_20261215_140000.bak`}
              helperText="Leave blank to auto-generate {DbName}_{yyyyMMdd_HHmmss}.bak."
            />

            <FormInput
              label="Backup Notes (Optional)"
              value={backupNotes}
              onChange={(event) => setBackupNotes(event.target.value)}
              placeholder="Pre-deployment maintenance snapshot"
            />

            <div className="flex items-center justify-between gap-md rounded-md border border-border-subtle bg-surface-subtle px-md py-sm">
              <div>
                <p className="font-body text-body-sm font-semibold text-on-surface">
                  Enable Backup Compression
                </p>
                <p className="font-body text-body-sm text-on-surface-muted">
                  Appends <span className="mono-id">COMPRESSION</span> on supported SQL Server editions.
                </p>
              </div>
              <button
                type="button"
                role="switch"
                aria-checked={useCompression}
                aria-label="Toggle backup compression"
                onClick={() => setUseCompression((prev) => !prev)}
                className={`relative inline-flex h-6 w-11 shrink-0 items-center rounded-full transition-colors focus:ring-2 focus:ring-primary/30 focus:outline-none cursor-pointer ${
                  useCompression ? 'bg-primary' : 'bg-border'
                }`}
              >
                <span
                  className={`inline-block size-4 transform rounded-full bg-surface shadow-xs transition-transform ${
                    useCompression ? 'translate-x-6' : 'translate-x-1'
                  }`}
                />
              </button>
            </div>
          </div>

          <div className="mt-auto pt-md border-t border-border-subtle flex justify-end">
            <Button
              variant={BUTTON_VARIANT.PRIMARY}
              isLoading={isCreatingBackup}
              leftIcon={<Database className="size-4" aria-hidden="true" />}
              onClick={() => void handleCreateBackup()}
            >
              Create .bak Backup
            </Button>
          </div>
        </section>

        {/* Restore from .bak Card */}
        <section
          ref={restoreCardRef}
          className="rounded-lg border border-border-subtle bg-surface p-lg flex flex-col gap-md"
        >
          <div className="flex items-start justify-between gap-sm border-b border-border-subtle pb-md">
            <div className="flex items-center gap-sm">
              <span className="size-9 rounded-md bg-warning-subtle text-on-warning-subtle flex items-center justify-center shrink-0">
                <RotateCcw className="size-4.5" aria-hidden="true" />
              </span>
              <div>
                <h2 className="font-headline text-headline-sm text-on-surface">
                  Restore from .bak
                </h2>
                <p className="font-body text-body-sm text-on-surface-muted">
                  Restore from an uploaded <span className="mono-id">.bak</span> archive or server snapshot.
                </p>
              </div>
            </div>
          </div>

          {/* High-visibility amber/red border-l-4 warning banner */}
          <div className="rounded-md border border-warning/40 border-l-4 border-l-error bg-warning-subtle px-md py-sm flex items-start gap-sm">
            <AlertTriangle
              className="size-4.5 text-warning mt-0.5 shrink-0"
              aria-hidden="true"
            />
            <p className="font-body text-body-sm text-on-warning-subtle leading-snug">
              <strong className="font-semibold">Warning:</strong> Restoring overwrites{' '}
              <span className="mono-id font-semibold">[{activeDatabaseName}]</span> using{' '}
              <span className="mono-id">SINGLE_USER WITH ROLLBACK IMMEDIATE</span> and{' '}
              <span className="mono-id">WITH REPLACE</span>. All uncommitted transactions will be
              rolled back.
            </p>
          </div>

          {/* Mode Switch */}
          <div
            role="tablist"
            aria-label="Restore snapshot source mode"
            className="grid grid-cols-2 gap-xs rounded-md border border-border-subtle bg-surface-subtle p-1"
          >
            <button
              type="button"
              role="tab"
              aria-selected={restoreMode === 'existing'}
              onClick={() => setRestoreMode('existing')}
              className={`h-8.5 rounded-sm font-label text-label-md transition-colors cursor-pointer ${
                restoreMode === 'existing'
                  ? 'bg-surface text-on-surface shadow-subtle'
                  : 'text-on-surface-muted hover:text-on-surface'
              }`}
            >
              Existing Server .bak
            </button>
            <button
              type="button"
              role="tab"
              aria-selected={restoreMode === 'upload'}
              onClick={() => setRestoreMode('upload')}
              className={`h-8.5 rounded-sm font-label text-label-md transition-colors cursor-pointer ${
                restoreMode === 'upload'
                  ? 'bg-surface text-on-surface shadow-subtle'
                  : 'text-on-surface-muted hover:text-on-surface'
              }`}
            >
              Upload .bak Archive
            </button>
          </div>

          {restoreMode === 'existing' ? (
            <div className="flex flex-col gap-xs">
              {isLoadingFiles ? (
                <ShimmerBar className="h-9.5 w-full" />
              ) : (
                <CustomSelect
                  label="Select Server Backup Snapshot"
                  required
                  searchable={serverFileOptions.length > 5}
                  options={serverFileOptions}
                  value={selectedServerPath}
                  onChange={setSelectedServerPath}
                  placeholder={
                    serverFileOptions.length === 0
                      ? 'No .bak snapshots found in backup directory'
                      : 'Choose a .bak file...'
                  }
                />
              )}
              <p className="font-body text-body-sm text-on-surface-muted">
                {serverFiles.length} snapshot{serverFiles.length === 1 ? '' : 's'} available on server.
              </p>
            </div>
          ) : (
            <div className="flex flex-col gap-xs">
              <span className="font-label text-label-lg text-on-surface">
                Upload .bak File <span className="text-error">*</span>
              </span>
              <input
                ref={restoreFileInputRef}
                type="file"
                accept=".bak"
                onChange={handleFileInputChange}
                className="hidden"
                aria-label="Upload SQL Server .bak archive"
              />
              {!uploadedFile ? (
                <button
                  type="button"
                  onClick={() => restoreFileInputRef.current?.click()}
                  onDragOver={(event) => {
                    event.preventDefault();
                    setIsDraggingBak(true);
                  }}
                  onDragLeave={(event) => {
                    event.preventDefault();
                    setIsDraggingBak(false);
                  }}
                  onDrop={handleRestoreDrop}
                  className={`rounded-md border border-dashed p-md flex items-center justify-center gap-sm text-body-sm transition-colors cursor-pointer ${
                    isDraggingBak
                      ? 'border-primary bg-primary-subtle text-on-primary-subtle'
                      : 'border-border bg-surface-input hover:border-primary text-on-surface-muted'
                  }`}
                >
                  <UploadCloud className="size-4 text-primary shrink-0" aria-hidden="true" />
                  <span>
                    Drop <span className="mono-id font-semibold text-on-surface">.bak</span> archive
                    here or Browse
                  </span>
                </button>
              ) : (
                <div className="rounded-md border border-dashed border-border bg-surface-input p-sm flex items-center justify-between gap-sm">
                  <div className="inline-flex items-center gap-xs min-w-0">
                    <FileArchive className="size-4 text-primary shrink-0" aria-hidden="true" />
                    <span className="mono-id text-label-sm text-on-surface truncate">
                      {uploadedFile.name}
                    </span>
                    <span className="mono-id text-label-xs text-on-surface-muted shrink-0 tabular-nums">
                      ({formatByteSize(uploadedFile.size)})
                    </span>
                  </div>
                  <button
                    type="button"
                    onClick={() => setUploadedFile(null)}
                    aria-label="Remove selected .bak file"
                    className="size-7 rounded-sm text-on-surface-muted hover:text-error hover:bg-error-subtle flex items-center justify-center shrink-0"
                  >
                    <X className="size-3.5" aria-hidden="true" />
                  </button>
                </div>
              )}
            </div>
          )}

          <div className="flex flex-col gap-xs">
            <label
              htmlFor="restore-reason-input"
              className="font-label text-label-lg text-on-surface"
            >
              Restore Reason <span className="text-error">*</span>
            </label>
            <textarea
              id="restore-reason-input"
              rows={2}
              value={restoreReason}
              onChange={(event) => setRestoreReason(event.target.value)}
              placeholder="Document the operational reason for restoring this database snapshot..."
              className="p-md rounded-md border border-border bg-surface-input text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            />
          </div>

          <div className="mt-auto pt-md border-t border-border-subtle flex justify-end">
            <Button
              variant={BUTTON_VARIANT.DESTRUCTIVE}
              leftIcon={<RotateCcw className="size-4" aria-hidden="true" />}
              onClick={handleOpenRestoreConfirm}
            >
              Restore Database...
            </Button>
          </div>
        </section>
      </div>

      {/* Uniform Backup & Restore History DataTable */}
      <section
        aria-label="Backup and restore history"
        className="flex flex-col gap-md"
      >
        <div className="bg-surface border border-border-subtle rounded-lg p-md flex flex-col gap-md">
          <div className="flex flex-wrap items-center justify-between gap-sm">
            <div className="flex flex-wrap items-center gap-sm">
              <div>
                <h2 className="font-headline text-headline-sm text-on-surface">
                  Backup &amp; Restore History
                </h2>
                <p className="font-body text-body-sm text-on-surface-muted tabular-nums">
                  {totalHistoryCount} recorded operation{totalHistoryCount === 1 ? '' : 's'}
                </p>
              </div>
              {selectedHistoryRows.length > 0 && (
                <button
                  type="button"
                  onClick={() => setRowSelection({})}
                  className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md hover:opacity-90"
                >
                  <span>{selectedHistoryRows.length} selected</span>
                  <X className="size-3.5" aria-hidden="true" />
                </button>
              )}
            </div>

            {isSuperAdmin && selectedHistoryRows.length > 0 && (
              <Button
                variant={BUTTON_VARIANT.DESTRUCTIVE}
                size={BUTTON_SIZE.SM}
                leftIcon={<Trash2 className="size-3.5" aria-hidden="true" />}
                onClick={() => setIsBulkDeleteOpen(true)}
              >
                Delete Selected ({selectedHistoryRows.length})
              </Button>
            )}
          </div>

          <div className="flex flex-wrap items-center gap-sm">
            <div className="relative flex-1 min-w-65">
              <Search
                className="size-4.5 text-on-surface-muted absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none"
                aria-hidden="true"
              />
              <input
                type="search"
                aria-label="Search backup and restore history"
                value={searchQuery}
                onChange={(event) => {
                  setSearchQuery(event.target.value);
                  setPagination((prev) => ({ ...prev, pageIndex: 0 }));
                }}
                placeholder="Search file name, actor, or reason..."
                className="w-full h-9.5 pl-9 pr-md rounded-md border border-border bg-surface-input text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
              />
            </div>

            <div className="w-44">
              <CustomSelect
                compact
                searchable={false}
                ariaLabel="Filter by operation"
                options={OPERATION_FILTER_OPTIONS}
                value={operationFilter}
                onChange={(nextValue) => {
                  setOperationFilter(nextValue);
                  setPagination((prev) => ({ ...prev, pageIndex: 0 }));
                }}
              />
            </div>

            <div className="w-40">
              <CustomSelect
                compact
                searchable={false}
                ariaLabel="Filter by status"
                options={STATUS_FILTER_OPTIONS}
                value={statusFilter}
                onChange={(nextValue) => {
                  setStatusFilter(nextValue);
                  setPagination((prev) => ({ ...prev, pageIndex: 0 }));
                }}
              />
            </div>

            <Button variant={BUTTON_VARIANT.GHOST} onClick={handleClearFilters}>
              Clear Filters
            </Button>

            <div ref={columnsMenuRef} className="relative">
              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                aria-expanded={isColumnsMenuOpen}
                leftIcon={<Columns3 className="size-4" aria-hidden="true" />}
                onClick={() => {
                  setIsExportMenuOpen(false);
                  setIsColumnsMenuOpen((prev) => !prev);
                }}
              >
                Columns
              </Button>

              <AnchoredPortalMenu
                isOpen={isColumnsMenuOpen}
                onClose={() => setIsColumnsMenuOpen(false)}
                anchorRef={columnsMenuRef}
                minWidth={220}
                align="right"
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
                aria-expanded={isExportMenuOpen}
                leftIcon={<Download className="size-4" aria-hidden="true" />}
                onClick={() => {
                  setIsColumnsMenuOpen(false);
                  setIsExportMenuOpen((prev) => !prev);
                }}
              >
                {selectedHistoryRows.length > 0
                  ? `Export (${selectedHistoryRows.length} selected)`
                  : 'Export'}
              </Button>

              <AnchoredPortalMenu
                isOpen={isExportMenuOpen}
                onClose={() => setIsExportMenuOpen(false)}
                anchorRef={exportMenuRef}
                minWidth={220}
                align="right"
                className="p-xs flex flex-col"
              >
                <button
                  type="button"
                  onClick={() => handleExportCsv(false)}
                  className="rounded-md px-sm py-sm text-left font-body text-body-sm text-on-surface hover:bg-surface-subtle"
                >
                  {selectedHistoryRows.length > 0
                    ? `Export Selected CSV (${selectedHistoryRows.length})`
                    : `Export Page CSV (${historyRows.length})`}
                </button>
                <button
                  type="button"
                  onClick={() => handleExportJson(false)}
                  className="rounded-md px-sm py-sm text-left font-body text-body-sm text-on-surface hover:bg-surface-subtle"
                >
                  {selectedHistoryRows.length > 0
                    ? `Export Selected JSON (${selectedHistoryRows.length})`
                    : `Export Page JSON (${historyRows.length})`}
                </button>
                {selectedHistoryRows.length === 0 && (
                  <>
                    <div className="my-xs border-t border-border-subtle" />
                    <button
                      type="button"
                      onClick={() => handleExportCsv(true)}
                      className="rounded-md px-sm py-sm text-left font-body text-body-sm text-on-surface-muted hover:bg-surface-subtle"
                    >
                      Export Selected Only (0 selected)
                    </button>
                  </>
                )}
              </AnchoredPortalMenu>
            </div>
          </div>
        </div>

        <div className="bg-surface border border-border-subtle rounded-lg overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-250 border-collapse text-left">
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
                {isLoadingHistory ? (
                  Array.from({ length: 4 }).map((_, skeletonIdx) => (
                    <tr key={`backup-skeleton-${skeletonIdx}`}>
                      <td colSpan={table.getVisibleLeafColumns().length} className="px-md py-md">
                        <ShimmerBar className="h-6 w-full" />
                      </td>
                    </tr>
                  ))
                ) : tableRows.length === 0 ? (
                  <tr>
                    <td
                      colSpan={table.getVisibleLeafColumns().length}
                      className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted"
                    >
                      No backup or restore history entries match your active filters.
                    </td>
                  </tr>
                ) : (
                  tableRows.map((row) => (
                    <tr
                      key={row.id}
                      className="hover:bg-surface-subtle/60 table-row-interactive"
                    >
                      {row.getVisibleCells().map((cell) => (
                        <td key={cell.id} className="px-md py-md align-middle">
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
            totalFilteredCount={totalHistoryCount}
            pageCount={totalPageCount}
            onPageIndexChange={(nextPageIndex) =>
              setPagination((prev) => ({ ...prev, pageIndex: nextPageIndex }))
            }
            onPageSizeChange={(nextPageSize) =>
              setPagination({ pageIndex: 0, pageSize: nextPageSize })
            }
          />
        </div>
      </section>

      <RestoreConfirmModal
        isOpen={isConfirmModalOpen}
        onClose={() => {
          if (!isRestoring) {
            setIsConfirmModalOpen(false);
          }
        }}
        onConfirm={handleExecuteRestore}
        databaseName={activeDatabaseName}
        confirmationPhrase={confirmationPhrase}
        sourceLabel={restoreSourceLabel}
        reason={restoreReason.trim()}
        isSubmitting={isRestoring}
      />

      <ConfirmDeleteModal
        isOpen={deleteTarget !== null}
        onClose={() => {
          if (!isDeletingBackup) {
            setDeleteTarget(null);
          }
        }}
        onConfirm={handleConfirmSingleDelete}
        entityLabel={deleteTarget?.fileName ?? 'Database Snapshot'}
        entityIdentifier={deleteTarget ? normalizeOperation(deleteTarget.operation) : undefined}
        title="Delete Database Backup Snapshot"
        warningMessage="This permanently removes the backup history entry and deletes the associated .bak snapshot file from server storage (unless referenced by another snapshot). This action is logged to the HIPAA Activity Audit Trail."
        confirmButtonLabel="Delete Backup"
        isSubmitting={isDeletingBackup}
      />

      <ConfirmDeleteModal
        isOpen={isBulkDeleteOpen}
        onClose={() => {
          if (!isDeletingBackup) {
            setIsBulkDeleteOpen(false);
          }
        }}
        onConfirm={handleConfirmBulkDelete}
        entityLabel={`${selectedHistoryRows.length} selected backup record(s)`}
        title="Delete Selected Database Backups"
        warningMessage="This permanently removes the selected backup history entries and deletes their unreferenced .bak snapshot files from server storage while preserving newer snapshots. Recorded permanently in Activity Audit."
        confirmButtonLabel={`Delete ${selectedHistoryRows.length} Backup(s)`}
        isSubmitting={isDeletingBackup}
      />
    </div>
  );
}
