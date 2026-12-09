import {
  forwardRef,
  useCallback,
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
  type ChangeEventHandler,
  type CSSProperties,
  type FocusEventHandler,
  type InputHTMLAttributes,
} from 'react';
import { createPortal } from 'react-dom';
import {
  Calendar,
  ChevronLeft,
  ChevronRight,
  Lock,
  X,
} from 'lucide-react';
import { CustomSelect } from './CustomSelect';
import { computePortalPosition } from './portalPosition';

const MONTH_OPTIONS = [
  { value: '0', label: 'January' },
  { value: '1', label: 'February' },
  { value: '2', label: 'March' },
  { value: '3', label: 'April' },
  { value: '4', label: 'May' },
  { value: '5', label: 'June' },
  { value: '6', label: 'July' },
  { value: '7', label: 'August' },
  { value: '8', label: 'September' },
  { value: '9', label: 'October' },
  { value: '10', label: 'November' },
  { value: '11', label: 'December' },
] as const;

const WEEKDAY_LABELS = ['Su', 'Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa'] as const;

const YEAR_OPTIONS = Array.from({ length: 101 }, (_, index) => {
  const year = 1940 + index;
  return { value: String(year), label: String(year) };
});

function formatIsoDate(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

function parseIsoDate(isoDate?: string): Date | null {
  if (!isoDate || !/^\d{4}-\d{2}-\d{2}$/.test(isoDate)) {
    return null;
  }
  const [y, m, d] = isoDate.split('-').map(Number);
  if (y === undefined || m === undefined || d === undefined) {
    return null;
  }
  const parsed = new Date(y, m - 1, d);
  if (
    parsed.getFullYear() !== y ||
    parsed.getMonth() !== m - 1 ||
    parsed.getDate() !== d
  ) {
    return null;
  }
  return parsed;
}

export interface CustomDatePickerProps {
  label?: string;
  required?: boolean;
  value?: string;
  onChange?: (nextIsoDate: string) => void;
  onBlur?: () => void;
  placeholder?: string;
  helperText?: string;
  errorMessage?: string;
  disabled?: boolean;
  isFormulaReadOnly?: boolean;
  compact?: boolean;
  ariaLabel?: string;
  id?: string;
  containerClassName?: string;
  className?: string;
}

export function CustomDatePicker({
  label,
  required = false,
  value = '',
  onChange,
  onBlur,
  placeholder = 'YYYY-MM-DD',
  helperText,
  errorMessage,
  disabled = false,
  isFormulaReadOnly = false,
  compact = false,
  ariaLabel,
  id,
  containerClassName = '',
  className = '',
}: CustomDatePickerProps) {
  const generatedId = useId();
  const controlId = id ?? generatedId;
  const helperId = `${controlId}-helper`;
  const errorId = `${controlId}-error`;
  const rootRef = useRef<HTMLDivElement>(null);
  const triggerRef = useRef<HTMLButtonElement>(null);
  const dialogRef = useRef<HTMLDivElement>(null);

  const selectedDate = parseIsoDate(value);
  const todayIso = formatIsoDate(new Date());

  const [isOpen, setIsOpen] = useState(false);
  const [viewYear, setViewYear] = useState<number>(
    () => (selectedDate ?? new Date()).getFullYear(),
  );
  const [viewMonth, setViewMonth] = useState<number>(
    () => (selectedDate ?? new Date()).getMonth(),
  );
  const [portalStyle, setPortalStyle] = useState<CSSProperties>({
    position: 'fixed',
    top: 0,
    left: 0,
    zIndex: 9999,
  });

  const updateDialogPosition = useCallback(() => {
    setPortalStyle(
      computePortalPosition(triggerRef.current, {
        estimatedHeight: 360,
        minWidth: 296,
        matchTriggerWidth: false,
        align: 'left',
      }),
    );
  }, []);

  const isDisabled = Boolean(disabled || isFormulaReadOnly);
  const hasError = Boolean(errorMessage);

  useEffect(() => {
    if (!isOpen) {
      return;
    }

    updateDialogPosition();

    const baseDate = parseIsoDate(value) ?? new Date();
    setViewYear(baseDate.getFullYear());
    setViewMonth(baseDate.getMonth());

    function handleClickOutside(event: MouseEvent) {
      const target = event.target as Element | null;
      if (
        target &&
        !rootRef.current?.contains(target) &&
        !dialogRef.current?.contains(target) &&
        !target.closest?.('[data-medisync-select-portal="true"]')
      ) {
        setIsOpen(false);
        onBlur?.();
      }
    }

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        setIsOpen(false);
        onBlur?.();
      }
    }

    function handleViewportChange() {
      updateDialogPosition();
    }

    document.addEventListener('mousedown', handleClickOutside);
    document.addEventListener('keydown', handleKeyDown);
    window.addEventListener('scroll', handleViewportChange, true);
    window.addEventListener('resize', handleViewportChange);
    return () => {
      document.removeEventListener('mousedown', handleClickOutside);
      document.removeEventListener('keydown', handleKeyDown);
      window.removeEventListener('scroll', handleViewportChange, true);
      window.removeEventListener('resize', handleViewportChange);
    };
  }, [isOpen, value, onBlur, updateDialogPosition]);

  const calendarCells = useMemo(() => {
    const firstDayOfMonth = new Date(viewYear, viewMonth, 1);
    const startWeekday = firstDayOfMonth.getDay();
    const gridStartDate = new Date(viewYear, viewMonth, 1 - startWeekday);

    return Array.from({ length: 42 }, (_, index) => {
      const cellDate = new Date(
        gridStartDate.getFullYear(),
        gridStartDate.getMonth(),
        gridStartDate.getDate() + index,
      );
      const cellIso = formatIsoDate(cellDate);
      return {
        iso: cellIso,
        dayNumber: cellDate.getDate(),
        inCurrentMonth: cellDate.getMonth() === viewMonth,
        isToday: cellIso === todayIso,
        isSelected: cellIso === value,
      };
    });
  }, [viewYear, viewMonth, todayIso, value]);

  function handlePrevMonth() {
    if (viewMonth === 0) {
      setViewMonth(11);
      setViewYear((y) => y - 1);
    } else {
      setViewMonth((m) => m - 1);
    }
  }

  function handleNextMonth() {
    if (viewMonth === 11) {
      setViewMonth(0);
      setViewYear((y) => y + 1);
    } else {
      setViewMonth((m) => m + 1);
    }
  }

  function commitDate(nextIso: string) {
    onChange?.(nextIso);
    setIsOpen(false);
    onBlur?.();
  }

  return (
    <div
      ref={rootRef}
      className={`relative flex flex-col gap-xs ${containerClassName}`.trim()}
    >
      {label && (
        <label
          htmlFor={controlId}
          className="font-label text-label-lg text-on-surface flex items-center gap-1"
        >
          <span>{label}</span>
          {required && (
            <span className="text-error" aria-hidden="true">
              *
            </span>
          )}
        </label>
      )}

      <div className="relative flex items-center">
        <button
          ref={triggerRef}
          type="button"
          id={controlId}
          disabled={isDisabled}
          aria-haspopup="dialog"
          aria-expanded={isOpen}
          aria-label={ariaLabel ?? label ?? placeholder}
          aria-invalid={hasError}
          aria-describedby={
            hasError ? errorId : helperText ? helperId : undefined
          }
          onClick={() => {
            if (!isDisabled) {
              setIsOpen((prev) => !prev);
            }
          }}
          className={[
            'w-full rounded-[8px] border px-3 text-left flex items-center justify-between gap-2 transition-colors duration-150 focus:outline-none tabular-nums',
            compact ? 'h-[36px] text-body-sm' : 'h-[38px] text-body-md',
            isFormulaReadOnly
              ? 'bg-surface-subtle text-on-surface-muted border-border-subtle cursor-not-allowed'
              : 'bg-surface-input text-on-surface border-border hover:border-primary/60 focus:border-primary focus:ring-2 focus:ring-primary/20 disabled:bg-surface-subtle disabled:text-on-surface-muted disabled:cursor-not-allowed',
            hasError
              ? 'border-error focus:border-error focus:ring-error/20'
              : '',
            className,
          ]
            .filter(Boolean)
            .join(' ')}
        >
          <span className={value ? 'text-on-surface' : 'text-on-surface-muted'}>
            {value || placeholder}
          </span>

          <span className="flex items-center gap-1 text-on-surface-muted shrink-0">
            {value && !isDisabled && (
              <span
                role="button"
                tabIndex={-1}
                aria-label="Clear date"
                onClick={(event) => {
                  event.stopPropagation();
                  onChange?.('');
                }}
                className="p-0.5 rounded hover:bg-surface-subtle hover:text-on-surface"
              >
                <X className="h-3.5 w-3.5" aria-hidden="true" />
              </span>
            )}
            {isFormulaReadOnly ? (
              <Lock className="h-4 w-4" aria-hidden="true" />
            ) : (
              <Calendar
                className={`h-4 w-4 ${isOpen ? 'text-primary' : ''}`}
                aria-hidden="true"
              />
            )}
          </span>
        </button>
      </div>

      {isOpen &&
        typeof document !== 'undefined' &&
        createPortal(
          <div
            ref={dialogRef}
            role="dialog"
            aria-label="Select date"
            data-medisync-select-portal="true"
            style={{ ...portalStyle, width: 296 }}
            className="rounded-[10px] border border-border bg-surface p-3 shadow-[var(--shadow-overlay)] flex flex-col gap-2.5 overflow-visible"
          >
          {/* Calendar Header with Month / Year Selectors */}
          <div className="flex items-center justify-between gap-1.5">
            <button
              type="button"
              onClick={handlePrevMonth}
              aria-label="Previous month"
              className="w-[30px] h-[30px] rounded-md border border-border-subtle bg-surface-input hover:bg-surface-subtle text-on-surface flex items-center justify-center shrink-0"
            >
              <ChevronLeft className="h-4 w-4" aria-hidden="true" />
            </button>

            <div className="flex-1 grid grid-cols-2 gap-1.5 min-w-0">
              <CustomSelect
                compact
                searchable={false}
                options={MONTH_OPTIONS}
                value={String(viewMonth)}
                onChange={(next) => setViewMonth(Number(next))}
                ariaLabel="Select month"
              />
              <CustomSelect
                compact
                searchable
                options={YEAR_OPTIONS}
                value={String(viewYear)}
                onChange={(next) => setViewYear(Number(next))}
                ariaLabel="Select year"
              />
            </div>

            <button
              type="button"
              onClick={handleNextMonth}
              aria-label="Next month"
              className="w-[30px] h-[30px] rounded-md border border-border-subtle bg-surface-input hover:bg-surface-subtle text-on-surface flex items-center justify-center shrink-0"
            >
              <ChevronRight className="h-4 w-4" aria-hidden="true" />
            </button>
          </div>

          {/* Weekday Row */}
          <div className="grid grid-cols-7 gap-1 text-center">
            {WEEKDAY_LABELS.map((dayName) => (
              <span
                key={dayName}
                className="font-label text-[11px] uppercase text-on-surface-muted py-1"
              >
                {dayName}
              </span>
            ))}
          </div>

          {/* 6-Week Day Grid */}
          <div className="grid grid-cols-7 gap-1">
            {calendarCells.map((cell) => (
              <button
                key={cell.iso}
                type="button"
                onClick={() => commitDate(cell.iso)}
                className={[
                  'h-[32px] rounded-md text-body-sm tabular-nums flex items-center justify-center transition-colors duration-100',
                  cell.isSelected
                    ? 'bg-primary text-on-primary font-label'
                    : cell.isToday
                      ? 'border border-primary text-primary font-label hover:bg-primary-subtle'
                      : cell.inCurrentMonth
                        ? 'text-on-surface hover:bg-primary-subtle/60'
                        : 'text-on-surface-muted/50 hover:bg-surface-subtle/50',
                ].join(' ')}
              >
                {cell.dayNumber}
              </button>
            ))}
          </div>

          {/* Footer: Today & Clear */}
          <div className="pt-2 border-t border-border-subtle flex items-center justify-between gap-2">
            <button
              type="button"
              onClick={() => commitDate(todayIso)}
              className="px-2.5 py-1 rounded-md bg-primary-subtle text-on-primary-subtle hover:bg-primary hover:text-on-primary font-label text-label-sm transition-colors duration-150"
            >
              Today
            </button>
            <button
              type="button"
              onClick={() => commitDate('')}
              className="px-2.5 py-1 rounded-md border border-border-subtle bg-surface-input text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle font-label text-label-sm transition-colors duration-150"
            >
              Clear
            </button>
          </div>
        </div>,
        document.body,
        )}

      {hasError ? (
        <p id={errorId} role="alert" className="font-body text-body-sm text-error">
          {errorMessage}
        </p>
      ) : helperText ? (
        <p id={helperId} className="font-body text-body-sm text-on-surface-muted">
          {helperText}
        </p>
      ) : null}
    </div>
  );
}

