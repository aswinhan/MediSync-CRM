import { useFormContext, useWatch } from 'react-hook-form';
import { AlertTriangle, CheckCircle2, FileSignature, Scale } from 'lucide-react';
import {
  ConditionalPanel,
  CustomCheckbox,
  FormDatePicker,
  FormInput,
  StatusBadge,
} from '../../../components/ui';
import { PICKLIST_CATEGORIES } from '../../../constants/credentialingConstants';
import { useMasterData } from '../../../hooks/useMasterData';
import {
  BADGE_VARIANT,
  CONDITIONAL_PANEL_TONE,
} from '../../../types/constants';
import { YES_NO_CHOICE } from '../../practitioners/wizard/practitionerSchema';
import {
  THREE_OPTION_CHOICE,
  type OrganizationWizardFormValues,
} from './organizationSchema';

interface ThreeOptionDisclosureSpec {
  id: string;
  questionNumber: number;
  answerField:
    | 'liabilityClaims5Yr'
    | 'accreditationRevokedLimited'
    | 'accreditationActionPending';
  explanationField:
    | 'liabilityClaims5YrExplanation'
    | 'accreditationRevokedLimitedExplanation'
    | 'accreditationActionPendingExplanation';
  prompt: string;
  helperNote: string;
}

interface BinaryDisclosureSpec {
  id: string;
  questionNumber: number;
  answerField:
    | 'licenseActionPending'
    | 'medicaidSanctions'
    | 'medicareSanctions'
    | 'liabilityInsuranceDeniedCancelled'
    | 'sudLawsuit50kPlus'
    | 'malpracticeClaimsHistory';
  explanationField:
    | 'licenseActionPendingExplanation'
    | 'medicaidSanctionsExplanation'
    | 'medicareSanctionsExplanation'
    | 'liabilityInsuranceDeniedCancelledExplanation'
    | 'sudLawsuit50kPlusExplanation'
    | 'malpracticeClaimsHistoryExplanation';
  prompt: string;
}

const THREE_OPTION_DISCLOSURES: readonly ThreeOptionDisclosureSpec[] = [
  {
    id: 'q1-liability-5yr',
    questionNumber: 1,
    answerField: 'liabilityClaims5Yr',
    explanationField: 'liabilityClaims5YrExplanation',
    prompt:
      'Have there been any professional liability claims or settlements paid on behalf of the organization in the past 5 years?',
    helperNote:
      'Selecting Yes or N/A requires an explanation (e.g., claim summary or why claims history does not apply).',
  },
  {
    id: 'q2-accreditation-revoked',
    questionNumber: 2,
    answerField: 'accreditationRevokedLimited',
    explanationField: 'accreditationRevokedLimitedExplanation',
    prompt:
      'Has the organization’s accreditation ever been revoked, suspended, denied, or placed on provisional or limited status?',
    helperNote:
      'Selecting Yes or N/A requires context (or confirmation if the organization is non-accredited).',
  },
  {
    id: 'q3-accreditation-pending',
    questionNumber: 3,
    answerField: 'accreditationActionPending',
    explanationField: 'accreditationActionPendingExplanation',
    prompt:
      'Is any adverse accreditation action, conditional status, or corrective citation currently pending?',
    helperNote:
      'Selecting Yes or N/A requires an explanation for Region 4 review.',
  },
];

