import { useEffect, useMemo, useState } from 'react';
import { ArrowRight, Copy } from 'lucide-react';
import {
  Button,
  SlideOverDrawer,
  StatusBadge,
  type AttachedPdfFile,
} from '../../../components/ui';
import { extractApiErrorMessage } from '../../../services/apiClient';
import { formatSalesforceDispatchTier, formatSalesforceEnvironment, moduleApi, type SalesforcePreflightResponse } from '../../../services/moduleApi';
import {
  BADGE_VARIANT,
  BUTTON_VARIANT,
  PROFILE_STATUS,
  SALESFORCE_ENVIRONMENT,
  SALESFORCE_ENVIRONMENT_LABELS,
} from '../../../types/constants';
import {
  YES_NO_CHOICE,
  type PractitionerWizardFormValues,
} from './practitionerSchema';

export interface SalesforceSyncDrawerProps {
  isOpen: boolean;
  onClose: () => void;
  values: PractitionerWizardFormValues;
  canPushSalesforce: boolean;
  onPushToSalesforce: () => void;
}

interface CompositeSubrequest {
  method: 'GET' | 'POST' | 'PATCH';
  url: string;
  referenceId: string;
  body?: Record<string, string | number | boolean | string[]>;
}

interface CompositeApiPayload {
  apiVersion: 'v59.0';
  endpoint: '/services/data/v59.0/composite';
  allOrNone: boolean;
  compositeRequest: CompositeSubrequest[];
}

const DRAWER_TAB = {
  SYNC_PREVIEW: 'sync_preview',
  ACTIVITY_DIFF: 'activity_diff',
} as const;

type DrawerTab = (typeof DRAWER_TAB)[keyof typeof DRAWER_TAB];

function collectAttachedPdfs(
  values: PractitionerWizardFormValues,
): Array<{ documentType: string; file: AttachedPdfFile }> {
  const collected: Array<{ documentType: string; file: AttachedPdfFile }> = [];

  values.licenses.forEach((licenseItem, index) => {
    if (licenseItem.pdfDocument) {
      collected.push({
        documentType: `License_${index + 1}`,
        file: licenseItem.pdfDocument,
      });
    }
  });

  if (values.coiPdf) {
    collected.push({ documentType: 'COI_Liability', file: values.coiPdf });
  }
  if (values.malpracticePdf) {
    collected.push({
      documentType: 'Malpractice_Policy',
      file: values.malpracticePdf,
    });
  }
  if (values.resumePdf) {
    collected.push({ documentType: 'Work_History_Resume', file: values.resumePdf });
  }

  const psvPdfEntries: Array<[string, AttachedPdfFile | null]> = [
    ['ICHAT_Background', values.ichatBackgroundCheck.pdfDocument],
    ['Workforce_Background', values.workforceBackgroundCheck.pdfDocument],
    ['Medicare_Opt_Out', values.medicareOptOut.pdfDocument],
    ['LARA_Primary_Source', values.laraLicenseVerified.pdfDocument],
    ['Official_Transcript', values.officialTranscriptVerified.pdfDocument],
    ['Degree_Verification', values.degreeVerification.pdfDocument],
    ['ECFMG_Verification', values.ecfmgVerification.pdfDocument],
    ['AMA_Verification', values.amaVerification.pdfDocument],
    ['AOA_Verification', values.aoaVerification.pdfDocument],
    ['MCBAP_Verification', values.mcbapVerification.pdfDocument],
    ['MDHHS_Sanction_Check', values.mdhhsSanctionedCheck.pdfDocument],
    ['OIG_Check', values.oigCheck.pdfDocument],
    ['SAM_Gov_Check', values.samGovCheck.pdfDocument],
    ['MI_PSOR_Check', values.miPsorCheck.pdfDocument],
    ['National_PSOR_Check', values.nationalPsorCheck.pdfDocument],
  ];

  for (const [docLabel, pdfFile] of psvPdfEntries) {
    if (pdfFile) {
      collected.push({ documentType: docLabel, file: pdfFile });
    }
  }

  return collected;
}

