import { useEffect, useState } from 'react';
import { createPortal } from 'react-dom';
import { Link } from 'react-router-dom';
import {
  Download,
  ExternalLink,
  FileText,
  ZoomIn,
  ZoomOut,
  X,
} from 'lucide-react';
import { Button, StatusBadge, formatPdfFileSize } from '../../components/ui';
import { VAULT_SF_SYNC_STATE, type VaultDocumentRecord } from '../../data/mockProfiles';
import {
  BADGE_VARIANT,
  BUTTON_SIZE,
  BUTTON_VARIANT,
  ENTITY_TYPE,
} from '../../types/constants';

export interface DocumentPreviewModalProps {
  documentRecord: VaultDocumentRecord | null;
  isOpen: boolean;
  onClose: () => void;
  onDownloadRawPdf: (doc: VaultDocumentRecord) => void;
}

/**
 * Centered read-only PDF preview modal (max-w-4xl) for inspecting a credentialing
 * PDF without upload or metadata-editing controls.
 */
export function DocumentPreviewModal({
  documentRecord,
  isOpen,
  onClose,
  onDownloadRawPdf,
}: DocumentPreviewModalProps) {
  const [zoomPercent, setZoomPercent] = useState<number>(100);

  useEffect(() => {
    if (!isOpen) {
      return;
    }
    setZoomPercent(100);

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        onClose();
      }
    }

    document.addEventListener('keydown', handleKeyDown);
    return () => document.removeEventListener('keydown', handleKeyDown);
  }, [isOpen, onClose]);

  if (!isOpen || !documentRecord || typeof document === 'undefined') {
    return null;
  }

  const ownerEditRoute =
    documentRecord.ownerEntityType === ENTITY_TYPE.PRACTITIONER
      ? `/practitioners/${documentRecord.ownerEntityId}/edit`
      : `/organizations/${documentRecord.ownerEntityId}/edit`;

  return createPortal(
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/60 backdrop-blur-[2px] p-4"
      role="dialog"
      aria-modal="true"
      aria-labelledby="doc-preview-modal-title"
      onClick={(event) => {
        if (event.target === event.currentTarget) {
          onClose();
        }
      }}
    >
      <div className="w-full max-w-4xl max-h-[90vh] rounded-xl border border-border-subtle bg-surface shadow-[var(--shadow-overlay)] flex flex-col overflow-hidden">
        {/* Header */}
        <header className="px-5 py-4 border-b border-border-subtle bg-surface-subtle/60 flex items-start justify-between gap-4 shrink-0">
          <div className="flex items-start gap-3 min-w-0">
            <div className="w-10 h-10 rounded-lg bg-[#EEF2FF] dark:bg-[#312E81]/60 text-[#4F46E5] dark:text-[#A5B4FC] flex items-center justify-center shrink-0">
              <FileText className="h-5 w-5" aria-hidden="true" />
            </div>
            <div className="min-w-0">
              <div className="flex flex-wrap items-center gap-2">
                <h2
                  id="doc-preview-modal-title"
                  className="font-headline text-headline-md text-on-surface truncate"
                >
                  {documentRecord.fileName}
                </h2>
                <StatusBadge
                  variant={BADGE_VARIANT.INFO}
                  label={documentRecord.ucDocumentType}
                />
                <StatusBadge
                  variant={
                    documentRecord.sfSyncState === VAULT_SF_SYNC_STATE.SUPERSEDED
                      ? BADGE_VARIANT.NEUTRAL
                      : BADGE_VARIANT.VERIFIED
                  }
                  label={documentRecord.sfSyncState}
                />
              </div>

              <div className="mt-1 flex flex-wrap items-center gap-x-4 gap-y-1 text-body-sm text-on-surface-muted">
                <span>
                  Owner:{' '}
                  <Link
                    to={ownerEditRoute}
                    onClick={onClose}
                    className="font-label text-primary hover:underline inline-flex items-center gap-1"
                  >
                    <span>{documentRecord.ownerEntityName}</span>
                    <ExternalLink className="h-3 w-3" aria-hidden="true" />
                  </Link>
                </span>
                <span>
                  Size:{' '}
                  <strong className="text-on-surface">
                    {formatPdfFileSize(documentRecord.sizeBytes)}
                  </strong>
                </span>
                <span>
                  SHA-256:{' '}
                  <code className="mono-id text-label-sm text-on-surface">
                    {documentRecord.sha256Short}
                  </code>
                </span>
                {documentRecord.expirationDate && (
                  <span>
                    Expires:{' '}
                    <strong className="tabular-nums text-on-surface">
                      {documentRecord.expirationDate}
                    </strong>
                  </span>
                )}
              </div>
            </div>
          </div>

          <button
            type="button"
            onClick={onClose}
            aria-label="Close document preview"
            className="w-8 h-8 rounded-md text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle flex items-center justify-center shrink-0"
          >
            <X className="h-4 w-4" aria-hidden="true" />
          </button>
        </header>

        {/* Viewer Toolbar */}
        <div className="px-5 py-2.5 border-b border-border-subtle bg-surface flex flex-wrap items-center justify-between gap-3 shrink-0">
          <div className="flex items-center gap-1.5">
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              size={BUTTON_SIZE.SM}
              aria-label="Zoom out"
              onClick={() => setZoomPercent((z) => Math.max(70, z - 15))}
              leftIcon={<ZoomOut className="h-3.5 w-3.5" aria-hidden="true" />}
            >
              Zoom Out
            </Button>
            <span className="px-2.5 font-label text-label-md tabular-nums text-on-surface">
              {zoomPercent}%
            </span>
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              size={BUTTON_SIZE.SM}
              aria-label="Zoom in"
              onClick={() => setZoomPercent((z) => Math.min(160, z + 15))}
              leftIcon={<ZoomIn className="h-3.5 w-3.5" aria-hidden="true" />}
            >
              Zoom In
            </Button>
          </div>

          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            size={BUTTON_SIZE.SM}
            onClick={() => onDownloadRawPdf(documentRecord)}
            leftIcon={<Download className="h-3.5 w-3.5" aria-hidden="true" />}
          >
            Download PDF
          </Button>
        </div>

        {/* Embedded PDF Viewer Canvas */}
        <div className="flex-1 overflow-auto bg-neutral p-6 flex justify-center">
          <div
            style={{
              width: `${Math.round((680 * zoomPercent) / 100)}px`,
              minHeight: `${Math.round((560 * zoomPercent) / 100)}px`,
            }}
            className="rounded-lg border border-border bg-surface shadow-md p-6 flex flex-col justify-between transition-[width] duration-150"
          >
            <div>
              <div className="flex items-center justify-between pb-3 border-b border-border-subtle">
                <span className="mono-id text-label-sm text-on-surface-muted uppercase">
                  MDHHS CVO Document Custody Preview
                </span>
                <span className="mono-id text-label-sm text-primary">
                  %PDF-1.7 VERIFIED
                </span>
              </div>

              <div className="mt-5 space-y-3">
                <h3 className="font-headline text-headline-md text-on-surface">
                  {documentRecord.ucDocumentType}
                </h3>
                <p className="font-body text-body-sm text-on-surface-muted">
                  Associated Profile:{' '}
                  <strong className="text-on-surface">
                    {documentRecord.ownerEntityName}
                  </strong>{' '}
                  ({documentRecord.ownerEntityType})
                </p>
                <div className="rounded-md border border-border-subtle bg-surface-subtle p-4 space-y-2 text-body-sm text-on-surface-muted">
                  <p>
                    <strong className="text-on-surface">Filename:</strong>{' '}
                    {documentRecord.fileName}
                  </p>
                  <p>
                    <strong className="text-on-surface">SHA-256 Digest:</strong>{' '}
                    <span className="mono-id">{documentRecord.sha256Short}</span>
                  </p>
                  <p>
                    <strong className="text-on-surface">Custody Status:</strong>{' '}
                    {documentRecord.statusLabel}
                  </p>
                  <p>
                    <strong className="text-on-surface">Salesforce ContentVersion:</strong>{' '}
                    {documentRecord.sfSyncState}
                  </p>
                </div>
                <div className="pt-4 space-y-2 opacity-65">
                  <div className="h-3 w-5/6 rounded bg-border-subtle" />
                  <div className="h-3 w-full rounded bg-border-subtle" />
                  <div className="h-3 w-4/5 rounded bg-border-subtle" />
                  <div className="h-3 w-3/4 rounded bg-border-subtle" />
                </div>
              </div>
            </div>

            <footer className="pt-4 border-t border-border-subtle flex items-center justify-between text-label-sm text-on-surface-muted">
              <span>MediSync Blob Custody Vault • AES-256 Encrypted</span>
              <span className="tabular-nums">Page 1 of 1</span>
            </footer>
          </div>
        </div>
      </div>
    </div>,
    document.body,
  );
}
