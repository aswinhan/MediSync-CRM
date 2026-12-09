import React, { forwardRef, useEffect, useRef } from 'react';

export interface CustomCheckboxProps
  extends Omit<React.InputHTMLAttributes<HTMLInputElement>, 'type' | 'size'> {
  /** Renders a horizontal indeterminate dash instead of a checkmark when true */
  indeterminate?: boolean;
  /** Optional wrapper class name for the outer visual checkbox box */
  boxClassName?: string;
}

/**
 * Accessible custom checkbox styled with MediSync's Electric Royal Indigo (#4F46E5) accent.
 * Uses a CSS `peer` hidden `<input type="checkbox">` so both controlled React props
 * (`checked`, `onChange`, `indeterminate`) and uncontrolled `react-hook-form` `register()`
 * refs work identically without needing `<Controller>`.
 */
export const CustomCheckbox = forwardRef<HTMLInputElement, CustomCheckboxProps>(
  function CustomCheckbox(
    { indeterminate = false, className = '', boxClassName = '', disabled, ...rest },
    forwardedRef,
  ) {
    const localRef = useRef<HTMLInputElement | null>(null);

    const setRefs = (node: HTMLInputElement | null) => {
      localRef.current = node;
      if (typeof forwardedRef === 'function') {
        forwardedRef(node);
      } else if (forwardedRef) {
        forwardedRef.current = node;
      }
    };

    useEffect(() => {
      if (localRef.current) {
        localRef.current.indeterminate = Boolean(indeterminate);
      }
    }, [indeterminate]);

    return (
      <span
        className={[
          'relative inline-flex shrink-0 items-center justify-center align-middle select-none',
          disabled ? 'cursor-not-allowed opacity-60' : 'cursor-pointer',
          className,
        ]
          .filter(Boolean)
          .join(' ')}
      >
        <input
          ref={setRefs}
          type="checkbox"
          disabled={disabled}
          className="peer sr-only"
          {...rest}
        />
        <span
          aria-hidden="true"
          className={[
            'inline-flex h-[18px] w-[18px] items-center justify-center rounded-[5px] border-[1.5px] transition-all duration-150',
            'border-[#CBD5E1] dark:border-[#334155] bg-surface-input',
            'peer-hover:border-[#4F46E5] dark:peer-hover:border-[#6366F1]',
            'peer-focus-visible:ring-[3px] peer-focus-visible:ring-[#E0E7FF] dark:peer-focus-visible:ring-[#312E81]',
            indeterminate
              ? 'border-[#4F46E5] bg-[#4F46E5] hover:bg-[#4338CA]'
              : 'peer-checked:border-[#4F46E5] peer-checked:bg-[#4F46E5] peer-checked:hover:bg-[#4338CA]',
            'peer-disabled:opacity-50 peer-disabled:cursor-not-allowed',
            indeterminate ? '[&>svg.check-icon]:hidden' : '[&>svg.check-icon]:opacity-0 peer-checked:[&>svg.check-icon]:opacity-100',
            boxClassName,
          ]
            .filter(Boolean)
            .join(' ')}
        >
          {indeterminate ? (
            <svg
              viewBox="0 0 12 12"
              fill="none"
              className="h-3 w-3 text-white"
              aria-hidden="true"
            >
              <path
                d="M2.5 6H9.5"
                stroke="currentColor"
                strokeWidth="2"
                strokeLinecap="round"
              />
            </svg>
          ) : (
            <svg
              viewBox="0 0 12 12"
              fill="none"
              className="check-icon h-3 w-3 text-white transition-opacity duration-100"
              aria-hidden="true"
            >
              <path
                d="M2.5 6.2L4.9 8.6L9.5 3.6"
                stroke="currentColor"
                strokeWidth="1.9"
                strokeLinecap="round"
                strokeLinejoin="round"
              />
            </svg>
          )}
        </span>
      </span>
    );
  },
);
