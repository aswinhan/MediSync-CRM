import { useMemo, useRef, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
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
  Columns3,
  Download,
  Plus,
  Search,
  X,
} from 'lucide-react';
import { DataTablePagination } from '../../components/directory';
import {
  AnchoredPortalMenu,
  Button,
  CustomCheckbox,
  CustomSelect,
  FormInput,
  SlideOverDrawer,
  StatusBadge,
  TOAST_VARIANT,
  useToast,
} from '../../components/ui';
import { MASTER_DATA_QUERY_KEY } from '../../hooks/useMasterData';
import { extractApiErrorMessage } from '../../services/apiClient';
import {
  moduleApi,
  type MasterPicklistItemDto,
  type UpsertMasterPicklistItemRequest,
} from '../../services/moduleApi';
import { BADGE_VARIANT, BUTTON_SIZE, BUTTON_VARIANT } from '../../types/constants';
import { exportRecordsAsCsv, exportRecordsAsJson } from '../../utils/exportHelpers';
import { PERMISSION_KEY, useAuth } from '../auth';

interface MasterDataForm {
  category: string;
  label: string;
}

interface MasterDataExportRow {
  category: string;
  label: string;
  status: string;
}

const EMPTY_FORM: MasterDataForm = { category: '', label: '' };
const NEW_CATEGORY_OPTION = '__new_category__';

const masterDataTableFeatures = tableFeatures({
  columnVisibilityFeature,
  rowSelectionFeature,
  rowSortingFeature,
});

const columnHelper = createColumnHelper<
  typeof masterDataTableFeatures,
  MasterPicklistItemDto
>();

const STATUS_FILTER_OPTIONS = [
  { value: 'ALL', label: 'All statuses' },
  { value: 'Active', label: 'Active' },
  { value: 'Inactive', label: 'Inactive' },
] as const;

const COLUMN_LABEL_MAP: Record<string, string> = {
  category: 'Category',
  label: 'Label',
  isActive: 'Status',
};

