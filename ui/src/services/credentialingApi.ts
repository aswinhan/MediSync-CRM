import {
  PROFILE_STATUS,
  PSV_STATUS,
  SYNC_STATUS,
  type ProfileStatus,
  type PsvStatus,
  type SyncStatus,
} from '../types/constants';
import { apiClient, type ApiResponse } from './apiClient';
import { formatRelativeTimeFromUtc as formatSharedRelativeTimeFromUtc } from '../utils/dateFormat';

export interface PagedResponse<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface DirectoryQueryParams {
  search?: string;
  profileStatus?: string;
  psvStatus?: string;
  expiryWindowDays?: string;
  syncStatus?: string;
  sortBy?: string;
  sortDir?: 'asc' | 'desc';
  page?: number;
  pageSize?: number;
}

export interface BackendDocumentReferenceDto {
  documentId: string | null;
  fileName: string | null;
  expirationDate: string | null;
  status: string | null;
  sizeBytes?: number | null;
  fileSizeBytes?: number | null;
  sha256Hash?: string;
  documentCategory?: string | number;
}

export interface BackendPractitionerSummaryDto {
  id: string;
  salesforceProfileId: string | null;
  displayName: string;
  npiNumber: string | null;
  taxIdLast4: string;
  completionPercentage: number;
  profileStatus: string;
  psvStatus: string;
  syncStatus: string;
  lastSyncedAtUtc: string | null;
  nearestDocumentExpiryUtc: string | null;
  createdAtUtc: string;
  updatedAtUtc: string | null;
  rowVersionBase64: string;
}

export interface BackendSubmissionDetailsDto {
  submissionDate: string | null;
  submittedByEmail: string | null;
  salesforceProfileId: string | null;
  salesforceRecordTypeId?: string | null;
}

export interface BackendPractitionerIdentityDto {
  firstName: string | null;
  middleName: string | null;
  lastName: string | null;
  formerLastName: string | null;
  dateOfBirth: string | null;
  taxIdRaw: string | null;
  individualNpi: string | null;
  isMedicareProvider: boolean;
  medicareNumber: string | null;
}

export interface BackendAddressDetailsDto {
  street1: string | null;
  street2: string | null;
  city: string | null;
  state: string | null;
  zipCode: string | null;
  county: string | null;
}

export interface BackendEducationRecordDto {
  degree: string | null;
  collegeName: string | null;
  collegeAddress: string | null;
  graduationDate: string | null;
}

export interface BackendPostGraduateTrainingDto {
  hospitalAddress: string | null;
  institutionName: string | null;
  trainingType: string | null;
  specialty: string | null;
  startDate: string | null;
  endDate: string | null;
}

export interface BackendHospitalAffiliationDto {
  hospitalName: string | null;
  hospitalAddress: string | null;
  category: string | null;
  startDate: string | null;
  endDate: string | null;
  isCurrentAffiliation: boolean;
}

export interface BackendLicenseCertificationDto {
  licenseCertificationType: number | string;
  laraLicenseType: string | null;
  otherLicenseType: string | null;
  boardCertification: string | null;
  otherBoardCertification: string | null;
  nursingCertification: string | null;
  expirationDate: string | null;
  status: string | null;
  documentRef: BackendDocumentReferenceDto | null;
}

export interface BackendProfessionalBackgroundDto {
  specialties: string[];
  otherSpecialty: string | null;
  languagesSpoken: string[];
  culturalCompetencyTrained: string | null;
  culturalCompetencyDetails?: string | null;
  certificateOfLiability: boolean;
  certificateOfLiabilityExpirationDate: string | null;
  certificateOfLiabilityDocumentRef: BackendDocumentReferenceDto | null;
  currentMalpracticeInsuranceCoverage: string | null;
  malpracticeExpirationDate: string | null;
  malpracticeDocumentRef: BackendDocumentReferenceDto | null;
  malpracticeExplanation: string | null;
}

export interface BackendWorkHistoryDto {
  fiveYearWorkHistory: boolean;
  fiveYearWorkHistoryDocumentRef: BackendDocumentReferenceDto | null;
  sixMonthEmploymentGap: string | null;
  gapStartDate: string | null;
  gapEndDate: string | null;
  gapActivity: string | null;
  gapReason: string | null;
}

