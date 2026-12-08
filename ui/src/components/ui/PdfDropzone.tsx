import {
  useId,
  useRef,
  useState,
  type ChangeEvent,
  type DragEvent,
} from 'react';
import { Eye, FileText, RefreshCw, Trash2, UploadCloud, X } from 'lucide-react';
import {
  BADGE_VARIANT,
  DOCUMENT_STATUS,
} from '../../types/constants';
import { Button } from './Button';
import {
  deriveDocumentStatus,
  formatPdfFileSize,
  type AttachedPdfFile,
} from './pdfDocumentUtils';
import { StatusBadge } from './StatusBadge';

export interface PdfDropzoneProps {
  label: string;
  helperText?: string;
  required?: boolean;
  maxSizeMegabytes?: number;
  attachedFile: AttachedPdfFile | null;
  expirationDate: string;
  onFileSelect: (nextFile: AttachedPdfFile) => void;
  onFileRemove?: () => void;
  onExpirationDateChange: (nextDate: string) => void;
  onPreviewRequest?: (file: AttachedPdfFile) => void;
  errorMessage?: string;
  disabled?: boolean;
  className?: string;
}

export function PdfDropzone({
  label,
  helperText,
  required = false,
  maxSizeMegabytes = 10,
  attachedFile,
  expirationDate,
  onFileSelect,
  onFileRemove,
  onExpirationDateChange,
  onPreviewRequest,
  errorMessage,
  disabled = false,
  className = '',
}: PdfDropzoneProps) {
  const fileInputRef = useRef<HTMLInputElement>(null);
  const expirationInputId = useId();
  const [isDraggingOver, setIsDraggingOver] = useState<boolean>(false);
  const [localValidationError, setLocalValidationError] = useState<string>('');
  const [isPreviewModalOpen, setIsPreviewModalOpen] = useState<boolean>(false);

  const computedStatus = deriveDocumentStatus(attachedFile, expirationDate);
  const effectiveError = errorMessage || localValidationError;

  function validateAndAcceptFile(candidateFile: File) {
    const isPdfExtension = candidateFile.name.toLowerCase().endsWith('.pdf');
    const isPdfMimeType =
      candidateFile.type === 'application/pdf' || candidateFile.type === '';

    if (!isPdfExtension || !isPdfMimeType) {
      setLocalValidationError('Only .pdf files are accepted for MDHHS CVO uploads.');
      return;
    }

    const maxAllowedBytes = maxSizeMegabytes * 1024 * 1024;
    if (candidateFile.size > maxAllowedBytes) {
      setLocalValidationError(
        `File exceeds maximum size of ${maxSizeMegabytes} MB.`,
      );
      return;
    }

    setLocalValidationError('');
    const objectUrl = URL.createObjectURL(candidateFile);
    onFileSelect({
      fileName: candidateFile.name,
      fileSizeBytes: candidateFile.size,
      previewUrl: objectUrl,
      rawFile: candidateFile,
    });
  }

  function handleFileInputChange(event: ChangeEvent<HTMLInputElement>) {
    const selectedFile = event.target.files?.[0];
    if (selectedFile) {
      validateAndAcceptFile(selectedFile);
    }
    event.target.value = '';
  }

  function handleDragOver(event: DragEvent<HTMLButtonElement>) {
    event.preventDefault();
    if (!disabled) {
      setIsDraggingOver(true);
    }
  }

  function handleDragLeave(event: DragEvent<HTMLButtonElement>) {
    event.preventDefault();
    setIsDraggingOver(false);
  }

  function handleDrop(event: DragEvent<HTMLButtonElement>) {
    event.preventDefault();
    setIsDraggingOver(false);
    if (disabled) {
      return;
    }
    const droppedFile = event.dataTransfer.files?.[0];
    if (droppedFile) {
      validateAndAcceptFile(droppedFile);
    }
  }

  function handlePreviewClick() {
    if (!attachedFile) {
      return;
    }
    if (onPreviewRequest) {
      onPreviewRequest(attachedFile);
      return;
    }
    setIsPreviewModalOpen(true);
  }

  const badgeVariant =
    computedStatus === DOCUMENT_STATUS.ACTIVE
      ? BADGE_VARIANT.VERIFIED
      : computedStatus === DOCUMENT_STATUS.EXPIRED
        ? BADGE_VARIANT.ERROR
        : BADGE_VARIANT.NEUTRAL;

  return (
    <div
      className={[
        'rounded-lg border border-border-subtle bg-neutral p-md flex flex-col gap-sm',
        className,
      ]
        .filter(Boolean)
        .join(' ')}
    >
      <div className="flex items-center justify-between gap-sm">
        <span className="font-headline text-headline-md text-on-surface">
          {label}
          {required && (
            <span className="text-error ml-1" aria-hidden="true">
              *
            </span>
          )}
        </span>

        <StatusBadge
          variant={badgeVariant}
          label={computedStatus}
          showDot={attachedFile !== null}
        />
      </div>

      {helperText && (
        <p className="font-body text-body-sm text-on-surface-muted">{helperText}</p>
      )}

      <input
        ref={fileInputRef}
        type="file"
        accept=".pdf,application/pdf"
        disabled={disabled}
        onChange={handleFileInputChange}
        className="hidden"
        aria-label={`Upload ${label} PDF`}
      />

      {!attachedFile ? (
        <button
          type="button"
          disabled={disabled}
          onClick={() => fileInputRef.current?.click()}
          onDragOver={handleDragOver}
          onDragLeave={handleDragLeave}
          onDrop={handleDrop}
          className={[
            'rounded-md border border-dashed p-md flex items-center justify-center gap-sm text-body-sm transition-colors duration-150',
            isDraggingOver
              ? 'border-primary bg-primary-subtle text-on-primary-subtle'
              : 'border-border bg-surface hover:border-primary text-on-surface-muted',
            disabled ? 'opacity-60 cursor-not-allowed' : 'cursor-pointer',
          ]
            .filter(Boolean)
            .join(' ')}
        >
          <UploadCloud className="h-4 w-4 text-primary shrink-0" aria-hidden="true" />
          <span>
            Drop <span className="font-label text-on-surface">.pdf</span> here or Browse • Max{' '}
            {maxSizeMegabytes} MB
          </span>
        </button>
      ) : (
        <div className="rounded-md border border-dashed border-border bg-surface p-sm flex flex-wrap items-center justify-between gap-sm">
          <div className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-sm min-w-0">
            <FileText className="h-4 w-4 shrink-0" aria-hidden="true" />
            <span className="truncate">{attachedFile.fileName}</span>
            <span className="text-on-surface-muted shrink-0 tabular-nums">
              • {formatPdfFileSize(attachedFile.fileSizeBytes)}
            </span>
          </div>

          <div className="flex items-center gap-xs shrink-0">
            <Button
              variant="ghost"
              size="sm"
              leftIcon={<Eye className="h-3.5 w-3.5" />}
              onClick={handlePreviewClick}
              aria-label={`Preview ${label}`}
            >
              Preview
            </Button>
            <Button
              variant="secondary"
              size="sm"
              disabled={disabled}
              leftIcon={<RefreshCw className="h-3.5 w-3.5" />}
              onClick={() => fileInputRef.current?.click()}
            >
              Replace
            </Button>
            {onFileRemove && (
              <button
                type="button"
                disabled={disabled}
                onClick={onFileRemove}
                aria-label={`Remove ${label} PDF`}
                className="inline-flex items-center justify-center w-[32px] h-[32px] rounded-md text-on-surface-muted hover:text-error hover:bg-error-subtle transition-colors duration-150 disabled:opacity-50"
              >
                <Trash2 className="h-4 w-4" aria-hidden="true" />
              </button>
            )}
          </div>
        </div>
      )}

      <div className="grid grid-cols-1 sm:grid-cols-2 gap-sm pt-xs">
        <div className="flex flex-col gap-xs">
          <label
            htmlFor={expirationInputId}
            className="font-label text-label-sm text-on-surface-muted"
          >
            Expiration Date {required && <span className="text-error">*</span>}
          </label>
          <input
            id={expirationInputId}
            type="date"
            disabled={disabled}
            value={expirationDate}
            onChange={(event) => onExpirationDateChange(event.target.value)}
            className="h-[36px] px-sm rounded-md border border-border bg-surface text-body-sm text-on-surface tabular-nums focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20 disabled:bg-surface-subtle disabled:cursor-not-allowed"
          />
        </div>

        <div className="flex flex-col gap-xs">
          <span className="font-label text-label-sm text-on-surface-muted">
            Document Status
          </span>
          <div className="h-[36px] px-sm rounded-md border border-border-subtle bg-surface-subtle flex items-center justify-between">
            <span className="font-body text-body-sm text-on-surface">
              {computedStatus}
            </span>
            <StatusBadge variant={badgeVariant} label={computedStatus} />
          </div>
        </div>
      </div>

      {effectiveError && (
        <p role="alert" className="font-body text-body-sm text-error">
          {effectiveError}
        </p>
      )}

      {isPreviewModalOpen && attachedFile && (
        <div
          role="dialog"
          aria-modal="true"
          aria-label={`PDF Preview: ${attachedFile.fileName}`}
          className="fixed inset-0 z-50 bg-surface-dark/45 flex items-center justify-center p-md"
        >
          <div className="w-full max-w-3xl bg-surface border border-border-subtle rounded-lg shadow-[0_12px_32px_rgba(15,23,42,0.12)] flex flex-col overflow-hidden max-h-[85vh]">
            <header className="px-lg py-md border-b border-border-subtle flex items-center justify-between gap-sm">
              <div className="flex items-center gap-sm min-w-0">
                <FileText className="h-5 w-5 text-primary shrink-0" aria-hidden="true" />
                <div className="min-w-0">
                  <p className="font-headline text-headline-md text-on-surface truncate">
                    {attachedFile.fileName}
                  </p>
                  <p className="font-body text-body-sm text-on-surface-muted tabular-nums">
                    {label} • {formatPdfFileSize(attachedFile.fileSizeBytes)}
                  </p>
                </div>
              </div>
              <button
                type="button"
                onClick={() => setIsPreviewModalOpen(false)}
                aria-label="Close PDF preview"
                className="w-[32px] h-[32px] rounded-md text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle flex items-center justify-center"
              >
                <X className="h-4 w-4" aria-hidden="true" />
              </button>
            </header>

            <div className="flex-1 bg-surface-subtle p-lg flex items-center justify-center min-h-[420px]">
              {attachedFile.previewUrl ? (
                <iframe
                  title={attachedFile.fileName}
                  src={attachedFile.previewUrl}
                  className="w-full h-[460px] rounded-md border border-border-subtle bg-surface"
                />
              ) : (
                <div className="text-center flex flex-col items-center gap-sm max-w-[384px]">
                  <FileText className="h-10 w-10 text-primary" aria-hidden="true" />
                  <p className="font-label text-label-lg text-on-surface">
                    PDF Attached in Vault
                  </p>
                  <p className="font-body text-body-sm text-on-surface-muted">
                    Preview stream is ready when hydrated from the MDHHS Document Vault
                    or newly uploaded locally.
                  </p>
                </div>
              )}
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
