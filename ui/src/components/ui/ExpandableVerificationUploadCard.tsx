import type { ReactNode } from 'react';
import { CustomCheckbox } from './CustomCheckbox';
import { PdfDropzone } from './PdfDropzone';
import type { AttachedPdfFile } from './pdfDocumentUtils';

export interface ExpandableVerificationUploadCardProps {
  /** Checkbox title displayed in the header row */
  label: string;
  /** Optional helper/description below the title */
  helperText?: string;
  /** Whether the verification checkbox is checked */
  checked: boolean;
  /** Toggle handler when user checks or unchecks the verification item */
  onCheckedChange: (checked: boolean) => void;
  /** Current attached PDF object or null */
  attachedFile: AttachedPdfFile | null;
  /** PDF selection handler */
  onFileSelect: (file: AttachedPdfFile) => void;
  /** PDF removal handler */
  onFileRemove: () => void;
  /** Optional expiration date passed through to PdfDropzone */
  expirationDate?: string;
  /** Optional expiration date change handler passed through to PdfDropzone */
  onExpirationDateChange?: (nextDate: string) => void;
  /** Category assigned to the uploaded PDF. PSV cards default to PSV verification. */
  documentCategory?: 'CvoApplication' | 'PsvVerification';
  childItemKey?: string;
  documentSlotName?: string;
  /** Label shown inside the inset PdfDropzone */
  pdfLabel?: string;
  /** Badge rendered on the right of the header row */
  requirementTag?: 'Required' | 'Optional';
  /** Optional custom tag text overriding requirementTag */
  customBadgeLabel?: string;
  /** Optional conditional fields rendered above PdfDropzone inside the expanded container (e.g., LARA License Type) */
  children?: ReactNode;
  /** Optional validation error message */
  errorMessage?: string;
  /** Disables checkbox and nested inputs when true (e.g., Edit Locked in CRM) */
  disabled?: boolean;
  /** Optional checkbox input id */
  id?: string;
  /** Optional outer container class name */
  className?: string;
}

/**
 * Standardized verification checkbox + expandable PDF upload card matching the
 * Certificate of Liability pattern across Practitioner & Organization wizards.
 */
export function ExpandableVerificationUploadCard({
  label,
  helperText,
  checked,
  onCheckedChange,
  attachedFile,
  onFileSelect,
  onFileRemove,
  expirationDate,
  onExpirationDateChange,
  documentCategory = 'PsvVerification',
  childItemKey,
  documentSlotName,
  pdfLabel = 'Supporting Verification PDF',
  requirementTag = 'Optional',
  customBadgeLabel,
  children,
  errorMessage,
  disabled = false,
  id,
  className = '',
}: ExpandableVerificationUploadCardProps) {
  const badgeText = customBadgeLabel ?? (attachedFile ? 'Uploaded' : requirementTag);
  const isUploaded = Boolean(attachedFile) && !customBadgeLabel;
  const isRequired = requirementTag === 'Required' && !customBadgeLabel && !isUploaded;

  return (
    <div
      className={[
        'rounded-lg border transition-colors duration-150',
        checked
          ? 'border-primary/45 bg-surface shadow-subtle'
          : 'border-border-subtle bg-surface-subtle hover:border-primary/50',
        errorMessage ? 'border-error' : '',
        className,
      ]
        .filter(Boolean)
        .join(' ')}
    >
      <label
        htmlFor={id}
        className={[
          'flex items-start justify-between gap-2.5 sm:gap-3 px-3 sm:px-4 py-3 sm:py-3.5 select-none',
          disabled ? 'cursor-not-allowed opacity-70' : 'cursor-pointer',
        ].join(' ')}
      >
        <span className="flex items-start gap-2.5 min-w-0">
          <CustomCheckbox
            id={id}
            checked={checked}
            disabled={disabled}
            onChange={(event) => onCheckedChange(event.target.checked)}
            className="mt-0.5"
          />
          <span className="flex flex-col gap-0.5 min-w-0">
            <span className="font-label text-label-lg text-on-surface leading-snug">
              {label}
            </span>
            {helperText && (
              <span className="font-body text-body-sm text-on-surface-muted leading-snug">
                {helperText}
              </span>
            )}
          </span>
        </span>

        <span
          className={[
            'shrink-0 inline-flex items-center rounded-full px-2 py-0.5 font-label text-micro/tight border',
            isUploaded
              ? 'bg-success-subtle text-on-success-subtle border-success/30'
              : isRequired
                ? 'bg-primary-subtle text-on-primary-subtle border-primary/25'
                : 'bg-surface text-on-surface-muted border-border',
          ].join(' ')}
        >
          {badgeText}
        </span>
      </label>

      {checked && (
        <div className="mx-2.5 sm:mx-3.5 mb-3 sm:mb-3.5 pl-3 sm:pl-3.5 pr-2.5 sm:pr-3 py-3 rounded-r-md border-l-3 border-l-primary border-y border-r border-border-subtle bg-surface-subtle/60 flex flex-col gap-3 animate-popover-in origin-top">
          {children}
          <PdfDropzone
            label={pdfLabel}
            required={requirementTag === 'Required'}
            attachedFile={attachedFile}
            expirationDate={expirationDate}
            documentCategory={documentCategory}
            childItemKey={childItemKey}
            documentSlotName={documentSlotName}
            onFileSelect={onFileSelect}
            onFileRemove={onFileRemove}
            onExpirationDateChange={onExpirationDateChange}
            disabled={disabled}
            errorMessage={errorMessage}
          />
        </div>
      )}

      {!checked && errorMessage && (
        <p role="alert" className="px-3.5 pb-2.5 font-body text-body-sm text-error">
          {errorMessage}
        </p>
      )}
    </div>
  );
}
