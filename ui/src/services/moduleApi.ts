import { apiClient } from './apiClient';
import type { BackendDocumentReferenceDto, BackendSalesforcePushResponse, PagedResponse } from './credentialingApi';

export interface DocumentReferenceDto extends BackendDocumentReferenceDto {
  documentId: string;
  fileName: string;
  sizeBytes: number;
  sha256Hash: string;
  ownerEntityType?: string | number;
  ownerEntityId?: string;
  childItemKey?: string | null;
  ucDocumentType?: string | number;
  ucDocumentTypeApiName?: string;
  documentCategory?: string | number;
  documentStatus?: string | number;
  isSuperseded?: boolean;
  supersededById?: string | null;
  syncStatus?: string | number;
  salesforceContentVersionId?: string | null;
  createdAtUtc?: string;
}

export interface DocumentVaultRowDto extends DocumentReferenceDto {
  ownerEntityType: string | number;
  ownerEntityId: string;
  ucDocumentTypeApiName: string;
  isSuperseded: boolean;
  ownerDisplayName: string;
  uploadedByUserId: string;
  uploadedByEmail: string;
}

export interface DocumentVaultSummaryDto {
  totalActivePdfs: number;
  totalStoredBytes: number;
  expiringWithin30Days: number;
  expiringIn60To90Days: number;
  expiredCount: number;
}

export interface SalesforceEnvironmentConfigDto {
  environmentKey: string;
  displayName: string;
  baseUrl: string;
  tokenUrl: string;
  apiVersion: string;
  clientId: string;
  clientSecretMasked: string;
  integrationUsername: string;
  integrationPasswordMasked: string;
  isActiveEnvironment: boolean;
  lastConnectionTestUtc: string | null;
  lastConnectionTestSucceeded: boolean | null;
  lastCatalogSyncUtc: string | null;
  activeServiceListingCount: number;
}

export interface SalesforceSettingsResponse {
  activeEnvironmentKey: string;
  environments: SalesforceEnvironmentConfigDto[];
}

export interface MasterPicklistItemDto {
  id: string;
  category: string;
  code: string;
  label: string;
  subCategoryOrOrg: string | null;
  sortOrder: number;
  isActive: boolean;
}

export interface MasterDataCategoryDto {
  category: string;
  items: MasterPicklistItemDto[];
}

export interface UpsertMasterPicklistItemRequest {
  category: string;
  label: string;
}

export interface SalesforcePreflightValidationErrorDto {
  code: string;
  documentType: string;
  fileName: string;
  documentId: string;
  message: string;
}

export interface SalesforcePreflightResponse {
  entityType: string | number;
  entityId: string;
  entityDisplayName: string;
  environment: string | number;
  dispatchTier: string | number;
  totalSubrequests: number;
  totalAttachments: number;
  totalRawPdfBytes: number;
  estimatedCollectionsBatches: number;
  willUseMultipartPdfUpload: boolean;
  isPostPublishAmendment: boolean;
  generatedChangeLogSummary: string | null;
  warnings: string[];
  compositeRequestPreviewJson: string;
  validationErrors?: SalesforcePreflightValidationErrorDto[] | null;
}

export interface SyncQueueSummaryDto {
  readyToSync: number;
  syncing: number;
  syncedToday: number;
  syncFailed: number;
}

export interface SyncQueueItemDto {
  itemKey: string;
  entityType: string | number;
  entityId: string;
  displayName: string;
  salesforceProfileId: string | null;
  profileStatus: string;
  psvStatus: string;
  syncStatus: string;
  recommendedTier: string | number;
  estimatedSubrequests: number;
  estimatedBase64Bytes: number;
  readinessPassed: boolean;
  validationErrorCount: number;
  isPostPublishAmendment: boolean;
  changeLogSummary: string | null;
  submissionJobId: string | null;
  jobStatus: string | null;
  errorMessage: string | null;
  lastActivityUtc: string | null;
  errorCode?: string | null;
  failedSubrequestReferenceId?: string | null;
  rawResponseExcerpt?: string | null;
}

export interface BatchSyncResponseDto {
  batchId: string;
  totalRequested: number;
  succeededCount: number;
  failedCount: number;
  results: Array<{ succeeded: boolean; displayName: string; errorCode?: string | null; errorMessage: string | null }>;
}

export interface AuditSummaryDto {
  totalLoggedEvents30d: number;
  profilesCreatedAndPublished: number;
  salesforceDispatchesCount: number;
  salesforceSuccessRatePercent: number;
  adminDeletesAndRbacChangesCount: number;
}

export interface AuditEventSummaryDto {
  sequenceNumber: number;
  eventId: string;
  timestampUtc: string;
  actorUserId: string;
  actorEmail: string;
  actorRoleSnapshot: string;
  correlationId: string;
  category: string | number;
  action: string | number;
  entityType: string;
  entityId: string;
  entityDisplayName: string;
  reason: string | null;
  diffCount: number;
  currentRowHash: string;
}

