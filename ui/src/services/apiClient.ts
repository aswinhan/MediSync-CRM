import { ROUTE_PATH } from '../types/constants';

const SESSION_STORAGE_KEY = 'medisync.auth.session.v2';

let csrfToken: string | null = null;
let unauthorizedHandler: (() => void) | null = null;

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  errors?: Record<string, string[]>;
  [key: string]: unknown;
}

export interface ApiRequestOptions {
  headers?: Record<string, string>;
  ifMatch?: string;
  signal?: AbortSignal;
  skipAuthRedirect?: boolean;
}

export interface ApiResponse<T> {
  data: T;
  etag: string | null;
  status: number;
}

export class ApiError extends Error {
  readonly status: number;
  readonly title: string;
  readonly detail?: string;
  readonly errors?: Record<string, string[]>;
  readonly problem?: ProblemDetails;

  constructor(
    status: number,
    title: string,
    detail?: string,
    errors?: Record<string, string[]>,
    problem?: ProblemDetails,
  ) {
    super(detail ? `${title}: ${detail}` : title);
    this.name = 'ApiError';
    this.status = status;
    this.title = title;
    this.detail = detail;
    this.errors = errors;
    this.problem = problem;
  }
}

/**
 * Stores the antiforgery token strictly in memory (never in browser storage).
 */
export function setCsrfToken(token: string | null): void {
  csrfToken = token && token.trim().length > 0 ? token.trim() : null;
}

export function getCsrfToken(): string | null {
  return csrfToken;
}

/**
 * Registers an optional callback invoked when a BFF call returns 401 Unauthorized.
 */
export function setUnauthorizedHandler(handler: (() => void) | null): void {
  unauthorizedHandler = handler;
}

function isMutatingMethod(method: string): boolean {
  const normalized = method.toUpperCase();
  return (
    normalized === 'POST' ||
    normalized === 'PUT' ||
    normalized === 'PATCH' ||
    normalized === 'DELETE'
  );
}

function clearClientAuthAndRedirectToLogin(): void {
  setCsrfToken(null);

  try {
    window.localStorage.removeItem(SESSION_STORAGE_KEY);
    window.sessionStorage.removeItem(SESSION_STORAGE_KEY);
  } catch {
    // Ignore storage access errors in restricted environments.
  }

  unauthorizedHandler?.();

  if (
    typeof window !== 'undefined' &&
    window.location.pathname !== ROUTE_PATH.LOGIN
  ) {
    window.location.replace(ROUTE_PATH.LOGIN);
  }
}

async function parseProblemDetails(
  response: Response,
): Promise<ProblemDetails | undefined> {
  const contentType = response.headers.get('content-type') ?? '';
  if (
    !contentType.includes('application/problem+json') &&
    !contentType.includes('application/json')
  ) {
    return undefined;
  }

  try {
    const raw = (await response.json()) as unknown;
    if (raw && typeof raw === 'object') {
      return raw as ProblemDetails;
    }
    return undefined;
  } catch {
    return undefined;
  }
}

async function handleErrorResponse(
  response: Response,
  options?: ApiRequestOptions,
): Promise<never> {
  const problem = await parseProblemDetails(response);
  const status = response.status;

  if (status === 401) {
    setCsrfToken(null);
    if (!options?.skipAuthRedirect) {
      clearClientAuthAndRedirectToLogin();
    }
    throw new ApiError(
      401,
      problem?.title ?? 'Session Expired',
      problem?.detail ?? 'Your session is invalid or has expired. Please sign in again.',
      problem?.errors,
      problem,
    );
  }

  if (status === 403) {
    throw new ApiError(
      403,
      problem?.title ?? 'Permission Denied',
      problem?.detail ?? 'You do not have permission to perform this action.',
      problem?.errors,
      problem,
    );
  }

  if (status === 409) {
    throw new ApiError(
      409,
      problem?.title ?? 'Concurrency Conflict',
      problem?.detail ??
        'This record was modified by another user. Reload the latest version and retry.',
      problem?.errors,
      problem,
    );
  }

  if (status === 423) {
    throw new ApiError(
      423,
      problem?.title ?? 'Profile Edit Locked',
      problem?.detail ??
        'This profile is locked by MDHHS Salesforce workflow status and cannot be edited.',
      problem?.errors,
      problem,
    );
  }

  throw new ApiError(
    status,
    problem?.title ?? `Request Failed (${status})`,
    problem?.detail ?? (response.statusText || 'An unexpected server error occurred.'),
    problem?.errors,
    problem,
  );
}

