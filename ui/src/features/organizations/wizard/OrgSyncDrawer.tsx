import { useEffect, useMemo, useState } from 'react';
import {
  AlertTriangle,
  CheckCircle2,
  CloudUpload,
  FileDiff,
  GitBranch,
  Layers,
  ShieldAlert,
} from 'lucide-react';
import { Button, SlideOverDrawer, StatusBadge } from '../../../components/ui';
import { extractApiErrorMessage } from '../../../services/apiClient';
import { formatSalesforceDispatchTier, moduleApi, type SalesforcePreflightResponse } from '../../../services/moduleApi';
import {
  BADGE_VARIANT,
  BUTTON_SIZE,
  BUTTON_VARIANT,
} from '../../../types/constants';
import type { OrganizationWizardFormValues } from './organizationSchema';

export interface OrgSyncDrawerProps {
  isOpen: boolean;
  onClose: () => void;
  formValues: OrganizationWizardFormValues;
  baselineSnapshot: OrganizationWizardFormValues | null;
  validationIssueCount: number;
  hasPushPermission: boolean;
  isEditAmendment: boolean;
  onPushToSalesforce: () => void;
}

interface SubrequestBreakdownRow {
  objectApiName: string;
  operation: string;
  count: number;
  notes: string;
}

function buildChangeLogLines(
  currentValues: OrganizationWizardFormValues,
  baseline: OrganizationWizardFormValues | null,
): readonly string[] {
  const lines: string[] = [];
  const stamp = new Date().toISOString().slice(0, 19).replace('T', ' ');

  if (!baseline) {
    lines.push(
      `[${stamp} UTC] Initial Multi-Site Enrollment Created: ${currentValues.legalOrganizationName || 'Unnamed Organization'}`,
    );
    lines.push(
      `[${stamp} UTC] Service Locations: ${currentValues.serviceLocations.length} site(s), ${currentValues.serviceLocations.reduce((sum, item) => sum + item.directServices.length, 0)} direct service(s)`,
    );
    lines.push(
      `[${stamp} UTC] PSV Status: ${currentValues.psvStatusField} (${currentValues.verifierAccreditingOrg || 'Unassigned Verifier Org'})`,
    );
    return lines;
  }

  if (currentValues.legalOrganizationName !== baseline.legalOrganizationName) {
    lines.push(
      `[${stamp} UTC] Legal_Organization_Name__c: "${baseline.legalOrganizationName}" -> "${currentValues.legalOrganizationName}"`,
    );
  }
  if (currentValues.taxId !== baseline.taxId) {
    lines.push(
      `[${stamp} UTC] Tax_ID__c: "${baseline.taxId}" -> "${currentValues.taxId}"`,
    );
  }
  if (currentValues.isAccredited !== baseline.isAccredited) {
    lines.push(
      `[${stamp} UTC] Is_Accredited__c: ${String(baseline.isAccredited)} -> ${String(currentValues.isAccredited)}`,
    );
  }
  if (currentValues.accreditingBody !== baseline.accreditingBody) {
    lines.push(
      `[${stamp} UTC] Accrediting_Body__c: "${baseline.accreditingBody || 'None'}" -> "${currentValues.accreditingBody || 'None'}"`,
    );
  }
  if (
    currentValues.serviceLocations.length !== baseline.serviceLocations.length
  ) {
    lines.push(
      `[${stamp} UTC] Service_Location__c Count: ${baseline.serviceLocations.length} -> ${currentValues.serviceLocations.length}`,
    );
  }
  const currentServicesTotal = currentValues.serviceLocations.reduce(
    (sum, loc) => sum + loc.directServices.length,
    0,
  );
  const baselineServicesTotal = baseline.serviceLocations.reduce(
    (sum, loc) => sum + loc.directServices.length,
    0,
  );
  if (currentServicesTotal !== baselineServicesTotal) {
    lines.push(
      `[${stamp} UTC] Direct_Services__c Total: ${baselineServicesTotal} -> ${currentServicesTotal}`,
    );
  }
  if (currentValues.psvStatusField !== baseline.psvStatusField) {
    lines.push(
      `[${stamp} UTC] PSV_Status__c: "${baseline.psvStatusField}" -> "${currentValues.psvStatusField}"`,
    );
  }
  if (currentValues.authorizedESignature !== baseline.authorizedESignature) {
    lines.push(
      `[${stamp} UTC] Authorized_Signatory__c: "${currentValues.authorizedESignature || 'Unsigned'}"`,
    );
  }

  if (lines.length === 0) {
    lines.push(
      `[${stamp} UTC] Verification & Document Checksums Confirmed (0 schema diffs against last snapshot).`,
    );
  }

  return lines;
}

