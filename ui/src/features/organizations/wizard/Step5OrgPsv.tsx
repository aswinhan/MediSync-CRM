import { useRef, useState, type ChangeEvent } from 'react';
import { useFormContext, useWatch } from 'react-hook-form';
import {
  CheckSquare,
  FileText,
  Lock,
  RefreshCw,
  ShieldCheck,
  Upload,
  X,
} from 'lucide-react';
import {
  ConditionalPanel,
  FormDatePicker,
  FormInput,
  FormSelect,
  StatusBadge,
  type AttachedPdfFile,
  type SelectOption,
} from '../../../components/ui';
import {
  LARA_LICENSE_TYPE_OPTIONS,
  VERIFIER_ACCREDITING_ORG_OPTIONS,
} from '../../../constants/practitionerCatalogs';
import {
  BADGE_VARIANT,
  CONDITIONAL_PANEL_TONE,
} from '../../../types/constants';
import { PSV_STATUS_DROPDOWN } from '../../practitioners/wizard/practitionerSchema';
import type { OrganizationWizardFormValues } from './organizationSchema';

const ORG_PSV_STATUS_OPTIONS: readonly SelectOption[] = [
  { value: PSV_STATUS_DROPDOWN.IN_PROGRESS, label: 'In-Progress' },
  { value: PSV_STATUS_DROPDOWN.COMPLETE, label: 'Complete' },
  {
    value: PSV_STATUS_DROPDOWN.EXPIRED_LICENSURE,
    label: 'Expired Licensure/Certification',
  },
  { value: PSV_STATUS_DROPDOWN.EXPIRED, label: 'Expired' },
];

type OrgSanctionsFieldPath =
  | 'mdhhsSanctionedCheck'
  | 'oigCheck'
  | 'samGovCheck';

interface SanctionSpec {
  fieldPath: OrgSanctionsFieldPath;
  label: string;
  description: string;
}

const ORG_MANDATORY_SANCTIONS: readonly SanctionSpec[] = [
  {
    fieldPath: 'mdhhsSanctionedCheck',
    label: 'MDHHS Sanctioned Provider List',
    description:
      'Michigan Medicaid excluded & sanctioned organization registry clearance.',
  },
  {
    fieldPath: 'oigCheck',
    label: 'HHS OIG LEIE Exclusion Check',
    description:
      'Federal Office of Inspector General List of Excluded Entities verification.',
  },
  {
    fieldPath: 'samGovCheck',
    label: 'SAM.gov Federal Debarment Check',
    description:
      'System for Award Management active entity & zero federal debarment search.',
  },
];

interface InlinePsvPdfControlProps {
  label: string;
  attachedFile: AttachedPdfFile | null;
  onSelect: (nextFile: AttachedPdfFile) => void;
  onRemove?: () => void;
}

