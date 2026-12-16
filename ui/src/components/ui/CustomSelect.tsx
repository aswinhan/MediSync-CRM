import {
  useCallback,
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
  type CSSProperties,
  type KeyboardEvent as ReactKeyboardEvent,
} from 'react';
import { createPortal } from 'react-dom';
import { Check, ChevronDown, Lock, Search } from 'lucide-react';
import type { SelectOption } from './FormSelect';
import { computePortalPosition } from './portalPosition';

export interface CustomSelectProps<TValue extends string = string> {
  label?: string;
  required?: boolean;
  options: readonly SelectOption<TValue>[];
  value?: string;
  onChange?: (nextValue: string) => void;
  onBlur?: () => void;
  placeholder?: string;
  helperText?: string;
  errorMessage?: string;
  disabled?: boolean;
  isFormulaReadOnly?: boolean;
  searchable?: boolean;
  compact?: boolean;
  ariaLabel?: string;
  id?: string;
  containerClassName?: string;
  className?: string;
}

export function CustomSelect<TValue extends string = string>({
  label,
  required = false,
  options,
  value = '',
  onChange,
  onBlur,
  placeholder = 'Select option...',
  helperText,
  errorMessage,
  disabled = false,
  isFormulaReadOnly = false,
  searchable,
  compact = false,
  ariaLabel,
  id,
  containerClassName = '',
  className = '',
}: CustomSelectProps<TValue>) {
  const generatedId = useId();
  const controlId = id ?? generatedId;
  const helperId = `${controlId}-helper`;
  const errorId = `${controlId}-error`;
  const rootRef = useRef<HTMLDivElement>(null);
  const triggerRef = useRef<HTMLButtonElement>(null);
  const menuRef = useRef<HTMLDivElement>(null);
  const searchInputRef = useRef<HTMLInputElement>(null);

  const [isOpen, setIsOpen] = useState(false);
  const [searchTerm, setSearchTerm] = useState('');
  const [highlightedIndex, setHighlightedIndex] = useState(0);
  const [portalStyle, setPortalStyle] = useState<CSSProperties>({
    position: 'fixed',
    top: 0,
    left: 0,
    zIndex: 9999,
  });

  const updateMenuPosition = useCallback(() => {
    setPortalStyle(
      computePortalPosition(triggerRef.current, {
        estimatedHeight: showSearch ? 290 : 240,
        minWidth: 210,
        matchTriggerWidth: true,
        align: 'left',
      }),
    );
  }, []);

  const isDisabled = Boolean(disabled || isFormulaReadOnly);
  const hasError = Boolean(errorMessage);
  const showSearch = searchable ?? options.length > 6;

  const selectedOption = useMemo(
    () => options.find((option) => option.value === value),
    [options, value],
  );

  const filteredOptions = useMemo(() => {
    const query = searchTerm.trim().toLowerCase();
    if (!query) {
      return options;
    }
    return options.filter(
      (option) =>
        option.label.toLowerCase().includes(query) ||
        option.value.toLowerCase().includes(query),
    );
  }, [options, searchTerm]);

  useEffect(() => {
    if (!isOpen) {
      return;
    }

    updateMenuPosition();

    const activeIdx = filteredOptions.findIndex(
      (option) => option.value === value && !option.disabled,
    );
    setHighlightedIndex(activeIdx >= 0 ? activeIdx : 0);

    if (showSearch) {
      window.setTimeout(() => searchInputRef.current?.focus(), 0);
    }

    function handleClickOutside(event: MouseEvent) {
      const target = event.target as Node;
      if (
        rootRef.current &&
        !rootRef.current.contains(target) &&
        !(menuRef.current && menuRef.current.contains(target))
      ) {
        setIsOpen(false);
        setSearchTerm('');
        onBlur?.();
      }
    }

    function handleViewportChange() {
      updateMenuPosition();
    }

    document.addEventListener('mousedown', handleClickOutside);
    window.addEventListener('scroll', handleViewportChange, true);
    window.addEventListener('resize', handleViewportChange);
    return () => {
      document.removeEventListener('mousedown', handleClickOutside);
      window.removeEventListener('scroll', handleViewportChange, true);
      window.removeEventListener('resize', handleViewportChange);
    };
  }, [isOpen, showSearch, onBlur, filteredOptions, value, updateMenuPosition]);

  function selectValue(nextValue: string) {
    onChange?.(nextValue);
    setIsOpen(false);
    setSearchTerm('');
    onBlur?.();
  }

  function handleKeyDown(event: ReactKeyboardEvent<HTMLDivElement>) {
    if (isDisabled) {
      return;
    }

    if (!isOpen) {
      if (
        event.key === 'Enter' ||
        event.key === ' ' ||
        event.key === 'ArrowDown'
      ) {
        event.preventDefault();
        setIsOpen(true);
      }
      return;
    }

    if (event.key === 'Escape') {
      event.preventDefault();
      setIsOpen(false);
      setSearchTerm('');
      onBlur?.();
      return;
    }

    if (event.key === 'ArrowDown') {
      event.preventDefault();
      setHighlightedIndex((previous) =>
        filteredOptions.length === 0
          ? 0
          : (previous + 1) % filteredOptions.length,
      );
      return;
    }

    if (event.key === 'ArrowUp') {
      event.preventDefault();
      setHighlightedIndex((previous) =>
        filteredOptions.length === 0
          ? 0
          : (previous - 1 + filteredOptions.length) % filteredOptions.length,
      );
      return;
    }

    if (event.key === 'Enter') {
      const targetOption = filteredOptions[highlightedIndex];
      if (targetOption && !targetOption.disabled) {
        event.preventDefault();
        selectValue(targetOption.value);
      }
    }
  }

  return (
    <div
      ref={rootRef}
      onKeyDown={handleKeyDown}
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

      <button
        ref={triggerRef}
        type="button"
        id={controlId}
        disabled={isDisabled}
        aria-haspopup="listbox"
        aria-expanded={isOpen}
        aria-label={ariaLabel ?? label}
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
          'w-full rounded-md border px-3 text-left flex items-center justify-between gap-2 transition-colors duration-150 focus:outline-none',
          compact ? 'h-9 text-body-sm' : 'h-9.5 text-body-md',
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
        <span
          className={`truncate ${
            selectedOption ? 'text-on-surface' : 'text-on-surface-muted'
          }`}
        >
          {selectedOption ? selectedOption.label : placeholder}
        </span>

        <span className="text-on-surface-muted shrink-0">
          {isFormulaReadOnly ? (
            <Lock className="size-4" aria-hidden="true" />
          ) : (
            <ChevronDown
              className={`size-4 transition-transform duration-150 ${
                isOpen ? 'rotate-180 text-primary' : ''
              }`}
              aria-hidden="true"
            />
          )}
        </span>
      </button>

      {isOpen &&
        typeof document !== 'undefined' &&
        createPortal(
          <div
            ref={menuRef}
            data-medisync-select-portal="true"
            style={portalStyle}
            className="rounded-md border border-border bg-surface shadow-overlay max-w-[calc(100vw-1.5rem)] overflow-hidden flex flex-col animate-popover-in origin-top"
          >
            {showSearch && (
              <div className="p-2 border-b border-border-subtle bg-surface shrink-0">
                <div className="relative">
                  <Search
                    className="size-3.5 text-on-surface-muted absolute left-2.5 top-1/2 -translate-y-1/2 pointer-events-none"
                    aria-hidden="true"
                  />
                  <input
                    ref={searchInputRef}
                    type="text"
                    value={searchTerm}
                    onChange={(event) => {
                      setSearchTerm(event.target.value);
                      setHighlightedIndex(0);
                    }}
                    placeholder="Search options..."
                    className="w-full h-8 pl-8 pr-2.5 rounded-md border border-border bg-surface-input text-body-sm text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                  />
                </div>
              </div>
            )}

            <ul
              role="listbox"
              className="max-h-55 overflow-y-auto p-1 flex flex-col gap-0.5"
            >
              {filteredOptions.length === 0 ? (
                <li className="px-3 py-2 text-body-sm text-on-surface-muted text-center">
                  No matching options
                </li>
              ) : (
                filteredOptions.map((option, index) => {
                  const isSelected = option.value === value;
                  const isHighlighted = index === highlightedIndex;

                  return (
                    <li key={`${option.value}-${index}`}>
                      <button
                        type="button"
                        role="option"
                        aria-selected={isSelected}
                        disabled={option.disabled}
                        onMouseEnter={() => setHighlightedIndex(index)}
                        onClick={() => selectValue(option.value)}
                        className={[
                          'w-full px-2.5 py-2 rounded-md text-left text-body-md flex items-center justify-between gap-2 transition-colors duration-100',
                          option.disabled
                            ? 'opacity-50 cursor-not-allowed text-on-surface-muted'
                            : isSelected
                              ? 'bg-primary-subtle text-on-primary-subtle font-label'
                              : isHighlighted
                                ? 'bg-primary-subtle/60 text-on-surface'
                                : 'text-on-surface hover:bg-primary-subtle/50',
                        ].join(' ')}
                      >
                        <span className="truncate">{option.label}</span>
                        {isSelected && (
                          <Check
                            className="size-4 text-primary shrink-0"
                            aria-hidden="true"
                          />
                        )}
                      </button>
                    </li>
                  );
                })
              )}
            </ul>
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