export interface BackendDisclosuresAndAttestationsDto {
  canPerformEssentialDuties: string | null;
  canPerformEssentialDutiesReason: string | null;
  lackOfPresentIllegalDrugUse: string | null;
  lackOfPresentIllegalDrugUseExplanation: string | null;
  historyOfLossOfLicense: string | null;
  historyOfLossOfLicenseExplanation: string | null;
  historyOfFelonyConvictions: string | null;
  historyOfFelonyConvictionsExplanation: string | null;
  historyOfLossOrLimitationsOfPrivileges: string | null;
  historyOfLossOrLimitationsOfPrivilegesExplanation: string | null;
  appealNoticeAcknowledged: boolean;
  attestationSignature: string | null;
  attestationSignedAtUtc: string | null;
}

export interface BackendPsvDetailsDto {
  psvId: string | null;
  psvType: string | null;
  psvRecordStatus: number | string;
  psvCreationDate: string | null;
  psvCompletionDate: string | null;
  psvExpirationDate: string | null;
  primarySourceVerifier: string | null;
  psvOwner: string | null;
  verifierAccreditingOrganization: string | null;
  otherAccreditingOrganization: string | null;
  ichatBackgroundCheck: boolean;
  ichatDocumentRef: BackendDocumentReferenceDto | null;
  workforceBackgroundCheck: boolean;
  workforceDocumentRef: BackendDocumentReferenceDto | null;
  medicareBaseEnrollment?: boolean;
  medicareOptOut: boolean;
  laraUploaded: boolean;
  laraLicenseType: string | null;
  laraDocumentRef: BackendDocumentReferenceDto | null;
  officialTranscript: boolean;
  officialTranscriptDocumentRef: BackendDocumentReferenceDto | null;
  degreeVerification: boolean;
  degreeVerificationDocumentRef: BackendDocumentReferenceDto | null;
  ecfmg: boolean;
  ecfmgDocumentRef: BackendDocumentReferenceDto | null;
  amaVerification: boolean;
  amaDocumentRef: BackendDocumentReferenceDto | null;
  aoaVerification: boolean;
  aoaDocumentRef: BackendDocumentReferenceDto | null;
  mcbapVerification?: boolean;
  mcbapDocumentRef?: BackendDocumentReferenceDto | null;
  mdhhsSanctionedProviderCheck: boolean;
  mdhhsSanctionedDocumentRef: BackendDocumentReferenceDto | null;
  officeOfInspectorGeneralCheck: boolean;
  oigDocumentRef: BackendDocumentReferenceDto | null;
  samGovCheck: boolean;
  samGovDocumentRef: BackendDocumentReferenceDto | null;
  miPublicSexOffenderRegistryCheck: boolean;
  miPsorDocumentRef: BackendDocumentReferenceDto | null;
  nationalSexOffenderRegistryCheck: boolean;
  nationalPsorDocumentRef: BackendDocumentReferenceDto | null;
}

export interface BackendPractitionerDocumentDto {
  submissionDetails: BackendSubmissionDetailsDto;
  practitionerIdentity: BackendPractitionerIdentityDto;
  officeAddress: BackendAddressDetailsDto;
  homeAddress: BackendAddressDetailsDto;
  sameAsOfficeAddress: boolean;
  educationRecords: BackendEducationRecordDto[];
  postGraduateMedicalTrainingRecords: BackendPostGraduateTrainingDto[];
  hospitalAffiliations: BackendHospitalAffiliationDto[];
  licensesAndCertifications: BackendLicenseCertificationDto[];
  professionalBackground: BackendProfessionalBackgroundDto;
  workHistory: BackendWorkHistoryDto;
  disclosuresAndAttestations: BackendDisclosuresAndAttestationsDto;
  psvDetails: BackendPsvDetailsDto;
}

export interface BackendPractitionerDetailDto {
  id: string;
  salesforceProfileId: string | null;
  displayName: string;
  taxIdLast4: string;
  npiNumber: string | null;
  profileStatus: number | string;
  psvStatus: number | string;
  syncStatus: number | string;
  completionPercentage: number;
  nearestDocumentExpiryUtc: string | null;
  rowVersionBase64: string;
  profileDocument: BackendPractitionerDocumentDto;
  lastPublishedSnapshot: BackendPractitionerDocumentDto | null;
  createdAtUtc: string;
  updatedAtUtc: string | null;
}

export interface BackendOrganizationSummaryDto {
  id: string;
  salesforceProfileId: string | null;
  legalOrganizationName: string;
  primaryContactName: string;
  taxIdLast4: string;
  organizationNpi: string | null;
  completionPercentage: number;
  profileStatus: string;
  psvStatus: string;
  syncStatus: string;
  lastSyncedAtUtc: string | null;
  nearestDocumentExpiryUtc: string | null;
  rowVersionBase64: string;
  createdAtUtc: string;
  updatedAtUtc: string | null;
}

