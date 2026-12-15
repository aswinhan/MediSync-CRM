import { useState } from 'react';
import { useFormContext, useWatch } from 'react-hook-form';
import {
  Info,
  Lock,
  LockKeyhole,
  X,
} from 'lucide-react';
import {
  ConditionalPanel,
  ExpandableVerificationUploadCard,
  FormDatePicker,
  FormInput,
  FormSelect,
  StatusBadge,
  type AttachedPdfFile,
} from '../../../components/ui';
import { PICKLIST_CATEGORIES } from '../../../constants/credentialingConstants';
import { useMasterData } from '../../../hooks/useMasterData';
import {
  BADGE_VARIANT,
  CONDITIONAL_PANEL_TONE,
} from '../../../types/constants';
import {
  type PractitionerWizardFormValues,
  type PsvCheckSlotValues,
} from './practitionerSchema';

type PsvSlotFieldPath =
  | 'ichatBackgroundCheck'
  | 'workforceBackgroundCheck'
  | 'medicareOptOut'
  | 'laraLicenseVerified'
  | 'officialTranscriptVerified'
  | 'degreeVerification'
  | 'ecfmgVerification'
  | 'amaVerification'
  | 'aoaVerification'
  | 'mcbapVerification'
  | 'mdhhsSanctionedCheck'
  | 'oigCheck'
  | 'samGovCheck'
  | 'miPsorCheck'
  | 'nationalPsorCheck';

export interface Step5PractitionerPsvProps {
  editLockBannerMessage?: string;
}

