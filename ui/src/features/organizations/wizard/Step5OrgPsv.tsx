import { useFormContext, useWatch } from 'react-hook-form';
import {
  CheckSquare,
  Lock,
  ShieldCheck,
} from 'lucide-react';
import {
  ConditionalPanel,
  ExpandableVerificationUploadCard,
  FormDatePicker,
  FormInput,
  FormSelect,
  StatusBadge,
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

export interface Step5OrgPsvProps {
  editLockBannerMessage?: string;
}

export function Step5OrgPsv({
  editLockBannerMessage,
}: Step5OrgPsvProps = {}) {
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
  const psvLaraLicenseVerified = useWatch({
    control,
    name: 'psvLaraLicenseVerified',
  });
  const psvLaraLicensePdf = useWatch({
    control,
    name: 'psvLaraLicensePdf',
  });
  const proofOfAccreditationVerified = useWatch({
    control,
    name: 'proofOfAccreditationVerified',
  });
  const proofOfAccreditationVerifiedPdf = useWatch({
    control,
    name: 'proofOfAccreditationVerifiedPdf',
  });
  const disciplinaryStatusChecked = useWatch({
    control,
    name: 'disciplinaryStatusChecked',
  });
  const disciplinaryStatusCheckedPdf = useWatch({
    control,
    name: 'disciplinaryStatusCheckedPdf',
  });
  const orgLiabilityClaimsVerified = useWatch({
    control,
    name: 'orgLiabilityClaimsVerified',
  });
  const orgLiabilityClaimsVerifiedPdf = useWatch({
    control,
    name: 'orgLiabilityClaimsVerifiedPdf',
  });
  const onSiteQualityAssessmentCompleted = useWatch({
    control,
    name: 'onSiteQualityAssessmentCompleted',
  });
  const onSiteQualityAssessmentPdf = useWatch({
    control,
    name: 'onSiteQualityAssessmentPdf',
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
      {editLockBannerMessage ? (
        <div
          role="alert"
          className="rounded-lg border border-error/40 bg-error-subtle p-md flex items-start gap-sm"
        >
          <Lock className="size-5 text-error shrink-0 mt-0.5" aria-hidden="true" />
          <div className="flex flex-col gap-xs">
            <p className="font-label text-label-lg text-on-error-subtle">
              Edit-Locked in MDHHS Salesforce (423 Locked)
            </p>
            <p className="font-body text-body-sm text-on-error-subtle">
              {editLockBannerMessage}
            </p>
          </div>
        </div>
      ) : null}

      {/* Disabled Formula Telemetry Strip */}
      <div className="rounded-lg border border-border-subtle bg-surface-subtle p-4 xl:p-5">
        <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
          <div className="flex items-center gap-2">
            <Lock className="size-4 text-on-surface-muted" aria-hidden="true" />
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
            <div className="flex size-10 shrink-0 items-center justify-center rounded-lg bg-primary-subtle text-on-primary-subtle">
              <ShieldCheck className="size-5" aria-hidden="true" />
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
            placeholder="Enter the record owner"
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
              <ExpandableVerificationUploadCard
                key={sanctionItem.fieldPath}
                id={`org-psv-${sanctionItem.fieldPath}`}
                label={`${sanctionItem.label} *`}
                helperText={sanctionItem.description}
                checked={Boolean(slotValue?.checked)}
                onCheckedChange={(checked) => {
                  setValue(`${sanctionItem.fieldPath}.checked`, checked, {
                    shouldDirty: true,
                    shouldValidate: true,
                  });
                  if (!checked) {
                    setValue(`${sanctionItem.fieldPath}.pdfDocument`, null, {
                      shouldDirty: true,
                    });
                  }
                }}
                attachedFile={slotValue?.pdfDocument ?? null}
                onFileSelect={(nextFile) => {
                  setValue(`${sanctionItem.fieldPath}.checked`, true, {
                    shouldDirty: true,
                    shouldValidate: true,
                  });
                  setValue(`${sanctionItem.fieldPath}.pdfDocument`, nextFile, {
                    shouldDirty: true,
                    shouldValidate: true,
                  });
                }}
                onFileRemove={() =>
                  setValue(`${sanctionItem.fieldPath}.pdfDocument`, null, {
                    shouldDirty: true,
                    shouldValidate: true,
                  })
                }
                pdfLabel={`${sanctionItem.label} Clearance PDF`}
                requirementTag="Required"
                errorMessage={
                  slotError?.checked?.message ?? slotError?.pdfDocument?.message
                }
              />
            );
          })}
        </div>
      </div>

      {/* LARA License Dropdown + Optional Verification Checkboxes */}
      <div className="rounded-lg border border-border-subtle bg-surface p-4 xl:p-5 space-y-4">
        <div className="flex items-center gap-2 border-b border-border-subtle pb-3">
          <CheckSquare className="size-5 text-tertiary" aria-hidden="true" />
          <h3 className="font-headline text-headline-md text-on-surface">
            LARA Verification &amp; Supplemental Review Items
          </h3>
        </div>

        <ExpandableVerificationUploadCard
          id="org-psv-lara-license"
          label="LARA License"
          helperText="Check if organizational LARA facility/agency license primary verification applies."
          checked={Boolean(psvLaraLicenseVerified)}
          onCheckedChange={(checked) => {
            setValue('psvLaraLicenseVerified', checked, {
              shouldDirty: true,
            });
            if (!checked) {
              setValue('psvLaraLicenseType', '', { shouldDirty: true });
              setValue('psvLaraLicensePdf', null, { shouldDirty: true });
            }
          }}
          attachedFile={psvLaraLicensePdf ?? null}
          onFileSelect={(nextFile) => {
            setValue('psvLaraLicenseVerified', true, { shouldDirty: true });
            setValue('psvLaraLicensePdf', nextFile, { shouldDirty: true });
          }}
          onFileRemove={() =>
            setValue('psvLaraLicensePdf', null, { shouldDirty: true })
          }
          pdfLabel="LARA Organization Verification PDF"
          requirementTag="Optional"
        >
          <FormSelect
            label="LARA License Type Verified"
            options={LARA_LICENSE_TYPE_OPTIONS}
            placeholder="Select LARA license classification..."
            {...register('psvLaraLicenseType')}
          />
        </ExpandableVerificationUploadCard>

        <div className="grid grid-cols-1 gap-3 md:grid-cols-2 items-start">
          <ExpandableVerificationUploadCard
            id="org-psv-proof-accreditation"
            label="Proof of Accreditation Verified"
            helperText="Confirm national accrediting survey report and status."
            checked={Boolean(proofOfAccreditationVerified)}
            onCheckedChange={(checked) => {
              setValue('proofOfAccreditationVerified', checked, {
                shouldDirty: true,
              });
              if (!checked) {
                setValue('proofOfAccreditationVerifiedPdf', null, {
                  shouldDirty: true,
                });
              }
            }}
            attachedFile={proofOfAccreditationVerifiedPdf ?? null}
            onFileSelect={(nextFile) => {
              setValue('proofOfAccreditationVerified', true, {
                shouldDirty: true,
              });
              setValue('proofOfAccreditationVerifiedPdf', nextFile, {
                shouldDirty: true,
              });
            }}
            onFileRemove={() =>
              setValue('proofOfAccreditationVerifiedPdf', null, {
                shouldDirty: true,
              })
            }
            pdfLabel="Proof of Accreditation PDF"
            requirementTag="Optional"
          />

          <ExpandableVerificationUploadCard
            id="org-psv-disciplinary-status"
            label="Disciplinary Status with Regulatory Board"
            helperText="State licensing & regulatory board disciplinary clearance check."
            checked={Boolean(disciplinaryStatusChecked)}
            onCheckedChange={(checked) => {
              setValue('disciplinaryStatusChecked', checked, {
                shouldDirty: true,
              });
              if (!checked) {
                setValue('disciplinaryStatusCheckedPdf', null, {
                  shouldDirty: true,
                });
              }
            }}
            attachedFile={disciplinaryStatusCheckedPdf ?? null}
            onFileSelect={(nextFile) => {
              setValue('disciplinaryStatusChecked', true, {
                shouldDirty: true,
              });
              setValue('disciplinaryStatusCheckedPdf', nextFile, {
                shouldDirty: true,
              });
            }}
            onFileRemove={() =>
              setValue('disciplinaryStatusCheckedPdf', null, {
                shouldDirty: true,
              })
            }
            pdfLabel="Disciplinary Status Clearance PDF"
            requirementTag="Optional"
          />

          <ExpandableVerificationUploadCard
            id="org-psv-liability-claims"
            label="Organizational Liability Claims"
            helperText="5-year organizational liability & claims history verification."
            checked={Boolean(orgLiabilityClaimsVerified)}
            onCheckedChange={(checked) => {
              setValue('orgLiabilityClaimsVerified', checked, {
                shouldDirty: true,
              });
              if (!checked) {
                setValue('orgLiabilityClaimsVerifiedPdf', null, {
                  shouldDirty: true,
                });
              }
            }}
            attachedFile={orgLiabilityClaimsVerifiedPdf ?? null}
            onFileSelect={(nextFile) => {
              setValue('orgLiabilityClaimsVerified', true, {
                shouldDirty: true,
              });
              setValue('orgLiabilityClaimsVerifiedPdf', nextFile, {
                shouldDirty: true,
              });
            }}
            onFileRemove={() =>
              setValue('orgLiabilityClaimsVerifiedPdf', null, {
                shouldDirty: true,
              })
            }
            pdfLabel="Organizational Liability Claims PDF"
            requirementTag="Optional"
          />

          <ExpandableVerificationUploadCard
            id="org-psv-onsite-quality"
            label="On-Site Quality Assessment"
            helperText="Region 4 PIHP On-Site Quality & Environmental Safety Assessment."
            checked={Boolean(onSiteQualityAssessmentCompleted)}
            onCheckedChange={(checked) => {
              setValue('onSiteQualityAssessmentCompleted', checked, {
                shouldDirty: true,
              });
              if (!checked) {
                setValue('onSiteQualityAssessmentPdf', null, {
                  shouldDirty: true,
                });
              }
            }}
            attachedFile={onSiteQualityAssessmentPdf ?? null}
            onFileSelect={(nextFile) => {
              setValue('onSiteQualityAssessmentCompleted', true, {
                shouldDirty: true,
              });
              setValue('onSiteQualityAssessmentPdf', nextFile, {
                shouldDirty: true,
              });
            }}
            onFileRemove={() =>
              setValue('onSiteQualityAssessmentPdf', null, {
                shouldDirty: true,
              })
            }
            pdfLabel="On-Site Quality Assessment Report PDF"
            requirementTag="Optional"
          />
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
