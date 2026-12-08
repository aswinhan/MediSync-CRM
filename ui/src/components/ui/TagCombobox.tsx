import { useEffect, useId, useMemo, useRef, useState, type KeyboardEvent } from 'react';
import { Check, Search, X } from 'lucide-react';
import type { SelectOption } from './FormSelect';

export interface TagComboboxProps<TValue extends string = string> {
  label: string;
  options: readonly SelectOption<TValue>[];
  selectedValues: readonly TValue[];
  onChange: (nextValues: TValue[]) => void;
  placeholder?: string;
  helperText?: string;
  errorMessage?: string;
  required?: boolean;
  disabled?: boolean;
  chipTone?: 'primary' | 'neutral';
  emptySearchMessage?: string;
  containerClassName?: string;
}

export function TagCombobox<TValue extends string = string>({
  label,
  options,
  selectedValues,
  onChange,
  placeholder = 'Search and select items...',
  helperText,
  errorMessage,
  required = false,
  disabled = false,
  chipTone = 'primary',
  emptySearchMessage = 'No matching options found.',
  containerClassName = '',
}: TagComboboxProps<TValue>) {
  const inputId = useId();
  const listboxId = `${inputId}-listbox`;
  const containerRef = useRef<HTMLDivElement>(null);
  const [searchQuery, setSearchQuery] = useState<string>('');
  const [isOpen, setIsOpen] = useState<boolean>(false);
  const [highlightedIndex, setHighlightedIndex] = useState<number>(0);

  const optionLookup = useMemo(() => {
    const map = new Map<TValue, SelectOption<TValue>>();
    for (const optionItem of options) {
      map.set(optionItem.value, optionItem);
    }
    return map;
  }, [options]);

  const filteredOptions = useMemo(() => {
    const normalizedQuery = searchQuery.trim().toLowerCase();
    return options.filter((optionItem) => {
      if (!normalizedQuery) {
        return true;
      }
      return (
        optionItem.label.toLowerCase().includes(normalizedQuery) ||
        optionItem.value.toLowerCase().includes(normalizedQuery)
      );
    });
  }, [options, searchQuery]);

  useEffect(() => {
    function handleOutsideClick(event: MouseEvent) {
      if (
        containerRef.current &&
        event.target instanceof Node &&
        !containerRef.current.contains(event.target)
      ) {
        setIsOpen(false);
      }
    }
    document.addEventListener('mousedown', handleOutsideClick);
    return () => {
      document.removeEventListener('mousedown', handleOutsideClick);
    };
  }, []);

  function toggleValue(optionValue: TValue) {
    if (disabled) {
      return;
    }
    const alreadySelected = selectedValues.includes(optionValue);
    if (alreadySelected) {
      onChange(selectedValues.filter((currentValue) => currentValue !== optionValue));
    } else {
      onChange([...selectedValues, optionValue]);
    }
    setSearchQuery('');
  }

  function removeValue(optionValue: TValue) {
    if (disabled) {
      return;
    }
    onChange(selectedValues.filter((currentValue) => currentValue !== optionValue));
  }

  function handleKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'ArrowDown') {
      event.preventDefault();
      setIsOpen(true);
      setHighlightedIndex((previousIndex) =>
        filteredOptions.length === 0
          ? 0
          : (previousIndex + 1) % filteredOptions.length,
      );
      return;
    }

    if (event.key === 'ArrowUp') {
      event.preventDefault();
      setIsOpen(true);
      setHighlightedIndex((previousIndex) =>
        filteredOptions.length === 0
          ? 0
          : (previousIndex - 1 + filteredOptions.length) % filteredOptions.length,
      );
      return;
    }

    if (event.key === 'Enter' && isOpen) {
      event.preventDefault();
      const targetOption = filteredOptions[highlightedIndex];
      if (targetOption && !targetOption.disabled) {
        toggleValue(targetOption.value);
      }
      return;
    }

    if (event.key === 'Backspace' && searchQuery === '' && selectedValues.length > 0) {
      const lastValue = selectedValues[selectedValues.length - 1];
      if (lastValue !== undefined) {
        removeValue(lastValue);
      }
      return;
    }

    if (event.key === 'Escape') {
      setIsOpen(false);
    }
  }

  const chipClassName =
    chipTone === 'primary'
      ? 'bg-primary-subtle text-on-primary-subtle'
      : 'bg-surface-subtle text-on-surface';

  const hasError = Boolean(errorMessage);

  return (
    <div ref={containerRef} className={`flex flex-col gap-xs ${containerClassName}`.trim()}>
      <label
        htmlFor={inputId}
        className="font-label text-label-lg text-on-surface flex items-center gap-1"
      >
        <span>{label}</span>
        {required && (
          <span className="text-error" aria-hidden="true">
            *
          </span>
        )}
      </label>

      <div className="relative">
        <div
          className={[
            'rounded-md border bg-surface p-sm flex flex-col gap-sm transition-colors duration-150',
            hasError ? 'border-error' : 'border-border focus-within:border-primary',
            disabled ? 'bg-surface-subtle opacity-75 cursor-not-allowed' : '',
          ]
            .filter(Boolean)
            .join(' ')}
        >
          {selectedValues.length > 0 && (
            <div className="flex flex-wrap gap-xs">
              {selectedValues.map((selectedValue) => {
                const matchedOption = optionLookup.get(selectedValue);
                const chipLabel = matchedOption ? matchedOption.label : selectedValue;

                return (
                  <span
                    key={selectedValue}
                    className={`inline-flex items-center gap-xs px-sm py-xs rounded-full font-label text-label-md ${chipClassName}`}
                  >
                    <span>{chipLabel}</span>
                    {!disabled && (
                      <button
                        type="button"
                        onClick={() => removeValue(selectedValue)}
                        aria-label={`Remove ${chipLabel}`}
                        className="inline-flex items-center justify-center rounded-full hover:text-error focus:outline-none"
                      >
                        <X className="h-3.5 w-3.5" aria-hidden="true" />
                      </button>
                    )}
                  </span>
                );
              })}
            </div>
          )}

          <div className="relative">
            <Search
              className="h-4 w-4 text-on-surface-muted absolute left-2.5 top-1/2 -translate-y-1/2 pointer-events-none"
              aria-hidden="true"
            />
            <input
              id={inputId}
              type="text"
              role="combobox"
              aria-expanded={isOpen}
              aria-controls={listboxId}
              aria-autocomplete="list"
              disabled={disabled}
              value={searchQuery}
              placeholder={placeholder}
              onFocus={() => {
                if (!disabled) {
                  setIsOpen(true);
                  setHighlightedIndex(0);
                }
              }}
              onChange={(event) => {
                setSearchQuery(event.target.value);
                setIsOpen(true);
                setHighlightedIndex(0);
              }}
              onKeyDown={handleKeyDown}
              className="w-full h-[36px] pl-8 pr-sm rounded-sm border border-border-subtle bg-neutral text-body-sm text-on-surface placeholder:text-on-surface-muted focus:bg-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20 disabled:cursor-not-allowed"
            />
          </div>
        </div>

        {isOpen && !disabled && (
          <ul
            id={listboxId}
            role="listbox"
            aria-multiselectable="true"
            className="absolute z-30 mt-1 w-full max-h-60 overflow-y-auto rounded-md border border-border-subtle bg-surface py-xs shadow-[0_12px_32px_rgba(15,23,42,0.12)]"
          >
            {filteredOptions.length === 0 ? (
              <li className="px-md py-sm text-body-sm text-on-surface-muted">
                {emptySearchMessage}
              </li>
            ) : (
              filteredOptions.map((optionItem, optionIndex) => {
                const isSelected = selectedValues.includes(optionItem.value);
                const isHighlighted = optionIndex === highlightedIndex;

                return (
                  <li
                    key={optionItem.value}
                    role="option"
                    aria-selected={isSelected}
                    aria-disabled={optionItem.disabled}
                    onMouseEnter={() => setHighlightedIndex(optionIndex)}
                    onMouseDown={(event) => {
                      event.preventDefault();
                      if (!optionItem.disabled) {
                        toggleValue(optionItem.value);
                      }
                    }}
                    className={[
                      'px-md py-sm flex items-center justify-between gap-sm text-body-sm cursor-pointer transition-colors duration-100',
                      isHighlighted ? 'bg-surface-subtle' : '',
                      optionItem.disabled
                        ? 'text-on-surface-muted opacity-50 cursor-not-allowed'
                        : 'text-on-surface',
                    ]
                      .filter(Boolean)
                      .join(' ')}
                  >
                    <span className={isSelected ? 'font-label text-on-primary-subtle' : ''}>
                      {optionItem.label}
                    </span>
                    {isSelected && (
                      <Check
                        className="h-4 w-4 text-primary shrink-0"
                        aria-hidden="true"
                      />
                    )}
                  </li>
                );
              })
            )}
          </ul>
        )}
      </div>

      {hasError ? (
        <p role="alert" className="font-body text-body-sm text-error">
          {errorMessage}
        </p>
      ) : helperText ? (
        <p className="font-body text-body-sm text-on-surface-muted">{helperText}</p>
      ) : null}
    </div>
  );
}
