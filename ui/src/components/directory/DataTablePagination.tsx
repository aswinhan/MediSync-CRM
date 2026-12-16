import { CustomSelect } from '../ui/CustomSelect';

export interface DataTablePaginationProps {
  pageIndex: number;
  pageSize: number;
  totalFilteredCount: number;
  pageCount: number;
  onPageIndexChange: (nextPageIndex: number) => void;
  onPageSizeChange: (nextPageSize: number) => void;
}

const PAGE_SIZE_OPTIONS = [
  { value: '10', label: '10' },
  { value: '25', label: '25' },
  { value: '50', label: '50' },
  { value: '100', label: '100' },
] as const;

export function DataTablePagination({
  pageIndex,
  pageSize,
  totalFilteredCount,
  pageCount,
  onPageIndexChange,
  onPageSizeChange,
}: DataTablePaginationProps) {
  const safePageCount = Math.max(1, pageCount);
  const startRow = totalFilteredCount === 0 ? 0 : pageIndex * pageSize + 1;
  const endRow = Math.min(totalFilteredCount, (pageIndex + 1) * pageSize);

  const pageNumbers = Array.from(
    { length: safePageCount },
    (_unused, index) => index,
  );

  return (
    <div className="px-3 sm:px-md py-sm border-t border-border-subtle bg-surface flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
      <div className="flex flex-wrap items-center justify-between sm:justify-start gap-3 sm:gap-md">
        <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
          Showing {startRow}–{endRow} of {totalFilteredCount}
        </span>

        <div className="flex items-center gap-xs text-body-sm text-on-surface-muted">
          <span>Rows per page:</span>
          <div className="w-20.5">
            <CustomSelect
              compact
              searchable={false}
              ariaLabel="Rows per page"
              options={PAGE_SIZE_OPTIONS}
              value={String(pageSize)}
              onChange={(nextValue) => onPageSizeChange(Number(nextValue))}
            />
          </div>
        </div>
      </div>

      <div className="flex flex-wrap items-center justify-end gap-xs">
        <button
          type="button"
          disabled={pageIndex <= 0}
          onClick={() => onPageIndexChange(pageIndex - 1)}
          className="h-8 px-sm rounded-md border border-border bg-surface-input hover:bg-surface-subtle text-on-surface font-label text-label-md transition-colors disabled:border-border-subtle disabled:bg-surface-subtle disabled:text-on-surface-muted disabled:cursor-not-allowed"
        >
          Prev
        </button>

        {pageNumbers.map((pageNumber) => {
          const isCurrent = pageNumber === pageIndex;
          return (
            <button
              key={pageNumber}
              type="button"
              aria-current={isCurrent ? 'page' : undefined}
              onClick={() => onPageIndexChange(pageNumber)}
              className={
                isCurrent
                  ? 'size-8 rounded-md bg-primary text-on-primary font-label text-label-md tabular-nums'
                  : 'size-8 rounded-md border border-border-subtle bg-surface-input hover:bg-surface-subtle text-on-surface font-label text-label-md tabular-nums'
              }
            >
              {pageNumber + 1}
            </button>
          );
        })}

        <button
          type="button"
          disabled={pageIndex + 1 >= safePageCount}
          onClick={() => onPageIndexChange(pageIndex + 1)}
          className="h-8 px-sm rounded-md border border-border bg-surface-input hover:bg-surface-subtle text-on-surface font-label text-label-md transition-colors disabled:border-border-subtle disabled:bg-surface-subtle disabled:text-on-surface-muted disabled:cursor-not-allowed"
        >
          Next
        </button>
      </div>
    </div>
  );
}