const BINARY_DISCLOSURES: readonly BinaryDisclosureSpec[] = [
  {
    id: 'q4-license-action-pending',
    questionNumber: 4,
    answerField: 'licenseActionPending',
    explanationField: 'licenseActionPendingExplanation',
    prompt:
      'Are there any pending state licensing, LARA, or regulatory disciplinary actions against the organization or its sites?',
  },
  {
    id: 'q5-medicaid-sanctions',
    questionNumber: 5,
    answerField: 'medicaidSanctions',
    explanationField: 'medicaidSanctionsExplanation',
    prompt:
      'Has the organization or any managing officer ever been excluded, sanctioned, or terminated from Michigan Medicaid or any state Medicaid program?',
  },
  {
    id: 'q6-medicare-sanctions',
    questionNumber: 6,
    answerField: 'medicareSanctions',
    explanationField: 'medicareSanctionsExplanation',
    prompt:
      'Has the organization or any managing officer ever been excluded, sanctioned, or terminated from Medicare or TRICARE?',
  },
  {
    id: 'q7-liability-denied',
    questionNumber: 7,
    answerField: 'liabilityInsuranceDeniedCancelled',
    explanationField: 'liabilityInsuranceDeniedCancelledExplanation',
    prompt:
      'Has the organization’s professional, general, or cyber liability insurance ever been denied, cancelled, or non-renewed?',
  },
  {
    id: 'q8-sud-lawsuit',
    questionNumber: 8,
    answerField: 'sudLawsuit50kPlus',
    explanationField: 'sudLawsuit50kPlusExplanation',
    prompt:
      'Has the organization been party to any behavioral health or SUD lawsuit, false-claims settlement, or judgment of $50,000 or greater?',
  },
  {
    id: 'q9-malpractice-pending',
    questionNumber: 9,
    answerField: 'malpracticeClaimsHistory',
    explanationField: 'malpracticeClaimsHistoryExplanation',
    prompt:
      'Are there any unresolved malpractice claims, administrative investigations, or Recipient Rights sanctions currently pending?',
  },
];