export interface FormDatePickerProps
  extends Omit<InputHTMLAttributes<HTMLInputElement>, 'type'> {
  label: string;
  helperText?: string;
  errorMessage?: string;
  isFormulaReadOnly?: boolean;
  containerClassName?: string;
  onChange?: ChangeEventHandler<HTMLInputElement>;
  onBlur?: FocusEventHandler<HTMLInputElement>;
}

/**
 * Drop-in React Hook Form wrapper for CustomDatePicker supporting `{...register(...)}` as well as controlled `value`/`onChange`.
 */
export const FormDatePicker = forwardRef<HTMLInputElement, FormDatePickerProps>(
  function FormDatePicker(
    {
      label,
      required = false,
      helperText,
      errorMessage,
      isFormulaReadOnly = false,
      containerClassName = '',
      className = '',
      disabled,
      id,
      name,
      value,
      defaultValue,
      onChange,
      onBlur,
      placeholder = 'YYYY-MM-DD',
    },
    forwardedRef,
  ) {
    const internalInputRef = useRef<HTMLInputElement | null>(null);
    const [displayValue, setDisplayValue] = useState<string>(() =>
      typeof value === 'string'
        ? value
        : typeof defaultValue === 'string'
          ? defaultValue
          : '',
    );

    useEffect(() => {
      if (typeof value === 'string') {
        setDisplayValue(value);
      } else if (internalInputRef.current) {
        setDisplayValue(internalInputRef.current.value);
      }
    }, [value]);

    function handleDateChange(nextIso: string) {
      setDisplayValue(nextIso);
      if (internalInputRef.current) {
        internalInputRef.current.value = nextIso;
        onChange?.({
          target: internalInputRef.current,
          currentTarget: internalInputRef.current,
        } as unknown as React.ChangeEvent<HTMLInputElement>);
      }
    }

    function handleDateBlur() {
      if (internalInputRef.current) {
        onBlur?.({
          target: internalInputRef.current,
          currentTarget: internalInputRef.current,
        } as unknown as React.FocusEvent<HTMLInputElement>);
      }
    }

    return (
      <div className={containerClassName}>
        <input
          type="hidden"
          name={name}
          defaultValue={typeof defaultValue === 'string' ? defaultValue : undefined}
          ref={(element) => {
            internalInputRef.current = element;
            if (element && typeof value === 'string') {
              element.value = value;
            }
            if (element && element.value !== displayValue && typeof value !== 'string') {
              setDisplayValue(element.value);
            }
            if (typeof forwardedRef === 'function') {
              forwardedRef(element);
            } else if (forwardedRef) {
              forwardedRef.current = element;
            }
          }}
        />
        <CustomDatePicker
          id={id}
          label={label}
          required={required}
          value={typeof value === 'string' ? value : displayValue}
          onChange={handleDateChange}
          onBlur={handleDateBlur}
          placeholder={placeholder}
          helperText={helperText}
          errorMessage={errorMessage}
          disabled={disabled}
          isFormulaReadOnly={isFormulaReadOnly}
          className={className}
        />
      </div>
    );
  },
);