function InlinePsvPdfControl({
  label,
  attachedFile,
  onSelect,
  onRemove,
}: InlinePsvPdfControlProps) {
  const fileInputRef = useRef<HTMLInputElement>(null);
  const [uploadError, setUploadError] = useState<string>('');

  function handleFileChange(event: ChangeEvent<HTMLInputElement>) {
    const selectedFile = event.target.files?.[0];
    event.target.value = '';
    if (!selectedFile) {
      return;
    }
    if (!selectedFile.name.toLowerCase().endsWith('.pdf')) {
      setUploadError('Only .pdf files are accepted.');
      return;
    }
    setUploadError('');
    onSelect({
      fileName: selectedFile.name,
      fileSizeBytes: selectedFile.size,
      previewUrl: URL.createObjectURL(selectedFile),
    });
  }

  return (
    <div className="flex flex-col items-end gap-1">
      <input
        ref={fileInputRef}
        type="file"
        accept=".pdf,application/pdf"
        onChange={handleFileChange}
        className="hidden"
        aria-label={`Upload PDF for ${label}`}
      />

      {attachedFile ? (
        <div className="flex flex-wrap items-center gap-1.5">
          <span className="inline-flex items-center gap-1.5 rounded-full bg-primary-subtle px-2.5 py-1 font-label text-label-sm text-on-primary-subtle">
            <FileText className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
            <span className="max-w-[180px] truncate">
              {attachedFile.fileName}
            </span>
          </span>
          <button
            type="button"
            onClick={() => fileInputRef.current?.click()}
            className="inline-flex h-7 items-center gap-1 rounded border border-border bg-surface px-2 font-label text-label-sm text-on-surface hover:bg-surface-subtle"
          >
            <RefreshCw className="h-3 w-3" aria-hidden="true" />
            <span>Replace</span>
          </button>
          {onRemove ? (
            <button
              type="button"
              onClick={onRemove}
              aria-label={`Remove ${label} PDF`}
              className="flex h-7 w-7 items-center justify-center rounded text-on-surface-muted hover:bg-error-subtle hover:text-error"
            >
              <X className="h-3.5 w-3.5" aria-hidden="true" />
            </button>
          ) : null}
        </div>
      ) : (
        <button
          type="button"
          onClick={() => fileInputRef.current?.click()}
          className="inline-flex h-8 items-center gap-1.5 rounded-md border border-border bg-surface px-3 font-label text-label-md text-on-surface transition-colors hover:border-primary hover:bg-surface-subtle"
        >
          <Upload className="h-3.5 w-3.5 text-primary" aria-hidden="true" />
          <span>Upload PDF</span>
        </button>
      )}

      {uploadError ? (
        <span className="font-body text-label-sm text-error">{uploadError}</span>
      ) : null}
    </div>
  );
}