function buildCompositePayload(
  values: PractitionerWizardFormValues,
  attachedPdfs: Array<{ documentType: string; file: AttachedPdfFile }>,
): CompositeApiPayload {
  const existingProfileId = values.salesforceProfileId.trim();
  const profileRefExpr = existingProfileId || '@{upsertCredentialingProfile.id}';

  const subrequests: CompositeSubrequest[] = [];

  if (existingProfileId) {
    subrequests.push({
      method: 'GET',
      url: `/services/data/v59.0/sobjects/Credentialing_Profile__c/${existingProfileId}`,
      referenceId: 'getCredentialingProfile',
    });
    subrequests.push({
      method: 'PATCH',
      url: `/services/data/v59.0/sobjects/Credentialing_Profile__c/${existingProfileId}`,
      referenceId: 'upsertCredentialingProfile',
      body: {
        First_Name__c: values.firstName,
        Last_Name__c: values.lastName,
        Practitioner_NPI__c: values.npi,
        Medicare_Provider__c: Boolean(values.medicareProvider),
        Same_As_Office_Address__c: Boolean(values.sameAsOfficeAddress),
        Specialties__c: values.specialties.join(';'),
        Languages_Spoken__c: values.languagesSpoken.join(';'),
        Cultural_Competency_Trained__c:
          values.culturalCompetencyTrained === YES_NO_CHOICE.YES,
        Current_Malpractice_Coverage__c:
          values.currentMalpracticeCoverage === YES_NO_CHOICE.YES,
        Six_Month_Employment_Gap__c: values.hasSixMonthGap === YES_NO_CHOICE.YES,
        Appeal_Notice_Acknowledged__c: Boolean(values.appealNoticeAcknowledged),
        Status__c: 'Published',
      },
    });
  } else {
    subrequests.push({
      method: 'POST',
      url: '/services/data/v59.0/sobjects/Credentialing_Profile__c',
      referenceId: 'upsertCredentialingProfile',
      body: {
        First_Name__c: values.firstName,
        Last_Name__c: values.lastName,
        Practitioner_NPI__c: values.npi,
        Medicare_Provider__c: Boolean(values.medicareProvider),
        Same_As_Office_Address__c: Boolean(values.sameAsOfficeAddress),
        Specialties__c: values.specialties.join(';'),
        Languages_Spoken__c: values.languagesSpoken.join(';'),
        Cultural_Competency_Trained__c:
          values.culturalCompetencyTrained === YES_NO_CHOICE.YES,
        Current_Malpractice_Coverage__c:
          values.currentMalpracticeCoverage === YES_NO_CHOICE.YES,
        Six_Month_Employment_Gap__c: values.hasSixMonthGap === YES_NO_CHOICE.YES,
        Appeal_Notice_Acknowledged__c: Boolean(values.appealNoticeAcknowledged),
        Status__c: 'Published',
      },
    });
  }

  if (values.hasEducationRecords) {
    values.educationRecords.forEach((educationItem, itemIndex) => {
      subrequests.push({
        method: 'POST',
        url: '/services/data/v59.0/sobjects/Education__c',
        referenceId: `createEducation${itemIndex + 1}`,
        body: {
          Credentialing_Profile__c: profileRefExpr,
          Degree__c: educationItem.degree,
          Institution_Name__c: educationItem.institutionName,
          Graduation_Date__c: educationItem.graduationDate,
        },
      });
    });
  }

  if (values.hasPostGradTraining) {
    values.trainingRecords.forEach((trainingItem, itemIndex) => {
      subrequests.push({
        method: 'POST',
        url: '/services/data/v59.0/sobjects/Medical_Training__c',
        referenceId: `createTraining${itemIndex + 1}`,
        body: {
          Credentialing_Profile__c: profileRefExpr,
          Training_Type__c: trainingItem.trainingType,
          Hospital_Name__c: trainingItem.hospitalName,
        },
      });
    });
  }

  if (values.hasHospitalAffiliations) {
    values.hospitalAffiliations.forEach((affiliationItem, itemIndex) => {
      subrequests.push({
        method: 'POST',
        url: '/services/data/v59.0/sobjects/Hospital_Affiliation__c',
        referenceId: `createAffiliation${itemIndex + 1}`,
        body: {
          Credentialing_Profile__c: profileRefExpr,
          Hospital_Name__c: affiliationItem.hospitalName,
          Is_Current_Affiliation__c: Boolean(affiliationItem.isCurrent),
        },
      });
    });
  }

  values.licenses.forEach((licenseItem, itemIndex) => {
    subrequests.push({
      method: 'POST',
      url: '/services/data/v59.0/sobjects/License_Certification__c',
      referenceId: `createLicense${itemIndex + 1}`,
      body: {
        Credentialing_Profile__c: profileRefExpr,
        Branch_Type__c: licenseItem.branchType,
        Expiration_Date__c: licenseItem.expirationDate,
        Status__c: licenseItem.status,
      },
    });
  });

  subrequests.push({
    method: 'POST',
    url: '/services/data/v59.0/sobjects/Primary_Source_Verification__c',
    referenceId: 'createPSV',
    body: {
      Credentialing_Profile__c: profileRefExpr,
      PSV_Status__c: values.psvStatusField,
      Primary_Source_Verifier__c: values.primarySourceVerifier,
      Ichat_Background_Check__c: Boolean(values.ichatBackgroundCheck.checked),
      Workforce_Background_Check__c: Boolean(
        values.workforceBackgroundCheck.checked,
      ),
      Medicare_Base_Enrollment__c: Boolean(values.medicareBaseEnrollment),
      Medicare_Opt_Out__c: Boolean(values.medicareOptOut.checked),
      LARA_License_Uploaded__c: Boolean(values.laraLicenseVerified.checked),
      MDHHS_Sanctioned_Provider_Check__c: Boolean(
        values.mdhhsSanctionedCheck.checked,
      ),
      OIG_Check__c: Boolean(values.oigCheck.checked),
      SAM_Gov_Check__c: Boolean(values.samGovCheck.checked),
      MI_PSOR_Check__c: Boolean(values.miPsorCheck.checked),
      National_PSOR_Check__c: Boolean(values.nationalPsorCheck.checked),
    },
  });

  attachedPdfs.forEach((pdfEntry, pdfIndex) => {
    subrequests.push({
      method: 'POST',
      url: '/services/data/v59.0/sobjects/ContentVersion',
      referenceId: `uploadPdf${pdfIndex + 1}`,
      body: {
        Title: pdfEntry.file.fileName,
        PathOnClient: pdfEntry.file.fileName,
        FirstPublishLocationId: profileRefExpr,
        Document_Type__c: pdfEntry.documentType,
        VersionData: `[BASE64_PDF_STREAM_${Math.max(1, Math.round(pdfEntry.file.fileSizeBytes / 1024))}KB]`,
      },
    });
  });

  return {
    apiVersion: 'v59.0',
    endpoint: '/services/data/v59.0/composite',
    allOrNone: true,
    compositeRequest: subrequests,
  };
}

