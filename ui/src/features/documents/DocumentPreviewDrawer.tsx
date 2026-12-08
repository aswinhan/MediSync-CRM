import { useEffect, useState, type ChangeEvent } from 'react';
import {
  CheckCircle2,
  FileText,
  ShieldCheck,
  Upload,
} from 'lucide-react';
import {
  Button,
  CustomDatePicker,
  CustomSelect,
  SlideOverDrawer,
  StatusBadge,
  formatPdfFileSize,
} from '../../components/ui';
import {
  VAULT_SF_SYNC_STATE,
  type VaultDocumentRecord,
} from '../../data/mockProfiles';
import {
  BADGE_VARIANT,
  BUTTON_VARIANT,
} from '../../types/constants';

export interface DocumentPreviewDrawerProps {
  documentRecord: VaultDocumentRecord | null;
  isOpen: boolean;
  canUpload: boolean;
  onClose: () => void;
  onSaveMetadata: (
    docId: string,
    expirationDate: string,
    statusLabel: string,
  ) => void;
  onReplacePdf: (
    targetDoc: VaultDocumentRecord,
    nextFile: File,
    expirationDate: string,
  ) => void;
}

const DOC_STATUS_OPTIONS = [
  { value: 'Active', label: 'Active' },
  { value: 'Expiring in 18d', label: 'Expiring Soon' },
  { value: 'Expired', label: 'Expired' },
  { value: 'Superseded', label: 'Superseded' },
] as const;

