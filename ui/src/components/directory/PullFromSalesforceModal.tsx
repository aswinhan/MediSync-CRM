import { useEffect, useId, useState, type FormEvent } from 'react';
import { createPortal } from 'react-dom';
import { CloudDownload, X } from 'lucide-react';
import { BUTTON_VARIANT, ENTITY_TYPE, type EntityType } from '../../types/constants';
import { Button } from '../ui/Button';

export interface PullFromSalesforceModalProps {
  isOpen: boolean;
  entityType: EntityType;
  onClose: () => void;
  onPullSubmit: (salesforceId: string) => void;
}

export function PullFromSalesforceModal({
  isOpen,
  entityType,
  onClose,
  onPullSubmit,
}: PullFromSalesforceModalProps) {
  const titleId = useId();
  const inputId = useId();
  const [salesforceId, setSalesforceId] = useState<string>('');
  const [validationError, setValidationError] = useState<string>('');

  useEffect(() => {
    if (!isOpen) return;
    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        onClose();
      }
    }
    document.addEventListener('keydown', handleKeyDown);
    return () => document.removeEventListener('keydown', handleKeyDown);
  }, [isOpen, onClose]);

  if (!isOpen || typeof document === 'undefined') {
    return null;
  }

  const isPractitioner = entityType === ENTITY_TYPE.PRACTITIONER;
  const placeholderId = isPractitioner
    ? 'a20BZ000001sVvXYAU'
    : 'a20BZ000001sOrg1AU';

  function handleFormSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const trimmedId = salesforceId.trim();
    if (trimmedId.length < 10) {
      setValidationError(
        'Enter a valid 15- or 18-character Salesforce Profile ID.',
      );
      return;
    }
    setValidationError('');
    onPullSubmit(trimmedId);
    setSalesforceId('');
    onClose();
  }

  return createPortal(
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby={titleId}
      onClick={(event) => {
        if (event.target === event.currentTarget) {
          onClose();
        }
      }}
      className="fixed inset-0 z-50 bg-slate-950/60 backdrop-blur-subtle animate-backdrop-in flex items-center justify-center p-3 sm:p-6"
    >
      <form
        onSubmit={handleFormSubmit}
        className="w-[calc(100vw-1.5rem)] sm:w-[min(42rem,calc(100vw-2rem))] shrink-0 max-h-[90dvh] overflow-y-auto bg-surface border border-border-subtle rounded-xl p-4 sm:p-6 shadow-overlay flex flex-col gap-md animate-modal-in"
        noValidate
      >
        <header className="flex items-center justify-between gap-sm">
          <div className="flex items-center gap-sm">
            <CloudDownload
              className="size-5 text-tertiary shrink-0"
              aria-hidden="true"
            />
            <h2
              id={titleId}
              className="font-headline text-headline-md text-on-surface"
            >
              Pull {isPractitioner ? 'Practitioner' : 'Organization'} from
              Salesforce
            </h2>
          </div>

          <button
            type="button"
            onClick={onClose}
            aria-label="Close modal"
            className="size-8 rounded-md hover:bg-surface-subtle text-on-surface-muted flex items-center justify-center"
          >
            <X className="size-4" aria-hidden="true" />
          </button>
        </header>

        <p className="font-body text-body-sm text-on-surface-muted">
          Enter an existing Salesforce Profile ID to import its latest CVO and PSV records into MediSync.
        </p>

        <div className="flex flex-col gap-xs">
          <label
            htmlFor={inputId}
            className="font-label text-label-lg text-on-surface"
          >
            Salesforce Profile ID
          </label>
          <input
            id={inputId}
            type="text"
            value={salesforceId}
            placeholder={placeholderId}
            onChange={(event) => {
              setSalesforceId(event.target.value);
              if (validationError) {
                setValidationError('');
              }
            }}
            className="mono-id h-10 px-md rounded-md border border-border bg-surface text-label-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
          />
          {validationError && (
            <p role="alert" className="font-body text-body-sm text-error">
              {validationError}
            </p>
          )}
        </div>

        <footer className="flex items-center justify-end gap-sm pt-sm border-t border-border-subtle">
          <Button variant={BUTTON_VARIANT.SECONDARY} onClick={onClose}>
            Cancel
          </Button>
          <Button type="submit" variant={BUTTON_VARIANT.PRIMARY}>
            Fetch Profile
          </Button>
        </footer>
      </form>
    </div>,
    document.body,
  );
}
