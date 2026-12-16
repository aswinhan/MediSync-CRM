import { useEffect, useState } from 'react';
import { extractApiErrorMessage } from '../../services/apiClient';
import { moduleApi } from '../../services/moduleApi';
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
import { formatIsoToUsDate } from '../../utils/dateFormat';
import { Button, StatusBadge, formatPdfFileSize } from '../../components/ui';
import { VAULT_SF_SYNC_STATE, type VaultDocumentRecord } from '../../data/profileModels';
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
  const [pdfUrl, setPdfUrl] = useState<string>('');
  const [isLoadingPdf, setIsLoadingPdf] = useState<boolean>(false);
  const [pdfError, setPdfError] = useState<string>('');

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

  useEffect(() => {
    if (!isOpen || !documentRecord) {
      setPdfUrl('');
      return;
    }
    let active = true;
    let objectUrl = '';
    setIsLoadingPdf(true);
    setPdfError('');
    void moduleApi.streamDocument(documentRecord.id)
      .then((blob) => {
        if (active) {
          objectUrl = URL.createObjectURL(blob);
          setPdfUrl(objectUrl);
        }
      })
      .catch((error: unknown) => {
        if (active) setPdfError(extractApiErrorMessage(error, 'Could not load this PDF.'));
      })
      .finally(() => {
        if (active) setIsLoadingPdf(false);
      });
    return () => {
      active = false;
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [isOpen, documentRecord]);

  if (!isOpen || !documentRecord || typeof document === 'undefined') {
    return null;
  }

  const ownerEditRoute =
    documentRecord.ownerEntityType === ENTITY_TYPE.PRACTITIONER
      ? `/practitioners/${documentRecord.ownerEntityId}/edit`
      : `/organizations/${documentRecord.ownerEntityId}/edit`;

  return createPortal(
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/60 backdrop-blur-subtle animate-backdrop-in p-3 sm:p-6"
      role="dialog"
      aria-modal="true"
      aria-labelledby="doc-preview-modal-title"
      onClick={(event) => {
        if (event.target === event.currentTarget) {
          onClose();
        }
      }}
    >
      <div className="w-[calc(100vw-1.5rem)] sm:w-full max-w-4xl max-h-[90dvh] rounded-xl border border-border-subtle bg-surface shadow-overlay flex flex-col overflow-hidden animate-modal-in">
        {/* Header */}
        <header className="px-5 py-4 border-b border-border-subtle bg-surface-subtle/60 flex items-start justify-between gap-4 shrink-0">
          <div className="flex items-start gap-3 min-w-0">
            <div className="size-10 rounded-lg bg-primary-subtle text-primary dark:text-indigo-300 flex items-center justify-center shrink-0">
              <FileText className="size-5" aria-hidden="true" />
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
                    <ExternalLink className="size-3" aria-hidden="true" />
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
                      {formatIsoToUsDate(documentRecord.expirationDate)}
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
            className="size-8 rounded-md text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle flex items-center justify-center shrink-0"
          >
            <X className="size-4" aria-hidden="true" />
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
              leftIcon={<ZoomOut className="size-3.5" aria-hidden="true" />}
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
              leftIcon={<ZoomIn className="size-3.5" aria-hidden="true" />}
            >
              Zoom In
            </Button>
          </div>

          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            size={BUTTON_SIZE.SM}
            onClick={() => onDownloadRawPdf(documentRecord)}
            leftIcon={<Download className="size-3.5" aria-hidden="true" />}
          >
            Download PDF
          </Button>
        </div>

        <div className="flex-1 min-h-105 overflow-auto bg-neutral p-4">
          {isLoadingPdf ? (
            <p role="status" className="p-6 text-center font-body text-body-md text-on-surface-muted">Loading protected PDF…</p>
          ) : pdfError ? (
            <p role="alert" className="p-6 text-center font-body text-body-md text-error">{pdfError}</p>
          ) : pdfUrl ? (
            <iframe
              title={`PDF preview: ${documentRecord.fileName}`}
              src={`${pdfUrl}#zoom=${zoomPercent}`}
              className="h-full min-h-140 w-full rounded-md border border-border-subtle bg-surface"
            />
          ) : null}
        </div>
      </div>
    </div>,
    document.body,
  );
}