export function Step5PractitionerPsv({
  editLockBannerMessage,
}: Step5PractitionerPsvProps = {}) {
  const {
    register,
    control,
    setValue,
    formState: { errors },
  } = useFormContext<PractitionerWizardFormValues>();
  const masterData = useMasterData();
  const psvStatusOptions = masterData.options(PICKLIST_CATEGORIES.psvStatus);
  const verifierOrgOptions = masterData.options(PICKLIST_CATEGORIES.verifierAccreditingOrg);
  const laraLicenseTypeOptions = masterData.options(PICKLIST_CATEGORIES.laraLicenseType);

  const [isBannerDismissed, setIsBannerDismissed] = useState<boolean>(false);

  const firstName = useWatch({ control, name: 'firstName' });
  const lastName = useWatch({ control, name: 'lastName' });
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

  const ichatSlot = useWatch({ control, name: 'ichatBackgroundCheck' });
  const workforceSlot = useWatch({ control, name: 'workforceBackgroundCheck' });
  const medicareBaseEnrollment = useWatch({
    control,
    name: 'medicareBaseEnrollment',
  });
  const medicareBaseEnrollmentPdf = useWatch({
    control,
    name: 'medicareBaseEnrollmentPdf',
  });
  const medicareOptOutSlot = useWatch({ control, name: 'medicareOptOut' });

  const laraSlot = useWatch({ control, name: 'laraLicenseVerified' });
  const transcriptSlot = useWatch({
    control,
    name: 'officialTranscriptVerified',
  });
  const degreeSlot = useWatch({ control, name: 'degreeVerification' });
  const ecfmgSlot = useWatch({ control, name: 'ecfmgVerification' });
  const amaSlot = useWatch({ control, name: 'amaVerification' });
  const aoaSlot = useWatch({ control, name: 'aoaVerification' });
  const mcbapSlot = useWatch({ control, name: 'mcbapVerification' });

  const mdhhsSlot = useWatch({ control, name: 'mdhhsSanctionedCheck' });
  const oigSlot = useWatch({ control, name: 'oigCheck' });
  const samSlot = useWatch({ control, name: 'samGovCheck' });
  const miPsorSlot = useWatch({ control, name: 'miPsorCheck' });
  const nationalPsorSlot = useWatch({ control, name: 'nationalPsorCheck' });

  const isBackgroundRuleSatisfied =
    (ichatSlot.checked && ichatSlot.pdfDocument !== null) ||
    (workforceSlot.checked && workforceSlot.pdfDocument !== null);

  const isEduLaraRuleSatisfied = [
    laraSlot.checked,
    transcriptSlot.checked,
    degreeSlot.checked,
    ecfmgSlot.checked,
    amaSlot.checked,
    aoaSlot.checked,
  ].some(Boolean);

  const mandatoryRegistryRows: Array<{
    fieldPath: PsvSlotFieldPath;
    label: string;
    helperText?: string;
    slot: PsvCheckSlotValues;
  }> = [
    {
      fieldPath: 'mdhhsSanctionedCheck',
      label: 'MDHHS Sanctioned Provider Check',
      slot: mdhhsSlot,
    },
    {
      fieldPath: 'oigCheck',
      label: 'Office of Inspector General (OIG) Check',
      slot: oigSlot,
    },
    {
      fieldPath: 'samGovCheck',
      label: 'SAM.gov Check',
      slot: samSlot,
    },
    {
      fieldPath: 'miPsorCheck',
      label: 'MI Public Sex Offender Registry Check',
      helperText:
        'Michigan Public Sex Offender Registry clearance report. Argus-Search 50-State Criminal background check PDF is also accepted for this slot.',
      slot: miPsorSlot,
    },
    {
      fieldPath: 'nationalPsorCheck',
      label: 'National Sex Offender Registry Check',
      helperText:
        'National Sex Offender Public Website (NSOPW) clearance report. Argus-Search 50-State Criminal background check PDF is also accepted for this slot.',
      slot: nationalPsorSlot,
    },
  ];

  const completedMandatoryCount = mandatoryRegistryRows.filter(
    (rowItem) => rowItem.slot.checked && rowItem.slot.pdfDocument !== null,
  ).length;

  const providerDisplayName =
    [firstName.trim(), lastName.trim()].filter(Boolean).join(' ') ||
    'Draft Practitioner';

  function updateSlotChecked(fieldPath: PsvSlotFieldPath, checked: boolean) {
    setValue(`${fieldPath}.checked`, checked, { shouldDirty: true });
    if (!checked) {
      setValue(`${fieldPath}.pdfDocument`, null, { shouldDirty: true });
      if (fieldPath === 'laraLicenseVerified') {
        setValue('psvLaraLicenseType', '', { shouldDirty: true });
      }
    }
  }

  function updateSlotPdf(
    fieldPath: PsvSlotFieldPath,
    nextFile: AttachedPdfFile | null,
  ) {
    setValue(`${fieldPath}.pdfDocument`, nextFile, { shouldDirty: true });
    if (nextFile) {
      setValue(`${fieldPath}.checked`, true, { shouldDirty: true });
    }
  }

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
              Edit-Locked in MDHHS Salesforce
            </p>
            <p className="font-body text-body-sm text-on-error-subtle">
              {editLockBannerMessage}
            </p>
          </div>
        </div>
      ) : null}

      {!isBannerDismissed && (
        <div className="rounded-lg bg-warning-subtle border border-border-subtle border-l-3 border-l-warning p-md flex items-center justify-between gap-md">
          <div className="flex items-center gap-sm">
            <LockKeyhole
              className="size-5 text-warning shrink-0"
              aria-hidden="true"
            />
            <p className="font-body text-body-sm text-on-warning-subtle">
              <strong>MDHHS Edit-Lock Rule:</strong> If Salesforce status is
              ‘Pending Provider Edits’ or ‘Edits Pending Approval’, PSV
              submission is automatically locked until edits are approved.
            </p>
          </div>
          <button
            type="button"
            onClick={() => setIsBannerDismissed(true)}
            aria-label="Dismiss edit-lock note"
            className="size-7 rounded-sm text-on-warning-subtle hover:bg-surface/60 flex items-center justify-center shrink-0"
          >
            <X className="size-4.5" aria-hidden="true" />
          </button>
        </div>
      )}

      {/* Card 1: PSV Details & Salesforce Computed Telemetry */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle flex flex-wrap items-center justify-between gap-md">
          <div>
            <h2 className="font-headline text-headline-lg text-on-surface">
              PSV Details &amp; Salesforce Computed Telemetry
            </h2>
            <p className="font-body text-body-sm text-on-surface-muted">
              Read-only Salesforce formula fields and CVO verifier metadata.
            </p>
          </div>
          <StatusBadge variant={BADGE_VARIANT.PSV} label="SF Formula Synced" />
        </header>

        {/* Disabled Formula Telemetry Strip */}
        <div className="rounded-md bg-surface-subtle border border-border-subtle p-4 grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-6 gap-3.5">
          <FormInput
            label="PSV ID"
            value={psvId}
            isFormulaReadOnly
            isMonospace
            readOnly
          />

          <FormInput
            label="PSV Type"
            value={psvType}
            isFormulaReadOnly
            readOnly
          />

          <FormDatePicker
            label="Expiration Date (2 yrs)"
            value={psvExpirationDate}
            isFormulaReadOnly
            disabled
          />

          <div className="flex flex-col gap-xs">
            <span className="inline-flex items-center gap-xs font-label text-label-lg text-on-surface">
              <Lock
                className="size-3.5 text-on-surface-muted"
                aria-hidden="true"
              />
              <span>180 Days Passed</span>
            </span>
            <div className="h-9.5 px-sm rounded-md border border-border-subtle bg-surface-subtle flex items-center cursor-not-allowed">
              <StatusBadge
                variant={
                  psv180DaysPassed ? BADGE_VARIANT.ERROR : BADGE_VARIANT.VERIFIED
                }
                label={
                  psv180DaysPassed ? 'Yes • Expired' : 'No • Within Window'
                }
              />
            </div>
          </div>

          <FormDatePicker
            label="Subscription Deadline"
            value={psvSubscriptionDeadline}
            isFormulaReadOnly
            disabled
          />

          <div
            className="flex flex-col gap-xs"
            title="The number of days left until this Primary Source Verification can no longer accept new subscriptions"
          >
            <FormInput
              label="Days Left"
              value={`${psvDaysUntilDeadline} days`}
              isFormulaReadOnly
              isTabular
              readOnly
              rightAdornment={
                <Info
                  className="size-4 text-primary"
                  aria-label="Days remaining in 180-day PSV subscription window"
                />
              }
            />
          </div>
        </div>

        {/* Editable PSV Metadata */}
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-3.5">
          <FormSelect
            label="PSV Status"
            required
            options={psvStatusOptions}
            errorMessage={errors.psvStatusField?.message}
            {...register('psvStatusField')}
          />

          <FormInput
            label="Credentialing Profile ID"
            isMonospace
            placeholder="a20BZ..."
            errorMessage={errors.salesforceProfileId?.message}
            {...register('salesforceProfileId')}
          />

          <FormDatePicker
            label="Creation Date"
            required
            placeholder="MM/DD/YYYY"
            errorMessage={errors.psvCreationDate?.message}
            {...register('psvCreationDate')}
          />

          <FormDatePicker
            label="Completion Date"
            placeholder="MM/DD/YYYY"
            errorMessage={errors.psvCompletionDate?.message}
            {...register('psvCompletionDate')}
          />

          <FormInput
            label="Provider Name"
            value={providerDisplayName}
            isFormulaReadOnly
            readOnly
          />

          <FormInput
            label="Primary Source Verifier"
            required
            placeholder="Enter verifier name and role"
            errorMessage={errors.primarySourceVerifier?.message}
            {...register('primarySourceVerifier')}
          />

          <FormInput
            label="Owner"
            placeholder="Assigned CVO Owner"
            errorMessage={errors.psvOwner?.message}
            {...register('psvOwner')}
          />

          <FormSelect
            label="Verifier’s Accrediting Organization"
            required
            options={verifierOrgOptions}
            placeholder="Select organization..."
            errorMessage={errors.verifierAccreditingOrg?.message}
            {...register('verifierAccreditingOrg', {
              onChange: (event) => {
                const nextOrg = (event.target as HTMLSelectElement).value;
                if (nextOrg !== 'Other') {
                  setValue('otherAccreditingOrgDetails', '', {
                    shouldDirty: true,
                  });
                }
              },
            })}
          />

          <ConditionalPanel
            isVisible={verifierAccreditingOrg === 'Other'}
            tone={CONDITIONAL_PANEL_TONE.INFO}
            className="md:col-span-2"
          >
            <div className="flex flex-col gap-xs">
              <label
                htmlFor="other-accrediting-org-textarea"
                className="font-label text-label-lg text-on-surface"
              >
                Other Accrediting Organization{' '}
                <span className="text-error">*</span>
              </label>
              <textarea
                id="other-accrediting-org-textarea"
                rows={2}
                placeholder="Specify the accrediting or CVO audit organization..."
                className="p-md rounded-md border border-border bg-surface-input text-body-md text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                {...register('otherAccreditingOrgDetails')}
              />
              {errors.otherAccreditingOrgDetails?.message && (
                <p role="alert" className="font-body text-body-sm text-error">
                  {errors.otherAccreditingOrgDetails.message}
                </p>
              )}
            </div>
          </ConditionalPanel>
        </div>
      </section>

      {/* Card 2: Criminal Background & Medicare Checks (1-of-2 OR-Rule) */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle flex flex-wrap items-center justify-between gap-md">
          <div>
            <h2 className="font-headline text-headline-lg text-on-surface">
              Criminal Background &amp; Medicare Checks
            </h2>
            <p className="font-body text-body-sm text-on-surface-muted">
              At least one criminal background check must be verified with an
              attached PDF report.
            </p>
          </div>
          <StatusBadge
            variant={
              isBackgroundRuleSatisfied
                ? BADGE_VARIANT.VERIFIED
                : BADGE_VARIANT.DRAFT
            }
            label={
              isBackgroundRuleSatisfied
                ? '1 of 2 Background Checks Required • Satisfied ✓'
                : '1 of 2 Background Checks Required • Pending'
            }
          />
        </header>

        <div className="flex flex-col gap-3">
          {/* ICHAT Background Check */}
          <ExpandableVerificationUploadCard
            id="psv-ichat-background-check"
            label="ICHAT Background Check"
            helperText="Michigan State Police Internet Criminal History Access Tool clearance report. Argus-Search 50-State Criminal background check PDF is also accepted for this slot."
            checked={ichatSlot.checked}
            onCheckedChange={(checked) =>
              updateSlotChecked('ichatBackgroundCheck', checked)
            }
            attachedFile={ichatSlot.pdfDocument}
            onFileSelect={(nextFile) =>
              updateSlotPdf('ichatBackgroundCheck', nextFile)
            }
            onFileRemove={() => updateSlotPdf('ichatBackgroundCheck', null)}
            pdfLabel="ICHAT Background Check PDF"
            customBadgeLabel="1-of-2 Required"
            errorMessage={errors.ichatBackgroundCheck?.pdfDocument?.message}
          />

          {/* Workforce Background Check */}
          <ExpandableVerificationUploadCard
            id="psv-workforce-background-check"
            label="Workforce Background Check"
            helperText="MDHHS Michigan Workforce Background Check registry clearance report."
            checked={workforceSlot.checked}
            onCheckedChange={(checked) =>
              updateSlotChecked('workforceBackgroundCheck', checked)
            }
            attachedFile={workforceSlot.pdfDocument}
            onFileSelect={(nextFile) =>
              updateSlotPdf('workforceBackgroundCheck', nextFile)
            }
            onFileRemove={() =>
              updateSlotPdf('workforceBackgroundCheck', null)
            }
            pdfLabel="Workforce Background Check PDF"
            customBadgeLabel="1-of-2 Required"
            errorMessage={
              errors.workforceBackgroundCheck?.pdfDocument?.message ??
              errors.workforceBackgroundCheck?.checked?.message
            }
          />

          {/* Optional Medicare Check Row */}
          <div className="pt-3 border-t border-border-subtle flex flex-col gap-2.5">
            <span className="font-label text-label-md text-on-surface-muted uppercase tracking-wide">
              Optional Medicare Verification
            </span>
            <div className="grid grid-cols-1 md:grid-cols-2 gap-3 items-start">
              <ExpandableVerificationUploadCard
                id="psv-medicare-base-enrollment"
                label="Medicare Base Enrollment"
                helperText="Optional PECOS / Medicare base enrollment verification."
                checked={Boolean(medicareBaseEnrollment)}
                onCheckedChange={(checked) => {
                  setValue('medicareBaseEnrollment', checked, {
                    shouldDirty: true,
                  });
                  if (!checked) {
                    setValue('medicareBaseEnrollmentPdf', null, {
                      shouldDirty: true,
                    });
                  }
                }}
                attachedFile={medicareBaseEnrollmentPdf ?? null}
                onFileSelect={(nextFile) => {
                  setValue('medicareBaseEnrollment', true, {
                    shouldDirty: true,
                  });
                  setValue('medicareBaseEnrollmentPdf', nextFile, {
                    shouldDirty: true,
                  });
                }}
                onFileRemove={() =>
                  setValue('medicareBaseEnrollmentPdf', null, {
                    shouldDirty: true,
                  })
                }
                pdfLabel="Medicare Base Enrollment PDF"
                requirementTag="Optional"
              />

              <ExpandableVerificationUploadCard
                id="psv-medicare-opt-out"
                label="Medicare Opt Out"
                helperText="Upload Medicare opt-out affidavit or CMS lookup confirmation if applicable."
                checked={medicareOptOutSlot.checked}
                onCheckedChange={(checked) =>
                  updateSlotChecked('medicareOptOut', checked)
                }
                attachedFile={medicareOptOutSlot.pdfDocument}
                onFileSelect={(nextFile) =>
                  updateSlotPdf('medicareOptOut', nextFile)
                }
                onFileRemove={() => updateSlotPdf('medicareOptOut', null)}
                pdfLabel="Medicare Opt Out PDF"
                requirementTag="Optional"
              />
            </div>
          </div>
        </div>
      </section>

      {/* Card 3: Education & LARA Licensure Primary Verification (1-of-6 OR-Rule) */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle flex flex-wrap items-center justify-between gap-md">
          <div>
            <h2 className="font-headline text-headline-lg text-on-surface">
              Education &amp; LARA Licensure Primary Verification
            </h2>
            <p className="font-body text-body-sm text-on-surface-muted">
              Verify primary source credentials using at least one of the six
              MDHHS verification pathways.
            </p>
          </div>
          <StatusBadge
            variant={
              isEduLaraRuleSatisfied
                ? BADGE_VARIANT.VERIFIED
                : BADGE_VARIANT.DRAFT
            }
            label={
              isEduLaraRuleSatisfied
                ? 'At least 1 of 6 Required • Satisfied ✓'
                : 'At least 1 of 6 Required • Pending'
            }
          />
        </header>

        <div className="flex flex-col gap-3">
          {/* Pathway 1: LARA License Uploaded (Reveals LARA License Type + PDF) */}
          <ExpandableVerificationUploadCard
            id="psv-lara-license-verified"
            label="LARA License Verified / Uploaded"
            helperText="Primary source Michigan LARA licensure lookup confirmation."
            checked={laraSlot.checked}
            onCheckedChange={(checked) =>
              updateSlotChecked('laraLicenseVerified', checked)
            }
            attachedFile={laraSlot.pdfDocument}
            onFileSelect={(nextFile) =>
              updateSlotPdf('laraLicenseVerified', nextFile)
            }
            onFileRemove={() => updateSlotPdf('laraLicenseVerified', null)}
            pdfLabel="LARA License PDF *"
            customBadgeLabel="1-of-6 Required"
            errorMessage={
              errors.laraLicenseVerified?.pdfDocument?.message ??
              errors.laraLicenseVerified?.checked?.message
            }
          >
            <FormSelect
              label="LARA License Type"
              required
              options={laraLicenseTypeOptions}
              placeholder="Select LARA License..."
              errorMessage={errors.psvLaraLicenseType?.message}
              {...register('psvLaraLicenseType')}
            />
          </ExpandableVerificationUploadCard>

          {/* Pathways 2-6 */}
          <div className="grid grid-cols-1 md:grid-cols-2 gap-3 items-start">
            {(
              [
                {
                  fieldPath: 'officialTranscriptVerified',
                  label: 'Official Transcript from Accredited School',
                  slot: transcriptSlot,
                },
                {
                  fieldPath: 'degreeVerification',
                  label: 'Degree Verification',
                  helper: 'National Student Clearinghouse Degree Verification',
                  slot: degreeSlot,
                },
                {
                  fieldPath: 'ecfmgVerification',
                  label: 'ECFMG Verification',
                  helper: 'Foreign medical school graduates',
                  slot: ecfmgSlot,
                },
                {
                  fieldPath: 'amaVerification',
                  label: 'AMA Verification',
                  slot: amaSlot,
                },
                {
                  fieldPath: 'aoaVerification',
                  label: 'AOA Verification',
                  slot: aoaSlot,
                },
              ] as const
            ).map((pathwayItem) => (
              <ExpandableVerificationUploadCard
                key={pathwayItem.fieldPath}
                id={`psv-${pathwayItem.fieldPath}`}
                label={pathwayItem.label}
                helperText={'helper' in pathwayItem ? pathwayItem.helper : undefined}
                checked={pathwayItem.slot.checked}
                onCheckedChange={(checked) =>
                  updateSlotChecked(pathwayItem.fieldPath, checked)
                }
                attachedFile={pathwayItem.slot.pdfDocument}
                onFileSelect={(nextFile) =>
                  updateSlotPdf(pathwayItem.fieldPath, nextFile)
                }
                onFileRemove={() =>
                  updateSlotPdf(pathwayItem.fieldPath, null)
                }
                childItemKey={`psv-${pathwayItem.fieldPath}`}
                documentSlotName={pathwayItem.label}
                pdfLabel={`${pathwayItem.label} PDF`}
                customBadgeLabel="1-of-6 Required"
              />
            ))}
          </div>

          {/* Optional MCBAP */}
          <div className="pt-3 border-t border-border-subtle">
            <ExpandableVerificationUploadCard
              id="psv-mcbap-verification"
              label="MCBAP Verification (if applicable)"
              helperText="Michigan Certification Board for Addiction Professionals primary source lookup."
              checked={mcbapSlot.checked}
              onCheckedChange={(checked) =>
                updateSlotChecked('mcbapVerification', checked)
              }
              attachedFile={mcbapSlot.pdfDocument}
              onFileSelect={(nextFile) =>
                updateSlotPdf('mcbapVerification', nextFile)
              }
              onFileRemove={() => updateSlotPdf('mcbapVerification', null)}
              pdfLabel="MCBAP Verification PDF"
              requirementTag="Optional"
            />
          </div>
        </div>
      </section>

      {/* Card 4: Mandatory Compliance & Registry Checks (5/5 Mandatory) */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle flex flex-wrap items-center justify-between gap-md">
          <div>
            <h2 className="font-headline text-headline-lg text-on-surface">
              Mandatory Compliance &amp; Registry Checks
            </h2>
            <p className="font-body text-body-sm text-on-surface-muted">
              All five federal and state sanction/registry checks with PDF proof
              are required to mark PSV Complete.
            </p>
          </div>
          <StatusBadge
            variant={
              completedMandatoryCount === 5
                ? BADGE_VARIANT.VERIFIED
                : BADGE_VARIANT.DRAFT
            }
            label={`${completedMandatoryCount} / 5 Mandatory Completed`}
            isTabular
          />
        </header>

        <div className="flex flex-col gap-3">
          {mandatoryRegistryRows.map((rowItem) => {
            const slotErr = errors[rowItem.fieldPath];
            return (
              <ExpandableVerificationUploadCard
                key={rowItem.fieldPath}
                id={`psv-${rowItem.fieldPath}`}
                label={`${rowItem.label} *`}
                helperText={rowItem.helperText}
                checked={rowItem.slot.checked}
                onCheckedChange={(checked) =>
                  updateSlotChecked(rowItem.fieldPath, checked)
                }
                attachedFile={rowItem.slot.pdfDocument}
                onFileSelect={(nextFile) =>
                  updateSlotPdf(rowItem.fieldPath, nextFile)
                }
                onFileRemove={() => updateSlotPdf(rowItem.fieldPath, null)}
                childItemKey={`psv-${rowItem.fieldPath}`}
                pdfLabel={`${rowItem.label} Proof PDF`}
                requirementTag="Required"
                errorMessage={
                  slotErr?.checked?.message ?? slotErr?.pdfDocument?.message
                }
              />
            );
          })}
        </div>
      </section>
    </div>
  );
}
