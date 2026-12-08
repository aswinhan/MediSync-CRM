import type { ReactNode } from 'react';
import { AlertTriangle, Info } from 'lucide-react';
import {
  CONDITIONAL_PANEL_TONE,
  type ConditionalPanelTone,
} from '../../types/constants';

export interface ConditionalPanelProps {
  isVisible?: boolean;
  tone?: ConditionalPanelTone;
  title?: string;
  description?: string;
  children: ReactNode;
  className?: string;
}

const PANEL_STYLE_MAP: Record<
  ConditionalPanelTone,
  { container: string; titleColor: string; iconColor: string }
> = {
  [CONDITIONAL_PANEL_TONE.INFO]: {
    container: 'bg-neutral border-border-subtle border-l-primary',
    titleColor: 'text-on-surface',
    iconColor: 'text-primary',
  },
  [CONDITIONAL_PANEL_TONE.WARNING]: {
    container: 'bg-warning-subtle border-border-subtle border-l-warning',
    titleColor: 'text-on-warning-subtle',
    iconColor: 'text-warning',
  },
};

export function ConditionalPanel({
  isVisible = true,
  tone = CONDITIONAL_PANEL_TONE.INFO,
  title,
  description,
  children,
  className = '',
}: ConditionalPanelProps) {
  if (!isVisible) {
    return null;
  }

  const panelStyle = PANEL_STYLE_MAP[tone];

  return (
    <div
      className={[
        'rounded-md border border-l-[3px] p-md flex flex-col gap-sm',
        panelStyle.container,
        className,
      ]
        .filter(Boolean)
        .join(' ')}
    >
      {(title || description) && (
        <div className="flex items-start gap-sm">
          {tone === CONDITIONAL_PANEL_TONE.WARNING ? (
            <AlertTriangle
              className={`h-4 w-4 mt-0.5 shrink-0 ${panelStyle.iconColor}`}
              aria-hidden="true"
            />
          ) : (
            <Info
              className={`h-4 w-4 mt-0.5 shrink-0 ${panelStyle.iconColor}`}
              aria-hidden="true"
            />
          )}
          <div className="flex flex-col gap-0.5">
            {title && (
              <p className={`font-label text-label-lg ${panelStyle.titleColor}`}>
                {title}
              </p>
            )}
            {description && (
              <p className="font-body text-body-sm text-on-surface-muted">
                {description}
              </p>
            )}
          </div>
        </div>
      )}

      <div>{children}</div>
    </div>
  );
}
