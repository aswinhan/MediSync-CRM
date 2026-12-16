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
import { CustomDatePicker } from './CustomDatePicker';
import { useDocumentUploadScope } from './DocumentUploadScope';
import { moduleApi } from '../../services/moduleApi';
import { extractApiErrorMessage } from '../../services/apiClient';

export interface PdfDropzoneProps {
  label: string;
  helperText?: string;
  required?: boolean;
  maxSizeMegabytes?: number;
  attachedFile: AttachedPdfFile | null;
  expirationDate?: string;
  onFileSelect: (nextFile: AttachedPdfFile) => void;
  onFileRemove?: () => void;
  onExpirationDateChange?: (nextDate: string) => void;
  onPreviewRequest?: (file: AttachedPdfFile) => void;
  documentCategory?: 'CvoApplication' | 'PsvVerification';
  ucDocumentType?: string;
  childItemKey?: string;
  documentSlotName?: string;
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
  expirationDate = '',
  onFileSelect,
  onFileRemove,
  onExpirationDateChange,
  onPreviewRequest,
  documentCategory,
  ucDocumentType,
  childItemKey,
  documentSlotName,
  errorMessage,
  disabled = false,
  className = '',
}: PdfDropzoneProps) {
  const fileInputRef = useRef<HTMLInputElement>(null);
  const expirationInputId = useId();
  const [isDraggingOver, setIsDraggingOver] = useState<boolean>(false);
  const [localValidationError, setLocalValidationError] = useState<string>('');
  const [isPreviewModalOpen, setIsPreviewModalOpen] = useState<boolean>(false);
  const [isUploading, setIsUploading] = useState<boolean>(false);
  const uploadScope = useDocumentUploadScope();

  const computedStatus = deriveDocumentStatus(attachedFile, expirationDate);
  const badgeLabel =
    !onExpirationDateChange && attachedFile !== null
      ? 'Uploaded'
      : computedStatus;
  const effectiveError = errorMessage || localValidationError;

  function resolveDocumentType(): string {
    if (ucDocumentType && ucDocumentType.trim().length > 0) {
      return ucDocumentType.trim();
    }
    const normalized = label.toLowerCase();
    if (normalized.includes('mcbap')) return 'McbapVerification';
    if (normalized.includes('malpractice')) return 'CurrentMalpracticeInsuranceCoverage';
    if (normalized.includes('certificate of liability')) return 'CertificateOfLiability';
    if (normalized.includes('professional liability')) return 'ProfessionalLiability';
    if (normalized.includes('commercial liability')) return 'CommercialLiability';
    if (normalized.includes('workers')) return 'WorkersCompensation';
    if (normalized.includes('cyber')) return 'CyberLiabilityIfApplicable';
    if (normalized.includes('w-9') || normalized.includes('w9')) return 'W9';
    if (normalized.includes('disclosure')) return 'DisclosureForm';
    if (normalized.includes('accreditation')) return 'ProfessionalLiability';
    if (normalized.includes('ichat')) return 'IchatBackgroundCheck';
    if (normalized.includes('workforce')) return 'WorkforceBackgroundCheck';
    if (normalized.includes('sanction')) return 'MdhhsSanctionedProviderCheck';
    if (normalized.includes('inspector general') || normalized.includes('oig')) return 'OfficeOfInspectorGeneralCheck';
    if (normalized.includes('sam.gov') || normalized.includes('sam gov')) return 'SamGovCheck';
    if (normalized.includes('mi public') || normalized.includes('mi psor')) return 'MiPublicSexOffenderRegistryCheck';
    if (normalized.includes('national sex')) return 'NationalSexOffenderRegistryCheck';
    if (
      normalized.includes('transcript') ||
      normalized.includes('degree') ||
      normalized.includes('ecfmg') ||
      normalized.includes('ama') ||
      normalized.includes('aoa')
    ) {
      return 'OfficialTranscriptFromAccreditedSchool';
    }
    if (normalized.includes('nursing certification')) return 'NursingCertification';
    if (normalized.includes('certification')) return 'Certification';
    if (normalized.includes('lara') || normalized.includes('license')) return 'LaraLicense';
    if (normalized.includes('work history') || normalized.includes('resume')) return 'FiveYearWorkHistory';
    return 'CertificateOfLiability';
  }

  async function validateAndAcceptFile(candidateFile: File) {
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

    const objectUrl = URL.createObjectURL(candidateFile);
    const localFile: AttachedPdfFile = {
      fileName: candidateFile.name,
      fileSizeBytes: candidateFile.size,
      previewUrl: objectUrl,
      rawFile: candidateFile,
    };
    setLocalValidationError('');

    if (!uploadScope) {
      onFileSelect(localFile);
      return;
    }
    if (!uploadScope.ownerEntityId) {
      URL.revokeObjectURL(objectUrl);
      setLocalValidationError('The profile must finish loading before uploading documents.');
      return;
    }

    setIsUploading(true);
    try {
      const formData = new FormData();
      formData.append('file', candidateFile);
      formData.append('ownerEntityType', uploadScope.ownerEntityType);
      formData.append('ownerEntityId', uploadScope.ownerEntityId);
      formData.append('ucDocumentType', resolveDocumentType());
      formData.append('documentCategory', documentCategory ?? 'CvoApplication');
      formData.append(
        'childItemKey',
        childItemKey ??
          (documentSlotName ?? label)
            .toLowerCase()
            .replace(/[^a-z0-9]+/g, '-')
            .replace(/^-|-$/g, ''),
      );
      if (documentSlotName) {
        formData.append('documentSlotName', documentSlotName);
      }
      if (expirationDate) formData.append('expirationDate', expirationDate);
      const reference = (await moduleApi.uploadDocument(formData)).data;
      const resolvedSizeBytes = reference.fileSizeBytes ?? reference.sizeBytes ?? candidateFile.size;
      onFileSelect({
        ...localFile,
        documentId: reference.documentId,
        fileName: reference.fileName,
        fileSizeBytes: resolvedSizeBytes,
        sizeBytes: resolvedSizeBytes,
        sha256Hash: reference.sha256Hash,
        documentCategory: reference.documentCategory,
        childItemKey: reference.childItemKey,
        previewUrl: objectUrl,
      });
    } catch (error) {
      URL.revokeObjectURL(objectUrl);
      setLocalValidationError(extractApiErrorMessage(error, 'PDF upload failed.'));
    } finally {
      setIsUploading(false);
    }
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
          label={badgeLabel}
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
        disabled={disabled || isUploading}
        onChange={handleFileInputChange}
        className="hidden"
        aria-label={`Upload ${label} PDF`}
      />

      {!attachedFile ? (
        <button
          type="button"
          disabled={disabled || isUploading}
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
          <UploadCloud className="size-4 text-primary shrink-0" aria-hidden="true" />
          <span>
            Drop <span className="font-label text-on-surface">.pdf</span> here or Browse • Max{' '}
            {maxSizeMegabytes} MB
          </span>
        </button>
      ) : (
        <div className="rounded-md border border-dashed border-border bg-surface p-sm flex flex-wrap items-center justify-between gap-sm">
          <div className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-sm min-w-0">
            <FileText className="size-4 shrink-0" aria-hidden="true" />
            <span className="truncate">{attachedFile.fileName}</span>
            <span className="text-on-surface-muted shrink-0 tabular-nums">
              • {formatPdfFileSize(attachedFile.fileSizeBytes)}
            </span>
          </div>

          <div className="flex items-center gap-xs shrink-0">
            <Button
              variant="ghost"
              size="sm"
              leftIcon={<Eye className="size-3.5" />}
              onClick={handlePreviewClick}
              aria-label={`Preview ${label}`}
            >
              Preview
            </Button>
            <Button
              variant="secondary"
              size="sm"
              disabled={disabled}
              leftIcon={<RefreshCw className="size-3.5" />}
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
                className="inline-flex items-center justify-center size-8 rounded-md text-on-surface-muted hover:text-error hover:bg-error-subtle transition-colors duration-150 disabled:opacity-50"
              >
                <Trash2 className="size-4" aria-hidden="true" />
              </button>
            )}
          </div>
        </div>
      )}
      {isUploading && (
        <p role="status" className="font-body text-body-sm text-primary">Uploading PDF to the Document Vault…</p>
      )}

      {onExpirationDateChange && (
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-sm pt-xs">
          <div className="flex flex-col gap-xs">
            <CustomDatePicker
              id={expirationInputId}
              compact
              label="Expiration Date"
              required={required}
              disabled={disabled}
              value={expirationDate}
              onChange={(nextIso) => onExpirationDateChange(nextIso)}
            />
          </div>

          <div className="flex flex-col gap-xs">
            <span className="font-label text-label-sm text-on-surface-muted">
              Document Status
            </span>
            <div className="h-9 px-sm rounded-md border border-border-subtle bg-surface-subtle flex items-center justify-between">
              <span className="font-body text-body-sm text-on-surface">
                {computedStatus}
              </span>
              <StatusBadge variant={badgeVariant} label={computedStatus} />
            </div>
          </div>
        </div>
      )}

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
          className="fixed inset-0 z-50 bg-slate-950/60 backdrop-blur-subtle animate-backdrop-in flex items-center justify-center p-3 sm:p-6"
        >
          <div className="w-[calc(100vw-1.5rem)] sm:w-full max-w-3xl bg-surface border border-border-subtle rounded-xl shadow-overlay flex flex-col overflow-hidden max-h-[90dvh] animate-modal-in">
            <header className="px-lg py-md border-b border-border-subtle flex items-center justify-between gap-sm">
              <div className="flex items-center gap-sm min-w-0">
                <FileText className="size-5 text-primary shrink-0" aria-hidden="true" />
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
                className="size-8 rounded-md text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle flex items-center justify-center"
              >
                <X className="size-4" aria-hidden="true" />
              </button>
            </header>

            <div className="flex-1 bg-surface-subtle p-lg flex items-center justify-center min-h-105">
              {attachedFile.previewUrl ? (
                <iframe
                  title={attachedFile.fileName}
                  src={attachedFile.previewUrl}
                  className="w-full h-115 rounded-md border border-border-subtle bg-surface"
                />
              ) : (
                <div className="text-center flex flex-col items-center gap-sm max-w-96">
                  <FileText className="size-10 text-primary" aria-hidden="true" />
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
