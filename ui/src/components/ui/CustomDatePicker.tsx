import {
  forwardRef,
  useCallback,
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
  type ChangeEventHandler,
  type ClipboardEvent,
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
import {
  formatIsoDateLocal,
  formatIsoToUsDate,
  parseIsoDateLocal,
  parseUsDateToIso,
} from '../../utils/dateFormat';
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
  placeholder = 'MM/DD/YYYY',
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
  const inputWrapperRef = useRef<HTMLDivElement>(null);
  const dialogRef = useRef<HTMLDivElement>(null);

  const selectedDate = parseIsoDateLocal(value);
  const todayIso = formatIsoDateLocal(new Date());

  const [inputText, setInputText] = useState<string>(() =>
    formatIsoToUsDate(value),
  );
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

  useEffect(() => {
    setInputText(formatIsoToUsDate(value));
  }, [value]);

  const updateDialogPosition = useCallback(() => {
    setPortalStyle(
      computePortalPosition(inputWrapperRef.current, {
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

    const baseDate = parseIsoDateLocal(value) ?? new Date();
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
      const cellIso = formatIsoDateLocal(cellDate);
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
    setInputText(formatIsoToUsDate(nextIso));
    onChange?.(nextIso);
    setIsOpen(false);
    onBlur?.();
  }

  function handleTextChange(rawValue: string) {
    // Support pasted ISO YYYY-MM-DD directly
    if (/^\d{4}-\d{1,2}-\d{1,2}$/.test(rawValue.trim())) {
      const isoFromRaw = parseUsDateToIso(rawValue.trim());
      if (isoFromRaw) {
        setInputText(formatIsoToUsDate(isoFromRaw));
        onChange?.(isoFromRaw);
        return;
      }
    }

    const sanitized = rawValue.replace(/[^\d/]/g, '');
    let formatted = sanitized;

    if (/^\d{8}$/.test(sanitized)) {
      formatted = `${sanitized.slice(0, 2)}/${sanitized.slice(2, 4)}/${sanitized.slice(4, 8)}`;
    } else if (
      sanitized.length > inputText.length &&
      (/^\d{2}$/.test(sanitized) || /^\d{2}\/\d{2}$/.test(sanitized))
    ) {
      formatted = `${sanitized}/`;
    }

    if (formatted.length > 10) {
      formatted = formatted.slice(0, 10);
    }

    setInputText(formatted);

    if (!formatted.trim()) {
      onChange?.('');
      return;
    }

    const parsedIso = parseUsDateToIso(formatted);
    if (parsedIso) {
      onChange?.(parsedIso);
    }
  }

  function handleTextPaste(event: ClipboardEvent<HTMLInputElement>) {
    const pasted = event.clipboardData.getData('text').trim();
    if (!pasted) {
      return;
    }
    const parsedIso = parseUsDateToIso(pasted);
    if (parsedIso) {
      event.preventDefault();
      setInputText(formatIsoToUsDate(parsedIso));
      onChange?.(parsedIso);
    }
  }

  function handleInputBlur(relatedTarget: EventTarget | null) {
    const relatedEl = relatedTarget as Element | null;
    if (
      relatedEl &&
      (rootRef.current?.contains(relatedEl) ||
        dialogRef.current?.contains(relatedEl))
    ) {
      return;
    }

    const trimmed = inputText.trim();
    if (!trimmed) {
      if (value) {
        onChange?.('');
      }
      onBlur?.();
      return;
    }

    const parsedIso = parseUsDateToIso(trimmed);
    if (parsedIso) {
      setInputText(formatIsoToUsDate(parsedIso));
      if (parsedIso !== value) {
        onChange?.(parsedIso);
      }
    } else {
      setInputText(formatIsoToUsDate(value));
    }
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

      <div ref={inputWrapperRef} className="relative flex items-center">
        <input
          type="text"
          id={controlId}
          inputMode="numeric"
          maxLength={10}
          disabled={isDisabled}
          readOnly={isFormulaReadOnly}
          value={inputText}
          placeholder={placeholder}
          aria-label={ariaLabel ?? label ?? placeholder}
          aria-invalid={hasError}
          aria-describedby={
            hasError ? errorId : helperText ? helperId : undefined
          }
          onChange={(event) => handleTextChange(event.target.value)}
          onPaste={handleTextPaste}
          onBlur={(event) => handleInputBlur(event.relatedTarget)}
          onKeyDown={(event) => {
            if (event.key === 'ArrowDown' && !isDisabled && !isOpen) {
              event.preventDefault();
              setIsOpen(true);
            }
          }}
          className={[
            'w-full rounded-md border pl-3 pr-14 transition-colors duration-150 focus:outline-none tabular-nums',
            compact ? 'h-9 text-body-sm' : 'h-9.5 text-body-md',
            isFormulaReadOnly
              ? 'bg-surface-subtle text-on-surface-muted border-border-subtle cursor-not-allowed'
              : 'bg-surface-input text-on-surface border-border placeholder:text-on-surface-muted hover:border-primary/60 focus:border-primary focus:ring-2 focus:ring-primary/20 disabled:bg-surface-subtle disabled:text-on-surface-muted disabled:cursor-not-allowed',
            hasError
              ? 'border-error focus:border-error focus:ring-error/20'
              : '',
            className,
          ]
            .filter(Boolean)
            .join(' ')}
        />

        <div className="absolute right-2 flex items-center gap-1 text-on-surface-muted shrink-0">
          {inputText && !isDisabled && (
            <button
              type="button"
              tabIndex={-1}
              aria-label="Clear date"
              onClick={() => {
                setInputText('');
                onChange?.('');
                onBlur?.();
              }}
              className="p-0.5 rounded hover:bg-surface-subtle hover:text-on-surface"
            >
              <X className="size-3.5" aria-hidden="true" />
            </button>
          )}
          {isFormulaReadOnly ? (
            <Lock className="size-4" aria-hidden="true" />
          ) : (
            <button
              type="button"
              disabled={isDisabled}
              aria-haspopup="dialog"
              aria-expanded={isOpen}
              aria-label={`Open calendar for ${ariaLabel ?? label ?? 'date'}`}
              onClick={() => {
                if (!isDisabled) {
                  setIsOpen((prev) => !prev);
                }
              }}
              className="p-0.5 rounded hover:bg-surface-subtle hover:text-on-surface disabled:opacity-50"
            >
              <Calendar
                className={`size-4 ${isOpen ? 'text-primary' : ''}`}
                aria-hidden="true"
              />
            </button>
          )}
        </div>
      </div>

      {isOpen &&
        typeof document !== 'undefined' &&
        createPortal(
          <div
            ref={dialogRef}
            role="dialog"
            aria-label="Select date"
            data-medisync-select-portal="true"
            style={{ ...portalStyle, width: 'min(296px, calc(100vw - 1.5rem))' }}
            className="rounded-popover border border-border bg-surface p-3 shadow-overlay flex flex-col gap-2.5 overflow-visible animate-popover-in origin-top"
          >
          {/* Calendar Header with Month / Year Selectors */}
          <div className="flex items-center justify-between gap-1.5">
            <button
              type="button"
              onClick={handlePrevMonth}
              aria-label="Previous month"
              className="size-7.5 rounded-md border border-border-subtle bg-surface-input hover:bg-surface-subtle text-on-surface flex items-center justify-center shrink-0"
            >
              <ChevronLeft className="size-4" aria-hidden="true" />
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
              className="size-7.5 rounded-md border border-border-subtle bg-surface-input hover:bg-surface-subtle text-on-surface flex items-center justify-center shrink-0"
            >
              <ChevronRight className="size-4" aria-hidden="true" />
            </button>
          </div>

          {/* Weekday Row */}
          <div className="grid grid-cols-7 gap-1 text-center">
            {WEEKDAY_LABELS.map((dayName) => (
              <span
                key={dayName}
                className="font-label text-micro uppercase text-on-surface-muted py-1"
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
                  'h-8 rounded-md text-body-sm tabular-nums flex items-center justify-center transition-colors duration-100',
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
      placeholder = 'MM/DD/YYYY',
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
