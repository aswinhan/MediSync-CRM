/**
 * Timezone-safe US date formatting and parsing helpers.
 * UI displays and accepts MM/DD/YYYY while API/form state stays ISO YYYY-MM-DD.
 */

const ISO_DATE_PREFIX_REGEX = /^(\d{4})-(\d{2})-(\d{2})/;
const US_DATE_REGEX = /^(\d{1,2})\/(\d{1,2})\/(\d{4})$/;

function isValidCalendarDate(year: number, month: number, day: number): boolean {
  if (year < 1900 || year > 2100 || month < 1 || month > 12 || day < 1 || day > 31) {
    return false;
  }
  const candidate = new Date(year, month - 1, day);
  return (
    candidate.getFullYear() === year &&
    candidate.getMonth() === month - 1 &&
    candidate.getDate() === day
  );
}

export function formatIsoDateLocal(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

export function getTodayIsoLocal(): string {
  return formatIsoDateLocal(new Date());
}

export function parseIsoDateLocal(isoDate?: string | null): Date | null {
  if (!isoDate) {
    return null;
  }
  const match = ISO_DATE_PREFIX_REGEX.exec(isoDate.trim());
  if (!match) {
    return null;
  }
  const year = Number(match[1]);
  const month = Number(match[2]);
  const day = Number(match[3]);
  if (!isValidCalendarDate(year, month, day)) {
    return null;
  }
  return new Date(year, month - 1, day);
}

/**
 * Formats an ISO date (YYYY-MM-DD or ISO timestamp) into US MM/DD/YYYY without UTC shift.
 */
export function formatIsoToUsDate(value?: string | null): string {
  if (!value) {
    return '';
  }
  const trimmed = value.trim();
  if (!trimmed) {
    return '';
  }

  const isoMatch = ISO_DATE_PREFIX_REGEX.exec(trimmed);
  if (isoMatch) {
    const year = Number(isoMatch[1]);
    const month = Number(isoMatch[2]);
    const day = Number(isoMatch[3]);
    if (isValidCalendarDate(year, month, day)) {
      return `${String(month).padStart(2, '0')}/${String(day).padStart(2, '0')}/${String(year).padStart(4, '0')}`;
    }
  }

  const usMatch = US_DATE_REGEX.exec(trimmed);
  if (usMatch) {
    const month = Number(usMatch[1]);
    const day = Number(usMatch[2]);
    const year = Number(usMatch[3]);
    if (isValidCalendarDate(year, month, day)) {
      return `${String(month).padStart(2, '0')}/${String(day).padStart(2, '0')}/${String(year).padStart(4, '0')}`;
    }
  }

  return trimmed;
}

/**
 * Parses a US MM/DD/YYYY (or M/D/YYYY or pasted YYYY-MM-DD) string into strict ISO YYYY-MM-DD.
 * Returns null if incomplete or invalid calendar date.
 */
export function parseUsDateToIso(rawInput: string): string | null {
  const trimmed = rawInput.trim();
  if (!trimmed) {
    return null;
  }

  const usMatch = US_DATE_REGEX.exec(trimmed);
  if (usMatch) {
    const month = Number(usMatch[1]);
    const day = Number(usMatch[2]);
    const year = Number(usMatch[3]);
    if (!isValidCalendarDate(year, month, day)) {
      return null;
    }
    return `${String(year).padStart(4, '0')}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
  }

  const isoMatch = /^(\d{4})-(\d{1,2})-(\d{1,2})$/.exec(trimmed);
  if (isoMatch) {
    const year = Number(isoMatch[1]);
    const month = Number(isoMatch[2]);
    const day = Number(isoMatch[3]);
    if (!isValidCalendarDate(year, month, day)) {
      return null;
    }
    return `${String(year).padStart(4, '0')}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
  }

  return null;
}

const ISO_DATE_TIME_PREFIX_REGEX = /^\d{4}-\d{2}-\d{2}[T ]\d{2}:\d{2}:\d{2}(?:\.\d+)?$/;
const TIMEZONE_SUFFIX_REGEX = /(?:Z|[+-]\d{2}:\d{2}|[+-]\d{4})$/i;

/**
 * Normalizes ISO-like UTC timestamp strings returned without a timezone suffix
 * (for example SQL Server datetime2 strings serialized as "2026-12-15T12:00:00")
 * by appending 'Z' before constructing a UTC-parsed Date instance.
 */
export function parseUtcTimestamp(isoUtc?: string | number | null): Date | null {
  if (isoUtc === null || isoUtc === undefined || isoUtc === '') {
    return null;
  }
  if (typeof isoUtc === 'number') {
    const parsedFromMs = new Date(isoUtc);
    return Number.isNaN(parsedFromMs.getTime()) ? null : parsedFromMs;
  }
  const trimmed = isoUtc.trim();
  if (!trimmed) {
    return null;
  }
  const normalized =
    ISO_DATE_TIME_PREFIX_REGEX.test(trimmed) && !TIMEZONE_SUFFIX_REGEX.test(trimmed)
      ? `${trimmed.replace(' ', 'T')}Z`
      : trimmed;
  const parsed = new Date(normalized);
  return Number.isNaN(parsed.getTime()) ? null : parsed;
}

/**
 * Formats a UTC timestamp string into US MM/DD/YYYY, hh:mm AM/PM for UI tables and labels.
 */
export function formatUsDateTime(isoUtc?: string | null): string {
  if (!isoUtc) {
    return '';
  }
  const parsed = parseUtcTimestamp(isoUtc);
  if (!parsed) {
    return isoUtc;
  }
  return parsed.toLocaleString('en-US', {
    month: '2-digit',
    day: '2-digit',
    year: 'numeric',
    hour: 'numeric',
    minute: '2-digit',
  });
}

/**
 * Formats a UTC timestamp or Date into US MM/DD/YYYY using en-US locale.
 */
export function formatUsDateFromTimestamp(isoOrMs: string | number): string {
  const parsed = parseUtcTimestamp(isoOrMs);
  if (!parsed) {
    return String(isoOrMs);
  }
  return parsed.toLocaleDateString('en-US', {
    month: '2-digit',
    day: '2-digit',
    year: 'numeric',
  });
}

/**
 * Formats a UTC timestamp string into a relative time label ("Just now", "5m ago", "2h ago")
 * using UTC-safe parsing so timezone offsets never create phantom "5h ago" labels.
 */
export function formatRelativeTimeFromUtc(isoUtc: string | null | undefined): string {
  if (!isoUtc) {
    return '—';
  }
  const parsed = parseUtcTimestamp(isoUtc);
  if (!parsed) {
    return isoUtc;
  }
  const diffSeconds = Math.max(0, Math.floor((Date.now() - parsed.getTime()) / 1000));
  if (diffSeconds < 60) {
    return 'Just now';
  }
  const diffMinutes = Math.floor(diffSeconds / 60);
  if (diffMinutes < 60) {
    return `${diffMinutes}m ago`;
  }
  const diffHours = Math.floor(diffMinutes / 60);
  if (diffHours < 24) {
    return `${diffHours}h ago`;
  }
  const diffDays = Math.floor(diffHours / 24);
  if (diffDays < 30) {
    return `${diffDays}d ago`;
  }
  return formatUsDateFromTimestamp(parsed.getTime());
}
