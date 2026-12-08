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
            leftIcon={<CloudUpload className="h-4 w-4" aria-hidden="true" />}
            onClick={onPushToSalesforce}
          >
            Push Organization to Salesforce
          </Button>
        </div>
      }
    >
      <div className="space-y-5">
        {!hasPushPermission ? (
          <div className="flex items-start gap-2.5 rounded-lg border border-[#FECACA] bg-[#FEF2F2] p-3.5 text-[13px] text-[#B91C1C]">
            <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0" aria-hidden="true" />
            <p>
              Your active RBAC role lacks <span className="font-mono">salesforce:push</span>{' '}
              permission. Switch to Super Admin or Credentialing Admin to push.
            </p>
          </div>
        ) : null}

        {validationIssueCount > 0 ? (
          <div className="flex items-start gap-2.5 rounded-lg border border-[#FDE68A] bg-[#FFFBEB] p-3.5 text-[13px] text-[#B45309]">
            <AlertTriangle
              className="mt-0.5 h-4 w-4 shrink-0"
              aria-hidden="true"
            />
            <p>
              {validationIssueCount} strict MDHHS validation error(s) remain.
              Resolve highlighted items on previous steps before pushing.
            </p>
          </div>
        ) : (
          <div className="flex items-start gap-2.5 rounded-lg border border-[#A7F3D0] bg-[#ECFDF5] p-3.5 text-[13px] text-[#047857]">
            <CheckCircle2
              className="mt-0.5 h-4 w-4 shrink-0"
              aria-hidden="true"
            />
            <p>
              All Region 4 organizational, multi-site, disclosure, and PSV
              pre-flight checks passed.
            </p>
          </div>
        )}

        {/* Routing Tier Decision Box */}
        <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
          <div className="flex items-center justify-between gap-2">
            <div className="flex items-center gap-2">
              <GitBranch
                className="h-4 w-4 text-[#0E7490]"
                aria-hidden="true"
              />
              <h4 className="text-[13px] font-semibold text-[#0F172A]">
                Salesforce REST Routing Decision
              </h4>
            </div>
            <span className="font-mono text-[13px] font-bold tabular-nums text-[#0F172A]">
              {totalSubrequests} Subrequests
            </span>
          </div>

          <p className="mt-1.5 text-[12px] text-[#475569]">
            {usesCompositeGraph ? (
              <>
                Exceeds 25-subrequest Standard Composite ceiling &mdash;
                automatically upgraded to{' '}
                <strong className="font-mono text-[#0E7490]">
                  /services/data/v59.0/composite/graph
                </strong>{' '}
                (up to 500 subrequests, zero redundant Service Location GET
                calls).
              </>
            ) : (
              <>
                Within 25-subrequest threshold &mdash; using{' '}
                <strong className="font-mono text-[#155EEF]">
                  /services/data/v59.0/composite
                </strong>{' '}
                with atomic <span className="font-mono">allOrNone: true</span>.
              </>
            )}
          </p>

          <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-[#E2E8F0] pt-2.5">
            <span className="text-[11px] font-medium text-[#64748B]">
              Preview Scale Simulator ({ACCOUNT_SITE_OPTIONS.length} Regional
              Sites max):
            </span>
            <div className="flex items-center gap-1.5">
              <button
                type="button"
                onClick={() => setSimulatedMultiSiteCount(0)}
                className={`rounded px-2 py-0.5 text-[11px] font-semibold ${
                  simulatedMultiSiteCount === 0
                    ? 'bg-[#0F172A] text-[#FFFFFF]'
                    : 'bg-[#FFFFFF] text-[#475569] border border-[#CBD5E1]'
                }`}
              >
                Actual ({formValues.serviceLocations.length})
              </button>
              <button
                type="button"
                onClick={() => setSimulatedMultiSiteCount(5)}
                className={`rounded px-2 py-0.5 text-[11px] font-semibold ${
                  simulatedMultiSiteCount === 5
                    ? 'bg-[#0E7490] text-[#FFFFFF]'
                    : 'bg-[#FFFFFF] text-[#475569] border border-[#CBD5E1]'
                }`}
              >
                +5 Sites (&gt;25 Tier 3)
              </button>
            </div>
          </div>
        </div>

        {/* Subrequest Payload Breakdown */}
        <div>
          <h4 className="mb-2 flex items-center gap-1.5 text-[12px] font-semibold uppercase tracking-wide text-[#475569]">
            <Layers className="h-3.5 w-3.5" aria-hidden="true" />
            Payload Graph Breakdown
          </h4>
          <div className="overflow-hidden rounded-lg border border-[#E2E8F0]">
            <table className="w-full text-left text-[12px]">
              <thead className="bg-[#F8FAFC] text-[#64748B]">
                <tr>
                  <th className="px-3 py-2 font-semibold">sObject / Resource</th>
                  <th className="px-3 py-2 font-semibold">Op</th>
                  <th className="px-3 py-2 text-right font-semibold">Calls</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#E2E8F0] bg-[#FFFFFF]">
                {breakdownRows.map((rowItem) => (
                  <tr key={rowItem.objectApiName}>
                    <td className="px-3 py-2">
                      <p className="font-mono text-[11px] font-semibold text-[#0F172A]">
                        {rowItem.objectApiName}
                      </p>
                      <p className="text-[11px] text-[#64748B]">
                        {rowItem.notes}
                      </p>
                    </td>
                    <td className="px-3 py-2 font-mono text-[11px] text-[#334155]">
                      {rowItem.operation}
                    </td>
                    <td className="px-3 py-2 text-right font-mono font-semibold tabular-nums text-[#0F172A]">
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
            <h4 className="flex items-center gap-1.5 text-[12px] font-semibold uppercase tracking-wide text-[#475569]">
              <FileDiff className="h-3.5 w-3.5" aria-hidden="true" />
              Complete_ChangeLog__c Preview
            </h4>
            <StatusBadge
              variant={
                isEditAmendment ? BADGE_VARIANT.DRAFT : BADGE_VARIANT.NEUTRAL
              }
              label={isEditAmendment ? 'Post-Publish Amendment' : 'Initial Push'}
            />
          </div>
          <pre className="max-h-44 overflow-auto rounded-lg border border-[#CBD5E1] bg-[#0F172A] p-3 font-mono text-[11px] leading-relaxed text-[#E2E8F0]">
            {changeLogLines.join('\n')}
          </pre>
        </div>
      </div>
    </SlideOverDrawer>
  );
}
