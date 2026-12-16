import { useEffect, useState } from 'react';
import { createPortal } from 'react-dom';
import { AlertTriangle, RefreshCw, X } from 'lucide-react';
import {
  Button,
  CustomDatePicker,
  CustomSelect,
  PdfDropzone,
  StatusBadge,
  formatPdfFileSize,
  type AttachedPdfFile,
  type SelectOption,
} from '../../components/ui';
import type { VaultDocumentRecord } from '../../data/profileModels';
import { BADGE_VARIANT, BUTTON_SIZE, BUTTON_VARIANT } from '../../types/constants';
import { formatIsoToUsDate } from '../../utils/dateFormat';

const RENEW_STATUS_OPTIONS: readonly SelectOption[] = [
  { value: 'Active', label: 'Active' },
  { value: 'Expired', label: 'Expired' },
];

export interface DocumentRenewModalProps {
  documentRecord: VaultDocumentRecord | null;
  isOpen: boolean;
  canUpload: boolean;
  onClose: () => void;
  onConfirmReplace: (
    targetDoc: VaultDocumentRecord,
    nextFile: AttachedPdfFile,
    expirationDate: string,
    statusLabel: string,
  ) => void;
}

/**
 * Centered modal (max-w-lg) dedicated to uploading a replacement PDF that
 * supersedes the current document revision and moves Published owner profiles
 * into Amendment Draft for Complete_ChangeLog__c tracking.
 */
export function DocumentRenewModal({
  documentRecord,
  isOpen,
  canUpload,
  onClose,
  onConfirmReplace,
}: DocumentRenewModalProps) {
  const [replacementFile, setReplacementFile] = useState<AttachedPdfFile | null>(
    null,
  );
  const [expirationDate, setExpirationDate] = useState<string>('');
  const [statusLabel, setStatusLabel] = useState<string>('Active');
  const [validationError, setValidationError] = useState<string>('');

  useEffect(() => {
    if (!isOpen || !documentRecord) {
      return;
    }
    setReplacementFile(null);
    setExpirationDate(documentRecord.expirationDate || '');
    setStatusLabel('Active');
    setValidationError('');

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        onClose();
      }
    }

    document.addEventListener('keydown', handleKeyDown);
    return () => document.removeEventListener('keydown', handleKeyDown);
  }, [isOpen, documentRecord, onClose]);

  if (!isOpen || !documentRecord || typeof document === 'undefined') {
    return null;
  }

  function handleSubmit() {
    if (!replacementFile) {
      setValidationError('Attach a replacement .pdf file before submitting.');
      return;
    }
    if (!documentRecord) {
      return;
    }
    setValidationError('');
    onConfirmReplace(
      documentRecord,
      replacementFile,
      expirationDate,
      statusLabel,
    );
  }

  return createPortal(
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/60 backdrop-blur-subtle animate-backdrop-in p-3 sm:p-6"
      role="dialog"
      aria-modal="true"
      aria-labelledby="doc-renew-modal-title"
      onClick={(event) => {
        if (event.target === event.currentTarget) {
          onClose();
        }
      }}
    >
      <div className="w-[calc(100vw-1.5rem)] sm:w-full max-w-135 max-h-[90dvh] overflow-y-auto rounded-xl border border-border-subtle bg-surface shadow-overlay flex flex-col animate-modal-in">
        {/* Header */}
        <header className="px-5 py-4 border-b border-border-subtle flex items-center justify-between gap-3">
          <div className="flex items-center gap-2.5 min-w-0">
            <div className="size-9 rounded-lg bg-primary-subtle text-primary dark:text-indigo-300 flex items-center justify-center shrink-0">
              <RefreshCw className="size-4" aria-hidden="true" />
            </div>
            <div className="min-w-0">
              <h2
                id="doc-renew-modal-title"
                className="font-headline text-headline-md text-on-surface truncate"
              >
                Renew / Replace Document
              </h2>
              <p className="font-body text-body-sm text-on-surface-muted truncate">
                {documentRecord.ucDocumentType} • {documentRecord.ownerEntityName}
              </p>
            </div>
          </div>

          <button
            type="button"
            onClick={onClose}
            aria-label="Close document renewal modal"
            className="size-8 rounded-md text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle flex items-center justify-center shrink-0"
          >
            <X className="size-4" aria-hidden="true" />
          </button>
        </header>

        {/* Body */}
        <div className="p-5 space-y-4 overflow-y-auto max-h-[75vh]">
          {/* Current Active Document Summary */}
          <div className="rounded-lg border border-border-subtle bg-surface-subtle p-3.5 flex items-center justify-between gap-3">
            <div className="min-w-0">
              <p className="font-label text-label-sm text-on-surface-muted uppercase">
                Current Active File
              </p>
              <p className="font-label text-label-lg text-on-surface truncate">
                {documentRecord.fileName}
              </p>
              <p className="font-body text-body-sm text-on-surface-muted">
                {formatPdfFileSize(documentRecord.sizeBytes)} • Expires:{' '}
                {formatIsoToUsDate(documentRecord.expirationDate) || 'N/A'}
              </p>
            </div>
            <StatusBadge
              variant={BADGE_VARIANT.INFO}
              label={documentRecord.statusLabel}
            />
          </div>

          {/* Supersede & Amendment Notice */}
          <div className="rounded-lg border border-warning/30 border-l-3 border-l-warning bg-warning-subtle p-3.5 flex items-start gap-2.5">
            <AlertTriangle
              className="size-4 text-warning shrink-0 mt-0.5"
              aria-hidden="true"
            />
            <p className="font-body text-body-sm text-on-warning-subtle leading-snug">
              Uploading a replacement marks{' '}
              <strong>{documentRecord.fileName}</strong> as{' '}
              <strong>Superseded</strong> in custody history and transitions any{' '}
              <strong>Published</strong> owning profile to{' '}
              <strong>Amendment Draft</strong> so{' '}
              <code className="mono-id">Complete_ChangeLog__c</code> records
              this renewal on next Salesforce sync.
            </p>
          </div>

          {/* Required Replacement PdfDropzone */}
          <PdfDropzone
            label="Replacement Document PDF"
            required
            attachedFile={replacementFile}
            onFileSelect={(nextFile) => {
              setReplacementFile(nextFile);
              setValidationError('');
            }}
            onFileRemove={() => setReplacementFile(null)}
            errorMessage={validationError}
          />

          {/* Expiration & Status */}
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
            <CustomDatePicker
              label="New Expiration Date"
              value={expirationDate}
              onChange={(nextIso) => setExpirationDate(nextIso)}
              placeholder="MM/DD/YYYY"
            />

            <CustomSelect
              label="Document Status"
              searchable={false}
              options={RENEW_STATUS_OPTIONS}
              value={statusLabel}
              onChange={(nextStatus) => setStatusLabel(nextStatus)}
            />
          </div>
        </div>

        {/* Footer */}
        <footer className="px-5 py-3.5 border-t border-border-subtle bg-surface-subtle/40 flex items-center justify-end gap-2.5">
          <Button
            variant={BUTTON_VARIANT.SECONDARY}
            size={BUTTON_SIZE.MD}
            onClick={onClose}
          >
            Cancel
          </Button>
          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            size={BUTTON_SIZE.MD}
            disabled={!canUpload || documentRecord.isSuperseded}
            onClick={handleSubmit}
            leftIcon={<RefreshCw className="size-4" aria-hidden="true" />}
          >
            Upload Replacement &amp; Supersede
          </Button>
        </footer>
      </div>
    </div>,
    document.body,
  );
}
