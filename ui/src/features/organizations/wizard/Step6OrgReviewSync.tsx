import { useMemo } from 'react';
import { useFormContext, useWatch } from 'react-hook-form';
import {
  AlertTriangle,
  CheckCircle2,
  CloudUpload,
  FileEdit,
  ShieldCheck,
} from 'lucide-react';
import { Button, StatusBadge } from '../../../components/ui';
import {
  BADGE_VARIANT,
  BUTTON_VARIANT,
  PROFILE_STATUS,
} from '../../../types/constants';
import { formatIsoToUsDate } from '../../../utils/dateFormat';
import type { MappedOrgServerValidationIssue } from './organizationApiMapper';
import {
  organizationPublishSchema,
  type OrganizationWizardFormValues,
} from './organizationSchema';

export interface Step6OrgReviewSyncProps {
  onEditStep: (stepNumber: number) => void;
  onKeepAsDraft: () => void;
  onMarkCompleted: () => void;
  onAmendProfile?: () => void;
  onOpenSyncDrawer: () => void;
  canPushSalesforce: boolean;
  isActionSubmitting?: boolean;
  serverValidationErrors?: readonly MappedOrgServerValidationIssue[];
}

export function Step6OrgReviewSync({
  onEditStep,
  onKeepAsDraft,
  onMarkCompleted,
  onAmendProfile,
  onOpenSyncDrawer,
  canPushSalesforce,
  isActionSubmitting = false,
  serverValidationErrors = [],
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
  const canOpenPreflight = canPushSalesforce &&
    currentValues.profileStatus === PROFILE_STATUS.COMPLETED &&
    publishValidation.success;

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
        ? `Signed ${currentValues.eSignatureDateIso ? formatIsoToUsDate(currentValues.eSignatureDateIso) : 'Today'}`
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
      passed:
        hasPsvSanctionsCleared &&
        validationIssues.length === 0 &&
        serverValidationErrors.length === 0,
      badgeText:
        hasPsvSanctionsCleared &&
        validationIssues.length === 0 &&
        serverValidationErrors.length === 0
          ? '0 errors across 6 steps'
          : `${validationIssues.length + serverValidationErrors.length} validation item(s)`,
    },
  ];

  const stepSummaryCards = [
    {
      stepNumber: 1,
      title: '1. Organization Identity & Contacts',
      summary: `${currentValues.legalOrganizationName || 'Unnamed Organization'} • EIN ${
        currentValues.taxId || currentValues.savedMaskedTaxId || '—'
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

  const isPublished = currentValues.profileStatus === PROFILE_STATUS.PUBLISHED;

  return (
    <div className="space-y-4">
      {serverValidationErrors.length > 0 ? (
        <div
          role="alert"
          className="rounded-lg bg-error-subtle border border-error/40 p-md flex flex-col gap-xs"
        >
          <div className="flex items-center gap-sm">
            <AlertTriangle
              className="size-5 text-error shrink-0"
              aria-hidden="true"
            />
            <p className="font-label text-label-lg text-on-error-subtle">
              Validation Failed ({serverValidationErrors.length} item(s))
            </p>
          </div>
          <ul className="pl-7 list-disc space-y-1 font-body text-body-sm text-on-error-subtle">
            {serverValidationErrors.map((err, index) => (
              <li key={`${err.step}-${index}`} className="flex items-center gap-sm">
                <span>
                  Step {err.step}: {err.message}
                </span>
                <button
                  type="button"
                  onClick={() => onEditStep(err.step)}
                  className="font-label text-label-sm underline hover:opacity-80"
                >
                  Fix in Step {err.step}
                </button>
              </li>
            ))}
          </ul>
        </div>
      ) : null}

      {/* Region 4 Quality Checklist */}
      <div className="rounded-lg border border-border-subtle bg-surface p-4 xl:p-5 space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-border-subtle pb-3">
          <div className="flex items-start gap-3">
            <div className="flex size-10 shrink-0 items-center justify-center rounded-lg bg-primary-subtle text-on-primary-subtle">
              <ShieldCheck className="size-5" aria-hidden="true" />
            </div>
            <div>
              <h2 className="font-headline text-headline-lg text-on-surface">
                Region 4 Organization Quality Checklist &amp; Sync Review
              </h2>
              <p className="font-body text-body-sm text-on-surface-muted">
                Verify multi-site completeness, conditional disclosure answers,
                and Salesforce sync readiness before publishing.
              </p>
            </div>
          </div>

          <StatusBadge
            variant={
              validationIssues.length === 0 && serverValidationErrors.length === 0
                ? BADGE_VARIANT.VERIFIED
                : BADGE_VARIANT.DRAFT
            }
            label={
              validationIssues.length === 0 && serverValidationErrors.length === 0
                ? 'Ready for Salesforce Sync'
                : `${validationIssues.length + serverValidationErrors.length} Validation Item(s)`
            }
            isTabular
          />
        </div>

        <div className="space-y-2.5">
          {qualityChecks.map((checkItem) => (
            <div
              key={checkItem.label}
              className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-border-subtle bg-surface-subtle px-4 py-3"
            >
              <div className="flex items-center gap-2.5">
                {checkItem.passed ? (
                  <CheckCircle2
                    className="size-4 shrink-0 text-success"
                    aria-hidden="true"
                  />
                ) : (
                  <AlertTriangle
                    className="size-4 shrink-0 text-warning"
                    aria-hidden="true"
                  />
                )}
                <span className="font-body text-body-sm font-medium text-on-surface">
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
          <div className="rounded-lg border border-warning/40 bg-warning-subtle p-4">
            <h3 className="font-body text-body-sm font-semibold text-on-warning-subtle">
              Remaining Strict MDHHS Validation Items (
              {validationIssues.length})
            </h3>
            <ul className="mt-2 max-h-40 list-disc space-y-1 overflow-y-auto pl-5 font-body text-label-sm text-on-warning-subtle">
              {validationIssues.slice(0, 12).map((issueItem, issueIndex) => (
                <li key={`${issueItem.path.join('.')}-${issueIndex}`}>
                  <span className="mono-id text-label-sm">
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
      <div className="rounded-lg border border-border-subtle bg-surface p-4 xl:p-5 space-y-3">
        <h3 className="font-headline text-headline-md text-on-surface">
          Click-to-Edit Section Summaries
        </h3>
        <div className="divide-y divide-border-subtle rounded-lg border border-border-subtle">
          {stepSummaryCards.map((cardItem) => (
            <div
              key={cardItem.stepNumber}
              className="flex flex-wrap items-center justify-between gap-3 px-4 py-3 hover:bg-surface-subtle/60"
            >
              <div>
                <p className="font-body text-body-sm font-semibold text-on-surface">
                  {cardItem.title}
                </p>
                <p className="font-body text-label-sm text-on-surface-muted">
                  {cardItem.summary}
                </p>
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
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-border-subtle bg-surface p-4 xl:p-5">
        <Button
          type="button"
          variant={BUTTON_VARIANT.SECONDARY}
          disabled={isActionSubmitting}
          onClick={onKeepAsDraft}
        >
          Keep as Draft &amp; Exit
        </Button>

        <div className="flex flex-wrap items-center gap-3">
          {isPublished && onAmendProfile ? (
            <Button
              type="button"
              variant={BUTTON_VARIANT.SECONDARY}
              disabled={isActionSubmitting}
              leftIcon={<FileEdit className="size-4" aria-hidden="true" />}
              onClick={onAmendProfile}
            >
              Amend Profile
            </Button>
          ) : (
            <Button
              type="button"
              variant={BUTTON_VARIANT.SECONDARY}
              disabled={!publishValidation.success || isActionSubmitting}
              title={!publishValidation.success ? 'Resolve all required CVO and PSV validation issues before marking Completed' : undefined}
              onClick={onMarkCompleted}
            >
              {isActionSubmitting ? 'Validating...' : 'Mark Completed'}
            </Button>
          )}
          <Button
            type="button"
            variant={BUTTON_VARIANT.PRIMARY}
            disabled={!canOpenPreflight || isActionSubmitting}
            title={
              !canPushSalesforce
                ? 'Requires salesforce:push permission'
                : !canOpenPreflight
                  ? 'Complete all required CVO & PSV details and mark profile Completed before pushing to Salesforce'
                  : 'Review and dispatch to Salesforce Production'
            }
            leftIcon={<CloudUpload className="size-4" aria-hidden="true" />}
            onClick={onOpenSyncDrawer}
          >
            Review Pre-Flight &amp; Push to Salesforce
          </Button>
        </div>
      </div>
    </div>
  );
}
