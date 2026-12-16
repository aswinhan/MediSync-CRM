import {
  useCallback,
  useEffect,
  useRef,
  useState,
  type CSSProperties,
  type ReactNode,
  type RefObject,
} from 'react';
import { createPortal } from 'react-dom';
import { computePortalPosition } from './portalPosition';

export interface AnchoredPortalMenuProps {
  isOpen: boolean;
  onClose: () => void;
  anchorRef?: RefObject<HTMLElement | null>;
  anchorEl?: HTMLElement | null;
  children: ReactNode;
  align?: 'left' | 'right';
  minWidth?: number;
  estimatedHeight?: number;
  className?: string;
}

/**
 * Portals a popover/dropdown menu into `document.body` at z-[9999] with
 * dynamic viewport-boundary flip positioning so toolbars and overflow menus
 * never clip beneath table scroll containers, cards, or viewport bottom edges.
 */
export function AnchoredPortalMenu({
  isOpen,
  onClose,
  anchorRef,
  anchorEl,
  children,
  align = 'right',
  minWidth = 200,
  estimatedHeight = 260,
  className = '',
}: AnchoredPortalMenuProps) {
  const menuRef = useRef<HTMLDivElement>(null);
  const [portalStyle, setPortalStyle] = useState<CSSProperties>({
    position: 'fixed',
    top: 0,
    left: 0,
    zIndex: 9999,
  });

  const updatePosition = useCallback(() => {
    const resolvedAnchor = anchorRef?.current ?? anchorEl ?? null;
    setPortalStyle(
      computePortalPosition(resolvedAnchor, {
        estimatedHeight,
        minWidth,
        matchTriggerWidth: false,
        align,
      }),
    );
  }, [anchorRef, anchorEl, align, estimatedHeight, minWidth]);

  useEffect(() => {
    if (!isOpen) {
      return;
    }

    updatePosition();

    function handleMouseDown(event: MouseEvent) {
      const target = event.target as Node;
      const resolvedAnchor = anchorRef?.current ?? anchorEl ?? null;
      if (
        menuRef.current?.contains(target) ||
        resolvedAnchor?.contains(target)
      ) {
        return;
      }
      onClose();
    }

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        onClose();
      }
    }

    function handleViewportChange() {
      updatePosition();
    }

    document.addEventListener('mousedown', handleMouseDown);
    document.addEventListener('keydown', handleKeyDown);
    window.addEventListener('scroll', handleViewportChange, true);
    window.addEventListener('resize', handleViewportChange);
    return () => {
      document.removeEventListener('mousedown', handleMouseDown);
      document.removeEventListener('keydown', handleKeyDown);
      window.removeEventListener('scroll', handleViewportChange, true);
      window.removeEventListener('resize', handleViewportChange);
    };
  }, [isOpen, anchorRef, anchorEl, onClose, updatePosition]);

  if (!isOpen || typeof document === 'undefined') {
    return null;
  }

  return createPortal(
    <div
      ref={menuRef}
      data-medisync-select-portal="true"
      style={portalStyle}
      className={[
        'rounded-lg border border-border-subtle bg-surface shadow-overlay max-w-[calc(100vw-1.5rem)] overflow-y-auto animate-popover-in origin-top',
        className,
      ]
        .filter(Boolean)
        .join(' ')}
    >
      {children}
    </div>,
    document.body,
  );
}
