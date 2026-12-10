import { DOCUMENT_STATUS, type DocumentStatus } from '../../types/constants';

export interface AttachedPdfFile {
  fileName: string;
  fileSizeBytes: number;
  previewUrl?: string;
  rawFile?: File;
  documentId?: string;
  childItemKey?: string | null;
  sizeBytes?: number;
  sha256Hash?: string;
  documentCategory?: string | number;
}

export function formatPdfFileSize(fileSizeBytes: number): string {
  if (fileSizeBytes < 1024) {
    return `${fileSizeBytes} B`;
  }
  const kilobytes = fileSizeBytes / 1024;
  if (kilobytes < 1024) {
    return `${Math.round(kilobytes)} KB`;
  }
  const megabytes = kilobytes / 1024;
  return `${megabytes.toFixed(1)} MB`;
}

export function deriveDocumentStatus(
  attachedFile: AttachedPdfFile | null,
  expirationDate: string,
): DocumentStatus {
  if (!attachedFile) {
    return DOCUMENT_STATUS.MISSING;
  }
  if (!expirationDate) {
    return DOCUMENT_STATUS.ACTIVE;
  }

  const parsedDate = new Date(`${expirationDate}T23:59:59`);
  if (Number.isNaN(parsedDate.getTime())) {
    return DOCUMENT_STATUS.ACTIVE;
  }

  const today = new Date();
  today.setHours(0, 0, 0, 0);
  if (parsedDate < today) {
    return DOCUMENT_STATUS.EXPIRED;
  }
  return DOCUMENT_STATUS.ACTIVE;
}
