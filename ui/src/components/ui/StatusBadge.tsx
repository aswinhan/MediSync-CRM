import type { ReactNode } from 'react';
import { BADGE_VARIANT, type BadgeVariant } from '../../types/constants';

export interface StatusBadgeProps {
  variant?: BadgeVariant;
  label: string;
  icon?: ReactNode;
  showDot?: boolean;
  isTabular?: boolean;
  className?: string;
}

const BADGE_STYLE_MAP: Record<BadgeVariant, { container: string; dot: string }> = {
  [BADGE_VARIANT.VERIFIED]: {
    container: 'bg-success-subtle text-on-success-subtle',
    dot: 'bg-success',
  },
  [BADGE_VARIANT.DRAFT]: {
    container: 'bg-warning-subtle text-on-warning-subtle',
    dot: 'bg-warning',
  },
  [BADGE_VARIANT.ERROR]: {
    container: 'bg-error-subtle text-on-error-subtle',
    dot: 'bg-error',
  },
  [BADGE_VARIANT.INFO]: {
    container: 'bg-primary-subtle text-on-primary-subtle',
    dot: 'bg-primary',
  },
  [BADGE_VARIANT.PSV]: {
    container: 'bg-tertiary-subtle text-on-tertiary-subtle',
    dot: 'bg-tertiary',
  },
  [BADGE_VARIANT.NEUTRAL]: {
    container: 'bg-surface-subtle text-on-surface-muted',
    dot: 'bg-on-surface-muted',
  },
};

export function StatusBadge({
  variant = BADGE_VARIANT.NEUTRAL,
  label,
  icon,
  showDot = false,
  isTabular = false,
  className = '',
}: StatusBadgeProps) {
  const badgeStyle = BADGE_STYLE_MAP[variant];

  return (
    <span
      className={[
        'inline-flex w-fit items-center gap-1.5 rounded-full px-[10px] py-[4px] font-label text-label-md leading-none whitespace-nowrap',
        badgeStyle.container,
        isTabular ? 'tabular-nums' : '',
        className,
      ]
        .filter(Boolean)
        .join(' ')}
    >
      {showDot && (
        <span
          className={`h-1.5 w-1.5 rounded-full shrink-0 ${badgeStyle.dot}`}
          aria-hidden="true"
        />
      )}
      {icon && <span className="inline-flex shrink-0">{icon}</span>}
      <span>{label}</span>
    </span>
  );
}
