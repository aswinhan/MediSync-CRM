import { useEffect, useId, type ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { X } from 'lucide-react';

export interface SlideOverDrawerProps {
  isOpen: boolean;
  onClose: () => void;
  title: string;
  headerBadge?: ReactNode;
  children: ReactNode;
  footer?: ReactNode;
  closeLabel?: string;
  widthClassName?: string;
}

function resolveModalWidthClass(widthClassName?: string): string {
  if (!widthClassName) {
    return 'max-w-5xl';
  }
  if (widthClassName === 'max-w-2xl') {
    return 'w-[min(42rem,calc(100vw-2rem))]';
  }
  if (widthClassName.includes('max-w-') || widthClassName.includes('w-[')) {
    return widthClassName;
  }
  return 'max-w-5xl';
}

export function SlideOverDrawer({
  isOpen,
  onClose,
  title,
  headerBadge,
  children,
  footer,
  closeLabel = 'Close modal',
  widthClassName = 'max-w-5xl',
}: SlideOverDrawerProps) {
  const titleId = useId();

  useEffect(() => {
    if (!isOpen) {
      return;
    }

    const previousOverflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        onClose();
      }
    }

    document.addEventListener('keydown', handleKeyDown);
    return () => {
      document.removeEventListener('keydown', handleKeyDown);
      document.body.style.overflow = previousOverflow;
    };
  }, [isOpen, onClose]);

  if (!isOpen || typeof document === 'undefined') {
    return null;
  }

  const resolvedWidthClass = resolveModalWidthClass(widthClassName);

  return createPortal(
    <div
      className="fixed inset-0 z-50 flex items-center justify-center p-3 sm:p-6"
      role="presentation"
    >
      <div
        aria-hidden="true"
        onClick={onClose}
        className="fixed inset-0 bg-slate-950/60 backdrop-blur-subtle animate-backdrop-in"
      />

      <div
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        className={`relative z-10 w-[calc(100vw-1.5rem)] sm:w-full ${resolvedWidthClass} shrink-0 max-h-[90dvh] bg-surface border border-border-subtle rounded-xl shadow-overlay flex flex-col overflow-hidden animate-modal-in`}
      >
        <header className="px-4 sm:px-6 py-3.5 sm:py-4 border-b border-border-subtle bg-surface-subtle/40 flex items-center justify-between gap-sm shrink-0">
          <div className="flex flex-wrap items-center gap-sm min-w-0">
            <h2
              id={titleId}
              className="font-headline text-headline-lg text-on-surface truncate"
            >
              {title}
            </h2>
            {headerBadge && <div className="shrink-0">{headerBadge}</div>}
          </div>

          <button
            type="button"
            onClick={onClose}
            aria-label={closeLabel}
            className="inline-flex items-center justify-center size-8 rounded-md text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle transition-colors duration-150 shrink-0"
          >
            <X className="size-5" aria-hidden="true" />
          </button>
        </header>

        <div className="flex-1 overflow-y-auto p-4 sm:p-6 flex flex-col gap-md">
          {children}
        </div>

        {footer && (
          <footer className="px-4 sm:px-6 py-3.5 sm:py-4 border-t border-border-subtle bg-surface-subtle/30 flex flex-wrap items-center justify-end gap-sm shrink-0">
            {footer}
          </footer>
        )}
      </div>
    </div>,
    document.body,
  );
}