async function parseSuccessResponse<T>(
  response: Response,
): Promise<ApiResponse<T>> {
  const etag = response.headers.get('ETag');
  const status = response.status;

  if (status === 204 || status === 205) {
    return {
      data: undefined as T,
      etag,
      status,
    };
  }

  const contentType = response.headers.get('content-type') ?? '';
  if (contentType.includes('application/json')) {
    const text = await response.text();
    const parsed = text.trim().length > 0 ? (JSON.parse(text) as T) : (undefined as T);
    return {
      data: parsed,
      etag,
      status,
    };
  }

  const textBody = await response.text();
  return {
    data: (textBody as unknown) as T,
    etag,
    status,
  };
}

function buildRequestHeaders(
  method: string,
  options?: ApiRequestOptions,
  includeJsonContentType = false,
): Headers {
  const headers = new Headers();

  if (includeJsonContentType) {
    headers.set('Content-Type', 'application/json');
  }

  if (options?.headers) {
    for (const [key, value] of Object.entries(options.headers)) {
      headers.set(key, value);
    }
  }

  if (options?.ifMatch) {
    headers.set('If-Match', options.ifMatch);
  }

  if (isMutatingMethod(method) && csrfToken) {
    headers.set('X-CSRF-TOKEN', csrfToken);
  }

  return headers;
}

async function executeRequest<T>(
  method: string,
  url: string,
  body?: unknown,
  options?: ApiRequestOptions,
): Promise<ApiResponse<T>> {
  const hasJsonBody = body !== undefined;
  const headers = buildRequestHeaders(method, options, hasJsonBody);

  const response = await fetch(url, {
    method,
    credentials: 'include',
    headers,
    body: hasJsonBody ? JSON.stringify(body) : undefined,
    signal: options?.signal,
  });

  if (!response.ok) {
    return handleErrorResponse(response, options);
  }

  return parseSuccessResponse<T>(response);
}

async function executeMultipartUpload<T>(
  url: string,
  formData: FormData,
  options?: ApiRequestOptions,
): Promise<ApiResponse<T>> {
  // Never manually set Content-Type for FormData so the browser supplies the multipart boundary.
  const headers = buildRequestHeaders('POST', options, false);

  const response = await fetch(url, {
    method: 'POST',
    credentials: 'include',
    headers,
    body: formData,
    signal: options?.signal,
  });

  if (!response.ok) {
    return handleErrorResponse(response, options);
  }

  return parseSuccessResponse<T>(response);
}

async function executeDownloadBlob(
  url: string,
  options?: ApiRequestOptions,
): Promise<Blob> {
  const headers = buildRequestHeaders('GET', options, false);

  const response = await fetch(url, {
    method: 'GET',
    credentials: 'include',
    headers,
    signal: options?.signal,
  });

  if (!response.ok) {
    return handleErrorResponse(response, options);
  }

  return response.blob();
}

export function extractApiErrorMessage(
  error: unknown,
  fallback = 'Request failed. Please try again.',
): string {
  if (error instanceof ApiError) {
    if (error.errors) {
      const firstMessages = Object.values(error.errors).flat().filter(Boolean);
      if (firstMessages.length > 0) {
        return firstMessages.join(' ');
      }
    }
    if (error.detail && error.detail.trim().length > 0) {
      return error.detail;
    }
    if (error.title && error.title.trim().length > 0) {
      return error.title;
    }
  }
  if (error instanceof Error && error.message.trim().length > 0) {
    return error.message;
  }
  return fallback;
}

export const apiClient = {
  request: executeRequest,
  get: <T>(url: string, options?: ApiRequestOptions) =>
    executeRequest<T>('GET', url, undefined, options),
  post: <T>(url: string, body?: unknown, options?: ApiRequestOptions) =>
    executeRequest<T>('POST', url, body, options),
  put: <T>(url: string, body?: unknown, options?: ApiRequestOptions) =>
    executeRequest<T>('PUT', url, body, options),
  patch: <T>(url: string, body?: unknown, options?: ApiRequestOptions) =>
    executeRequest<T>('PATCH', url, body, options),
  delete: <T = void>(url: string, body?: unknown, options?: ApiRequestOptions) =>
    executeRequest<T>('DELETE', url, body, options),
  multipartUpload: executeMultipartUpload,
  downloadBlob: executeDownloadBlob,
  setCsrfToken,
  getCsrfToken,
  setUnauthorizedHandler,
};