export function Step5OrgPsv() {
  const {
    register,
    control,
    setValue,
    formState: { errors },
  } = useFormContext<OrganizationWizardFormValues>();

  const psvId = useWatch({ control, name: 'psvId' });
  const psvType = useWatch({ control, name: 'psvType' });
  const psvExpirationDate = useWatch({ control, name: 'psvExpirationDate' });
  const psv180DaysPassed = useWatch({ control, name: 'psv180DaysPassed' });
  const psvSubscriptionDeadline = useWatch({
    control,
    name: 'psvSubscriptionDeadline',
  });
  const psvDaysUntilDeadline = useWatch({
    control,
    name: 'psvDaysUntilDeadline',
  });
  const verifierAccreditingOrg = useWatch({
    control,
    name: 'verifierAccreditingOrg',
  });
  const mdhhsSanctionedCheck = useWatch({
    control,
    name: 'mdhhsSanctionedCheck',
  });
  const oigCheck = useWatch({ control, name: 'oigCheck' });
  const samGovCheck = useWatch({ control, name: 'samGovCheck' });
  const psvLaraLicensePdf = useWatch({
    control,
    name: 'psvLaraLicensePdf',
  });

  const sanctionValues = {
    mdhhsSanctionedCheck,
    oigCheck,
    samGovCheck,
  } as const;

  const mandatoryCompletedCount = [
    mdhhsSanctionedCheck,
    oigCheck,
    samGovCheck,
  ].filter((slot) => Boolean(slot?.checked && slot?.pdfDocument)).length;

  return (
    <div className="space-y-4">
      {/* Disabled Formula Telemetry Strip */}
      <div className="rounded-lg border border-border-subtle bg-surface-subtle p-4 xl:p-5">
        <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
          <div className="flex items-center gap-2">
            <Lock className="h-4 w-4 text-on-surface-muted" aria-hidden="true" />
            <span className="font-label text-label-md uppercase tracking-wide text-on-surface-muted">
              Salesforce Calculated PSV Formula Telemetry (Read-Only)
            </span>
          </div>
          <StatusBadge
            variant={
              psv180DaysPassed ? BADGE_VARIANT.ERROR : BADGE_VARIANT.VERIFIED
            }
            label={
              psv180DaysPassed ? '180+ Days Elapsed' : 'Within 180-Day Window'
            }
          />
        </div>

        <div className="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-6">
          <div className="rounded-lg border border-border-subtle bg-surface p-3">
            <p className="font-label text-label-sm text-on-surface-muted">PSV ID</p>
            <p className="mt-0.5 mono-id text-body-sm font-semibold text-on-surface">
              {psvId || 'PSV-ORG-NEW'}
            </p>
          </div>
          <div className="rounded-lg border border-border-subtle bg-surface p-3">
            <p className="font-label text-label-sm text-on-surface-muted">PSV Type</p>
            <p className="mt-0.5 font-body text-body-sm font-semibold text-on-surface">
              {psvType || 'Cred'}
            </p>
          </div>
          <div className="rounded-lg border border-border-subtle bg-surface p-3">
            <p className="font-label text-label-sm text-on-surface-muted">
              PSV Expiration
            </p>
            <p className="mt-0.5 mono-id text-body-sm font-semibold tabular-nums text-on-surface">
              {psvExpirationDate || '—'}
            </p>
          </div>
          <div className="rounded-lg border border-border-subtle bg-surface p-3">
            <p className="font-label text-label-sm text-on-surface-muted">
              180 Days Passed
            </p>
            <p className="mt-0.5 font-body text-body-sm font-semibold text-on-surface">
              {psv180DaysPassed ? 'Yes' : 'No'}
            </p>
          </div>
          <div className="rounded-lg border border-border-subtle bg-surface p-3">
            <p className="font-label text-label-sm text-on-surface-muted">
              Subscription Deadline
            </p>
            <p className="mt-0.5 mono-id text-body-sm font-semibold tabular-nums text-on-surface">
              {psvSubscriptionDeadline || '—'}
            </p>
          </div>
          <div className="rounded-lg border border-border-subtle bg-surface p-3">
            <p className="font-label text-label-sm text-on-surface-muted">
              Days Remaining
            </p>
            <p className="mt-0.5 mono-id text-body-sm font-semibold tabular-nums text-tertiary">
              {psvDaysUntilDeadline ?? 180}d
            </p>
          </div>
        </div>
      </div>

      {/* Editable PSV Metadata */}
      <div className="rounded-lg border border-border-subtle bg-surface p-4 xl:p-5 space-y-4">
        <div className="flex flex-wrap items-start justify-between gap-3 border-b border-border-subtle pb-3">
          <div className="flex items-start gap-3">
            <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-primary-subtle text-on-primary-subtle">
              <ShieldCheck className="h-5 w-5" aria-hidden="true" />
            </div>
            <div>
              <h2 className="font-headline text-headline-lg text-on-surface">
                Organization Primary Source Verification (PSV)
              </h2>
              <p className="font-body text-body-sm text-on-surface-muted">
                Verifier metadata, federal sanctions registry checks, and
                institutional LARA verification.
              </p>
            </div>
          </div>

          <StatusBadge
            variant={
              mandatoryCompletedCount === 3
                ? BADGE_VARIANT.VERIFIED
                : BADGE_VARIANT.DRAFT
            }
            label={`${mandatoryCompletedCount}/3 Mandatory Verified`}
            isTabular
          />
        </div>

        <div className="grid grid-cols-1 gap-3.5 md:grid-cols-2 lg:grid-cols-3">
          <FormSelect
            label="PSV Status"
            required
            options={ORG_PSV_STATUS_OPTIONS}
            errorMessage={errors.psvStatusField?.message}
            {...register('psvStatusField')}
          />

          <FormSelect
            label="Verifier's Accrediting Organization"
            required
            options={VERIFIER_ACCREDITING_ORG_OPTIONS}
            placeholder="Select verifier accrediting body..."
            errorMessage={errors.verifierAccreditingOrg?.message}
            {...register('verifierAccreditingOrg')}
          />

          <FormDatePicker
            label="PSV Creation Date"
            placeholder="YYYY-MM-DD"
            errorMessage={errors.psvCreationDate?.message}
            {...register('psvCreationDate')}
          />

          <FormDatePicker
            label="PSV Completion Date"
            placeholder="YYYY-MM-DD"
            errorMessage={errors.psvCompletionDate?.message}
            {...register('psvCompletionDate')}
          />

          <FormInput
            label="Primary Source Verifier"
            required
            placeholder="e.g., Jordan Vance, CVO Auditor"
            errorMessage={errors.primarySourceVerifier?.message}
            {...register('primarySourceVerifier')}
          />

          <FormInput
            label="PSV Record Owner"
            placeholder="e.g., Aswin Admin"
            errorMessage={errors.psvOwner?.message}
            {...register('psvOwner')}
          />
        </div>

        <ConditionalPanel
          isVisible={verifierAccreditingOrg === 'Other'}
          tone={CONDITIONAL_PANEL_TONE.INFO}
          title="Other Accrediting Organization Details"
        >
          <div>
            <label className="mb-1.5 block font-label text-label-lg text-on-surface">
              Specify Verifier Accrediting Organization *
            </label>
            <textarea
              rows={2}
              placeholder="Enter accrediting organization name and credentialing standard..."
              className="w-full rounded-lg border border-border bg-surface-input p-2.5 font-body text-body-sm text-on-surface focus:border-primary focus:outline-none"
              {...register('otherAccreditingOrgDetails')}
            />
            {errors.otherAccreditingOrgDetails?.message ? (
              <p className="mt-1 font-body text-label-sm font-medium text-error">
                {errors.otherAccreditingOrgDetails.message}
              </p>
            ) : null}
          </div>
        </ConditionalPanel>
      </div>

      {/* 3/3 Mandatory Sanctions Checks */}
      <div className="rounded-lg border border-border-subtle bg-surface p-4 xl:p-5 space-y-4">
        <div className="flex items-center justify-between border-b border-border-subtle pb-3">
          <h3 className="font-headline text-headline-md text-on-surface">
            3/3 Mandatory Federal &amp; State Sanctions Checks
          </h3>
          <StatusBadge
            variant={
              mandatoryCompletedCount === 3
                ? BADGE_VARIANT.VERIFIED
                : BADGE_VARIANT.DRAFT
            }
            label={`${mandatoryCompletedCount}/3 Complete`}
            isTabular
          />
        </div>

        <div className="space-y-3">
          {ORG_MANDATORY_SANCTIONS.map((sanctionItem) => {
            const slotValue = sanctionValues[sanctionItem.fieldPath];
            const slotError = errors[sanctionItem.fieldPath];
            return (
              <div
                key={sanctionItem.fieldPath}
                className="flex flex-col justify-between gap-3 rounded-lg border border-border-subtle bg-surface-subtle p-4 sm:flex-row sm:items-center"
              >
                <div className="space-y-1">
                  <label className="flex cursor-pointer items-center gap-2.5 font-body text-body-sm font-semibold text-on-surface">
                    <input
                      type="checkbox"
                      className="h-4 w-4 rounded border-border text-primary focus:ring-primary"
                      {...register(`${sanctionItem.fieldPath}.checked`)}
                    />
                    {sanctionItem.label} *
                  </label>
                  <p className="pl-6 font-body text-label-sm text-on-surface-muted">
                    {sanctionItem.description}
                  </p>
                  {slotError?.checked?.message ||
                  slotError?.pdfDocument?.message ? (
                    <p className="pl-6 font-body text-label-sm font-medium text-error">
                      {slotError?.checked?.message ??
                        slotError?.pdfDocument?.message}
                    </p>
                  ) : null}
                </div>

                <InlinePsvPdfControl
                  label={sanctionItem.label}
                  attachedFile={slotValue?.pdfDocument ?? null}
                  onSelect={(nextFile) =>
                    setValue(
                      `${sanctionItem.fieldPath}.pdfDocument`,
                      nextFile,
                      { shouldDirty: true, shouldValidate: true },
                    )
                  }
                  onRemove={() =>
                    setValue(`${sanctionItem.fieldPath}.pdfDocument`, null, {
                      shouldDirty: true,
                      shouldValidate: true,
                    })
                  }
                />
              </div>
            );
          })}
        </div>
      </div>

      {/* LARA License Dropdown + Optional Verification Checkboxes */}
      <div className="rounded-lg border border-border-subtle bg-surface p-4 xl:p-5 space-y-4">
        <div className="flex items-center gap-2 border-b border-border-subtle pb-3">
          <CheckSquare className="h-5 w-5 text-tertiary" aria-hidden="true" />
          <h3 className="font-headline text-headline-md text-on-surface">
            LARA Verification &amp; Supplemental Review Items
          </h3>
        </div>

        <div className="flex flex-col justify-between gap-4 rounded-lg border border-border-subtle bg-surface-subtle p-4 sm:flex-row sm:items-end">
          <div className="flex-1">
            <FormSelect
              label="LARA License Type Verified (Optional)"
              options={LARA_LICENSE_TYPE_OPTIONS}
              placeholder="Select LARA license classification..."
              {...register('psvLaraLicenseType')}
            />
          </div>
          <InlinePsvPdfControl
            label="LARA Organization Verification"
            attachedFile={psvLaraLicensePdf ?? null}
            onSelect={(nextFile) =>
              setValue('psvLaraLicensePdf', nextFile, { shouldDirty: true })
            }
            onRemove={() =>
              setValue('psvLaraLicensePdf', null, { shouldDirty: true })
            }
          />
        </div>

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <label className="flex cursor-pointer items-center gap-2.5 rounded-lg border border-border-subtle bg-surface-subtle px-3.5 py-2.5 font-body text-body-sm font-medium text-on-surface">
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-border text-primary focus:ring-primary"
              {...register('proofOfAccreditationVerified')}
            />
            Proof of Accreditation Verified
          </label>

          <label className="flex cursor-pointer items-center gap-2.5 rounded-lg border border-border-subtle bg-surface-subtle px-3.5 py-2.5 font-body text-body-sm font-medium text-on-surface">
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-border text-primary focus:ring-primary"
              {...register('disciplinaryStatusChecked')}
            />
            Disciplinary Status Checked
          </label>

          <label className="flex cursor-pointer items-center gap-2.5 rounded-lg border border-border-subtle bg-surface-subtle px-3.5 py-2.5 font-body text-body-sm font-medium text-on-surface">
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-border text-primary focus:ring-primary"
              {...register('orgLiabilityClaimsVerified')}
            />
            5-Year Org Liability Claims Verified
          </label>

          <label className="flex cursor-pointer items-center gap-2.5 rounded-lg border border-border-subtle bg-surface-subtle px-3.5 py-2.5 font-body text-body-sm font-medium text-on-surface">
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-border text-primary focus:ring-primary"
              {...register('onSiteQualityAssessmentCompleted')}
            />
            On-Site Quality Assessment Completed
          </label>
        </div>
      </div>

      {/* MDHHS Site Visit Informational Notice */}
      <ConditionalPanel
        isVisible
        tone={CONDITIONAL_PANEL_TONE.INFO}
        title="MDHHS On-Site Quality Assessment Policy"
      >
        <p className="font-body text-body-sm text-on-surface">
          Organizations without current national accreditation (CARF, TJC, NCQA,
          COA) require a documented Region 4 PIHP On-Site Quality &amp;
          Environmental Safety Assessment within 90 days of provisional
          enrollment.
        </p>
      </ConditionalPanel>
    </div>
  );
}
