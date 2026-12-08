import { useEffect, type ReactNode } from 'react';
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

export function SlideOverDrawer({
  isOpen,
  onClose,
  title,
  headerBadge,
  children,
  footer,
  closeLabel = 'Close drawer',
  widthClassName = 'w-[480px]',
}: SlideOverDrawerProps) {
  useEffect(() => {
    if (!isOpen) {
      return;
    }

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        onClose();
      }
    }

    document.addEventListener('keydown', handleKeyDown);
    return () => {
      document.removeEventListener('keydown', handleKeyDown);
    };
  }, [isOpen, onClose]);

  if (!isOpen) {
    return null;
  }

  return (
    <div className="fixed inset-0 z-40 flex justify-end">
      <div
        aria-hidden="true"
        onClick={onClose}
        className="fixed inset-0 bg-surface-dark/25 transition-opacity"
      />

      <aside
        role="dialog"
        aria-modal="true"
        aria-label={title}
        className={`relative z-10 h-full ${widthClassName} max-w-full bg-surface border-l border-border-subtle shadow-[var(--shadow-overlay)] flex flex-col`}
      >
        <header className="p-lg border-b border-border-subtle flex items-center justify-between gap-sm shrink-0">
          <div className="flex items-center gap-sm min-w-0">
            <h2 className="font-headline text-headline-md text-on-surface truncate">
              {title}
            </h2>
            {headerBadge && <div className="shrink-0">{headerBadge}</div>}
          </div>

          <button
            type="button"
            onClick={onClose}
            aria-label={closeLabel}
            className="inline-flex items-center justify-center w-[32px] h-[32px] rounded-md text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle transition-colors duration-150 shrink-0"
          >
            <X className="h-5 w-5" aria-hidden="true" />
          </button>
        </header>

        <div className="flex-1 overflow-y-auto p-lg flex flex-col gap-md">
          {children}
        </div>

        {footer && (
          <footer className="p-lg border-t border-border-subtle bg-surface flex items-center gap-sm shrink-0">
            {footer}
          </footer>
        )}
      </aside>
    </div>
  );
}
