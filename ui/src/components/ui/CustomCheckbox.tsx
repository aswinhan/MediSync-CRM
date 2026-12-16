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
          className="peer absolute inset-0 z-10 m-0 h-full w-full opacity-0 cursor-pointer disabled:cursor-not-allowed"
          {...rest}
        />
        <span
          aria-hidden="true"
          className={[
            'pointer-events-none inline-flex size-4.5 items-center justify-center rounded-checkbox border-checkbox transition-all duration-150',
            'border-border dark:border-slate-700 bg-surface-input',
            'peer-hover:border-primary dark:peer-hover:border-indigo-500',
            'peer-focus-visible:ring-3 peer-focus-visible:ring-indigo-100 dark:peer-focus-visible:ring-indigo-900',
            indeterminate
              ? 'border-primary bg-primary hover:bg-primary-hover'
              : 'peer-checked:border-primary peer-checked:bg-primary peer-checked:hover:bg-primary-hover',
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
              className="size-3 text-white"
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
              className="check-icon size-3 text-white transition-opacity duration-100"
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