export function DocumentPreviewDrawer({
  documentRecord,
  isOpen,
  canUpload,
  onClose,
  onSaveMetadata,
  onReplacePdf,
}: DocumentPreviewDrawerProps) {
  const [expirationDate, setExpirationDate] = useState<string>('');
  const [statusLabel, setStatusLabel] = useState<string>('Active');
  const [uploadError, setUploadError] = useState<string>('');

  useEffect(() => {
    if (documentRecord) {
      setExpirationDate(documentRecord.expirationDate);
      setStatusLabel(documentRecord.statusLabel);
      setUploadError('');
    }
  }, [documentRecord]);

  if (!documentRecord) {
    return null;
  }

  function handleFileSelected(event: ChangeEvent<HTMLInputElement>) {
    if (!documentRecord) {
      return;
    }
    const chosenFile = event.target.files?.[0];
    event.target.value = '';
    if (!chosenFile) {
      return;
    }
    if (!chosenFile.name.toLowerCase().endsWith('.pdf')) {
      setUploadError('Only valid PDF files (.pdf) up to 15 MB are accepted.');
      return;
    }
    if (chosenFile.size > 15 * 1024 * 1024) {
      setUploadError('File exceeds the 15 MB MDHHS single-PDF limit.');
      return;
    }

    setUploadError('');
    onReplacePdf(documentRecord, chosenFile, expirationDate);
  }

  return (
    <SlideOverDrawer
      isOpen={isOpen}
      onClose={onClose}
      title={documentRecord.fileName}
      widthClassName="w-[480px]"
      headerBadge={
        <StatusBadge
          variant={
            documentRecord.sfSyncState === VAULT_SF_SYNC_STATE.SYNCED
              ? BADGE_VARIANT.VERIFIED
              : documentRecord.sfSyncState === VAULT_SF_SYNC_STATE.SUPERSEDED
                ? BADGE_VARIANT.NEUTRAL
                : BADGE_VARIANT.INFO
          }
          label={documentRecord.sfSyncState}
        />
      }
      footer={
        <div className="flex items-center justify-end gap-sm">
          <Button variant={BUTTON_VARIANT.SECONDARY} onClick={onClose}>
            Close
          </Button>
          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            disabled={!canUpload || documentRecord.isSuperseded}
            onClick={() =>
              onSaveMetadata(documentRecord.id, expirationDate, statusLabel)
            }
          >
            Save Metadata
          </Button>
        </div>
      }
    >
      {/* Embedded PDF Preview Frame */}
      <div className="rounded-lg border border-border bg-surface-input p-md flex flex-col gap-sm">
        <div className="flex items-center justify-between gap-sm">
          <span className="inline-flex items-center gap-xs font-label text-label-md text-on-surface">
            <FileText className="h-4 w-4 text-error" aria-hidden="true" />
            <span>Embedded PDF Custody Preview</span>
          </span>
          <span className="mono-id text-label-sm text-on-surface-muted">
            {formatPdfFileSize(documentRecord.sizeBytes)}
          </span>
        </div>

        <div className="h-[190px] rounded-md border border-border-subtle bg-surface flex flex-col items-center justify-center p-md text-center gap-2">
          <div className="w-[44px] h-[44px] rounded-full bg-primary-subtle text-primary flex items-center justify-center">
            <ShieldCheck className="h-6 w-6" aria-hidden="true" />
          </div>
          <p className="font-label text-label-lg text-on-surface">
            {documentRecord.fileName}
          </p>
          <p className="font-body text-body-sm text-on-surface-muted">
            {documentRecord.ucDocumentType} • Owner: {documentRecord.ownerEntityName}
          </p>
          <div className="flex items-center gap-2 text-body-sm text-on-success-subtle">
            <CheckCircle2 className="h-3.5 w-3.5" aria-hidden="true" />
            <span>
              SHA-256 Verified: <code className="mono-id">{documentRecord.sha256Short}</code>
            </span>
          </div>
        </div>
      </div>

      {/* Custody Metadata */}
      <div className="rounded-lg border border-border-subtle bg-surface-input p-md flex flex-col gap-sm">
        <h3 className="font-headline text-headline-md text-on-surface">
          Document Custody Metadata
        </h3>

        <dl className="grid grid-cols-2 gap-sm text-body-sm">
          <div>
            <dt className="text-on-surface-muted">UC_Document_Type__c</dt>
            <dd className="font-label text-on-surface mt-0.5">
              {documentRecord.ucDocumentType}
            </dd>
          </div>
          <div>
            <dt className="text-on-surface-muted">Associated Owner</dt>
            <dd className="font-label text-on-surface mt-0.5">
              {documentRecord.ownerEntityName}
            </dd>
          </div>
          <div>
            <dt className="text-on-surface-muted">SHA-256 Digest</dt>
            <dd className="mono-id text-on-surface mt-0.5">
              {documentRecord.sha256Short}
            </dd>
          </div>
          <div>
            <dt className="text-on-surface-muted">ContentVersion ID</dt>
            <dd className="mono-id text-on-surface mt-0.5">
              {documentRecord.sfContentVersionId ?? 'Pending Push'}
            </dd>
          </div>
        </dl>

        <div className="grid grid-cols-1 sm:grid-cols-2 gap-sm pt-sm border-t border-border-subtle">
          <CustomDatePicker
            label="Expiration Date"
            value={expirationDate}
            onChange={(nextIso) => setExpirationDate(nextIso)}
            disabled={!canUpload || documentRecord.isSuperseded}
          />

          <CustomSelect
            label="Document Status"
            searchable={false}
            options={DOC_STATUS_OPTIONS}
            value={statusLabel}
            onChange={(nextStatus) => setStatusLabel(nextStatus)}
            disabled={!canUpload || documentRecord.isSuperseded}
          />
        </div>
      </div>

      {/* Replacement PDF Upload Zone (Supersedes Current) */}
      <div className="rounded-lg border border-dashed border-primary/50 bg-primary-subtle/30 p-md flex flex-col gap-sm">
        <div className="flex items-center justify-between gap-sm">
          <div className="flex items-center gap-xs font-label text-label-lg text-on-surface">
            <Upload className="h-4 w-4 text-primary" aria-hidden="true" />
            <span>Upload Replacement PDF (Supersedes Current)</span>
          </div>
        </div>

        <p className="font-body text-body-sm text-on-surface-muted">
          Attaching a new PDF automatically marks this revision as{' '}
          <strong className="text-on-surface">Superseded</strong> while preserving immutable HIPAA custody history.
        </p>

        {uploadError && (
          <p role="alert" className="font-body text-body-sm text-error">
            {uploadError}
          </p>
        )}

        <label className="inline-flex w-fit cursor-pointer">
          <input
            type="file"
            accept="application/pdf"
            disabled={!canUpload || documentRecord.isSuperseded}
            onChange={handleFileSelected}
            className="sr-only"
          />
          <span
            className={[
              'inline-flex items-center gap-xs h-[34px] px-3 rounded-md font-label text-label-md transition-colors',
              !canUpload || documentRecord.isSuperseded
                ? 'bg-surface-subtle text-on-surface-muted cursor-not-allowed'
                : 'bg-primary text-on-primary hover:bg-primary-hover',
            ].join(' ')}
          >
            <Upload className="h-3.5 w-3.5" aria-hidden="true" />
            <span>Choose Replacement PDF</span>
          </span>
        </label>
      </div>
    </SlideOverDrawer>
  );
}
