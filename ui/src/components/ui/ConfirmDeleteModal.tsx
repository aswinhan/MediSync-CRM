import { useEffect, useId, useState } from 'react';
import { createPortal } from 'react-dom';
import { AlertTriangle, ShieldAlert, X } from 'lucide-react';
import { BADGE_VARIANT, BUTTON_VARIANT } from '../../types/constants';
import { Button } from './Button';
import { StatusBadge } from './StatusBadge';

export interface ConfirmDeleteModalProps {
  isOpen: boolean;
  onClose: () => void;
  onConfirm: (deletionReason: string) => void | Promise<void>;
  entityLabel: string;
  entityIdentifier?: string;
  title?: string;
  warningMessage?: string;
  confirmButtonLabel?: string;
  minimumReasonLength?: number;
  isSubmitting?: boolean;
}

function ConfirmDeleteDialogContent({
  onClose,
  onConfirm,
  entityLabel,
  entityIdentifier,
  title = 'Confirm Permanent Deletion',
  warningMessage = 'This action is logged to the HIPAA Activity Audit Trail and cannot be undone once committed.',
  confirmButtonLabel = 'Delete Record',
  minimumReasonLength = 10,
  isSubmitting = false,
}: Omit<ConfirmDeleteModalProps, 'isOpen'>) {
  const titleId = useId();
  const textareaId = useId();
  const [deletionReason, setDeletionReason] = useState<string>('');
  const [validationError, setValidationError] = useState<string>('');

  useEffect(() => {
    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape' && !isSubmitting) {
        onClose();
      }
    }

    document.addEventListener('keydown', handleKeyDown);
    return () => {
      document.removeEventListener('keydown', handleKeyDown);
    };
  }, [isSubmitting, onClose]);

  async function handleConfirmSubmit() {
    const trimmedReason = deletionReason.trim();
    if (trimmedReason.length < minimumReasonLength) {
      setValidationError(
        `Please enter a deletion reason of at least ${minimumReasonLength} characters for audit compliance.`,
      );
      return;
    }

    setValidationError('');
    await onConfirm(trimmedReason);
  }

  if (typeof document === 'undefined') {
    return null;
  }

  return createPortal(
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby={titleId}
      onClick={(event) => {
        if (event.target === event.currentTarget && !isSubmitting) {
          onClose();
        }
      }}
      className="fixed inset-0 z-50 bg-slate-950/60 backdrop-blur-subtle animate-backdrop-in flex items-center justify-center p-3 sm:p-6"
    >
      <div className="w-[calc(100vw-1.5rem)] sm:w-[min(42rem,calc(100vw-2rem))] shrink-0 max-h-[90dvh] overflow-y-auto bg-surface border border-border-subtle rounded-xl p-4 sm:p-6 shadow-overlay flex flex-col gap-md animate-modal-in">
        <header className="flex items-start justify-between gap-sm">
          <div className="flex items-center gap-sm">
            <div className="size-9 rounded-full bg-error-subtle text-error flex items-center justify-center shrink-0">
              <ShieldAlert className="size-5" aria-hidden="true" />
            </div>
            <div className="flex flex-col gap-0.5">
              <div className="flex flex-wrap items-center gap-sm">
                <h2 id={titleId} className="font-headline text-headline-md text-on-surface">
                  {title}
                </h2>
                <StatusBadge variant={BADGE_VARIANT.ERROR} label="Admin Only" />
              </div>
              <p className="font-body text-body-sm text-on-surface-muted">
                Target: <span className="font-label text-on-surface">{entityLabel}</span>
                {entityIdentifier && (
                  <span className="mono-id text-label-sm ml-1.5 text-on-surface-muted">
                    ({entityIdentifier})
                  </span>
                )}
              </p>
            </div>
          </div>

          <button
            type="button"
            disabled={isSubmitting}
            onClick={onClose}
            aria-label="Close deletion modal"
            className="size-8 rounded-md hover:bg-surface-subtle text-on-surface-muted flex items-center justify-center shrink-0 disabled:opacity-50"
          >
            <X className="size-4" aria-hidden="true" />
          </button>
        </header>

        <div className="rounded-md bg-error-subtle border border-border-subtle border-l-3 border-l-error p-md flex items-start gap-sm">
          <AlertTriangle className="size-4 text-error mt-0.5 shrink-0" aria-hidden="true" />
          <p className="font-body text-body-sm text-on-error-subtle">
            {warningMessage}
          </p>
        </div>

        <div className="flex flex-col gap-xs">
          <label
            htmlFor={textareaId}
            className="font-label text-label-lg text-on-surface flex items-center gap-1"
          >
            <span>Mandatory Deletion Reason</span>
            <span className="text-error" aria-hidden="true">
              *
            </span>
          </label>
          <textarea
            id={textareaId}
            rows={3}
            disabled={isSubmitting}
            value={deletionReason}
            onChange={(event) => {
              setDeletionReason(event.target.value);
              if (validationError) {
                setValidationError('');
              }
            }}
            placeholder="Document why this credentialing record is being removed (e.g., Duplicate NPI entry created in error)..."
            className="w-full p-md rounded-md border border-border bg-surface text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20 disabled:bg-surface-subtle"
          />
          {validationError ? (
            <p role="alert" className="font-body text-body-sm text-error">
              {validationError}
            </p>
          ) : (
            <p className="font-body text-body-sm text-on-surface-muted">
              Minimum {minimumReasonLength} characters. Recorded permanently in Activity Audit.
            </p>
          )}
        </div>

        <footer className="flex items-center justify-end gap-sm pt-sm border-t border-border-subtle">
          <Button
            variant={BUTTON_VARIANT.SECONDARY}
            disabled={isSubmitting}
            onClick={onClose}
          >
            Cancel
          </Button>
          <Button
            variant={BUTTON_VARIANT.DESTRUCTIVE}
            isLoading={isSubmitting}
            onClick={() => void handleConfirmSubmit()}
          >
            {confirmButtonLabel}
          </Button>
        </footer>
      </div>
    </div>,
    document.body,
  );
}

export function ConfirmDeleteModal({
  isOpen,
  ...dialogProps
}: ConfirmDeleteModalProps) {
  if (!isOpen) {
    return null;
  }

  return <ConfirmDeleteDialogContent {...dialogProps} />;
}