export interface AuditFieldDiffDto {
  fieldPath: string;
  fieldLabel: string;
  beforeValue: string;
  afterValue: string;
}

export interface AuditEventDetailDto extends AuditEventSummaryDto {
  clientIp: string;
  beforeAfterDiff: AuditFieldDiffDto[];
  previousRowHash: string;
  completeChangeLogPreview: string;
}

export interface AuditChainVerificationDto {
  isValid: boolean;
  verifiedCount: number;
  brokenAtSequenceNumber: number | null;
}

export interface DatabaseBackupHistoryDto {
  id: string;
  timestampUtc: string;
  operation: string | number;
  fileName: string;
  filePath: string;
  fileSizeBytes: number;
  initiatedBy: string;
  reason: string | null;
  status: string | number;
  errorMessage: string | null;
  auditEventId: string | null;
}

export interface DatabaseBackupSummaryDto {
  lastSuccessfulBackupUtc: string | null;
  latestBackupSizeBytes: number | null;
  latestBackupFileName: string | null;
  targetBackupPath: string;
  totalRecordedBackups: number;
  databaseName: string;
  confirmationPhrase: string;
}

export interface BackupFileItemDto {
  fileName: string;
  fullPath: string;
  sizeBytes: number;
  lastModifiedUtc: string;
}

export interface BackupDirectoryFilesResponse {
  directoryPath: string;
  databaseName: string;
  confirmationPhrase: string;
  files: BackupFileItemDto[];
}

export interface CreateDatabaseBackupRequest {
  targetDirectory?: string | null;
  fileName?: string | null;
  notes?: string | null;
  useCompression: boolean;
}

export interface RestoreDatabaseBackupRequest {
  existingFilePath: string;
  reason: string;
}

export interface PurgeAuditLogsRequest {
  olderThanUtc?: string | null;
  eventIds?: string[] | null;
  reason: string;
}

export interface PurgeAuditLogsResponse {
  deletedCount: number;
  purgeAuditEventId: string;
}

export interface DeleteDatabaseBackupRequest {
  reason: string;
  deleteFile: boolean;
}

export interface DeleteDatabaseBackupResponse {
  deletedId: string;
  fileName: string;
  fileDeleted: boolean;
  auditEventId: string | null;
}

export interface BulkDeleteDatabaseBackupsRequest {
  ids: string[];
  reason: string;
  deleteFiles: boolean;
}

export interface BulkDeleteDatabaseBackupsResponse {
  deletedCount: number;
  filesDeletedCount: number;
  auditEventId: string | null;
}

export function formatSalesforceDispatchTier(tier: string | number): string {
  const normalized = String(tier).toLowerCase();
  if (normalized === '2' || normalized.includes('graph')) return 'Tier 3: Composite Graph';
  if (normalized === '1' || normalized.includes('collection')) return 'Tier 2: Compressed Collections';
  return 'Tier 1: Standard Composite';
}

export function formatSalesforceEnvironment(environment: string | number): string {
  const normalized = String(environment).toLowerCase();
  if (normalized === '0' || normalized === 'production' || normalized === 'prod') return 'Production';
  return String(environment);
}

function queryString(params: Record<string, string | number | undefined>): string {
  const query = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && String(value).trim() !== '') {
      query.set(key, String(value));
    }
  }
  const text = query.toString();
  return text ? `?${text}` : '';
}