export interface BackendOrganizationSubmissionDetailsDto {
  submittedByEmail: string | null;
  salesforceProfileId: string | null;
  salesforceRecordTypeId?: string | null;
}

export interface BackendOrganizationDetailsSectionDto {
  legalOrganizationName: string | null;
  taxIdRaw: string | null;
  organizationNpi: string | null;
  groupAffiliation: string | null;
  website: string | null;
  primaryEmail: string | null;
  culturalCompetencyTrained: boolean;
  languagesSpoken: string[];
  medicaidEnrolled: boolean;
  medicareEnrolled: boolean;
  interpretationServicesOffered: boolean;
  isOrganizationAccredited: boolean;
  hasSpecialtyKnownFor: boolean;
  specialties: string[];
  specialtyOther: string | null;
  officeSecondaryPhone: string | null;
  officePhone: string | null;
  officeFax: string | null;
}

export interface BackendCredentialingContactDto {
  firstName: string | null;
  lastName: string | null;
  role: string | null;
  email: string | null;
  phone: string | null;
  isPrimary: boolean;
}

export interface BackendDirectServiceDto {
  serviceListingId: string | null;
  serviceName: string | null;
  isCertification: boolean;
  serviceLocationLicenseNumber: string | null;
  serviceLocationLicenseExpiration: string | null;
  serviceLocationLicenseStatus: string | null;
}

export interface BackendServiceLocationDto {
  accountSiteId: string | null;
  accountSiteLabel: string | null;
  hoursOfOperation: string | null;
  accessibilityAccommodations: string[];
  accessibilityOther: string | null;
  licensedFacility: boolean;
  facilityLicenseConfirmed: boolean;
  facilityLicenseNumber: string | null;
  facilityLicenseExpiration: string | null;
  facilityLicenseStatus: string | null;
  directServices: BackendDirectServiceDto[];
}

export interface BackendOrganizationAccreditationSectionDto {
  isOrganizationAccredited: boolean;
  accreditingBody: string | null;
  accreditingBodyOther: string | null;
  lastAccreditationSurveyDate: string | null;
  accreditationStartDate: string | null;
  accreditationEndDate: string | null;
  proofOfAccreditation: boolean;
  proofOfAccreditationExpiration: string | null;
  proofOfAccreditationStatus: string | null;
  proofOfAccreditationDocumentRef: BackendDocumentReferenceDto | null;
}

export interface BackendOrganizationDocumentSlotDto {
  documentRef: BackendDocumentReferenceDto | null;
  expirationDate: string | null;
  status: string | null;
}

export interface BackendOrganizationDocumentsSectionDto {
  w9: BackendOrganizationDocumentSlotDto;
  disclosureForm: BackendOrganizationDocumentSlotDto;
  professionalLiability: BackendOrganizationDocumentSlotDto;
  commercialLiability: BackendOrganizationDocumentSlotDto;
  workersCompensation: BackendOrganizationDocumentSlotDto;
  cyberLiabilityApplicable: boolean;
  cyberLiability: BackendOrganizationDocumentSlotDto;
}

export interface BackendOrganizationDisclosuresSectionDto {
  appealNoticeAcknowledged: boolean;
  fiveYearOrgLiabilityClaims: number | string;
  fiveYearOrgLiabilityClaimsExplanation: string | null;
  orgAccreditationRevokedOrLimited: number | string;
  orgAccreditationRevokedOrLimitedExplanation: string | null;
  actionPendingCurrentAccreditation: number | string;
  actionPendingCurrentAccreditationExplanation: string | null;
  actionPendingOrgLicense: number | string;
  actionPendingOrgLicenseExplanation: string | null;
  orgMedicaidSanctions: number | string;
  orgMedicaidSanctionsExplanation: string | null;
  orgMedicareSanctions: number | string;
  orgMedicareSanctionsExplanation: string | null;
  orgInsuranceInitiallyRefused: number | string;
  orgInsuranceInitiallyRefusedExplanation: string | null;
  orgDefendantSudPayment50k: number | string;
  orgDefendantSudPayment50kExplanation: string | null;
  orgMalpracticeClaimsSud: number | string;
  orgMalpracticeClaimsSudExplanation: string | null;
  attestationSignature: string | null;
  attestationSignedAtUtc?: string | null;
}

