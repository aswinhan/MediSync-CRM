import {
  forwardRef,
  useId,
  type ForwardedRef,
  type ReactElement,
  type SelectHTMLAttributes,
} from 'react';
import { ChevronDown, Lock } from 'lucide-react';

export interface SelectOption<TValue extends string = string> {
  value: TValue;
  label: string;
  disabled?: boolean;
}

export interface FormSelectProps<TValue extends string = string>
  extends Omit<SelectHTMLAttributes<HTMLSelectElement>, 'children'> {
  label: string;
  options: readonly SelectOption<TValue>[];
  placeholder?: string;
  helperText?: string;
  errorMessage?: string;
  isFormulaReadOnly?: boolean;
  containerClassName?: string;
}

function FormSelectInner<TValue extends string = string>(
  {
    label,
    options,
    placeholder,
    required = false,
    helperText,
    errorMessage,
    isFormulaReadOnly = false,
    containerClassName = '',
    className = '',
    disabled,
    id,
    ...restProps
  }: FormSelectProps<TValue>,
  forwardedRef: ForwardedRef<HTMLSelectElement>,
) {
  const generatedId = useId();
  const selectId = id ?? generatedId;
  const helperId = `${selectId}-helper`;
  const errorId = `${selectId}-error`;
  const isDisabled = Boolean(disabled || isFormulaReadOnly);
  const hasError = Boolean(errorMessage);

  return (
    <div className={`flex flex-col gap-xs ${containerClassName}`.trim()}>
      <label
        htmlFor={selectId}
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
        <select
          ref={forwardedRef}
          id={selectId}
          required={required}
          disabled={isDisabled}
          aria-invalid={hasError}
          aria-describedby={
            hasError ? errorId : helperText ? helperId : undefined
          }
          className={[
            'w-full h-[40px] appearance-none rounded-md border pl-[12px] pr-9 text-body-md transition-colors duration-150 ease-out focus:outline-none',
            isFormulaReadOnly
              ? 'bg-surface-subtle text-on-surface-muted border-border-subtle cursor-not-allowed'
              : 'bg-surface text-on-surface border-border focus:border-primary focus:ring-2 focus:ring-primary/20 disabled:bg-surface-subtle disabled:text-on-surface-muted disabled:cursor-not-allowed',
            hasError
              ? 'border-error focus:border-error focus:ring-error/20'
              : '',
            className,
          ]
            .filter(Boolean)
            .join(' ')}
          {...restProps}
        >
          {placeholder !== undefined && (
            <option value="">{placeholder}</option>
          )}
          {options.map((optionItem) => (
            <option
              key={optionItem.value}
              value={optionItem.value}
              disabled={optionItem.disabled}
            >
              {optionItem.label}
            </option>
          ))}
        </select>

        <span className="pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-on-surface-muted">
          {isFormulaReadOnly ? (
            <Lock className="h-4 w-4" aria-hidden="true" />
          ) : (
            <ChevronDown className="h-4 w-4" aria-hidden="true" />
          )}
        </span>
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
}

export const FormSelect = forwardRef(FormSelectInner) as <
  TValue extends string = string,
>(
  props: FormSelectProps<TValue> & {
    ref?: ForwardedRef<HTMLSelectElement>;
  },
) => ReactElement;
