import { forwardRef, useId, type InputHTMLAttributes, type ReactNode } from 'react';
import { Lock } from 'lucide-react';

export interface FormInputProps extends InputHTMLAttributes<HTMLInputElement> {
  label: string;
  helperText?: string;
  errorMessage?: string;
  isFormulaReadOnly?: boolean;
  isMonospace?: boolean;
  isTabular?: boolean;
  rightAdornment?: ReactNode;
  containerClassName?: string;
}

export const FormInput = forwardRef<HTMLInputElement, FormInputProps>(function FormInput(
  {
    label,
    required = false,
    helperText,
    errorMessage,
    isFormulaReadOnly = false,
    isMonospace = false,
    isTabular = false,
    rightAdornment,
    containerClassName = '',
    className = '',
    disabled,
    id,
    ...restProps
  },
  forwardedRef,
) {
  const generatedId = useId();
  const inputId = id ?? generatedId;
  const helperId = `${inputId}-helper`;
  const errorId = `${inputId}-error`;
  const isDisabled = Boolean(disabled || isFormulaReadOnly);
  const hasError = Boolean(errorMessage);

  return (
    <div className={`flex flex-col gap-xs ${containerClassName}`.trim()}>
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

      <div className="relative flex items-center gap-sm">
        <div className="relative flex-1 min-w-0">
          <input
            ref={forwardedRef}
            id={inputId}
            required={required}
            disabled={isDisabled}
            aria-invalid={hasError}
            aria-describedby={
              hasError ? errorId : helperText ? helperId : undefined
            }
            className={[
              'w-full h-[38px] rounded-md border px-[12px] transition-colors duration-150 ease-out focus:outline-none',
              isFormulaReadOnly
                ? 'bg-surface-subtle text-on-surface-muted border-border-subtle pr-9 cursor-not-allowed'
                : 'bg-surface-input text-on-surface border-border placeholder:text-on-surface-muted focus:border-primary focus:ring-2 focus:ring-primary/20 disabled:bg-surface-subtle disabled:text-on-surface-muted disabled:cursor-not-allowed',
              hasError
                ? 'border-error focus:border-error focus:ring-error/20'
                : '',
              isMonospace ? 'mono-id text-label-sm' : 'text-body-md',
              isTabular ? 'tabular-nums' : '',
              className,
            ]
              .filter(Boolean)
              .join(' ')}
            {...restProps}
          />
          {isFormulaReadOnly && (
            <span
              title="Formula / Salesforce-computed read-only field"
              className="pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-on-surface-muted"
            >
              <Lock className="h-4 w-4" aria-hidden="true" />
            </span>
          )}
        </div>
        {rightAdornment && <div className="shrink-0">{rightAdornment}</div>}
      </div>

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
});