export interface BackendOrganizationPsvSectionDto {
  psvId: string | null;
  psvType: string | null;
  psvExpirationDate: string | null;
  oneHundredEightyDaysPassed: boolean;
  psvSubscriptionDeadline: string | null;
  daysUntilSubscriptionDeadline: number | null;
  psvRecordStatus: number | string;
  psvCreationDate: string | null;
  psvCompletionDate: string | null;
  primarySourceVerifier: string | null;
  psvOwner: string | null;
  verifierAccreditingOrganization: string | null;
  otherAccreditingOrganization: string | null;
  mdhhsSanctionedProviderCheck: boolean;
  mdhhsSanctionedDocumentRef: BackendDocumentReferenceDto | null;
  officeOfInspectorGeneralCheck: boolean;
  oigDocumentRef: BackendDocumentReferenceDto | null;
  samGovCheck: boolean;
  samGovDocumentRef: BackendDocumentReferenceDto | null;
  laraUploaded: boolean;
  laraLicenseType: string | null;
  laraDocumentRef: BackendDocumentReferenceDto | null;
  proofOfAccreditationVerified: boolean;
  disciplinaryStatusChecked: boolean;
  orgLiabilityClaimsVerified: boolean;
  onSiteQualityAssessmentCompleted: boolean;
}

export interface BackendOrganizationDocumentDto {
  submissionDetails: BackendOrganizationSubmissionDetailsDto;
  organizationDetails: BackendOrganizationDetailsSectionDto;
  officeAddress: BackendAddressDetailsDto;
  credentialingContacts: BackendCredentialingContactDto[];
  serviceLocations: BackendServiceLocationDto[];
  accreditationInfo: BackendOrganizationAccreditationSectionDto;
  organizationDocuments: BackendOrganizationDocumentsSectionDto;
  organizationDisclosuresAndAttestation: BackendOrganizationDisclosuresSectionDto;
  organizationPsvDetails: BackendOrganizationPsvSectionDto;
}

export interface BackendOrganizationDetailDto {
  id: string;
  salesforceProfileId: string | null;
  legalOrganizationName: string;
  taxIdLast4: string;
  organizationNpi: string | null;
  primaryContactName: string;
  serviceLocationCount: number;
  directServiceCount: number;
  accreditingBodySummary: string;
  profileStatus: number | string;
  psvStatus: number | string;
  syncStatus: number | string;
  completionPercentage: number;
  nearestDocumentExpiryUtc: string | null;
  rowVersionBase64: string;
  profileDocument: BackendOrganizationDocumentDto;
  lastPublishedSnapshot: BackendOrganizationDocumentDto | null;
  createdAtUtc: string;
  updatedAtUtc: string | null;
}

export interface BackendExpiringDocumentDto {
  documentId: string;
  ownerEntityType: string | number;
  ownerEntityId: string;
  ucDocumentType: string | number;
  ucDocumentTypeApiName: string;
  fileName: string;
  expirationDate: string | null;
  documentStatus: string | number;
  daysRemaining: number | null;
}

export interface BackendDocumentVaultSummaryDto {
  totalActivePdfs: number;
  totalStoredBytes: number;
  expiringWithin30Days: number;
  expiringIn60To90Days: number;
  expiredCount: number;
}

export interface BackendAuditEventSummaryDto {
  sequenceNumber: number;
  eventId: string;
  timestampUtc: string;
  actorUserId: string;
  actorEmail: string;
  actorRoleSnapshot: string;
  correlationId: string;
  category: number | string;
  action: number | string;
  entityType: string;
  entityId: string;
  entityDisplayName: string;
  reason: string | null;
  diffCount: number;
  currentRowHash: string;
}

export interface BackendSalesforcePullResponse {
  entityType: string;
  localProfileId: string;
  salesforceProfileId: string;
  environment: string;
  applicationStatus: string;
  isEditLockedInCrm: boolean;
  providerName: string | null;
  responsibleCoordinator: string | null;
  recordTypeId?: string | null;
}

export interface BackendServiceListingItemDto {
  id: string;
  name: string;
}

export interface BackendAccountSiteItemDto {
  id: string;
  name: string;
  addressSummary: string | null;
}

export interface BackendSalesforcePushResponse {
  submissionJobId: string;
  status: string;
  dispatchTier: string | number;
  environment: string | number;
  salesforceProfileId: string | null;
  totalSubrequests: number;
  allOrNoneRolledBack: boolean;
  failedSubrequestReferenceId: string | null;
  errorCode: string | null;
  errorMessage: string | null;
  createdRecords: Array<{ referenceId: string; salesforceId: string | null; objectApiName: string; httpStatusCode: number }>;
  documentToContentVersionIdMap?: Record<string, string> | null;
  failedFields?: string[] | null;
  rejectedValue?: string | null;
}

