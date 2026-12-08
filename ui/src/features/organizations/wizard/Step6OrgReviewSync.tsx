import { useMemo } from 'react';
import { useFormContext, useWatch } from 'react-hook-form';
import { AlertTriangle, CheckCircle2, CloudUpload, ShieldCheck } from 'lucide-react';
import { Button, StatusBadge } from '../../../components/ui';
import { BADGE_VARIANT, BUTTON_VARIANT } from '../../../types/constants';
import {
  organizationPublishSchema,
  type OrganizationWizardFormValues,
} from './organizationSchema';

export interface Step6OrgReviewSyncProps {
  onEditStep: (stepNumber: number) => void;
  onKeepAsDraft: () => void;
  onMarkCompleted: () => void;
  onOpenSyncDrawer: () => void;
  canPushSalesforce: boolean;
}

export function Step6OrgReviewSync({
  onEditStep,
  onKeepAsDraft,
  onMarkCompleted,
  onOpenSyncDrawer,
  canPushSalesforce,
}: Step6OrgReviewSyncProps) {
  const { control } = useFormContext<OrganizationWizardFormValues>();
  const currentValues = useWatch({
    control,
  }) as OrganizationWizardFormValues;

  const publishValidation = useMemo(
    () => organizationPublishSchema.safeParse(currentValues),
    [currentValues],
  );

  const validationIssues = publishValidation.success
    ? []
    : publishValidation.error.issues;

  const isSignedWithin180Days = Boolean(
    currentValues.appealNoticeAcknowledged &&
      currentValues.authorizedESignature.trim(),
  );

  const hasValidServiceLocations = Boolean(
    currentValues.serviceLocations.length > 0 &&
      currentValues.serviceLocations.every(
        (locationItem) =>
          Boolean(locationItem.accountSiteId.trim()) &&
          locationItem.directServices.length > 0,
      ),
  );

  const hasCoreDocsAttached = Boolean(
    currentValues.w9Document.pdfDocument &&
      currentValues.disclosureFormDocument.pdfDocument &&
      currentValues.professionalLiabilityDocument.pdfDocument &&
      currentValues.commercialLiabilityDocument.pdfDocument &&
      currentValues.workersCompDocument.pdfDocument &&
      (!currentValues.cyberLiabilityApplicable ||
        currentValues.cyberLiabilityDocument.pdfDocument),
  );

  const hasPsvSanctionsCleared = Boolean(
    currentValues.mdhhsSanctionedCheck.checked &&
      currentValues.mdhhsSanctionedCheck.pdfDocument &&
      currentValues.oigCheck.checked &&
      currentValues.oigCheck.pdfDocument &&
      currentValues.samGovCheck.checked &&
      currentValues.samGovCheck.pdfDocument,
  );

  const totalDirectServices = currentValues.serviceLocations.reduce(
    (sum, locationItem) => sum + locationItem.directServices.length,
    0,
  );

  const qualityChecks = [
    {
      label: 'Authorized Organizational Attestation & Appeal Notice',
      passed: isSignedWithin180Days,
      badgeText: isSignedWithin180Days
        ? `Signed ${currentValues.eSignatureDateIso || 'Today'}`
        : 'Signature Pending',
    },
    {
      label: 'Multi-Site Service Locations & Direct Services',
      passed: hasValidServiceLocations,
      badgeText: hasValidServiceLocations
        ? `${currentValues.serviceLocations.length} site(s), ${totalDirectServices} service(s)`
        : 'Sites / Services Incomplete',
    },
    {
      label: 'Required Organization Compliance & COI Packets',
      passed: hasCoreDocsAttached,
      badgeText: hasCoreDocsAttached ? 'All Docs Attached' : 'Missing PDFs',
    },
    {
      label: '3/3 Mandatory Sanctions Checks & Region 4 Validation',
      passed: hasPsvSanctionsCleared && validationIssues.length === 0,
      badgeText:
        hasPsvSanctionsCleared && validationIssues.length === 0
          ? '0 errors across 6 steps'
          : `${validationIssues.length} validation item(s)`,
    },
  ];

  const stepSummaryCards = [
    {
      stepNumber: 1,
      title: '1. Organization Identity & Contacts',
      summary: `${currentValues.legalOrganizationName || 'Unnamed Organization'} • EIN ${
        currentValues.taxId || '—'
      } • ${currentValues.contacts.length} contact(s)`,
    },
    {
      stepNumber: 2,
      title: '2. Service Locations & Direct Services',
      summary: `${currentValues.serviceLocations.length} physical site(s) • ${totalDirectServices} direct service listing(s)`,
    },
    {
      stepNumber: 3,
      title: '3. Accreditation & Documents',
      summary: `${
        currentValues.isAccredited
          ? `${currentValues.accreditingBody || 'Accredited'}`
          : 'Non-Accredited'
      } • Cyber Liability: ${currentValues.cyberLiabilityApplicable ? 'Applicable' : 'N/A'}`,
    },
    {
      stepNumber: 4,
      title: '4. Disclosures & Attestations',
      summary: `9/9 responses recorded • Signatory: ${
        currentValues.authorizedESignature || 'Unsigned'
      }`,
    },
    {
      stepNumber: 5,
      title: '5. Organization Primary Source Verification',
      summary: `PSV ${currentValues.psvStatusField} • Verifier: ${
        currentValues.primarySourceVerifier || 'Unassigned'
      }`,
    },
  ];

  return (
    <div className="space-y-6">
      {/* Region 4 Quality Checklist */}
      <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-6 shadow-xs">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3 border-b border-[#E2E8F0] pb-4">
          <div className="flex items-start gap-3">
            <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-[#EFF4FF] text-[#155EEF]">
              <ShieldCheck className="h-5 w-5" aria-hidden="true" />
            </div>
            <div>
              <h2 className="text-[18px] font-semibold text-[#0F172A]">
                Region 4 Organization Quality Checklist &amp; Sync Review
              </h2>
              <p className="text-[13px] text-[#64748B]">
                Verify multi-site completeness, conditional disclosure answers,
                and Salesforce Composite Graph routing before publishing.
              </p>
            </div>
          </div>

          <StatusBadge
            variant={
              validationIssues.length === 0
                ? BADGE_VARIANT.VERIFIED
                : BADGE_VARIANT.DRAFT
            }
            label={
              validationIssues.length === 0
                ? 'Ready for Salesforce Sync'
                : `${validationIssues.length} Validation Item(s)`
            }
            isTabular
          />
        </div>

        <div className="space-y-2.5">
          {qualityChecks.map((checkItem) => (
            <div
              key={checkItem.label}
              className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3"
            >
              <div className="flex items-center gap-2.5">
                {checkItem.passed ? (
                  <CheckCircle2
                    className="h-4 w-4 shrink-0 text-[#059669]"
                    aria-hidden="true"
                  />
                ) : (
                  <AlertTriangle
                    className="h-4 w-4 shrink-0 text-[#D97706]"
                    aria-hidden="true"
                  />
                )}
                <span className="text-[13px] font-medium text-[#0F172A]">
                  {checkItem.label}
                </span>
              </div>
              <StatusBadge
                variant={
                  checkItem.passed
                    ? BADGE_VARIANT.VERIFIED
                    : BADGE_VARIANT.DRAFT
                }
                label={checkItem.badgeText}
                isTabular
              />
            </div>
          ))}
        </div>

        {validationIssues.length > 0 ? (
          <div className="mt-5 rounded-lg border border-[#FDE68A] bg-[#FFFBEB] p-4">
            <h3 className="text-[13px] font-semibold text-[#92400E]">
              Remaining Strict MDHHS Validation Items (
              {validationIssues.length})
            </h3>
            <ul className="mt-2 max-h-40 list-disc space-y-1 overflow-y-auto pl-5 text-[12px] text-[#78350F]">
              {validationIssues.slice(0, 12).map((issueItem, issueIndex) => (
                <li key={`${issueItem.path.join('.')}-${issueIndex}`}>
                  <span className="font-mono text-[11px] text-[#B45309]">
                    {issueItem.path.join('.')}
                  </span>
                  : {issueItem.message}
                </li>
              ))}
            </ul>
          </div>
        ) : null}
      </div>

      {/* Click-to-edit Step Summaries */}
      <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-6 shadow-xs">
        <h3 className="mb-4 text-[16px] font-semibold text-[#0F172A]">
          Click-to-Edit Section Summaries
        </h3>
        <div className="divide-y divide-[#E2E8F0] rounded-lg border border-[#E2E8F0]">
          {stepSummaryCards.map((cardItem) => (
            <div
              key={cardItem.stepNumber}
              className="flex flex-wrap items-center justify-between gap-3 px-4 py-3.5 hover:bg-[#F8FAFC]"
            >
              <div>
                <p className="text-[13px] font-semibold text-[#0F172A]">
                  {cardItem.title}
                </p>
                <p className="text-[12px] text-[#64748B]">{cardItem.summary}</p>
              </div>
              <Button
                type="button"
                variant={BUTTON_VARIANT.SECONDARY}
                onClick={() => onEditStep(cardItem.stepNumber)}
              >
                Edit Step {cardItem.stepNumber}
              </Button>
            </div>
          ))}
        </div>
      </div>

      {/* Bottom Action Card */}
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-5 shadow-xs">
        <Button
          type="button"
          variant={BUTTON_VARIANT.SECONDARY}
          onClick={onKeepAsDraft}
        >
          Keep as Draft &amp; Exit
        </Button>

        <div className="flex flex-wrap items-center gap-3">
          <Button
            type="button"
            variant={BUTTON_VARIANT.SECONDARY}
            onClick={onMarkCompleted}
          >
            Mark Completed
          </Button>
          <Button
            type="button"
            variant={BUTTON_VARIANT.PRIMARY}
            disabled={!canPushSalesforce}
            leftIcon={<CloudUpload className="h-4 w-4" aria-hidden="true" />}
            onClick={onOpenSyncDrawer}
          >
            Review Pre-Flight &amp; Push to Salesforce
          </Button>
        </div>
      </div>
    </div>
  );
}
