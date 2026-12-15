import {
  forwardRef,
  useEffect,
  useRef,
  useState,
  type ForwardedRef,
  type ReactElement,
  type SelectHTMLAttributes,
} from 'react';
import { CustomSelect } from './CustomSelect';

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
  searchable?: boolean;
  compact?: boolean;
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
    searchable,
    compact = false,
    containerClassName = '',
    className = '',
    disabled,
    id,
    name,
    value,
    defaultValue,
    onChange,
    onBlur,
  }: FormSelectProps<TValue>,
  forwardedRef: ForwardedRef<HTMLSelectElement>,
) {
  const internalInputRef = useRef<HTMLInputElement | null>(null);
  const [selectedValue, setSelectedValue] = useState<string>(() =>
    typeof value === 'string'
      ? value
      : typeof defaultValue === 'string'
        ? defaultValue
        : '',
  );

  useEffect(() => {
    if (typeof value === 'string') {
      if (value !== selectedValue) {
        setSelectedValue(value);
      }
    } else if (
      internalInputRef.current &&
      internalInputRef.current.value !== selectedValue
    ) {
      setSelectedValue(internalInputRef.current.value);
    }
  });

  const effectiveOptions =
    placeholder !== undefined && options.every((opt) => opt.value !== '')
      ? [{ value: '' as TValue, label: placeholder }, ...options]
      : options;

  function handleSelectChange(nextValue: string) {
    setSelectedValue(nextValue);
    if (internalInputRef.current) {
      internalInputRef.current.value = nextValue;
      onChange?.({
        target: internalInputRef.current,
        currentTarget: internalInputRef.current,
      } as unknown as React.ChangeEvent<HTMLSelectElement>);
    }
  }

  function handleSelectBlur() {
    if (internalInputRef.current) {
      onBlur?.({
        target: internalInputRef.current,
        currentTarget: internalInputRef.current,
      } as unknown as React.FocusEvent<HTMLSelectElement>);
    }
  }

  return (
    <div className={containerClassName}>
      <input
        type="text"
        readOnly
        name={name}
        tabIndex={-1}
        aria-hidden="true"
        defaultValue={typeof defaultValue === 'string' ? defaultValue : undefined}
        ref={(element) => {
          internalInputRef.current = element;
          if (element && typeof value !== 'string' && element.value !== selectedValue) {
            setSelectedValue(element.value);
          }
          const forwardedElement = element as unknown as HTMLSelectElement | null;
          if (typeof forwardedRef === 'function') {
            forwardedRef(forwardedElement);
          } else if (forwardedRef) {
            forwardedRef.current = forwardedElement;
          }
        }}
        className="sr-only"
      />

      <CustomSelect
        id={id}
        label={label}
        required={required}
        options={effectiveOptions}
        value={typeof value === 'string' ? value : selectedValue}
        onChange={handleSelectChange}
        onBlur={handleSelectBlur}
        placeholder={placeholder ?? 'Select option...'}
        helperText={helperText}
        errorMessage={errorMessage}
        disabled={disabled}
        isFormulaReadOnly={isFormulaReadOnly}
        searchable={searchable}
        compact={compact}
        className={className}
      />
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
