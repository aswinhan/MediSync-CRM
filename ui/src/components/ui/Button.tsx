import { forwardRef, type ButtonHTMLAttributes, type ReactNode } from 'react';
import { Loader2 } from 'lucide-react';
import {
  BUTTON_SIZE,
  BUTTON_VARIANT,
  type ButtonSize,
  type ButtonVariant,
} from '../../types/constants';

export interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: ButtonVariant;
  size?: ButtonSize;
  isLoading?: boolean;
  onDarkHeader?: boolean;
  leftIcon?: ReactNode;
  rightIcon?: ReactNode;
}

const VARIANT_CLASS_MAP: Record<ButtonVariant, string> = {
  [BUTTON_VARIANT.PRIMARY]:
    'bg-primary hover:bg-primary-hover text-on-primary border border-transparent focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2',
  [BUTTON_VARIANT.SECONDARY]:
    'bg-surface hover:bg-surface-subtle text-on-surface border border-border focus-visible:ring-2 focus-visible:ring-primary/30',
  [BUTTON_VARIANT.DESTRUCTIVE]:
    'bg-error hover:bg-on-error-subtle text-on-error border border-transparent focus-visible:ring-2 focus-visible:ring-error focus-visible:ring-offset-2',
  [BUTTON_VARIANT.TERTIARY]:
    'bg-tertiary hover:bg-on-tertiary-subtle text-on-tertiary border border-transparent focus-visible:ring-2 focus-visible:ring-tertiary focus-visible:ring-offset-2',
  [BUTTON_VARIANT.GHOST]:
    'bg-transparent hover:bg-surface-subtle text-on-surface-muted hover:text-on-surface border border-transparent focus-visible:ring-2 focus-visible:ring-primary/30',
};

const SIZE_CLASS_MAP: Record<ButtonSize, string> = {
  [BUTTON_SIZE.SM]: 'h-8 px-sm text-label-md rounded-md',
  [BUTTON_SIZE.MD]: 'h-9.5 px-md text-label-lg rounded-lg',
};

export const Button = forwardRef<HTMLButtonElement, ButtonProps>(function Button(
  {
    variant = BUTTON_VARIANT.PRIMARY,
    size = BUTTON_SIZE.MD,
    isLoading = false,
    onDarkHeader = false,
    leftIcon,
    rightIcon,
    disabled,
    className = '',
    type = 'button',
    children,
    ...restProps
  },
  forwardedRef,
) {
  const isDisabled = Boolean(disabled || isLoading);

  const variantClasses =
    onDarkHeader && variant === BUTTON_VARIANT.SECONDARY
      ? 'bg-secondary-hover/70 hover:bg-secondary-hover text-on-secondary border border-secondary-border focus-visible:ring-2 focus-visible:ring-primary/40'
      : VARIANT_CLASS_MAP[variant];

  return (
    <button
      ref={forwardedRef}
      type={type}
      disabled={isDisabled}
      className={[
        'inline-flex items-center justify-center gap-sm font-label whitespace-nowrap',
        'transition-[background-color,border-color,color,transform] duration-150 ease-out active:scale-[0.98] focus:outline-none',
        'disabled:opacity-60 disabled:cursor-not-allowed disabled:active:scale-100',
        variantClasses,
        SIZE_CLASS_MAP[size],
        className,
      ]
        .filter(Boolean)
        .join(' ')}
      {...restProps}
    >
      {isLoading ? (
        <Loader2 className="size-4 animate-spin shrink-0" aria-hidden="true" />
      ) : (
        leftIcon && <span className="inline-flex shrink-0">{leftIcon}</span>
      )}
      <span>{children}</span>
      {!isLoading && rightIcon && (
        <span className="inline-flex shrink-0">{rightIcon}</span>
      )}
    </button>
  );
});