export function isSalesforcePushFailure(
  pushResult: BackendSalesforcePushResponse | null | undefined,
): boolean {
  if (!pushResult) return false;
  const normalizedStatus = String(pushResult.status ?? '').toLowerCase();
  return (
    Boolean(pushResult.errorMessage) ||
    Boolean(pushResult.errorCode) ||
    normalizedStatus === 'failed' ||
    normalizedStatus === 'rolledback' ||
    normalizedStatus === 'deadlettered'
  );
}

export function formatSalesforcePushError(
  pushResult: BackendSalesforcePushResponse,
): string {
  const details: string[] = [];
  if (pushResult.failedSubrequestReferenceId) {
    details.push(`Subrequest '${pushResult.failedSubrequestReferenceId}'`);
  }
  if (pushResult.failedFields && pushResult.failedFields.length > 0) {
    details.push(`field ${pushResult.failedFields.join(', ')}`);
  }
  if (pushResult.rejectedValue) {
    details.push(`rejected value '${pushResult.rejectedValue}'`);
  }
  if (pushResult.errorCode) {
    details.push(pushResult.errorCode);
  }
  const baseMessage = pushResult.errorMessage?.trim() || 'Salesforce transaction failed.';
  if (details.length === 0) {
    return baseMessage;
  }
  const prefix = details.join(' · ');
  return baseMessage.includes(pushResult.failedSubrequestReferenceId ?? '___')
    ? (pushResult.errorCode && !baseMessage.includes(pushResult.errorCode)
        ? `[${pushResult.errorCode}] ${baseMessage}`
        : baseMessage)
    : `${prefix}: ${baseMessage}`;
}

export function formatSalesforcePushSuccess(
  entityLabel: string,
  pushResult: BackendSalesforcePushResponse,
): string {
  const details: string[] = [];
  if (pushResult.salesforceProfileId) {
    details.push(`Profile ${pushResult.salesforceProfileId}`);
  }
  if (pushResult.totalSubrequests > 0) {
    details.push(`${pushResult.totalSubrequests} subrequest(s)`);
  }
  const uploadedDocsCount = pushResult.documentToContentVersionIdMap
    ? Object.keys(pushResult.documentToContentVersionIdMap).length
    : 0;
  if (uploadedDocsCount > 0) {
    details.push(`${uploadedDocsCount} PDF(s) synced`);
  }
  return details.length > 0
    ? `Synced ${entityLabel} to Salesforce (${details.join(' • ')}).`
    : `Synced ${entityLabel} to Salesforce successfully.`;
}

export function normalizeProfileStatusLabel(
  rawValue: number | string | null | undefined,
): ProfileStatus {
  if (typeof rawValue === 'number') {
    const byIndex: readonly ProfileStatus[] = [
      PROFILE_STATUS.DRAFT,
      PROFILE_STATUS.IN_REVIEW,
      PROFILE_STATUS.COMPLETED,
      PROFILE_STATUS.READY_TO_SYNC,
      PROFILE_STATUS.PUBLISHED,
      PROFILE_STATUS.AMENDMENT_DRAFT,
    ];
    return byIndex[rawValue] ?? PROFILE_STATUS.DRAFT;
  }

  switch (String(rawValue ?? '').trim().toLowerCase()) {
    case 'inreview':
    case 'in review':
      return PROFILE_STATUS.IN_REVIEW;
    case 'completed':
      return PROFILE_STATUS.COMPLETED;
    case 'syncing':
    case 'readytosync':
    case 'ready to sync':
      return PROFILE_STATUS.READY_TO_SYNC;
    case 'published':
      return PROFILE_STATUS.PUBLISHED;
    case 'amendmentdraft':
    case 'amendment draft':
      return PROFILE_STATUS.AMENDMENT_DRAFT;
    case 'syncfailed':
    case 'sync failed':
      return PROFILE_STATUS.SYNC_FAILED;
    default:
      return PROFILE_STATUS.DRAFT;
  }
}