export function Step4OrgDisclosures() {
  const {
    register,
    control,
    setValue,
    formState: { errors },
  } = useFormContext<OrganizationWizardFormValues>();

  const watchedValues = useWatch({ control });
  const masterData = useMasterData();
  const yesNoNaChoices: Array<{ value: 'yes' | 'no' | 'na'; label: string }> = [];
  const yesNoChoices: Array<{ value: 'yes' | 'no'; label: string }> = [];
  for (const option of masterData.options(PICKLIST_CATEGORIES.yesNoNa)) {
    if (option.value === 'Yes') {
      yesNoNaChoices.push({ value: THREE_OPTION_CHOICE.YES, label: option.label });
      yesNoChoices.push({ value: YES_NO_CHOICE.YES, label: option.label });
    } else if (option.value === 'No') {
      yesNoNaChoices.push({ value: THREE_OPTION_CHOICE.NO, label: option.label });
      yesNoChoices.push({ value: YES_NO_CHOICE.NO, label: option.label });
    } else if (option.value === 'N/A') {
      yesNoNaChoices.push({ value: THREE_OPTION_CHOICE.NA, label: option.label });
    }
  }

  return (
    <div className="space-y-4">
      <div className="rounded-lg border border-border-subtle bg-surface p-4 xl:p-5 space-y-4">
        <div className="flex flex-wrap items-start justify-between gap-3 border-b border-border-subtle pb-3">
          <div className="flex items-start gap-3">
            <div className="flex size-10 shrink-0 items-center justify-center rounded-lg bg-primary-subtle text-on-primary-subtle">
              <Scale className="size-5" aria-hidden="true" />
            </div>
            <div>
              <h2 className="font-headline text-headline-lg text-on-surface">
                Organizational Disclosures &amp; Legal Attestation
              </h2>
              <p className="font-body text-body-sm text-on-surface-muted">
                9 mandatory MDHHS organizational history questions. Conditional
                explanations enforce Region 4 audit completeness.
              </p>
            </div>
          </div>
          <StatusBadge variant={BADGE_VARIANT.INFO} label="9 Disclosures" />
        </div>

        {/* Q1 - Q3: Three-option (Yes / No / N/A) where Yes OR N/A reveals explanation */}
        <div className="space-y-3.5">
          {THREE_OPTION_DISCLOSURES.map((questionSpec) => {
            const currentAnswer =
              watchedValues[questionSpec.answerField] ?? THREE_OPTION_CHOICE.NO;
            const requiresExplanation =
              currentAnswer === THREE_OPTION_CHOICE.YES ||
              currentAnswer === THREE_OPTION_CHOICE.NA;
            const explanationError = errors[questionSpec.explanationField]?.message;

            return (
              <div
                key={questionSpec.id}
                className="rounded-lg border border-border-subtle bg-surface-subtle p-4"
              >
                <div className="flex flex-col justify-between gap-3 md:flex-row md:items-start">
                  <div className="space-y-1">
                    <p className="font-body text-body-sm font-semibold text-on-surface">
                      {questionSpec.questionNumber}. {questionSpec.prompt}
                    </p>
                    <p className="font-body text-label-sm text-on-surface-muted">
                      {questionSpec.helperNote}
                    </p>
                  </div>

                  <div className="inline-flex shrink-0 rounded-lg border border-border bg-surface p-1">
                    {yesNoNaChoices.map((choiceItem) => {
                      const isSelected = currentAnswer === choiceItem.value;
                      return (
                        <button
                          key={choiceItem.value}
                          type="button"
                          onClick={() =>
                            setValue(
                              questionSpec.answerField,
                              choiceItem.value,
                              { shouldDirty: true, shouldValidate: true },
                            )
                          }
                          className={`rounded-md px-3 py-1.5 font-label text-label-md transition-colors ${
                            isSelected
                              ? choiceItem.value === THREE_OPTION_CHOICE.NO
                                ? 'bg-primary text-on-primary'
                                : 'bg-warning text-on-primary'
                              : 'text-on-surface-muted hover:text-on-surface'
                          }`}
                        >
                          {choiceItem.label}
                        </button>
                      );
                    })}
                  </div>
                </div>

                <ConditionalPanel
                  isVisible={requiresExplanation}
                  tone={CONDITIONAL_PANEL_TONE.WARNING}
                  title={`Required Explanation (Question ${questionSpec.questionNumber}: ${
                    currentAnswer === THREE_OPTION_CHOICE.YES ? 'Yes' : 'N/A'
                  })`}
                  className="mt-3"
                >
                  <div>
                    <textarea
                      rows={3}
                      placeholder="Provide complete dates, docket or claim resolution details, or reason why N/A applies..."
                      className="w-full rounded-lg border border-warning bg-surface-input p-3 font-body text-body-sm text-on-surface placeholder:text-on-surface-muted focus:border-warning focus:ring-2 focus:ring-warning/20 focus:outline-none"
                      {...register(questionSpec.explanationField)}
                    />
                    {explanationError ? (
                      <p className="mt-1.5 flex items-center gap-1.5 font-body text-label-sm font-medium text-error">
                        <AlertTriangle className="size-3.5" aria-hidden="true" />
                        {explanationError}
                      </p>
                    ) : null}
                  </div>
                </ConditionalPanel>
              </div>
            );
          })}

          {/* Q4 - Q9: Binary (Yes / No) where ONLY Yes reveals explanation */}
          {BINARY_DISCLOSURES.map((questionSpec) => {
            const currentAnswer =
              watchedValues[questionSpec.answerField] ?? YES_NO_CHOICE.NO;
            const requiresExplanation = currentAnswer === YES_NO_CHOICE.YES;
            const explanationError = errors[questionSpec.explanationField]?.message;

            return (
              <div
                key={questionSpec.id}
                className="rounded-lg border border-border-subtle bg-surface-subtle p-4"
              >
                <div className="flex flex-col justify-between gap-3 md:flex-row md:items-start">
                  <p className="font-body text-body-sm font-semibold text-on-surface">
                    {questionSpec.questionNumber}. {questionSpec.prompt}
                  </p>

                  <div className="inline-flex shrink-0 rounded-lg border border-border bg-surface p-1">
                    {yesNoChoices.map((choiceItem) => {
                      const isSelected = currentAnswer === choiceItem.value;
                      return (
                        <button
                          key={choiceItem.value}
                          type="button"
                          onClick={() =>
                            setValue(
                              questionSpec.answerField,
                              choiceItem.value,
                              { shouldDirty: true, shouldValidate: true },
                            )
                          }
                          className={`rounded-md px-3.5 py-1.5 font-label text-label-md transition-colors ${
                            isSelected
                              ? choiceItem.value === YES_NO_CHOICE.YES
                                ? 'bg-warning text-on-primary'
                                : 'bg-primary text-on-primary'
                              : 'text-on-surface-muted hover:text-on-surface'
                          }`}
                        >
                          {choiceItem.label}
                        </button>
                      );
                    })}
                  </div>
                </div>

                <ConditionalPanel
                  isVisible={requiresExplanation}
                  tone={CONDITIONAL_PANEL_TONE.WARNING}
                  title={`Required Explanation (Question ${questionSpec.questionNumber}: Yes)`}
                  className="mt-3"
                >
                  <div>
                    <textarea
                      rows={3}
                      placeholder="Provide complete corrective action plan, dates, and regulatory disposition..."
                      className="w-full rounded-lg border border-warning bg-surface-input p-3 font-body text-body-sm text-on-surface placeholder:text-on-surface-muted focus:border-warning focus:ring-2 focus:ring-warning/20 focus:outline-none"
                      {...register(questionSpec.explanationField)}
                    />
                    {explanationError ? (
                      <p className="mt-1.5 flex items-center gap-1.5 font-body text-label-sm font-medium text-error">
                        <AlertTriangle className="size-3.5" aria-hidden="true" />
                        {explanationError}
                      </p>
                    ) : null}
                  </div>
                </ConditionalPanel>
              </div>
            );
          })}
        </div>
      </div>

      {/* Acknowledgements & Applicant Attestation */}
      <section className="rounded-lg border border-border-subtle bg-surface p-4 xl:p-5 space-y-4">
        <header className="flex items-start gap-3 border-b border-border-subtle pb-3">
          <div className="flex size-10 shrink-0 items-center justify-center rounded-lg bg-primary-subtle text-on-primary-subtle">
            <FileSignature className="size-5" aria-hidden="true" />
          </div>
          <div>
            <h3 className="font-headline text-headline-md text-on-surface">
              Acknowledgements &amp; Applicant Attestation
            </h3>
            <p className="font-body text-body-sm text-on-surface-muted">
              Review the MDHHS adverse decision appeal notice and sign to attest
              that all organizational details and disclosures are true and complete.
            </p>
          </div>
        </header>

        <div className="grid grid-cols-1 lg:grid-cols-2 gap-4 items-start">
          {/* Left Column: Bordered/tinted acknowledgement checkbox container */}
          <div className="rounded-lg border border-primary/25 bg-primary-subtle/50 p-3.5 flex flex-col gap-xs">
            <label className="flex cursor-pointer items-start gap-2.5 select-none">
              <CustomCheckbox
                className="mt-0.5"
                {...register('appealNoticeAcknowledged')}
              />
              <span className="font-body text-body-sm text-on-surface leading-relaxed">
                Please acknowledge: If denied credentialing, provider shall be
                informed in writing of the reason for the adverse credentialing
                decision, and each provider is afforded an appeal process by
                written notification within 30 days.{' '}
                <span className="text-error">*</span>
              </span>
            </label>
            {errors.appealNoticeAcknowledged?.message ? (
              <p role="alert" className="font-body text-body-sm text-error">
                {errors.appealNoticeAcknowledged.message}
              </p>
            ) : null}
          </div>

          {/* Right Column: Applicant e-Signature * + Attestation Date + compact pill badge */}
          <div className="flex flex-col gap-2">
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <div className="sm:col-span-2">
                <FormInput
                  label="Applicant e-Signature"
                  required
                  placeholder="e.g., Dr. Marcus Vance, Chief Executive Officer"
                  errorMessage={errors.authorizedESignature?.message}
                  {...register('authorizedESignature')}
                />
              </div>
              <FormDatePicker
                label="Attestation Date"
                required
                placeholder="MM/DD/YYYY"
                errorMessage={errors.eSignatureDateIso?.message}
                {...register('eSignatureDateIso')}
              />
            </div>

            <div className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full bg-surface-subtle border border-border-subtle text-on-surface-muted font-label text-label-sm w-fit">
              <CheckCircle2
                className="size-3.5 text-primary shrink-0"
                aria-hidden="true"
              />
              <span>
                Signed timestamp auto-recorded for MDHHS 180-day rule
              </span>
            </div>
          </div>
        </div>
      </section>
    </div>
  );
}