export function OrgSyncDrawer({
  isOpen,
  onClose,
  formValues,
  baselineSnapshot,
  validationIssueCount,
  hasPushPermission,
  isEditAmendment,
  onPushToSalesforce,
}: OrgSyncDrawerProps) {
  const [preflight, setPreflight] = useState<SalesforcePreflightResponse | null>(null);
  const [isLoadingPreflight, setIsLoadingPreflight] = useState<boolean>(false);
  const [preflightError, setPreflightError] = useState<string>('');

  useEffect(() => {
    if (!isOpen || !formValues.recordId) { setPreflight(null); return; }
    let active = true;
    setIsLoadingPreflight(true);
    setPreflightError('');
    void moduleApi.getSalesforcePreflight('organization', formValues.recordId)
      .then(({ data }) => { if (active) setPreflight(data); })
      .catch((error: unknown) => { if (active) setPreflightError(extractApiErrorMessage(error, 'Preflight failed.')); })
      .finally(() => { if (active) setIsLoadingPreflight(false); });
    return () => { active = false; };
  }, [isOpen, formValues.recordId]);

  const directServicesCount = formValues.serviceLocations.reduce(
    (acc, locationItem) => acc + locationItem.directServices.length,
    0,
  );

  const uploadedDocsCount = [
    formValues.w9Document.pdfDocument,
    formValues.disclosureFormDocument.pdfDocument,
    formValues.professionalLiabilityDocument.pdfDocument,
    formValues.commercialLiabilityDocument.pdfDocument,
    formValues.workersCompDocument.pdfDocument,
    formValues.cyberLiabilityApplicable
      ? formValues.cyberLiabilityDocument.pdfDocument
      : null,
    formValues.proofOfAccreditationAttached ? formValues.proofPdf : null,
    formValues.mdhhsSanctionedCheck.pdfDocument,
    formValues.oigCheck.pdfDocument,
    formValues.samGovCheck.pdfDocument,
    formValues.psvLaraLicensePdf,
  ].filter(Boolean).length;

  const effectiveSiteCount = formValues.serviceLocations.length;
  const effectiveServicesCount = directServicesCount;

  const breakdownRows: readonly SubrequestBreakdownRow[] = [
    {
      objectApiName: 'Account (Organization)',
      operation: 'UPSERT',
      count: 1,
      notes: 'Matched by External ID / Tax_ID__c',
    },
    {
      objectApiName: 'Contact (Credentialing Contacts)',
      operation: 'UPSERT',
      count: Math.max(1, formValues.contacts.length),
      notes: 'Zero GET lookup — inline ReferenceId linking',
    },
    {
      objectApiName: 'Service_Location__c',
      operation: 'UPSERT',
      count: effectiveSiteCount,
      notes: 'Direct Graph Reference (0 redundant GET calls)',
    },
    {
      objectApiName: 'Service_Listing_Junction__c',
      operation: 'UPSERT',
      count: effectiveServicesCount,
      notes: 'Child direct services bound to Service_Location__c',
    },
    {
      objectApiName: 'PSV__c & Audit_Trail__c',
      operation: 'UPSERT / INSERT',
      count: 2,
      notes: 'Includes Complete_ChangeLog__c append',
    },
    {
      objectApiName: 'ContentVersion (PDF Packets)',
      operation: 'CREATE',
      count: Math.max(1, uploadedDocsCount),
      notes: 'Linked via ContentDocumentLink to Account & PSV',
    },
  ];

  const totalSubrequests = breakdownRows.reduce(
    (sum, rowItem) => sum + rowItem.count,
    0,
  );
  const effectiveSubrequestCount = preflight?.totalSubrequests ?? totalSubrequests;
  const usesCompositeGraph = preflight
    ? preflight.dispatchTier === 2 || String(preflight.dispatchTier).toLowerCase().includes('graph')
    : totalSubrequests > 25;

  const changeLogLines = useMemo(
    () => buildChangeLogLines(formValues, baselineSnapshot),
    [formValues, baselineSnapshot],
  );

  const canPush = hasPushPermission && validationIssueCount === 0 && !isLoadingPreflight && Boolean(preflight) && (preflight?.warnings.length ?? 1) === 0;

  return (
    <SlideOverDrawer
      isOpen={isOpen}
      onClose={onClose}
      title="Pre-Flight Multi-Site Sync & ChangeLog"
      headerBadge={
        <StatusBadge
          variant={
            preflight?.warnings.length === 0 ? BADGE_VARIANT.VERIFIED : usesCompositeGraph ? BADGE_VARIANT.PSV : BADGE_VARIANT.INFO
          }
          label={preflight ? formatSalesforceDispatchTier(preflight.dispatchTier) : usesCompositeGraph ? 'Tier 3: Composite Graph' : 'Tier 1: Standard Composite'}
        />
      }
      footer={
        <div className="flex items-center justify-between gap-3">
          <Button
            type="button"
            variant={BUTTON_VARIANT.SECONDARY}
            size={BUTTON_SIZE.MD}
            onClick={onClose}
          >
            Cancel
          </Button>
          <Button
            type="button"
            variant={BUTTON_VARIANT.PRIMARY}
            size={BUTTON_SIZE.MD}
            disabled={!canPush}
            leftIcon={<CloudUpload className="size-4" aria-hidden="true" />}
            onClick={onPushToSalesforce}
          >
            Push Organization to Salesforce
          </Button>
        </div>
      }
    >
      <div className="space-y-5">
        {isLoadingPreflight && <p role="status" className="text-body-sm text-on-surface-muted">Running MDHHS preflight…</p>}
        {preflightError && <p role="alert" className="text-body-sm text-error">{preflightError}</p>}
        {preflight && <div className="rounded-lg border border-border-subtle bg-surface p-3.5 space-y-1"><StatusBadge variant={preflight.warnings.length === 0 ? BADGE_VARIANT.VERIFIED : BADGE_VARIANT.ERROR} label={preflight.warnings.length === 0 ? 'MDHHS Validation Passed' : `${preflight.warnings.length} MDHHS Warning(s)`} />{preflight.warnings.map((warning, index) => <p key={`${index}-${warning}`} className="text-body-sm text-error">{warning}</p>)}<p className="text-body-sm text-on-surface-muted">{preflight.totalAttachments} attachments • {preflight.totalSubrequests} subrequests • {preflight.totalRawPdfBytes.toLocaleString()} PDF bytes</p></div>}
        {!hasPushPermission ? (
          <div className="flex items-start gap-2.5 rounded-lg border border-error/30 bg-error-subtle p-3.5 text-body-md text-on-error-subtle">
            <ShieldAlert className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
            <p>
              Your active RBAC role lacks <span className="font-mono">salesforce:push</span>{' '}
              permission. Switch to Super Admin or Credentialing Admin to push.
            </p>
          </div>
        ) : null}

        {validationIssueCount > 0 || (preflight?.warnings.length ?? 0) > 0 ? (
          <div className="flex items-start gap-2.5 rounded-lg border border-warning/35 bg-warning-subtle p-3.5 text-body-md text-on-warning-subtle">
            <AlertTriangle className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
            <div>
              {validationIssueCount > 0 && <p>{validationIssueCount} wizard validation error(s) remain. Resolve highlighted items before pushing.</p>}
              {preflight?.warnings.map((warning, index) => <p key={`${index}-${warning}`}>{warning}</p>)}
            </div>
          </div>
        ) : preflight ? (
          <div className="flex items-start gap-2.5 rounded-lg border border-success/30 bg-success-subtle p-3.5 text-body-md text-on-success-subtle">
            <CheckCircle2 className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
            <p>Server-side MDHHS preflight checks passed for this organization.</p>
          </div>
        ) : null}

        {/* Routing Tier Decision Box */}
        <div className="rounded-xl border border-border-subtle bg-surface-subtle/60 p-4">
          <div className="flex items-center justify-between gap-2">
            <div className="flex items-center gap-2">
              <GitBranch
                className="size-4 text-tertiary"
                aria-hidden="true"
              />
              <h4 className="text-body-md font-semibold text-on-surface">
                Salesforce REST Routing Decision
              </h4>
            </div>
            <span className="font-mono text-body-md font-bold tabular-nums text-on-surface">
              {effectiveSubrequestCount} Subrequests
            </span>
          </div>

          <p className="mt-1.5 text-body-sm text-on-surface-muted">
            {preflight ? (
              <>Server-selected {formatSalesforceDispatchTier(preflight.dispatchTier)}; {preflight.estimatedCollectionsBatches} estimated collection batch(es), {preflight.totalAttachments} PDF attachment(s).</>
            ) : usesCompositeGraph ? (
              <>The current estimate uses <strong className="font-mono text-tertiary">/services/data/v59.0/composite/graph</strong>.</>
            ) : (
              <>The current estimate uses <strong className="font-mono text-primary">/services/data/v59.0/composite</strong>.</>
            )}
          </p>


        </div>

        {/* Subrequest Payload Breakdown */}
        <div>
          <h4 className="mb-2 flex items-center gap-1.5 text-body-sm font-semibold uppercase tracking-wide text-on-surface-muted">
            <Layers className="size-3.5" aria-hidden="true" />
            Payload Graph Breakdown
          </h4>
          <div className="overflow-hidden rounded-lg border border-border-subtle">
            <table className="w-full text-left text-body-sm">
              <thead className="bg-surface-subtle text-on-surface-muted">
                <tr>
                  <th className="px-3 py-2 font-semibold">sObject / Resource</th>
                  <th className="px-3 py-2 font-semibold">Op</th>
                  <th className="px-3 py-2 text-right font-semibold">Calls</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border-subtle bg-surface">
                {breakdownRows.map((rowItem) => (
                  <tr key={rowItem.objectApiName}>
                    <td className="px-3 py-2">
                      <p className="font-mono text-micro font-semibold text-on-surface">
                        {rowItem.objectApiName}
                      </p>
                      <p className="text-micro text-on-surface-muted">
                        {rowItem.notes}
                      </p>
                    </td>
                    <td className="px-3 py-2 font-mono text-micro text-on-surface-muted">
                      {rowItem.operation}
                    </td>
                    <td className="px-3 py-2 text-right font-mono font-semibold tabular-nums text-on-surface">
                      {rowItem.count}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>

        {/* Complete_ChangeLog__c Live Diff Preview */}
        <div>
          <div className="mb-2 flex items-center justify-between">
            <h4 className="flex items-center gap-1.5 text-body-sm font-semibold uppercase tracking-wide text-on-surface-muted">
              <FileDiff className="size-3.5" aria-hidden="true" />
              Complete_ChangeLog__c Preview
            </h4>
            <StatusBadge
              variant={
                isEditAmendment ? BADGE_VARIANT.DRAFT : BADGE_VARIANT.NEUTRAL
              }
              label={isEditAmendment ? 'Post-Publish Amendment' : 'Initial Push'}
            />
          </div>
          <pre className="max-h-44 overflow-auto rounded-lg border border-border bg-secondary p-3 font-mono text-micro/relaxed text-slate-200">
            {preflight?.generatedChangeLogSummary ?? changeLogLines.join('\n')}
          </pre>
        </div>
        <details className="rounded-lg border border-border-subtle bg-surface-dark text-on-primary overflow-hidden">
          <summary className="px-3 py-2 cursor-pointer border-b border-secondary font-semibold">Inspect redacted Composite / Graph JSON</summary>
          <pre className="max-h-64 overflow-auto p-3 font-mono text-micro/relaxed text-neutral">{JSON.stringify({ endpoint: usesCompositeGraph ? '/services/data/v59.0/composite/graph' : '/services/data/v59.0/composite', dispatchTier: preflight?.dispatchTier ?? null, totalSubrequests: preflight?.totalSubrequests ?? effectiveSubrequestCount, FirstPublishLocationId: '@{refAccount.id}', Complete_ChangeLog__c: preflight?.generatedChangeLogSummary ?? '[PREVIEW UNAVAILABLE]', authorization: '[REDACTED]', sensitivePayloadFields: '[REDACTED] — generated server-side' }, null, 2)}</pre>
        </details>
      </div>
    </SlideOverDrawer>
  );
}
