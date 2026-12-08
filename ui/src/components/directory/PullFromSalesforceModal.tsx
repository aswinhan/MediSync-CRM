import { useId, useState, type FormEvent } from 'react';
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

  if (!isOpen) {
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
        'Enter a valid 15- or 18-character Salesforce Credentialing_Profile__c ID.',
      );
      return;
    }
    setValidationError('');
    onPullSubmit(trimmedId);
    setSalesforceId('');
    onClose();
  }

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby={titleId}
      className="fixed inset-0 z-50 bg-surface-dark/40 flex items-center justify-center p-md"
    >
      <form
        onSubmit={handleFormSubmit}
        className="w-full max-w-[460px] bg-surface border border-border-subtle rounded-lg p-lg shadow-[0_12px_32px_rgba(15,23,42,0.12)] flex flex-col gap-md"
        noValidate
      >
        <header className="flex items-center justify-between gap-sm">
          <div className="flex items-center gap-sm">
            <CloudDownload
              className="h-5 w-5 text-tertiary shrink-0"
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
            className="w-[32px] h-[32px] rounded-md hover:bg-surface-subtle text-on-surface-muted flex items-center justify-center"
          >
            <X className="h-4 w-4" aria-hidden="true" />
          </button>
        </header>

        <p className="font-body text-body-sm text-on-surface-muted">
          Enter an existing Salesforce{' '}
          <span className="mono-id text-label-sm text-on-surface">
            Credentialing_Profile__c
          </span>{' '}
          ID to import its latest CVO and PSV records into MediSync.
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
            className="mono-id h-[40px] px-md rounded-md border border-border bg-surface text-label-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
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
    </div>
  );
}