export function normalizePsvStatusLabel(
  rawValue: number | string | null | undefined,
): PsvStatus {
  if (typeof rawValue === 'number') {
    const byIndex: readonly PsvStatus[] = [
      PSV_STATUS.NOT_STARTED,
      PSV_STATUS.IN_PROGRESS,
      PSV_STATUS.COMPLETE,
      PSV_STATUS.EXPIRED_LICENSURE,
      PSV_STATUS.EXPIRED,
    ];
    return byIndex[rawValue] ?? PSV_STATUS.NOT_STARTED;
  }

  switch (String(rawValue ?? '').trim().toLowerCase()) {
    case 'inprogress':
    case 'in-progress':
    case 'in progress':
      return PSV_STATUS.IN_PROGRESS;
    case 'complete':
      return PSV_STATUS.COMPLETE;
    case 'expiredlicensure':
    case 'expired licensure/cert':
    case 'expired licensure/certification':
      return PSV_STATUS.EXPIRED_LICENSURE;
    case 'expired':
      return PSV_STATUS.EXPIRED;
    default:
      return PSV_STATUS.NOT_STARTED;
  }
}

export function normalizeSyncStatusLabel(
  rawValue: number | string | null | undefined,
): SyncStatus {
  if (typeof rawValue === 'number') {
    const byIndex: readonly SyncStatus[] = [
      SYNC_STATUS.NOT_SYNCED,
      SYNC_STATUS.NOT_SYNCED,
      SYNC_STATUS.SYNCED,
      SYNC_STATUS.FAILED,
      SYNC_STATUS.EDIT_LOCKED,
    ];
    return byIndex[rawValue] ?? SYNC_STATUS.NOT_SYNCED;
  }

  switch (String(rawValue ?? '').trim().toLowerCase()) {
    case 'synced':
      return SYNC_STATUS.SYNCED;
    case 'syncfailed':
    case 'sync failed':
      return SYNC_STATUS.FAILED;
    case 'editlockedincrm':
    case 'edit locked':
      return SYNC_STATUS.EDIT_LOCKED;
    default:
      return SYNC_STATUS.NOT_SYNCED;
  }
}

export function toBackendProfileStatusParam(
  uiStatus: string,
): string | undefined {
  switch (uiStatus) {
    case PROFILE_STATUS.DRAFT:
      return 'Draft';
    case PROFILE_STATUS.IN_REVIEW:
      return 'InReview';
    case PROFILE_STATUS.COMPLETED:
      return 'Completed';
    case PROFILE_STATUS.READY_TO_SYNC:
      return 'Syncing';
    case PROFILE_STATUS.PUBLISHED:
      return 'Published';
    case PROFILE_STATUS.AMENDMENT_DRAFT:
      return 'AmendmentDraft';
    default:
      return undefined;
  }
}

export function toBackendPsvStatusParam(uiStatus: string): string | undefined {
  switch (uiStatus) {
    case PSV_STATUS.NOT_STARTED:
      return 'NotStarted';
    case PSV_STATUS.IN_PROGRESS:
      return 'InProgress';
    case PSV_STATUS.COMPLETE:
      return 'Complete';
    case PSV_STATUS.EXPIRED_LICENSURE:
      return 'ExpiredLicensure';
    case PSV_STATUS.EXPIRED:
      return 'Expired';
    default:
      return undefined;
  }
}

export function toBackendSyncStatusParam(
  uiStatus: string,
): string | undefined {
  switch (uiStatus) {
    case SYNC_STATUS.NOT_SYNCED:
      return 'NotSynced';
    case SYNC_STATUS.SYNCED:
      return 'Synced';
    case SYNC_STATUS.FAILED:
      return 'SyncFailed';
    case SYNC_STATUS.EDIT_LOCKED:
      return 'EditLockedInCrm';
    default:
      return undefined;
  }
}

export function toBackendExpiryWindowParam(
  uiRisk: string,
): string | undefined {
  switch (uiRisk) {
    case 'within_30d':
      return '30';
    case 'within_60d':
      return '60';
    case 'within_90d':
      return '90';
    case 'expired':
      return 'expired';
    default:
      return undefined;
  }
}

function buildDirectoryQueryString(params: DirectoryQueryParams): string {
  const searchParams = new URLSearchParams();
  if (params.search?.trim()) {
    searchParams.set('search', params.search.trim());
  }
  const profileParam = params.profileStatus
    ? toBackendProfileStatusParam(params.profileStatus)
    : undefined;
  if (profileParam) {
    searchParams.set('profileStatus', profileParam);
  }
  const psvParam = params.psvStatus
    ? toBackendPsvStatusParam(params.psvStatus)
    : undefined;
  if (psvParam) {
    searchParams.set('psvStatus', psvParam);
  }
  const expiryParam = params.expiryWindowDays
    ? toBackendExpiryWindowParam(params.expiryWindowDays)
    : undefined;
  if (expiryParam) {
    searchParams.set('expiryWindowDays', expiryParam);
  }
  const syncParam = params.syncStatus
    ? toBackendSyncStatusParam(params.syncStatus)
    : undefined;
  if (syncParam) {
    searchParams.set('syncStatus', syncParam);
  }
  if (params.sortBy) {
    searchParams.set('sortBy', params.sortBy);
  }
  if (params.sortDir) {
    searchParams.set('sortDir', params.sortDir);
  }
  if (params.page && params.page >= 1) {
    searchParams.set('page', String(params.page));
  }
  if (params.pageSize && params.pageSize >= 1) {
    searchParams.set('pageSize', String(params.pageSize));
  }
  const qs = searchParams.toString();
  return qs ? `?${qs}` : '';
}

