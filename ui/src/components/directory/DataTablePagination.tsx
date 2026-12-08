export interface DataTablePaginationProps {
  pageIndex: number;
  pageSize: number;
  totalFilteredCount: number;
  pageCount: number;
  onPageIndexChange: (nextPageIndex: number) => void;
  onPageSizeChange: (nextPageSize: number) => void;
}

const PAGE_SIZE_OPTIONS: readonly number[] = [10, 25, 50, 100];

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
    <div className="px-md py-sm border-t border-border-subtle bg-surface flex flex-wrap items-center justify-between gap-md">
      <div className="flex items-center gap-md">
        <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
          Showing {startRow}–{endRow} of {totalFilteredCount}
        </span>

        <label className="flex items-center gap-xs text-body-sm text-on-surface-muted">
          <span>Rows per page:</span>
          <select
            aria-label="Rows per page"
            value={pageSize}
            onChange={(event) => onPageSizeChange(Number(event.target.value))}
            className="h-[32px] px-sm rounded-md border border-border bg-surface text-body-sm text-on-surface tabular-nums focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
          >
            {PAGE_SIZE_OPTIONS.map((optionSize) => (
              <option key={optionSize} value={optionSize}>
                {optionSize}
              </option>
            ))}
          </select>
        </label>
      </div>

      <div className="flex items-center gap-xs">
        <button
          type="button"
          disabled={pageIndex <= 0}
          onClick={() => onPageIndexChange(pageIndex - 1)}
          className="h-[32px] px-sm rounded-md border border-border bg-surface hover:bg-surface-subtle text-on-surface font-label text-label-md transition-colors disabled:border-border-subtle disabled:bg-surface-subtle disabled:text-on-surface-muted disabled:cursor-not-allowed"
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
                  ? 'w-[32px] h-[32px] rounded-md bg-primary-subtle text-on-primary-subtle font-label text-label-md tabular-nums'
                  : 'w-[32px] h-[32px] rounded-md border border-border-subtle bg-surface hover:bg-surface-subtle text-on-surface font-label text-label-md tabular-nums'
              }
            >
              {pageNumber + 1}
            </button>
          );
        })}

        <button
          type="button"
          disabled={pageIndex >= safePageCount - 1}
          onClick={() => onPageIndexChange(pageIndex + 1)}
          className="h-[32px] px-sm rounded-md border border-border bg-surface hover:bg-surface-subtle text-on-surface font-label text-label-md transition-colors disabled:border-border-subtle disabled:bg-surface-subtle disabled:text-on-surface-muted disabled:cursor-not-allowed"
        >
          Next
        </button>
      </div>
    </div>
  );
}