export function SalesforceSyncDrawer({
  isOpen,
  onClose,
  values,
  canPushSalesforce,
  onPushToSalesforce,
}: SalesforceSyncDrawerProps) {
  const [activeTab, setActiveTab] = useState<DrawerTab>(
    DRAWER_TAB.SYNC_PREVIEW,
  );
  const [copiedJson, setCopiedJson] = useState<boolean>(false);
  const [preflight, setPreflight] = useState<SalesforcePreflightResponse | null>(null);
  const [isLoadingPreflight, setIsLoadingPreflight] = useState<boolean>(false);
  const [preflightError, setPreflightError] = useState<string>('');

  useEffect(() => {
    if (!isOpen || !values.recordId) { setPreflight(null); return; }
    let active = true;
    setIsLoadingPreflight(true);
    setPreflightError('');
    void moduleApi.getSalesforcePreflight('practitioner', values.recordId)
      .then(({ data }) => { if (active) setPreflight(data); })
      .catch((error: unknown) => { if (active) setPreflightError(extractApiErrorMessage(error, 'Preflight failed.')); })
      .finally(() => { if (active) setIsLoadingPreflight(false); });
    return () => { active = false; };
  }, [isOpen, values.recordId]);

  const attachedPdfs = useMemo(() => collectAttachedPdfs(values), [values]);

  const compositePayload = useMemo(
    () => buildCompositePayload(values, attachedPdfs),
    [values, attachedPdfs],
  );

  const formattedJson = useMemo(() => JSON.stringify({
    apiVersion: 'v59.0',
    endpoint: preflight && (String(preflight.dispatchTier).toLowerCase().includes('graph') || preflight.dispatchTier === 2)
      ? '/services/data/v59.0/composite/graph'
      : '/services/data/v59.0/composite',
    dispatchTier: preflight?.dispatchTier ?? '[PENDING]',
    totalSubrequests: preflight?.totalSubrequests ?? '[PENDING]',
    FirstPublishLocationId: '[REDACTED]',
    Complete_ChangeLog__c: preflight?.generatedChangeLogSummary ?? '[SERVER PREFLIGHT REQUIRED]',
    warnings: preflight?.warnings ?? [],
    authorization: '[REDACTED]',
    sensitivePayloadFields: '[REDACTED — generated server-side]',
  }, null, 2), [preflight]);

  const totalRawBytes = useMemo(
    () =>
      attachedPdfs.reduce(
        (runningTotal, entry) => runningTotal + entry.file.fileSizeBytes,
        0,
      ),
    [attachedPdfs],
  );

  const hydratedBase64Megabytes = ((totalRawBytes * 1.333) / (1024 * 1024)).toFixed(2);
  const subrequestCount = preflight?.totalSubrequests ?? compositePayload.compositeRequest.length;
  const subrequestMeterPercent = Math.min(100, Math.round((subrequestCount / 25) * 100));
  const isOverCompositeLimit = subrequestCount > 25;

  const providerFullName =
    [values.firstName.trim(), values.lastName.trim()]
      .filter(Boolean)
      .join(' ') || 'Draft Practitioner';

  function handleCopyJson() {
    if (navigator.clipboard && navigator.clipboard.writeText) {
      void navigator.clipboard.writeText(formattedJson);
    }
    setCopiedJson(true);
    window.setTimeout(() => setCopiedJson(false), 1500);
  }

  return (
    <SlideOverDrawer
      isOpen={isOpen}
      onClose={onClose}
      title="MDHHS Salesforce Pre-Flight Check"
      headerBadge={
        <StatusBadge
          variant={preflight?.warnings.length === 0 ? BADGE_VARIANT.VERIFIED : BADGE_VARIANT.DRAFT}
          label={preflight ? formatSalesforceEnvironment(preflight.environment) : SALESFORCE_ENVIRONMENT_LABELS[SALESFORCE_ENVIRONMENT.SIT]}
        />
      }
      footer={
        <>
          <Button variant={BUTTON_VARIANT.SECONDARY} onClick={onClose}>
            Cancel
          </Button>
          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            disabled={!canPushSalesforce || isLoadingPreflight || !preflight || preflight.warnings.length > 0}
            onClick={onPushToSalesforce}
            className="flex-1"
          >
            Push to Salesforce
          </Button>
        </>
      }
    >
      {/* Drawer Tabs */}
      <div
        className="-mx-lg px-lg border-b border-border-subtle flex items-center gap-md"
        role="tablist"
      >
        <button
          type="button"
          role="tab"
          aria-selected={activeTab === DRAWER_TAB.SYNC_PREVIEW}
          onClick={() => setActiveTab(DRAWER_TAB.SYNC_PREVIEW)}
          className={
            activeTab === DRAWER_TAB.SYNC_PREVIEW
              ? 'py-sm border-b-2 border-primary text-primary font-label text-label-lg'
              : 'py-sm border-b-2 border-transparent text-on-surface-muted hover:text-on-surface font-label text-label-lg'
          }
        >
          Sync Preview
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={activeTab === DRAWER_TAB.ACTIVITY_DIFF}
          onClick={() => setActiveTab(DRAWER_TAB.ACTIVITY_DIFF)}
          className={
            activeTab === DRAWER_TAB.ACTIVITY_DIFF
              ? 'py-sm border-b-2 border-primary text-primary font-label text-label-lg'
              : 'py-sm border-b-2 border-transparent text-on-surface-muted hover:text-on-surface font-label text-label-lg'
          }
        >
          Activity Diff
        </button>
      </div>

      {activeTab === DRAWER_TAB.SYNC_PREVIEW ? (
        <div className="flex flex-col gap-md">
          {isLoadingPreflight && <p role="status" className="text-body-sm text-on-surface-muted">Running MDHHS preflight…</p>}
          {preflightError && <p role="alert" className="text-body-sm text-error">{preflightError}</p>}
          {preflight && <div className="rounded-md border border-border-subtle bg-surface p-md space-y-1"><StatusBadge variant={preflight.warnings.length === 0 ? BADGE_VARIANT.VERIFIED : BADGE_VARIANT.ERROR} label={preflight.warnings.length === 0 ? 'MDHHS Validation Passed' : `${preflight.warnings.length} MDHHS Warning(s)`} />{preflight.warnings.map((warning, index) => <p key={`${index}-${warning}`} className="text-body-sm text-error">{warning}</p>)}<p className="text-body-sm text-on-surface-muted">{preflight.totalAttachments} attachments • {preflight.totalSubrequests} subrequests • {preflight.totalRawPdfBytes.toLocaleString()} PDF bytes</p></div>}
          {/* Target Record Summary */}
          <div className="rounded-md border border-border-subtle bg-surface p-md flex flex-col gap-xs">
            <div className="flex items-center justify-between gap-sm">
              <span className="font-label text-label-md text-on-surface-muted">
                Target Salesforce Profile ID
              </span>
              <span className="mono-id text-label-sm text-on-surface">
                {values.salesforceProfileId.trim() || 'New Record (POST)'}
              </span>
            </div>
            <div className="flex items-center justify-between gap-sm">
              <span className="font-label text-label-md text-on-surface-muted">
                Provider
              </span>
              <span className="font-label text-label-lg text-on-surface">
                {providerFullName}
              </span>
            </div>
            <div className="flex items-center justify-between gap-sm">
              <span className="font-label text-label-md text-on-surface-muted">
                Endpoint
              </span>
              <span className="mono-id text-label-sm text-on-primary-subtle">
                {preflight?.dispatchTier === 2 || String(preflight?.dispatchTier).toLowerCase().includes('graph') ? '/services/data/v59.0/composite/graph' : '/services/data/v59.0/composite'}
              </span>
            </div>
          </div>

          {/* Adaptive Transport & Sizing Telemetry */}
          <div className="rounded-md bg-neutral border border-border-subtle p-md flex flex-col gap-sm">
            <div className="flex items-center justify-between gap-sm">
              <span className="font-label text-label-md text-on-surface-muted">
                API Routing Tier
              </span>
              <StatusBadge
                variant={
                  isOverCompositeLimit
                    ? BADGE_VARIANT.DRAFT
                    : BADGE_VARIANT.INFO
                }
                label={preflight ? formatSalesforceDispatchTier(preflight.dispatchTier) : isOverCompositeLimit ? 'Tier 2: Chunked Composite Batching' : 'Tier 1: Standard Composite (allOrNone: true)'}
              />
            </div>

            <div className="flex flex-col gap-xs">
              <div className="flex items-center justify-between text-body-sm">
                <span className="font-label text-label-md text-on-surface-muted">
                  Subrequest Count
                </span>
                <span className="font-label text-label-md text-on-surface tabular-nums">
                  {preflight?.totalSubrequests ?? subrequestCount} / 25 safe limit
                </span>
              </div>
              <div className="w-full h-2 rounded-full bg-surface-subtle overflow-hidden">
                <div
                  className={`h-full rounded-full ${
                    isOverCompositeLimit ? 'bg-warning' : 'bg-primary'
                  }`}
                  style={{ width: `${subrequestMeterPercent}%` }}
                />
              </div>
            </div>

            <div className="flex flex-col gap-xs pt-xs border-t border-border-subtle">
              <span className="font-label text-label-md text-on-surface-muted">
                Hydrated Base64 Payload
              </span>
              <span className="font-body text-body-sm text-on-surface tabular-nums">
                {preflight ? `${(preflight.totalRawPdfBytes / (1024 * 1024)).toFixed(2)} MB` : `${hydratedBase64Megabytes} MB`} / {preflight?.totalAttachments ?? attachedPdfs.length} PDFs
              </span>
            </div>
          </div>

          {/* Pre-Flight Checklist */}
          <div className="flex flex-col gap-xs">
            <span className="font-label text-label-md text-on-surface-muted uppercase">
              Pre-Flight Validation
            </span>
            <div className="rounded-md border border-border-subtle bg-surface p-sm flex flex-col gap-xs text-body-sm text-on-surface">
              {preflight ? (preflight.warnings.length === 0 ? <span>All server-side MDHHS validation checks passed.</span> : preflight.warnings.map((warning, index) => <span key={`${index}-${warning}`} className="text-error">{warning}</span>)) : <span>Waiting for server-side validation…</span>}
              {preflight?.generatedChangeLogSummary && <p className="mt-1 border-t border-border-subtle pt-2 text-on-surface-muted">Complete_ChangeLog__c: {preflight.generatedChangeLogSummary}</p>}
            </div>
          </div>

          {/* Monospace v59.0 Composite JSON Preview */}
          <details
            className="rounded-md border border-border-subtle bg-surface-dark text-on-primary overflow-hidden"
            open
          >
            <summary className="px-md py-sm flex items-center justify-between gap-sm cursor-pointer select-none border-b border-secondary">
              <span className="font-label text-label-md text-on-primary">
                Inspect v59.0 Composite Request JSON
              </span>
              <button
                type="button"
                onClick={(event) => {
                  event.preventDefault();
                  event.stopPropagation();
                  handleCopyJson();
                }}
                className="h-7 px-sm rounded-sm bg-secondary hover:bg-primary text-on-primary font-label text-label-sm inline-flex items-center gap-1 transition-colors"
              >
                <Copy className="size-3" aria-hidden="true" />
                <span>{copiedJson ? 'Copied!' : 'Copy JSON'}</span>
              </button>
            </summary>
            <pre className="mono-id p-md text-label-sm leading-relaxed overflow-x-auto text-neutral max-h-80">
              {formattedJson}
            </pre>
          </details>
        </div>
      ) : (
        <div className="flex flex-col gap-sm">
          <div className="rounded-md border border-border-subtle bg-neutral p-md flex flex-col gap-xs">
            <span className="font-label text-label-md text-on-surface">
              Credentialing_Profile__c.Status__c
            </span>
            <div className="flex items-center gap-sm text-body-sm">
              <span className="px-sm py-xs rounded-sm bg-error-subtle text-on-error-subtle line-through">
                {values.profileStatus}
              </span>
              <ArrowRight
                className="size-4 text-on-surface-muted"
                aria-hidden="true"
              />
              <span className="px-sm py-xs rounded-sm bg-success-subtle text-on-success-subtle">
                {PROFILE_STATUS.PUBLISHED}
              </span>
            </div>
          </div>

          <div className="rounded-md border border-border-subtle bg-neutral p-md flex flex-col gap-xs">
            <span className="font-label text-label-md text-on-surface">
              Primary_Source_Verification__c.PSV_Status__c
            </span>
            <div className="flex items-center gap-sm text-body-sm">
              <span className="px-sm py-xs rounded-sm bg-error-subtle text-on-error-subtle line-through">
                In-Progress
              </span>
              <ArrowRight
                className="size-4 text-on-surface-muted"
                aria-hidden="true"
              />
              <span className="px-sm py-xs rounded-sm bg-success-subtle text-on-success-subtle">
                {values.psvStatusField}
              </span>
            </div>
          </div>
        </div>
      )}
    </SlideOverDrawer>
  );
}
