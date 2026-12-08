import { useRef, useState, type ChangeEvent } from 'react';
import { useFormContext, useWatch } from 'react-hook-form';
import {
  FileText,
  Info,
  Lock,
  LockKeyhole,
  RefreshCw,
  Upload,
  X,
} from 'lucide-react';
import {
  ConditionalPanel,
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
import {
  PSV_STATUS_DROPDOWN,
  type PractitionerWizardFormValues,
  type PsvCheckSlotValues,
} from './practitionerSchema';

const PSV_STATUS_OPTIONS: readonly SelectOption[] = [
  { value: PSV_STATUS_DROPDOWN.IN_PROGRESS, label: 'In-Progress' },
  { value: PSV_STATUS_DROPDOWN.COMPLETE, label: 'Complete' },
  {
    value: PSV_STATUS_DROPDOWN.EXPIRED_LICENSURE,
    label: 'Expired Licensure/Certification',
  },
  { value: PSV_STATUS_DROPDOWN.EXPIRED, label: 'Expired' },
];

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

interface InlinePsvPdfButtonProps {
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
}: InlinePsvPdfButtonProps) {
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
        <div className="flex flex-wrap items-center gap-xs">
          <span className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-sm">
            <FileText className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
            <span className="max-w-[200px] truncate">
              {attachedFile.fileName}
            </span>
          </span>
          <button
            type="button"
            onClick={() => fileInputRef.current?.click()}
            className="h-[28px] px-sm rounded-sm border border-border bg-surface hover:bg-surface-subtle font-label text-label-sm text-on-surface inline-flex items-center gap-1"
          >
            <RefreshCw className="h-3 w-3" aria-hidden="true" />
            <span>Replace</span>
          </button>
          {onRemove && (
            <button
              type="button"
              onClick={onRemove}
              aria-label={`Remove ${label} PDF`}
              className="w-[28px] h-[28px] rounded-sm text-on-surface-muted hover:text-error hover:bg-error-subtle flex items-center justify-center"
            >
              <X className="h-3.5 w-3.5" aria-hidden="true" />
            </button>
          )}
        </div>
      ) : (
        <button
          type="button"
          onClick={() => fileInputRef.current?.click()}
          className="h-[32px] px-sm rounded-md border border-border bg-surface hover:border-primary hover:bg-surface-subtle text-on-surface font-label text-label-md inline-flex items-center gap-xs transition-colors"
        >
          <Upload className="h-3.5 w-3.5 text-primary" aria-hidden="true" />
          <span>Upload PDF</span>
        </button>
      )}

      {uploadError && (
        <span className="font-body text-body-sm text-error">{uploadError}</span>
      )}
    </div>
  );
}

