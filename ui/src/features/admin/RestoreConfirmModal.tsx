import { useEffect, useId, useState } from 'react';
import { createPortal } from 'react-dom';
import { AlertTriangle, ShieldAlert, X } from 'lucide-react';
import { Button, StatusBadge } from '../../components/ui';
import { BADGE_VARIANT, BUTTON_VARIANT } from '../../types/constants';

export interface RestoreConfirmModalProps {
  isOpen: boolean;
  onClose: () => void;
  onConfirm: () => void | Promise<void>;
  databaseName: string;
  confirmationPhrase: string;
  sourceLabel: string;
  reason: string;
  isSubmitting?: boolean;
}

export function RestoreConfirmModal({
  isOpen,
  onClose,
  onConfirm,
  databaseName,
  confirmationPhrase,
  sourceLabel,
  reason,
  isSubmitting = false,
}: RestoreConfirmModalProps) {
  const titleId = useId();
  const phraseInputId = useId();
  const [typedPhrase, setTypedPhrase] = useState<string>('');

  useEffect(() => {
    if (!isOpen) {
      setTypedPhrase('');
    }
  }, [isOpen]);

  useEffect(() => {
    if (!isOpen) {
      return;
    }

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape' && !isSubmitting) {
        onClose();
      }
    }

    document.addEventListener('keydown', handleKeyDown);
    return () => document.removeEventListener('keydown', handleKeyDown);
  }, [isOpen, isSubmitting, onClose]);

  if (!isOpen || typeof document === 'undefined') {
    return null;
  }

  const normalizedExpected = confirmationPhrase.trim();
  const isPhraseMatched =
    typedPhrase.trim().toUpperCase() === normalizedExpected.toUpperCase();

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
                  Confirm SQL Server Restore
                </h2>
                <StatusBadge
                  variant={BADGE_VARIANT.ERROR}
                  label="Admin & Super Admin Only"
                />
              </div>
              <p className="font-body text-body-sm text-on-surface-muted">
                Target Database:{' '}
                <span className="mono-id font-semibold text-on-surface">
                  {databaseName}
                </span>
              </p>
            </div>
          </div>

          <button
            type="button"
            disabled={isSubmitting}
            onClick={onClose}
            aria-label="Close restore confirmation modal"
            className="size-8 rounded-md hover:bg-surface-subtle text-on-surface-muted flex items-center justify-center shrink-0 disabled:opacity-50"
          >
            <X className="size-4" aria-hidden="true" />
          </button>
        </header>

        <div className="rounded-md bg-error-subtle border border-error/30 border-l-4 border-l-error p-md flex items-start gap-sm">
          <AlertTriangle className="size-4.5 text-error mt-0.5 shrink-0" aria-hidden="true" />
          <div className="flex flex-col gap-1 font-body text-body-sm text-on-error-subtle">
            <p className="font-semibold">
              Destructive Operation — Active Connections Will Be Terminated
            </p>
            <p>
              This action sets <span className="mono-id">[{databaseName}]</span> to{' '}
              <span className="mono-id">SINGLE_USER WITH ROLLBACK IMMEDIATE</span>, replaces
              all data from the selected snapshot, and restores{' '}
              <span className="mono-id">MULTI_USER</span> access upon completion.
            </p>
          </div>
        </div>

        <dl className="grid grid-cols-1 gap-sm rounded-md border border-border-subtle bg-surface-subtle p-md text-body-sm">
          <div>
            <dt className="font-label text-label-md text-on-surface-muted uppercase">
              Snapshot Source
            </dt>
            <dd className="mt-0.5 mono-id text-label-sm text-on-surface break-all">
              {sourceLabel}
            </dd>
          </div>
          <div>
            <dt className="font-label text-label-md text-on-surface-muted uppercase">
              Recorded Audit Reason
            </dt>
            <dd className="mt-0.5 text-body-sm text-on-surface">{reason}</dd>
          </div>
        </dl>

        <div className="flex flex-col gap-xs">
          <label
            htmlFor={phraseInputId}
            className="font-label text-label-lg text-on-surface"
          >
            Type{' '}
            <span className="mono-id rounded bg-surface-subtle px-1.5 py-0.5 text-label-sm font-bold text-error border border-border-subtle">
              {normalizedExpected}
            </span>{' '}
            to confirm restore
          </label>
          <input
            id={phraseInputId}
            type="text"
            autoComplete="off"
            disabled={isSubmitting}
            value={typedPhrase}
            onChange={(event) => setTypedPhrase(event.target.value)}
            placeholder={normalizedExpected}
            className="h-9.5 px-3 rounded-md border border-border bg-surface-input mono-id text-label-sm text-on-surface placeholder:text-on-surface-muted focus:border-error focus:outline-none focus:ring-2 focus:ring-error/20 disabled:opacity-60"
          />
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
            disabled={!isPhraseMatched || isSubmitting}
            isLoading={isSubmitting}
            onClick={() => void onConfirm()}
          >
            Execute Database Restore
          </Button>
        </footer>
      </div>
    </div>,
    document.body,
  );
}