export function MasterDataPage() {
  const queryClient = useQueryClient();
  const canManageMasterData = useAuth().hasPermission(PERMISSION_KEY.MASTER_DATA_MANAGE);
  const [form, setForm] = useState<MasterDataForm>(EMPTY_FORM);
  const [editingItem, setEditingItem] = useState<MasterPicklistItemDto | null>(null);
  const [isCreatingCategory, setIsCreatingCategory] = useState(false);
  const [isDrawerOpen, setIsDrawerOpen] = useState(false);
  const [errorMessage, setErrorMessage] = useState('');
  const { showToast } = useToast();
  const [searchQuery, setSearchQuery] = useState('');
  const [categoryFilter, setCategoryFilter] = useState('ALL');
  const [statusFilter, setStatusFilter] = useState('ALL');
  const [sorting, setSorting] = useState<SortingState>([{ id: 'label', desc: false }]);
  const [pagination, setPagination] = useState<PaginationState>({ pageIndex: 0, pageSize: 10 });
  const [columnVisibility, setColumnVisibility] = useState<ColumnVisibilityState>({});
  const [rowSelection, setRowSelection] = useState<RowSelectionState>({});
  const [isColumnsMenuOpen, setIsColumnsMenuOpen] = useState(false);
  const [isExportMenuOpen, setIsExportMenuOpen] = useState(false);
  const columnsMenuRef = useRef<HTMLDivElement | null>(null);
  const exportMenuRef = useRef<HTMLDivElement | null>(null);

  const dataQuery = useQuery({
    queryKey: [...MASTER_DATA_QUERY_KEY, 'admin'],
    queryFn: async () => (await moduleApi.getAllMasterData()).data,
  });

  const invalidateMasterData = async () => {
    await queryClient.invalidateQueries({ queryKey: MASTER_DATA_QUERY_KEY });
    await queryClient.invalidateQueries({ queryKey: [...MASTER_DATA_QUERY_KEY, 'admin'] });
  };

  const saveMutation = useMutation({
    mutationFn: async (request: UpsertMasterPicklistItemRequest) => editingItem
      ? moduleApi.updateMasterPicklistItem(editingItem.id, request)
      : moduleApi.createMasterPicklistItem(request),
    onSuccess: async () => {
      await invalidateMasterData();
      setEditingItem(null);
      setForm(EMPTY_FORM);
      setIsDrawerOpen(false);
      setErrorMessage('');
      showToast('Picklist item saved successfully.', TOAST_VARIANT.SUCCESS);
    },
    onError: (error: unknown) => setErrorMessage(extractApiErrorMessage(error, 'Could not save master data.')),
  });

  const toggleMutation = useMutation({
    mutationFn: (id: string) => moduleApi.toggleMasterPicklistItem(id),
    onSuccess: async () => {
      await invalidateMasterData();
      setErrorMessage('');
      showToast('Picklist item status updated.', TOAST_VARIANT.SUCCESS);
    },
    onError: (error: unknown) => setErrorMessage(extractApiErrorMessage(error, 'Could not update the master-data item.')),
  });

  const categories = useMemo(
    () => [...new Set((dataQuery.data ?? []).map((group) => group.category))]
      .sort((left, right) => left.localeCompare(right, undefined, { sensitivity: 'base' })),
    [dataQuery.data],
  );
  const categoryFilterOptions = useMemo(
    () => [{ value: 'ALL', label: 'All categories' }, ...categories.map((category) => ({ value: category, label: category }))],
    [categories],
  );
  const categoryFormOptions = useMemo(
    () => [...categories.map((category) => ({ value: category, label: category })), { value: NEW_CATEGORY_OPTION, label: 'Add a new category...' }],
    [categories],
  );
  const items = useMemo(
    () => (dataQuery.data ?? []).flatMap((group) => group.items),
    [dataQuery.data],
  );
  const filteredItems = useMemo(() => {
    const normalizedSearch = searchQuery.trim().toLocaleLowerCase();
    return items
      .filter((item) => {
        const matchesSearch = !normalizedSearch ||
          item.label.toLocaleLowerCase().includes(normalizedSearch) ||
          item.category.toLocaleLowerCase().includes(normalizedSearch);
        const matchesCategory = categoryFilter === 'ALL' || item.category === categoryFilter;
        const matchesStatus = statusFilter === 'ALL' ||
          (statusFilter === 'Active' ? item.isActive : !item.isActive);
        return matchesSearch && matchesCategory && matchesStatus;
      })
      .sort((left, right) => left.label.localeCompare(right.label, undefined, { sensitivity: 'base' }));
  }, [items, searchQuery, categoryFilter, statusFilter]);
  const selectedItems = useMemo(
    () => filteredItems.filter((item) => Boolean(rowSelection[item.id])),
    [filteredItems, rowSelection],
  );

  function toExportRows(source: readonly MasterPicklistItemDto[]): MasterDataExportRow[] {
    return source.map((item) => ({
      category: item.category,
      label: item.label,
      status: item.isActive ? 'Active' : 'Inactive',
    }));
  }

  const columns = useMemo(
    () => columnHelper.columns([
      columnHelper.display({
        id: 'select',
        enableHiding: false,
        header: ({ table }) => (
          <CustomCheckbox
            aria-label="Select all picklist items"
            checked={table.getIsAllRowsSelected()}
            indeterminate={table.getIsSomeRowsSelected() && !table.getIsAllRowsSelected()}
            onChange={table.getToggleAllRowsSelectedHandler()}
          />
        ),
        cell: ({ row }) => (
          <CustomCheckbox
            aria-label={`Select ${row.original.label}`}
            checked={row.getIsSelected()}
            onChange={row.getToggleSelectedHandler()}
          />
        ),
      }),
      columnHelper.accessor('category', {
        header: 'Category',
        cell: ({ row }) => <span className="font-label text-label-md text-on-surface">{row.original.category}</span>,
      }),
      columnHelper.accessor('label', {
        header: 'Label',
        sortFn: (rowA, rowB, columnId) => rowA.getValue<string>(columnId).localeCompare(
          rowB.getValue<string>(columnId),
          undefined,
          { sensitivity: 'base' },
        ),
        cell: ({ row }) => <span className="font-body text-body-md text-on-surface">{row.original.label}</span>,
      }),
      columnHelper.accessor('isActive', {
        header: 'Status',
        cell: ({ row }) => (
          <StatusBadge
            variant={row.original.isActive ? BADGE_VARIANT.VERIFIED : BADGE_VARIANT.NEUTRAL}
            label={row.original.isActive ? 'Active' : 'Inactive'}
          />
        ),
      }),
      columnHelper.display({
        id: 'actions',
        enableHiding: false,
        header: () => <span className="block text-right">Actions</span>,
        cell: ({ row }) => (
          <div className="flex items-center justify-end gap-xs">
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              size={BUTTON_SIZE.SM}
              disabled={!canManageMasterData}
              onClick={() => beginEdit(row.original)}
            >
              Edit
            </Button>
            <Button
              variant={BUTTON_VARIANT.GHOST}
              size={BUTTON_SIZE.SM}
              disabled={!canManageMasterData || toggleMutation.isPending}
              onClick={() => toggleMutation.mutate(row.original.id)}
            >
              {row.original.isActive ? 'Deactivate' : 'Activate'}
            </Button>
          </div>
        ),
      }),
    ]),
    [canManageMasterData, toggleMutation.isPending],
  );

  const table = useTable({
    features: masterDataTableFeatures,
    columns,
    data: filteredItems,
    getRowId: (item) => item.id,
    state: { sorting, columnVisibility, rowSelection },
    onSortingChange: (updater) => {
      setSorting(updater);
      setPagination((previous) => ({ ...previous, pageIndex: 0 }));
    },
    onColumnVisibilityChange: setColumnVisibility,
    onRowSelectionChange: setRowSelection,
  });

  const pageCount = Math.max(1, Math.ceil(filteredItems.length / pagination.pageSize));
  const pageIndex = Math.min(pagination.pageIndex, pageCount - 1);
  const tableRows = table.getRowModel().rows.slice(
    pageIndex * pagination.pageSize,
    (pageIndex + 1) * pagination.pageSize,
  );

  function submitForm(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setErrorMessage('');
    saveMutation.mutate({ category: form.category.trim(), label: form.label.trim() });
  }

  function beginCreate() {
    setEditingItem(null);
    setForm(EMPTY_FORM);
    setIsCreatingCategory(false);
    setErrorMessage('');
    setIsDrawerOpen(true);
  }

  function beginEdit(item: MasterPicklistItemDto) {
    setEditingItem(item);
    setForm({ category: item.category, label: item.label });
    setIsCreatingCategory(false);
    setErrorMessage('');
    setIsDrawerOpen(true);
  }

  function closeDrawer() {
    setIsDrawerOpen(false);
    setEditingItem(null);
    setForm(EMPTY_FORM);
    setIsCreatingCategory(false);
    setErrorMessage('');
  }

  function clearFilters() {
    setSearchQuery('');
    setCategoryFilter('ALL');
    setStatusFilter('ALL');
    setPagination((previous) => ({ ...previous, pageIndex: 0 }));
  }

  function exportCsv(isSelectedOnly = false) {
    const source = isSelectedOnly || selectedItems.length > 0 ? selectedItems : filteredItems;
    if (isSelectedOnly && source.length === 0) {
      showToast('Select one or more picklist items to export selected records.', TOAST_VARIANT.WARNING);
      setIsExportMenuOpen(false);
      return;
    }
    exportRecordsAsCsv('medisync-master-data.csv', toExportRows(source), [
      { key: 'category', header: 'Category' },
      { key: 'label', header: 'Label' },
      { key: 'status', header: 'Status' },
    ]);
    setIsExportMenuOpen(false);
    showToast(
      `Exported ${source.length} ${selectedItems.length > 0 ? 'selected ' : ''}picklist item(s) to CSV.`,
      TOAST_VARIANT.SUCCESS,
    );
  }

  function exportJson(isSelectedOnly = false) {
    const source = isSelectedOnly || selectedItems.length > 0 ? selectedItems : filteredItems;
    if (isSelectedOnly && source.length === 0) {
      showToast('Select one or more picklist items to export selected records.', TOAST_VARIANT.WARNING);
      setIsExportMenuOpen(false);
      return;
    }
    exportRecordsAsJson('medisync-master-data.json', toExportRows(source));
    setIsExportMenuOpen(false);
    showToast(
      `Exported ${source.length} ${selectedItems.length > 0 ? 'selected ' : ''}picklist item(s) to JSON.`,
      TOAST_VARIANT.SUCCESS,
    );
  }

  return (
    <div className="flex flex-col gap-lg">
      <header className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-md">
        <div className="flex flex-col gap-xs">
          <h1 className="font-headline text-headline-display text-on-surface">Master Data</h1>
          <p className="font-body text-body-md text-on-surface-muted">
            Manage the credentialing picklists used throughout MediSync.
          </p>
        </div>
        {canManageMasterData && (
          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            leftIcon={<Plus className="size-4" aria-hidden="true" />}
            onClick={beginCreate}
          >
            Add Picklist Item
          </Button>
        )}
      </header>

      {errorMessage && <p role="alert" className="rounded-md border border-error/30 bg-error-subtle px-md py-sm text-body-sm text-on-error-subtle">{errorMessage}</p>}
      {dataQuery.isError && <p role="alert" className="rounded-md border border-error/30 bg-error-subtle px-md py-sm text-body-sm text-on-error-subtle">{extractApiErrorMessage(dataQuery.error, 'Could not load master data.')}</p>}

      <section aria-label="Master data picklist options" className="flex flex-col gap-md">
        <div className="rounded-lg border border-border-subtle bg-surface p-md flex flex-col gap-md">
          <div className="flex flex-wrap items-center justify-between gap-sm">
            <div className="flex items-center gap-sm">
              <div>
                <h2 className="font-headline text-headline-sm text-on-surface">Picklist Options</h2>
                <p className="font-body text-body-sm text-on-surface-muted">{filteredItems.length} matching option{filteredItems.length === 1 ? '' : 's'}</p>
              </div>
              {selectedItems.length > 0 && (
                <button
                  type="button"
                  onClick={() => setRowSelection({})}
                  className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md hover:opacity-90"
                >
                  <span>{selectedItems.length} selected</span>
                  <X className="size-3.5" aria-hidden="true" />
                </button>
              )}
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-sm">
            <div className="relative min-w-65 flex-1">
              <Search className="size-4.5 text-on-surface-muted absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" aria-hidden="true" />
              <input
                type="search"
                aria-label="Search master data"
                value={searchQuery}
                onChange={(event) => {
                  setSearchQuery(event.target.value);
                  setPagination((previous) => ({ ...previous, pageIndex: 0 }));
                }}
                placeholder="Search category or label..."
                className="w-full h-9.5 pl-9 pr-md rounded-md border border-border bg-surface-input text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
              />
            </div>
            <div className="w-52">
              <CustomSelect
                compact
                searchable={categories.length > 6}
                ariaLabel="Filter by category"
                options={categoryFilterOptions}
                value={categoryFilter}
                onChange={(value) => {
                  setCategoryFilter(value);
                  setPagination((previous) => ({ ...previous, pageIndex: 0 }));
                }}
              />
            </div>
            <div className="w-44">
              <CustomSelect
                compact
                searchable={false}
                ariaLabel="Filter by status"
                options={STATUS_FILTER_OPTIONS}
                value={statusFilter}
                onChange={(value) => {
                  setStatusFilter(value);
                  setPagination((previous) => ({ ...previous, pageIndex: 0 }));
                }}
              />
            </div>
            <Button variant={BUTTON_VARIANT.GHOST} onClick={clearFilters}>Clear Filters</Button>

            <div ref={columnsMenuRef} className="relative">
              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                aria-expanded={isColumnsMenuOpen}
                leftIcon={<Columns3 className="size-4" aria-hidden="true" />}
                onClick={() => {
                  setIsExportMenuOpen(false);
                  setIsColumnsMenuOpen((previous) => !previous);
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
                <span className="px-xs py-xs font-label text-label-md text-on-surface-muted uppercase">Visible Columns</span>
                {table.getAllLeafColumns().filter((column) => column.getCanHide()).map((column) => (
                  <label key={column.id} className="px-xs py-xs rounded-sm hover:bg-surface-subtle flex items-center gap-sm cursor-pointer font-body text-body-sm text-on-surface select-none">
                    <CustomCheckbox checked={column.getIsVisible()} onChange={column.getToggleVisibilityHandler()} />
                    <span>{COLUMN_LABEL_MAP[column.id] ?? column.id}</span>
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
                  setIsExportMenuOpen((previous) => !previous);
                }}
              >
                {selectedItems.length > 0 ? `Export (${selectedItems.length} selected)` : 'Export'}
              </Button>
              <AnchoredPortalMenu
                isOpen={isExportMenuOpen}
                onClose={() => setIsExportMenuOpen(false)}
                anchorRef={exportMenuRef}
                minWidth={220}
                align="right"
                className="p-xs flex flex-col"
              >
                <button type="button" onClick={() => exportCsv(false)} className="rounded-md px-sm py-sm text-left font-body text-body-sm text-on-surface hover:bg-surface-subtle">
                  {selectedItems.length > 0 ? `Export Selected CSV (${selectedItems.length})` : `Export Filtered CSV (${filteredItems.length})`}
                </button>
                <button type="button" onClick={() => exportJson(false)} className="rounded-md px-sm py-sm text-left font-body text-body-sm text-on-surface hover:bg-surface-subtle">
                  {selectedItems.length > 0 ? `Export Selected JSON (${selectedItems.length})` : `Export Filtered JSON (${filteredItems.length})`}
                </button>
                {selectedItems.length === 0 && (
                  <>
                    <div className="my-xs border-t border-border-subtle" />
                    <button type="button" onClick={() => exportCsv(true)} className="rounded-md px-sm py-sm text-left font-body text-body-sm text-on-surface-muted hover:bg-surface-subtle">
                      Export Selected Only (0 selected)
                    </button>
                  </>
                )}
              </AnchoredPortalMenu>
            </div>
          </div>
        </div>

        <div className="rounded-lg border border-border-subtle bg-surface overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-160 border-collapse text-left">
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
                          aria-sort={sortDirection === 'asc' ? 'ascending' : sortDirection === 'desc' ? 'descending' : 'none'}
                          className={header.id === 'actions' ? 'px-md font-label text-label-md uppercase text-on-surface-muted text-right' : 'px-md font-label text-label-md uppercase text-on-surface-muted'}
                        >
                          {header.isPlaceholder ? null : canSort ? (
                            <button type="button" onClick={header.column.getToggleSortingHandler()} className="inline-flex items-center gap-xs hover:text-on-surface transition-colors uppercase">
                              <table.FlexRender header={header} />
                              {sortDirection === 'asc' ? <ArrowUp className="size-3.5" aria-hidden="true" /> : sortDirection === 'desc' ? <ArrowDown className="size-3.5" aria-hidden="true" /> : <ArrowUpDown className="size-3.5 opacity-60" aria-hidden="true" />}
                            </button>
                          ) : <table.FlexRender header={header} />}
                        </th>
                      );
                    })}
                  </tr>
                ))}
              </thead>
              <tbody className="divide-y divide-border-subtle">
                {dataQuery.isLoading ? (
                  <tr><td colSpan={table.getVisibleLeafColumns().length} className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted">Loading master data...</td></tr>
                ) : tableRows.length === 0 ? (
                  <tr><td colSpan={table.getVisibleLeafColumns().length} className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted">No master-data options match your active filters.</td></tr>
                ) : tableRows.map((row) => (
                  <tr key={row.id} className="hover:bg-surface-subtle/60 transition-colors">
                    {row.getVisibleCells().map((cell) => (
                      <td key={cell.id} className="px-md py-md align-middle"><table.FlexRender cell={cell} /></td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <DataTablePagination
            pageIndex={pageIndex}
            pageSize={pagination.pageSize}
            totalFilteredCount={filteredItems.length}
            pageCount={pageCount}
            onPageIndexChange={(nextPageIndex) => setPagination((previous) => ({ ...previous, pageIndex: nextPageIndex }))}
            onPageSizeChange={(nextPageSize) => setPagination({ pageIndex: 0, pageSize: nextPageSize })}
          />
        </div>
      </section>

      <SlideOverDrawer
        isOpen={isDrawerOpen}
        onClose={closeDrawer}
        title={editingItem ? 'Edit Picklist Item' : 'Add Picklist Item'}
        widthClassName="max-w-3xl"
        footer={(
          <div className="flex w-full justify-end gap-sm">
            <Button variant={BUTTON_VARIANT.SECONDARY} onClick={closeDrawer}>Cancel</Button>
            <Button type="submit" form="master-data-form" variant={BUTTON_VARIANT.PRIMARY} isLoading={saveMutation.isPending}>
              Save Item
            </Button>
          </div>
        )}
      >
        <form id="master-data-form" className="flex flex-col gap-md" onSubmit={submitForm}>
          {errorMessage && <p role="alert" className="rounded-md border border-error/30 bg-error-subtle px-md py-sm text-body-sm text-on-error-subtle">{errorMessage}</p>}
          <CustomSelect
            label="Category"
            required
            options={categoryFormOptions}
            value={isCreatingCategory ? NEW_CATEGORY_OPTION : form.category}
            onChange={(value) => {
              if (value === NEW_CATEGORY_OPTION) {
                setIsCreatingCategory(true);
                setForm((current) => ({ ...current, category: '' }));
              } else {
                setIsCreatingCategory(false);
                setForm((current) => ({ ...current, category: value }));
              }
            }}
            placeholder="Select a category"
          />
          {isCreatingCategory && (
            <FormInput
              label="New Category"
              required
              maxLength={80}
              value={form.category}
              onChange={(event) => setForm((current) => ({ ...current, category: event.target.value }))}
              placeholder="Enter a new category"
            />
          )}
          <FormInput
            label="Label"
            required
            maxLength={160}
            value={form.label}
            onChange={(event) => setForm((current) => ({ ...current, label: event.target.value }))}
            placeholder="Enter the picklist label"
            helperText="The Code is generated automatically from the trimmed label."
          />
        </form>
      </SlideOverDrawer>
    </div>
  );
}