export function Step5PractitionerPsv() {
  const {
    register,
    control,
    setValue,
    formState: { errors },
  } = useFormContext<PractitionerWizardFormValues>();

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
      slot: miPsorSlot,
    },
    {
      fieldPath: 'nationalPsorCheck',
      label: 'National Sex Offender Registry Check',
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
    <div className="flex flex-col gap-lg">
      {!isBannerDismissed && (
        <div className="rounded-lg bg-warning-subtle border border-border-subtle border-l-[3px] border-l-warning p-md flex items-center justify-between gap-md">
          <div className="flex items-center gap-sm">
            <LockKeyhole
              className="h-5 w-5 text-warning shrink-0"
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
            className="w-[28px] h-[28px] rounded-sm text-on-warning-subtle hover:bg-surface/60 flex items-center justify-center shrink-0"
          >
            <X className="h-[18px] w-[18px]" aria-hidden="true" />
          </button>
        </div>
      )}

      {/* Card 1: PSV Details & Salesforce Computed Telemetry */}
      <section className="bg-surface border border-border-subtle rounded-lg p-lg flex flex-col gap-lg">
        <header className="pb-md border-b border-border-subtle flex flex-wrap items-center justify-between gap-md">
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
        <div className="rounded-md bg-surface-subtle border border-border-subtle p-md grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 gap-md">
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

          <FormInput
            label="Expiration Date (2 yrs)"
            type="date"
            value={psvExpirationDate}
            isFormulaReadOnly
            isTabular
            readOnly
          />

          <div className="flex flex-col gap-xs">
            <span className="inline-flex items-center gap-xs font-label text-label-lg text-on-surface">
              <Lock
                className="h-3.5 w-3.5 text-on-surface-muted"
                aria-hidden="true"
              />
              <span>180 Days Passed</span>
            </span>
            <div className="h-[40px] px-sm rounded-md border border-border-subtle bg-surface-subtle flex items-center cursor-not-allowed">
              <StatusBadge
                variant={
                  psv180DaysPassed ? BADGE_VARIANT.ERROR : BADGE_VARIANT.VERIFIED
                }
                label={
                  psv180DaysPassed ? 'Yes • Expired Window' : 'No • Within Window'
                }
              />
            </div>
          </div>

          <FormInput
            label="Subscription Deadline"
            type="date"
            value={psvSubscriptionDeadline}
            isFormulaReadOnly
            isTabular
            readOnly
          />

          <div
            className="flex flex-col gap-xs"
            title="The number of days left until this Primary Source Verification can no longer accept new subscriptions"
          >
            <FormInput
              label="Days Until Subscription Deadline"
              value={`${psvDaysUntilDeadline} days left`}
              isFormulaReadOnly
              isTabular
              readOnly
              rightAdornment={
                <Info
                  className="h-4 w-4 text-primary"
                  aria-label="Days remaining in 180-day PSV subscription window"
                />
              }
            />
          </div>
        </div>

        {/* Editable PSV Metadata */}
        <div className="grid grid-cols-1 md:grid-cols-2 gap-md">
          <FormSelect
            label="PSV Status"
            required
            options={PSV_STATUS_OPTIONS}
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

          <FormInput
            label="Creation Date"
            type="date"
            required
            isTabular
            errorMessage={errors.psvCreationDate?.message}
            {...register('psvCreationDate')}
          />

          <FormInput
            label="Completion Date"
            type="date"
            isTabular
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
            placeholder="e.g., Sarah Jenkins, CVO Coordinator"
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
            options={VERIFIER_ACCREDITING_ORG_OPTIONS}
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
                className="p-md rounded-md border border-border bg-surface text-body-md text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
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
      <section className="bg-surface border border-border-subtle rounded-lg p-lg flex flex-col gap-md">
        <header className="pb-md border-b border-border-subtle flex flex-wrap items-center justify-between gap-md">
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

        <div className="flex flex-col gap-md">
          {/* Ichat Background Check */}
          <div className="rounded-md border border-border-subtle bg-neutral p-md flex flex-col gap-sm">
            <div className="flex flex-wrap items-center justify-between gap-sm">
              <label className="flex items-center gap-sm cursor-pointer select-none">
                <input
                  type="checkbox"
                  checked={ichatSlot.checked}
                  onChange={(event) =>
                    updateSlotChecked(
                      'ichatBackgroundCheck',
                      event.target.checked,
                    )
                  }
                  className="w-4 h-4 rounded-sm border-border text-primary focus:ring-primary"
                />
                <span className="font-label text-label-lg text-on-surface">
                  Ichat Background Check
                </span>
              </label>

              {ichatSlot.checked && (
                <InlinePsvPdfControl
                  label="Ichat Background Check"
                  attachedFile={ichatSlot.pdfDocument}
                  onSelect={(nextFile) =>
                    updateSlotPdf('ichatBackgroundCheck', nextFile)
                  }
                  onRemove={() => updateSlotPdf('ichatBackgroundCheck', null)}
                />
              )}
            </div>
          </div>

          {/* Workforce Background Check */}
          <div className="rounded-md border border-border-subtle bg-neutral p-md flex flex-col gap-sm">
            <div className="flex flex-wrap items-center justify-between gap-sm">
              <label className="flex items-center gap-sm cursor-pointer select-none">
                <input
                  type="checkbox"
                  checked={workforceSlot.checked}
                  onChange={(event) =>
                    updateSlotChecked(
                      'workforceBackgroundCheck',
                      event.target.checked,
                    )
                  }
                  className="w-4 h-4 rounded-sm border-border text-primary focus:ring-primary"
                />
                <span className="font-label text-label-lg text-on-surface">
                  Workforce Background Check
                </span>
              </label>

              {workforceSlot.checked && (
                <InlinePsvPdfControl
                  label="Workforce Background Check"
                  attachedFile={workforceSlot.pdfDocument}
                  onSelect={(nextFile) =>
                    updateSlotPdf('workforceBackgroundCheck', nextFile)
                  }
                  onRemove={() =>
                    updateSlotPdf('workforceBackgroundCheck', null)
                  }
                />
              )}
            </div>
          </div>

          {errors.workforceBackgroundCheck?.checked?.message && (
            <p role="alert" className="font-body text-body-sm text-error">
              {errors.workforceBackgroundCheck.checked.message}
            </p>
          )}

          {/* Optional Medicare Check Row */}
          <div className="pt-sm border-t border-border-subtle flex flex-col gap-sm">
            <span className="font-label text-label-md text-on-surface-muted">
              OPTIONAL MEDICARE VERIFICATION
            </span>
            <div className="grid grid-cols-1 md:grid-cols-2 gap-md">
              <label className="flex items-center gap-sm p-sm rounded-md border border-border-subtle bg-surface cursor-pointer">
                <input
                  type="checkbox"
                  className="w-4 h-4 rounded-sm border-border text-primary focus:ring-primary"
                  {...register('medicareBaseEnrollment')}
                />
                <span className="font-label text-label-lg text-on-surface">
                  Medicare Base Enrollment
                </span>
              </label>

              <div className="flex flex-col gap-xs p-sm rounded-md border border-border-subtle bg-surface">
                <div className="flex flex-wrap items-center justify-between gap-sm">
                  <label className="flex items-center gap-sm cursor-pointer">
                    <input
                      type="checkbox"
                      checked={medicareOptOutSlot.checked}
                      onChange={(event) =>
                        updateSlotChecked(
                          'medicareOptOut',
                          event.target.checked,
                        )
                      }
                      className="w-4 h-4 rounded-sm border-border text-primary focus:ring-primary"
                    />
                    <span className="font-label text-label-lg text-on-surface">
                      Medicare Opt Out
                    </span>
                  </label>

                  {medicareOptOutSlot.checked && (
                    <InlinePsvPdfControl
                      label="Medicare Opt Out"
                      attachedFile={medicareOptOutSlot.pdfDocument}
                      onSelect={(nextFile) =>
                        updateSlotPdf('medicareOptOut', nextFile)
                      }
                      onRemove={() => updateSlotPdf('medicareOptOut', null)}
                    />
                  )}
                </div>
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* Card 3: Education & LARA Licensure Primary Verification (1-of-6 OR-Rule) */}
      <section className="bg-surface border border-border-subtle rounded-lg p-lg flex flex-col gap-md">
        <header className="pb-md border-b border-border-subtle flex flex-wrap items-center justify-between gap-md">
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

        <div className="flex flex-col gap-sm">
          {/* Pathway 1: LARA License Uploaded (Reveals LARA License Type + PDF) */}
          <div className="rounded-md border border-border-subtle bg-neutral p-md flex flex-col gap-md">
            <label className="flex items-center gap-sm cursor-pointer select-none">
              <input
                type="checkbox"
                checked={laraSlot.checked}
                onChange={(event) =>
                  updateSlotChecked('laraLicenseVerified', event.target.checked)
                }
                className="w-4 h-4 rounded-sm border-border text-primary focus:ring-primary"
              />
              <span className="font-label text-label-lg text-on-surface">
                LARA License Verified / Uploaded
              </span>
            </label>

            <ConditionalPanel
              isVisible={laraSlot.checked}
              tone={CONDITIONAL_PANEL_TONE.INFO}
              className="bg-surface border-l-tertiary"
            >
              <div className="grid grid-cols-1 md:grid-cols-2 gap-md items-end">
                <FormSelect
                  label="LARA License Type"
                  required
                  options={LARA_LICENSE_TYPE_OPTIONS}
                  placeholder="Select LARA License..."
                  errorMessage={errors.psvLaraLicenseType?.message}
                  {...register('psvLaraLicenseType')}
                />

                <div className="flex flex-col gap-xs">
                  <span className="font-label text-label-lg text-on-surface">
                    LARA License PDF <span className="text-error">*</span>
                  </span>
                  <div className="min-h-[40px] rounded-md border border-dashed border-border bg-neutral px-sm py-xs flex items-center justify-between gap-sm">
                    <span className="font-body text-body-sm text-on-surface-muted">
                      Primary Source LARA PDF
                    </span>
                    <InlinePsvPdfControl
                      label="LARA License"
                      attachedFile={laraSlot.pdfDocument}
                      onSelect={(nextFile) =>
                        updateSlotPdf('laraLicenseVerified', nextFile)
                      }
                      onRemove={() => updateSlotPdf('laraLicenseVerified', null)}
                    />
                  </div>
                  {errors.laraLicenseVerified?.pdfDocument?.message && (
                    <p role="alert" className="font-body text-body-sm text-error">
                      {errors.laraLicenseVerified.pdfDocument.message}
                    </p>
                  )}
                </div>
              </div>
            </ConditionalPanel>
          </div>

          {/* Pathways 2-6 */}
          <div className="grid grid-cols-1 md:grid-cols-2 gap-sm">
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
              <div
                key={pathwayItem.fieldPath}
                className="rounded-md border border-border-subtle bg-neutral p-sm flex flex-col gap-xs"
              >
                <div className="flex items-start justify-between gap-sm">
                  <label className="flex items-start gap-sm cursor-pointer">
                    <input
                      type="checkbox"
                      checked={pathwayItem.slot.checked}
                      onChange={(event) =>
                        updateSlotChecked(
                          pathwayItem.fieldPath,
                          event.target.checked,
                        )
                      }
                      className="w-4 h-4 mt-1 rounded-sm border-border text-primary focus:ring-primary"
                    />
                    <div className="flex flex-col">
                      <span className="font-label text-label-lg text-on-surface">
                        {pathwayItem.label}
                      </span>
                      {'helper' in pathwayItem && pathwayItem.helper && (
                        <span className="font-body text-body-sm text-on-surface-muted">
                          {pathwayItem.helper}
                        </span>
                      )}
                    </div>
                  </label>
                </div>

                {pathwayItem.slot.checked && (
                  <div className="pt-xs border-t border-border-subtle flex items-center justify-between gap-sm">
                    <span className="font-body text-body-sm text-on-surface-muted">
                      Verification PDF
                    </span>
                    <InlinePsvPdfControl
                      label={pathwayItem.label}
                      attachedFile={pathwayItem.slot.pdfDocument}
                      onSelect={(nextFile) =>
                        updateSlotPdf(pathwayItem.fieldPath, nextFile)
                      }
                      onRemove={() => updateSlotPdf(pathwayItem.fieldPath, null)}
                    />
                  </div>
                )}
              </div>
            ))}
          </div>

          {errors.laraLicenseVerified?.checked?.message && (
            <p role="alert" className="font-body text-body-sm text-error">
              {errors.laraLicenseVerified.checked.message}
            </p>
          )}

          {/* Optional MCBAP */}
          <div className="pt-sm border-t border-border-subtle">
            <div className="rounded-md border border-border-subtle bg-surface p-sm flex flex-wrap items-center justify-between gap-sm">
              <label className="flex items-center gap-sm cursor-pointer">
                <input
                  type="checkbox"
                  checked={mcbapSlot.checked}
                  onChange={(event) =>
                    updateSlotChecked('mcbapVerification', event.target.checked)
                  }
                  className="w-4 h-4 rounded-sm border-border text-primary focus:ring-primary"
                />
                <span className="font-label text-label-lg text-on-surface">
                  MCBAP Verification (if applicable)
                </span>
              </label>

              {mcbapSlot.checked && (
                <InlinePsvPdfControl
                  label="MCBAP Verification"
                  attachedFile={mcbapSlot.pdfDocument}
                  onSelect={(nextFile) =>
                    updateSlotPdf('mcbapVerification', nextFile)
                  }
                  onRemove={() => updateSlotPdf('mcbapVerification', null)}
                />
              )}
            </div>
          </div>
        </div>
      </section>

      {/* Card 4: Mandatory Compliance & Registry Checks (5/5 Mandatory) */}
      <section className="bg-surface border border-border-subtle rounded-lg p-lg flex flex-col gap-md">
        <header className="pb-md border-b border-border-subtle flex flex-wrap items-center justify-between gap-md">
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

        <div className="flex flex-col gap-sm">
          {mandatoryRegistryRows.map((rowItem) => (
            <div
              key={rowItem.fieldPath}
              className="rounded-md border border-border-subtle bg-neutral p-sm flex flex-wrap items-center justify-between gap-sm"
            >
              <label className="flex items-center gap-sm cursor-pointer">
                <input
                  type="checkbox"
                  checked={rowItem.slot.checked}
                  onChange={(event) =>
                    updateSlotChecked(rowItem.fieldPath, event.target.checked)
                  }
                  className="w-4 h-4 rounded-sm border-border text-primary focus:ring-primary"
                />
                <span className="font-label text-label-lg text-on-surface">
                  {rowItem.label} <span className="text-error">*</span>
                </span>
              </label>

              <InlinePsvPdfControl
                label={rowItem.label}
                attachedFile={rowItem.slot.pdfDocument}
                onSelect={(nextFile) => updateSlotPdf(rowItem.fieldPath, nextFile)}
                onRemove={() => updateSlotPdf(rowItem.fieldPath, null)}
              />
            </div>
          ))}
        </div>
      </section>
    </div>
  );
}