export const moduleApi = {
  uploadDocument(formData: FormData) {
    return apiClient.multipartUpload<DocumentReferenceDto>('/api/v1/documents/upload', formData);
  },
  getDocumentSummary() {
    return apiClient.get<DocumentVaultSummaryDto>('/api/v1/documents/summary');
  },
  getDocuments(params: Record<string, string | number | undefined>) {
    return apiClient.get<PagedResponse<DocumentVaultRowDto>>(`/api/v1/documents${queryString(params)}`);
  },
  replaceDocument(id: string, formData: FormData) {
    return apiClient.multipartUpload<DocumentReferenceDto>(`/api/v1/documents/${encodeURIComponent(id)}/replace`, formData);
  },
  archiveDocument(id: string, reason: string) {
    return apiClient.post<void>(`/api/v1/documents/${encodeURIComponent(id)}/archive`, { reason });
  },
  streamDocument(id: string) {
    return apiClient.downloadBlob(`/api/v1/documents/${encodeURIComponent(id)}/stream`);
  },
  getSalesforceSettings() {
    return apiClient.get<SalesforceSettingsResponse>('/api/v1/salesforce/settings');
  },
  getMasterData() {
    return apiClient.get<MasterDataCategoryDto[]>('/api/v1/master-data');
  },
  getAllMasterData() {
    return apiClient.get<MasterDataCategoryDto[]>('/api/v1/admin/master-data');
  },
  createMasterPicklistItem(body: UpsertMasterPicklistItemRequest) {
    return apiClient.post<MasterPicklistItemDto>('/api/v1/admin/master-data', body);
  },
  updateMasterPicklistItem(id: string, body: UpsertMasterPicklistItemRequest) {
    return apiClient.put<MasterPicklistItemDto>(`/api/v1/admin/master-data/${encodeURIComponent(id)}`, body);
  },
  toggleMasterPicklistItem(id: string) {
    return apiClient.patch<MasterPicklistItemDto>(`/api/v1/admin/master-data/${encodeURIComponent(id)}/toggle-active`);
  },
  updateSalesforceSettings(environmentKey: string, body: unknown) {
    return apiClient.put<SalesforceSettingsResponse>(`/api/v1/salesforce/settings/${encodeURIComponent(environmentKey)}`, body);
  },
  testSalesforceConnection(environmentKey: string) {
    return apiClient.post<{ succeeded: boolean; latencyMs: number; errorMessage: string | null }>(`/api/v1/salesforce/settings/${encodeURIComponent(environmentKey)}/test-connection`);
  },
  syncSalesforceCatalog() {
    return apiClient.post<{ syncedAtUtc: string; activeServiceListingCount: number; recordTypeCount: number }>('/api/v1/salesforce/settings/sync-catalog');
  },
  getSyncQueueSummary() {
    return apiClient.get<SyncQueueSummaryDto>('/api/v1/sync-queue/summary');
  },
  getSyncQueue(params: Record<string, string | number | undefined>) {
    return apiClient.get<PagedResponse<SyncQueueItemDto>>(`/api/v1/sync-queue${queryString(params)}`);
  },
  getSalesforcePreflight(entityType: string, id: string) {
    return apiClient.get<SalesforcePreflightResponse>(`/api/v1/salesforce/preflight/${encodeURIComponent(entityType)}/${encodeURIComponent(id)}`);
  },
  pushSalesforce(entityType: string, id: string) {
    return apiClient.post<BackendSalesforcePushResponse>(
      `/api/v1/salesforce/push/${encodeURIComponent(entityType)}/${encodeURIComponent(id)}`,
      { idempotencyKey: null, targetEnvironment: null },
    );
  },
  batchPush(items: Array<{ entityType: string; entityId: string }>) {
    return apiClient.post<BatchSyncResponseDto>('/api/v1/sync-queue/batch-push', { items });
  },
  getAuditSummary() {
    return apiClient.get<AuditSummaryDto>('/api/v1/audit/summary');
  },
  getAuditEvents(params: Record<string, string | number | undefined>) {
    return apiClient.get<PagedResponse<AuditEventSummaryDto>>(`/api/v1/audit${queryString(params)}`);
  },
  getAuditEvent(id: string) {
    return apiClient.get<AuditEventDetailDto>(`/api/v1/audit/${encodeURIComponent(id)}`);
  },
  verifyAuditChain() {
    return apiClient.get<AuditChainVerificationDto>('/api/v1/audit/verify-chain');
  },
  exportAudit(params: Record<string, string | number | undefined>) {
    return apiClient.downloadBlob(`/api/v1/audit/export${queryString(params)}`);
  },
  purgeAuditLogs(body: PurgeAuditLogsRequest) {
    return apiClient.delete<PurgeAuditLogsResponse>('/api/v1/audit', body);
  },
  getDatabaseBackupSummary() {
    return apiClient.get<DatabaseBackupSummaryDto>('/api/v1/admin/database-backup/summary');
  },
  getDatabaseBackupHistory(params: Record<string, string | number | undefined>) {
    return apiClient.get<PagedResponse<DatabaseBackupHistoryDto>>(`/api/v1/admin/database-backup/history${queryString(params)}`);
  },
  getDatabaseBackupFiles(directory?: string) {
    return apiClient.get<BackupDirectoryFilesResponse>(`/api/v1/admin/database-backup/files${queryString({ directory })}`);
  },
  createDatabaseBackup(body: CreateDatabaseBackupRequest) {
    return apiClient.post<DatabaseBackupHistoryDto>('/api/v1/admin/database-backup/create', body);
  },
  restoreDatabaseBackupFromPath(body: RestoreDatabaseBackupRequest) {
    return apiClient.post<DatabaseBackupHistoryDto>('/api/v1/admin/database-backup/restore', body);
  },
  restoreDatabaseBackupFromFile(formData: FormData) {
    return apiClient.multipartUpload<DatabaseBackupHistoryDto>('/api/v1/admin/database-backup/restore', formData);
  },
  downloadDatabaseBackup(id: string) {
    return apiClient.downloadBlob(`/api/v1/admin/database-backup/${encodeURIComponent(id)}/download`);
  },
  deleteDatabaseBackup(id: string, body: DeleteDatabaseBackupRequest) {
    return apiClient.delete<DeleteDatabaseBackupResponse>(`/api/v1/admin/database-backup/${encodeURIComponent(id)}`, body);
  },
  bulkDeleteDatabaseBackups(body: BulkDeleteDatabaseBackupsRequest) {
    return apiClient.delete<BulkDeleteDatabaseBackupsResponse>('/api/v1/admin/database-backup/bulk', body);
  },
};
