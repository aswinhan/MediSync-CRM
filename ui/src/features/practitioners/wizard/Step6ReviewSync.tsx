import { useMemo } from 'react';
import { useFormContext, useWatch } from 'react-hook-form';
import { AlertTriangle, CheckCircle2, FileEdit, ShieldCheck } from 'lucide-react';
import { Button, StatusBadge } from '../../../components/ui';
import {
  BADGE_VARIANT,
  BUTTON_VARIANT,
  PROFILE_STATUS,
} from '../../../types/constants';
import { formatIsoToUsDate } from '../../../utils/dateFormat';
import type { MappedServerValidationIssue } from './practitionerApiMapper';
import {
  practitionerPublishSchema,
  type PractitionerWizardFormValues,
} from './practitionerSchema';

export interface Step6ReviewSyncProps {
  onEditStep: (stepNumber: number) => void;
  onKeepAsDraft: () => void;
  onMarkCompleted: () => void;
  onAmendProfile?: () => void;
  onOpenSyncDrawer: () => void;
  canPushSalesforce: boolean;
  isActionSubmitting?: boolean;
  serverValidationErrors?: readonly MappedServerValidationIssue[];
}

export function Step6ReviewSync({
  onEditStep,
  onKeepAsDraft,
  onMarkCompleted,
  onAmendProfile,
  onOpenSyncDrawer,
  canPushSalesforce,
  isActionSubmitting = false,
  serverValidationErrors = [],
}: Step6ReviewSyncProps) {
  const { control } = useFormContext<PractitionerWizardFormValues>();
  const currentValues = useWatch({
    control,
  }) as PractitionerWizardFormValues;

  const publishValidation = useMemo(
    () => practitionerPublishSchema.safeParse(currentValues),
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
      currentValues.applicantESignature.trim(),
  );
  const isPsvWithinSixMonths = Boolean(
    !currentValues.psv180DaysPassed &&
      currentValues.primarySourceVerifier.trim() &&
      (currentValues.ichatBackgroundCheck.checked ||
        currentValues.workforceBackgroundCheck.checked),
  );
  const hasMandatoryPdfs = Boolean(
    currentValues.licenses.every((licenseItem) => licenseItem.pdfDocument !== null) &&
      currentValues.coiPdf &&
      currentValues.resumePdf &&
      currentValues.mdhhsSanctionedCheck.pdfDocument &&
      currentValues.oigCheck.pdfDocument &&
      currentValues.samGovCheck.pdfDocument &&
      currentValues.miPsorCheck.pdfDocument &&
      currentValues.nationalPsorCheck.pdfDocument,
  );
  const passedConditionalParity =
    validationIssues.length === 0 && serverValidationErrors.length === 0;

  const qualityChecks = [
    {
      label: 'Application Signed Within 180 Days',
      passed: isSignedWithin180Days,
      badgeText: isSignedWithin180Days
        ? `Signed ${currentValues.eSignatureDateIso ? formatIsoToUsDate(currentValues.eSignatureDateIso) : 'Today'}`
        : 'Signature Pending',
    },
    {
      label: 'PSV Verification Completed Within 6 Months',
      passed: isPsvWithinSixMonths,
      badgeText: isPsvWithinSixMonths
        ? `${currentValues.psvDaysUntilDeadline}d remaining`
        : 'PSV Incomplete',
    },
    {
      label: 'Required CVO & PSV PDF Documents Attached',
      passed: hasMandatoryPdfs,
      badgeText: hasMandatoryPdfs ? 'All PDFs Attached' : 'Missing PDFs',
    },
    {
      label: 'Conditional Rules & Picklist Parity Check',
      passed: passedConditionalParity,
      badgeText: passedConditionalParity
        ? '0 errors across all steps'
        : `${validationIssues.length + serverValidationErrors.length} validation item(s)`,
    },
  ];

  const passedCount = qualityChecks.filter((checkItem) => checkItem.passed).length;

  const fullName =
    [currentValues.firstName.trim(), currentValues.lastName.trim()]
      .filter(Boolean)
      .join(' ') || 'Draft Practitioner';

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

      {/* Readiness Banner */}
      {publishValidation.success && serverValidationErrors.length === 0 ? (
        <div className="rounded-lg bg-success-subtle border border-border-subtle border-l-3 border-l-success p-md flex items-center gap-sm">
          <ShieldCheck
            className="size-5 text-success shrink-0"
            aria-hidden="true"
          />
          <p className="font-label text-label-lg text-on-success-subtle">
            All Mandatory MDHHS CVO &amp; PSV Fields Validated — Ready to Mark
            Completed &amp; Dispatch to Salesforce.
          </p>
        </div>
      ) : validationIssues.length > 0 ? (
        <div className="rounded-lg bg-warning-subtle border border-border-subtle border-l-3 border-l-warning p-md flex flex-col gap-xs">
          <div className="flex items-center gap-sm">
            <AlertTriangle
              className="size-5 text-warning shrink-0"
              aria-hidden="true"
            />
            <p className="font-label text-label-lg text-on-warning-subtle">
              {validationIssues.length} required field(s) or PDF attachment(s)
              must be completed before marking Completed or pushing to Salesforce.
            </p>
          </div>
          <ul className="pl-7 list-disc font-body text-body-sm text-on-warning-subtle">
            {validationIssues.slice(0, 5).map((issueItem, issueIndex) => (
              <li key={`${issueItem.path.join('.')}-${issueIndex}`}>
                {issueItem.message}
              </li>
            ))}
          </ul>
        </div>
      ) : null}

      {/* Region 4 Quality & Timeliness Check */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle flex items-center justify-between gap-md">
          <div>
            <h2 className="font-headline text-headline-lg text-on-surface">
              Region 4 Quality &amp; Timeliness Check
            </h2>
            <p className="font-body text-body-sm text-on-surface-muted">
              Automated pre-submission audit against MDHHS CVO committee rules.
            </p>
          </div>
          <StatusBadge
            variant={
              passedCount === 4 ? BADGE_VARIANT.VERIFIED : BADGE_VARIANT.DRAFT
            }
            label={`${passedCount} / 4 Passed`}
            isTabular
          />
        </header>

        <div className="flex flex-col divide-y divide-border-subtle">
          {qualityChecks.map((checkItem) => (
            <div
              key={checkItem.label}
              className="py-sm first:pt-0 last:pb-0 flex items-center justify-between gap-md"
            >
              <div className="flex items-center gap-sm">
                <CheckCircle2
                  className={
                    checkItem.passed
                      ? 'size-4.5 text-success shrink-0'
                      : 'size-4.5 text-warning shrink-0'
                  }
                  aria-hidden="true"
                />
                <span className="font-body text-body-md text-on-surface">
                  {checkItem.label}
                </span>
              </div>
              <StatusBadge
                variant={
                  checkItem.passed ? BADGE_VARIANT.VERIFIED : BADGE_VARIANT.DRAFT
                }
                label={checkItem.badgeText}
              />
            </div>
          ))}
        </div>
      </section>

      {/* Click-to-Edit Section Summaries */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-3">
        <h2 className="font-headline text-headline-md text-on-surface mb-xs">
          Application Section Summary
        </h2>

        <details
          className="rounded-md border border-border-subtle bg-neutral p-sm"
          open
        >
          <summary className="flex items-center justify-between gap-sm cursor-pointer select-none">
            <span className="font-label text-label-lg text-on-surface">
              1. Identity &amp; Addresses
            </span>
            <button
              type="button"
              onClick={() => onEditStep(1)}
              className="font-label text-label-md text-primary hover:underline"
            >
              Edit Step
            </button>
          </summary>
          <p className="font-body text-body-sm text-on-surface-muted mt-xs">
            {fullName} • NPI {currentValues.npi || 'Pending'} •{' '}
            {currentValues.officeAddress.street1 || 'Office address pending'}
            {currentValues.officeAddress.city
              ? `, ${currentValues.officeAddress.city}, ${currentValues.officeAddress.state}`
              : ''}
          </p>
        </details>

        <details className="rounded-md border border-border-subtle bg-neutral p-sm">
          <summary className="flex items-center justify-between gap-sm cursor-pointer select-none">
            <span className="font-label text-label-lg text-on-surface">
              2. Education &amp; Training
            </span>
            <button
              type="button"
              onClick={() => onEditStep(2)}
              className="font-label text-label-md text-primary hover:underline"
            >
              Edit Step
            </button>
          </summary>
          <p className="font-body text-body-sm text-on-surface-muted mt-xs">
            {currentValues.hasEducationRecords
              ? `${currentValues.educationRecords.length} Education record(s)`
              : 'No Education records'}{' '}
            •{' '}
            {currentValues.hasPostGradTraining
              ? `${currentValues.trainingRecords.length} Training record(s)`
              : 'No Post-Grad Training'}{' '}
            •{' '}
            {currentValues.hasHospitalAffiliations
              ? `${currentValues.hospitalAffiliations.length} Facility Affiliation(s)`
              : 'No Facility Affiliations'}
          </p>
        </details>

        <details className="rounded-md border border-border-subtle bg-neutral p-sm">
          <summary className="flex items-center justify-between gap-sm cursor-pointer select-none">
            <span className="font-label text-label-lg text-on-surface">
              3. Licenses &amp; Background
            </span>
            <button
              type="button"
              onClick={() => onEditStep(3)}
              className="font-label text-label-md text-primary hover:underline"
            >
              Edit Step
            </button>
          </summary>
          <p className="font-body text-body-sm text-on-surface-muted mt-xs">
            {currentValues.licenses.length} License/Cert(s) •{' '}
            {currentValues.specialties.join(', ') || 'No specialties selected'} •{' '}
            {currentValues.languagesSpoken.join(', ') || 'No languages selected'}
          </p>
        </details>

        <details className="rounded-md border border-border-subtle bg-neutral p-sm">
          <summary className="flex items-center justify-between gap-sm cursor-pointer select-none">
            <span className="font-label text-label-lg text-on-surface">
              4. Work History &amp; Attestations
            </span>
            <button
              type="button"
              onClick={() => onEditStep(4)}
              className="font-label text-label-md text-primary hover:underline"
            >
              Edit Step
            </button>
          </summary>
          <p className="font-body text-body-sm text-on-surface-muted mt-xs">
            {currentValues.resumePdf
              ? `Resume: ${currentValues.resumePdf.fileName}`
              : 'Resume PDF pending'}{' '}
            • 6+ Month Gap: {currentValues.hasSixMonthGap.toUpperCase()} •
            e-Signature: {currentValues.applicantESignature || 'Unsigned'}
          </p>
        </details>

        <details className="rounded-md border border-border-subtle bg-neutral p-sm">
          <summary className="flex items-center justify-between gap-sm cursor-pointer select-none">
            <span className="font-label text-label-lg text-on-surface">
              5. Primary Source Verification (PSV)
            </span>
            <button
              type="button"
              onClick={() => onEditStep(5)}
              className="font-label text-label-md text-primary hover:underline"
            >
              Edit Step
            </button>
          </summary>
          <p className="font-body text-body-sm text-on-surface-muted mt-xs">
            {currentValues.psvId} • Verifier:{' '}
            {currentValues.primarySourceVerifier || 'Unassigned'} • Status:{' '}
            {currentValues.psvStatusField}
          </p>
        </details>
      </section>

      {/* Action Footer */}
      <footer className="pt-sm flex flex-wrap items-center justify-between gap-md">
        <div className="flex items-center gap-sm">
          <Button
            variant={BUTTON_VARIANT.SECONDARY}
            disabled={isActionSubmitting}
            onClick={onKeepAsDraft}
          >
            Keep as Draft
          </Button>
          {isPublished && onAmendProfile ? (
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              disabled={isActionSubmitting}
              leftIcon={<FileEdit className="size-4" aria-hidden="true" />}
              onClick={onAmendProfile}
            >
              Amend Profile
            </Button>
          ) : (
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              disabled={!publishValidation.success || isActionSubmitting}
              title={!publishValidation.success ? 'Resolve all required CVO and PSV validation issues before marking Completed' : undefined}
              onClick={onMarkCompleted}
            >
              {isActionSubmitting ? 'Validating...' : 'Mark Completed'}
            </Button>
          )}
        </div>

        <Button
          variant={BUTTON_VARIANT.PRIMARY}
          disabled={!canOpenPreflight || isActionSubmitting}
          title={
            !canPushSalesforce
              ? 'Requires salesforce:push permission'
              : !canOpenPreflight
                ? 'Complete all required CVO & PSV details and mark profile Completed before pushing to Salesforce'
                : 'Review pre-flight check and push to Salesforce Production'
          }
          onClick={onOpenSyncDrawer}
        >
          Open Salesforce Pre-Flight &amp; Push →
        </Button>
      </footer>
    </div>
  );
}
