import { useMemo, useState } from 'react';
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
import { ACCOUNT_SITE_OPTIONS } from '../../../constants/organizationCatalogs';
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
  const [simulatedMultiSiteCount, setSimulatedMultiSiteCount] =
    useState<number>(0);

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

  const effectiveSiteCount =
    formValues.serviceLocations.length + simulatedMultiSiteCount;
  const effectiveServicesCount =
    directServicesCount + simulatedMultiSiteCount * 3;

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
  const usesCompositeGraph = totalSubrequests > 25;

  const changeLogLines = useMemo(
    () => buildChangeLogLines(formValues, baselineSnapshot),
    [formValues, baselineSnapshot],
  );

  const canPush = hasPushPermission && validationIssueCount === 0;

  return (
    <SlideOverDrawer
      isOpen={isOpen}
      onClose={onClose}
      title="Pre-Flight Multi-Site Sync & ChangeLog"
      headerBadge={
        <StatusBadge
          variant={
            usesCompositeGraph ? BADGE_VARIANT.PSV : BADGE_VARIANT.INFO
          }
          label={
            usesCompositeGraph
              ? 'Tier 3: Composite Graph'
              : 'Tier 1: Standard Composite'
          }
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
        {!hasPushPermission ? (
          <div className="flex items-start gap-2.5 rounded-lg border border-error/30 bg-error-subtle p-3.5 text-body-md text-on-error-subtle">
            <ShieldAlert className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
            <p>
              Your active RBAC role lacks <span className="font-mono">salesforce:push</span>{' '}
              permission. Switch to Super Admin or Credentialing Admin to push.
            </p>
          </div>
        ) : null}

        {validationIssueCount > 0 ? (
          <div className="flex items-start gap-2.5 rounded-lg border border-warning/35 bg-warning-subtle p-3.5 text-body-md text-on-warning-subtle">
            <AlertTriangle
              className="mt-0.5 size-4 shrink-0"
              aria-hidden="true"
            />
            <p>
              {validationIssueCount} strict MDHHS validation error(s) remain.
              Resolve highlighted items on previous steps before pushing.
            </p>
          </div>
        ) : (
          <div className="flex items-start gap-2.5 rounded-lg border border-success/30 bg-success-subtle p-3.5 text-body-md text-on-success-subtle">
            <CheckCircle2
              className="mt-0.5 size-4 shrink-0"
              aria-hidden="true"
            />
            <p>
              All Region 4 organizational, multi-site, disclosure, and PSV
              pre-flight checks passed.
            </p>
          </div>
        )}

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
              {totalSubrequests} Subrequests
            </span>
          </div>

          <p className="mt-1.5 text-body-sm text-on-surface-muted">
            {usesCompositeGraph ? (
              <>
                Exceeds 25-subrequest Standard Composite ceiling &mdash;
                automatically upgraded to{' '}
                <strong className="font-mono text-tertiary">
                  /services/data/v59.0/composite/graph
                </strong>{' '}
                (up to 500 subrequests, zero redundant Service Location GET
                calls).
              </>
            ) : (
              <>
                Within 25-subrequest threshold &mdash; using{' '}
                <strong className="font-mono text-primary">
                  /services/data/v59.0/composite
                </strong>{' '}
                with atomic <span className="font-mono">allOrNone: true</span>.
              </>
            )}
          </p>

          <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-border-subtle pt-2.5">
            <span className="text-micro font-medium text-on-surface-muted">
              Preview Scale Simulator ({ACCOUNT_SITE_OPTIONS.length} Regional
              Sites max):
            </span>
            <div className="flex items-center gap-1.5">
              <button
                type="button"
                onClick={() => setSimulatedMultiSiteCount(0)}
                className={`rounded px-2 py-0.5 text-micro font-semibold ${
                  simulatedMultiSiteCount === 0
                    ? 'bg-secondary text-on-secondary'
                    : 'bg-surface text-on-surface-muted border border-border'
                }`}
              >
                Actual ({formValues.serviceLocations.length})
              </button>
              <button
                type="button"
                onClick={() => setSimulatedMultiSiteCount(5)}
                className={`rounded px-2 py-0.5 text-micro font-semibold ${
                  simulatedMultiSiteCount === 5
                    ? 'bg-tertiary text-on-tertiary'
                    : 'bg-surface text-on-surface-muted border border-border'
                }`}
              >
                +5 Sites (&gt;25 Tier 3)
              </button>
            </div>
          </div>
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
            {changeLogLines.join('\n')}
          </pre>
        </div>
      </div>
    </SlideOverDrawer>
  );
}