export function formatRelativeTimeFromUtc(isoUtc: string | null | undefined): string {
  return formatSharedRelativeTimeFromUtc(isoUtc);
}

export const credentialingApi = {
  // Practitioners
  async listPractitioners(
    params: DirectoryQueryParams = {},
  ): Promise<PagedResponse<BackendPractitionerSummaryDto>> {
    const response = await apiClient.get<
      PagedResponse<BackendPractitionerSummaryDto>
    >(`/api/v1/practitioners${buildDirectoryQueryString(params)}`);
    return response.data;
  },

  async getPractitioner(
    id: string,
  ): Promise<ApiResponse<BackendPractitionerDetailDto>> {
    return apiClient.get<BackendPractitionerDetailDto>(
      `/api/v1/practitioners/${id}`,
    );
  },

  async createPractitioner(
    profileDocument: BackendPractitionerDocumentDto,
  ): Promise<ApiResponse<BackendPractitionerDetailDto>> {
    return apiClient.post<BackendPractitionerDetailDto>(
      '/api/v1/practitioners',
      { profileDocument },
    );
  },

  async patchPractitionerDraft(
    id: string,
    profileDocument: BackendPractitionerDocumentDto,
    options: { ifMatch?: string; step?: number; wizardExit?: boolean } = {},
  ): Promise<ApiResponse<BackendPractitionerDetailDto>> {
    const query = new URLSearchParams();
    if (options.step !== undefined) {
      query.set('step', String(options.step));
    }
    if (options.wizardExit !== undefined) {
      query.set('wizardExit', String(options.wizardExit));
    }
    const qs = query.toString();
    return apiClient.patch<BackendPractitionerDetailDto>(
      `/api/v1/practitioners/${id}/draft${qs ? `?${qs}` : ''}`,
      { profileDocument },
      { ifMatch: options.ifMatch },
    );
  },

  async patchPractitionerPsv(
    id: string,
    psvDetails: BackendPsvDetailsDto,
    options: { ifMatch?: string } = {},
  ): Promise<ApiResponse<BackendPractitionerDetailDto>> {
    return apiClient.patch<BackendPractitionerDetailDto>(
      `/api/v1/practitioners/${id}/psv`,
      { psvDetails },
      { ifMatch: options.ifMatch },
    );
  },

  async completePractitioner(
    id: string,
  ): Promise<ApiResponse<BackendPractitionerDetailDto>> {
    return apiClient.post<BackendPractitionerDetailDto>(
      `/api/v1/practitioners/${id}/complete`,
    );
  },

  async amendPractitioner(
    id: string,
  ): Promise<ApiResponse<BackendPractitionerDetailDto>> {
    return apiClient.post<BackendPractitionerDetailDto>(
      `/api/v1/practitioners/${id}/amend`,
    );
  },

  async deletePractitioner(id: string, reason: string): Promise<void> {
    await apiClient.delete<void>(`/api/v1/practitioners/${id}`, { reason });
  },

  // Organizations
  async listOrganizations(
    params: DirectoryQueryParams = {},
  ): Promise<PagedResponse<BackendOrganizationSummaryDto>> {
    const response = await apiClient.get<
      PagedResponse<BackendOrganizationSummaryDto>
    >(`/api/v1/organizations${buildDirectoryQueryString(params)}`);
    return response.data;
  },

  async getOrganization(
    id: string,
  ): Promise<ApiResponse<BackendOrganizationDetailDto>> {
    return apiClient.get<BackendOrganizationDetailDto>(
      `/api/v1/organizations/${id}`,
    );
  },

  async createOrganization(
    profileDocument: BackendOrganizationDocumentDto,
  ): Promise<ApiResponse<BackendOrganizationDetailDto>> {
    return apiClient.post<BackendOrganizationDetailDto>(
      '/api/v1/organizations',
      { profileDocument },
    );
  },

  async patchOrganizationDraft(
    id: string,
    profileDocument: BackendOrganizationDocumentDto,
    options: { ifMatch?: string; step?: number; wizardExit?: boolean } = {},
  ): Promise<ApiResponse<BackendOrganizationDetailDto>> {
    const query = new URLSearchParams();
    if (options.step !== undefined) {
      query.set('step', String(options.step));
    }
    if (options.wizardExit !== undefined) {
      query.set('wizardExit', String(options.wizardExit));
    }
    const qs = query.toString();
    return apiClient.patch<BackendOrganizationDetailDto>(
      `/api/v1/organizations/${id}/draft${qs ? `?${qs}` : ''}`,
      { profileDocument },
      { ifMatch: options.ifMatch },
    );
  },

  async patchOrganizationPsv(
    id: string,
    organizationPsvDetails: BackendOrganizationPsvSectionDto,
    options: { ifMatch?: string } = {},
  ): Promise<ApiResponse<BackendOrganizationDetailDto>> {
    return apiClient.patch<BackendOrganizationDetailDto>(
      `/api/v1/organizations/${id}/psv`,
      { organizationPsvDetails },
      { ifMatch: options.ifMatch },
    );
  },

  async completeOrganization(
    id: string,
  ): Promise<ApiResponse<BackendOrganizationDetailDto>> {
    return apiClient.post<BackendOrganizationDetailDto>(
      `/api/v1/organizations/${id}/complete`,
    );
  },

  async amendOrganization(
    id: string,
  ): Promise<ApiResponse<BackendOrganizationDetailDto>> {
    return apiClient.post<BackendOrganizationDetailDto>(
      `/api/v1/organizations/${id}/amend`,
    );
  },

  async deleteOrganization(id: string, reason: string): Promise<void> {
    await apiClient.delete<void>(`/api/v1/organizations/${id}`, { reason });
  },

  // Documents
  async getExpiringDocuments(
    days = 90,
    includeExpired = true,
  ): Promise<BackendExpiringDocumentDto[]> {
    const response = await apiClient.get<BackendExpiringDocumentDto[]>(
      `/api/v1/documents/expiring?days=${days}&includeExpired=${String(includeExpired)}`,
    );
    return response.data;
  },

  async getDocumentVaultSummary(): Promise<BackendDocumentVaultSummaryDto> {
    const response = await apiClient.get<BackendDocumentVaultSummaryDto>(
      '/api/v1/documents/summary',
    );
    return response.data;
  },

  // Activity Audit
  async getRecentAuditEvents(
    pageSize = 5,
  ): Promise<PagedResponse<BackendAuditEventSummaryDto>> {
    const response = await apiClient.get<
      PagedResponse<BackendAuditEventSummaryDto>
    >(`/api/v1/audit?page=1&pageSize=${pageSize}&sortBy=timestampUtc&sortDir=desc`);
    return response.data;
  },

  // Salesforce Integration & Lookups
  async pullFromSalesforce(
    entityType: 'Practitioner' | 'Organization',
    salesforceProfileId: string,
    localProfileId?: string,
  ): Promise<BackendSalesforcePullResponse> {
    const response = await apiClient.post<BackendSalesforcePullResponse>(
      `/api/v1/salesforce/pull/${entityType}`,
      { salesforceProfileId, localProfileId: localProfileId ?? null },
    );
    return response.data;
  },

  async getServiceListings(
    refresh = false,
  ): Promise<BackendServiceListingItemDto[]> {
    const response = await apiClient.get<BackendServiceListingItemDto[]>(
      `/api/v1/salesforce/lookups/service-listings${refresh ? '?refresh=true' : ''}`,
    );
    return response.data;
  },

  async getAccountSites(
    sfProfileId: string,
    refresh = false,
  ): Promise<BackendAccountSiteItemDto[]> {
    const encoded = encodeURIComponent(sfProfileId.trim());
    const response = await apiClient.get<BackendAccountSiteItemDto[]>(
      `/api/v1/salesforce/accounts/${encoded}${refresh ? '?refresh=true' : ''}`,
    );
    return response.data;
  },

  async pushToSalesforce(
    entityType: 'Practitioner' | 'Organization',
    id: string,
  ): Promise<BackendSalesforcePushResponse> {
    const response = await apiClient.post<BackendSalesforcePushResponse>(
      `/api/v1/salesforce/push/${entityType}/${id}`,
      { idempotencyKey: null, targetEnvironment: null },
    );
    return response.data;
  },
};
