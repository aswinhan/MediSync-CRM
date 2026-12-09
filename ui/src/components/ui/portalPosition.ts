import type { CSSProperties } from 'react';

export interface PortalPositionOptions {
  /** Estimated max height of the floating menu in px (used for upward flip detection) */
  estimatedHeight?: number;
  /** Minimum width in px (otherwise uses trigger width) */
  minWidth?: number;
  /** Whether to match trigger width cleanly */
  matchTriggerWidth?: boolean;
  /** Horizontal alignment relative to trigger */
  align?: 'left' | 'right';
  /** Vertical gap between trigger and floating panel in px */
  offset?: number;
}

/**
 * Computes fixed viewport coordinates for portaled dropdowns/popovers/menus.
 * Automatically flips upward when remaining viewport space below the trigger
 * is smaller than `estimatedHeight` and more space exists above.
 */
export function computePortalPosition(
  triggerEl: HTMLElement | null,
  options: PortalPositionOptions = {},
): CSSProperties {
  if (!triggerEl || typeof window === 'undefined') {
    return { position: 'fixed', top: 0, left: 0, zIndex: 9999 };
  }

  const {
    estimatedHeight = 240,
    minWidth = 0,
    matchTriggerWidth = true,
    align = 'left',
    offset = 6,
  } = options;

  const rect = triggerEl.getBoundingClientRect();
  const viewportHeight = window.innerHeight;
  const viewportWidth = window.innerWidth;

  const spaceBelow = viewportHeight - rect.bottom - offset;
  const spaceAbove = rect.top - offset;
  const shouldFlipUp = spaceBelow < estimatedHeight && spaceAbove > spaceBelow;

  const resolvedWidth = matchTriggerWidth
    ? Math.max(rect.width, minWidth)
    : Math.max(minWidth, 180);

  const clampedWidth = Math.min(resolvedWidth, viewportWidth - 16);

  let left = align === 'right' ? rect.right - clampedWidth : rect.left;
  if (left + clampedWidth > viewportWidth - 8) {
    left = Math.max(8, viewportWidth - clampedWidth - 8);
  }
  if (left < 8) {
    left = 8;
  }

  const style: CSSProperties = {
    position: 'fixed',
    left,
    width: matchTriggerWidth ? clampedWidth : undefined,
    minWidth: !matchTriggerWidth ? clampedWidth : undefined,
    zIndex: 9999,
  };

  if (shouldFlipUp) {
    style.bottom = Math.max(8, viewportHeight - rect.top + offset);
    style.maxHeight = Math.max(140, spaceAbove - 8);
  } else {
    style.top = Math.max(8, rect.bottom + offset);
    style.maxHeight = Math.max(140, spaceBelow - 8);
  }

  return style;
}
