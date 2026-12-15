import { Controller, useFormContext, useWatch } from 'react-hook-form';
import { CheckCircle2 } from 'lucide-react';
import {
  ConditionalPanel,
  CustomCheckbox,
  FormDatePicker,
  FormInput,
  PdfDropzone,
} from '../../../components/ui';
import { CONDITIONAL_PANEL_TONE } from '../../../types/constants';
import { getTodayIsoLocal } from '../../../utils/dateFormat';
import {
  YES_NO_CHOICE,
  type PractitionerWizardFormValues,
  type YesNoChoice,
} from './practitionerSchema';

interface DisclosureQuestionConfig {
  answerField:
    | 'canPerformEssentialDuties'
    | 'lackIllegalDrugUse'
    | 'lossOfLicenseHistory'
    | 'felonyConvictionsHistory'
    | 'disciplinaryActionHistory';
  explanationField:
    | 'essentialDutiesExplanation'
    | 'illegalDrugUseExplanation'
    | 'lossOfLicenseExplanation'
    | 'felonyConvictionsExplanation'
    | 'disciplinaryActionExplanation';
  questionText: string;
  triggerPolarity: YesNoChoice;
  explanationLabel: string;
}

const DISCLOSURE_QUESTIONS: readonly DisclosureQuestionConfig[] = [
  {
    answerField: 'canPerformEssentialDuties',
    explanationField: 'essentialDutiesExplanation',
    questionText: 'Can you perform the essential duties of the position?',
    triggerPolarity: YES_NO_CHOICE.NO,
    explanationLabel: 'Reason for inability to perform essential duties',
  },
  {
    answerField: 'lackIllegalDrugUse',
    explanationField: 'illegalDrugUseExplanation',
    questionText: 'Do you affirm a lack of present illegal drug use?',
    triggerPolarity: YES_NO_CHOICE.NO,
    explanationLabel: 'Explanation',
  },
  {
    answerField: 'lossOfLicenseHistory',
    explanationField: 'lossOfLicenseExplanation',
    questionText: 'Do you have any history of loss of license?',
    triggerPolarity: YES_NO_CHOICE.YES,
    explanationLabel: 'Explanation',
  },
  {
    answerField: 'felonyConvictionsHistory',
    explanationField: 'felonyConvictionsExplanation',
    questionText: 'Do you have any history of felony convictions?',
    triggerPolarity: YES_NO_CHOICE.YES,
    explanationLabel: 'Explanation',
  },
  {
    answerField: 'disciplinaryActionHistory',
    explanationField: 'disciplinaryActionExplanation',
    questionText:
      'Do you have any history of loss or limitations of privileges or disciplinary action?',
    triggerPolarity: YES_NO_CHOICE.YES,
    explanationLabel: 'Explanation',
  },
];

export function Step4WorkHistoryAttestations() {
  const {
    register,
    control,
    setValue,
    formState: { errors },
  } = useFormContext<PractitionerWizardFormValues>();

  const hasSixMonthGap = useWatch({ control, name: 'hasSixMonthGap' });
  const canPerformEssentialDuties = useWatch({
    control,
    name: 'canPerformEssentialDuties',
  });
  const lackIllegalDrugUse = useWatch({ control, name: 'lackIllegalDrugUse' });
  const lossOfLicenseHistory = useWatch({
    control,
    name: 'lossOfLicenseHistory',
  });
  const felonyConvictionsHistory = useWatch({
    control,
    name: 'felonyConvictionsHistory',
  });
  const disciplinaryActionHistory = useWatch({
    control,
    name: 'disciplinaryActionHistory',
  });

  const answerLookup: Record<
    DisclosureQuestionConfig['answerField'],
    YesNoChoice
  > = {
    canPerformEssentialDuties,
    lackIllegalDrugUse,
    lossOfLicenseHistory,
    felonyConvictionsHistory,
    disciplinaryActionHistory,
  };

  function handleGapToggle(nextChoice: YesNoChoice) {
    setValue('hasSixMonthGap', nextChoice, { shouldDirty: true });
    if (nextChoice === YES_NO_CHOICE.NO) {
      setValue('gapStartDate', '', { shouldDirty: true });
      setValue('gapEndDate', '', { shouldDirty: true });
      setValue('gapActivity', '', { shouldDirty: true });
      setValue('gapReason', '', { shouldDirty: true });
    }
  }

  function handleDisclosureChange(
    configItem: DisclosureQuestionConfig,
    nextChoice: YesNoChoice,
  ) {
    setValue(configItem.answerField, nextChoice, { shouldDirty: true });
    if (nextChoice !== configItem.triggerPolarity) {
      setValue(configItem.explanationField, '', { shouldDirty: true });
    }
  }

  return (
    <div className="space-y-4">
      {/* Card 1: Work History & Employment Gaps */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle">
          <h2 className="font-headline text-headline-lg text-on-surface">
            Work History &amp; Employment Gaps
          </h2>
          <p className="font-body text-body-sm text-on-surface-muted">
            Provide continuous 5-year employment history and explain any gaps of
            6 months or longer.
          </p>
        </header>

        <div className="flex flex-col gap-md">
          <label className="flex items-start gap-2.5 cursor-pointer select-none">
            <CustomCheckbox
              className="mt-0.5"
              {...register('fiveYearWorkHistoryConfirmed')}
            />
            <div className="flex flex-col">
              <span className="font-label text-label-lg text-on-surface">
                Five-Year Work History <span className="text-error">*</span>
              </span>
              <span className="font-body text-body-sm text-on-surface-muted">
                Please provide a resume with five years of work history.
              </span>
            </div>
          </label>
          {errors.fiveYearWorkHistoryConfirmed?.message && (
            <p role="alert" className="font-body text-body-sm text-error">
              {errors.fiveYearWorkHistoryConfirmed.message}
            </p>
          )}

          <Controller
            control={control}
            name="resumePdf"
            render={({ field, fieldState }) => (
              <PdfDropzone
                label="Upload 5-Year Work History / Resume PDF"
                required
                attachedFile={field.value}
                onFileSelect={(nextFile) => field.onChange(nextFile)}
                onFileRemove={() => field.onChange(null)}
                errorMessage={fieldState.error?.message}
              />
            )}
          />
        </div>

        {/* 6+ Month Employment Gap Segmented Select */}
        <div className="pt-md border-t border-border-subtle flex flex-col gap-md">
          <div className="flex flex-wrap items-center justify-between gap-md">
            <span className="font-label text-label-lg text-on-surface">
              Have you had a 6+ month gap in employment since being
              professionally licensed? <span className="text-error">*</span>
            </span>

            <div
              className="inline-flex p-xs rounded-md bg-neutral border border-border gap-xs"
              role="radiogroup"
              aria-label="6+ month gap in employment"
            >
              <button
                type="button"
                onClick={() => handleGapToggle(YES_NO_CHOICE.YES)}
                className={
                  hasSixMonthGap === YES_NO_CHOICE.YES
                    ? 'h-8 px-md rounded-sm bg-primary text-on-primary font-label text-label-md transition-colors duration-150'
                    : 'h-8 px-md rounded-sm text-on-surface-muted hover:bg-surface-subtle font-label text-label-md transition-colors duration-150'
                }
              >
                Yes
              </button>
              <button
                type="button"
                onClick={() => handleGapToggle(YES_NO_CHOICE.NO)}
                className={
                  hasSixMonthGap === YES_NO_CHOICE.NO
                    ? 'h-8 px-md rounded-sm bg-primary text-on-primary font-label text-label-md transition-colors duration-150'
                    : 'h-8 px-md rounded-sm text-on-surface-muted hover:bg-surface-subtle font-label text-label-md transition-colors duration-150'
                }
              >
                No
              </button>
            </div>
          </div>

          <ConditionalPanel
            isVisible={hasSixMonthGap === YES_NO_CHOICE.YES}
            tone={CONDITIONAL_PANEL_TONE.INFO}
          >
            <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-3.5">
              <FormDatePicker
                label="6+ Month Gap Start Date"
                required
                placeholder="MM/DD/YYYY"
                errorMessage={errors.gapStartDate?.message}
                {...register('gapStartDate')}
              />

              <FormDatePicker
                label="6+ Month Gap End Date"
                required
                placeholder="MM/DD/YYYY"
                errorMessage={errors.gapEndDate?.message}
                {...register('gapEndDate')}
              />

              <FormInput
                label="Activity During Gap"
                required
                placeholder="e.g., Sabbatical & Continuing Education"
                containerClassName="lg:col-span-2"
                errorMessage={errors.gapActivity?.message}
                {...register('gapActivity')}
              />

              <div className="md:col-span-2 lg:col-span-3 xl:col-span-4 flex flex-col gap-xs">
                <label
                  htmlFor="gap-reason-textarea"
                  className="font-label text-label-lg text-on-surface"
                >
                  Reason for Gap <span className="text-error">*</span>
                </label>
                <textarea
                  id="gap-reason-textarea"
                  rows={3}
                  placeholder="Provide detailed explanation for the 6+ month employment gap..."
                  className="p-md rounded-md border border-border bg-surface-input text-body-md text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                  {...register('gapReason')}
                />
                {errors.gapReason?.message && (
                  <p role="alert" className="font-body text-body-sm text-error">
                    {errors.gapReason.message}
                  </p>
                )}
              </div>
            </div>
          </ConditionalPanel>
        </div>
      </section>

      {/* Card 2: Professional & Practice Disclosures */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle">
          <h2 className="font-headline text-headline-lg text-on-surface">
            Professional &amp; Practice Disclosures
          </h2>
          <p className="font-body text-body-sm text-on-surface-muted">
            Answer all five MDHHS compliance disclosure questions accurately.
            Conditional explanations appear when triggered.
          </p>
        </header>

        <div className="flex flex-col divide-y divide-border-subtle">
          {DISCLOSURE_QUESTIONS.map((questionItem) => {
            const currentAnswer = answerLookup[questionItem.answerField];
            const isTriggered = currentAnswer === questionItem.triggerPolarity;
            const fieldError = errors[questionItem.explanationField]?.message;

            return (
              <div
                key={questionItem.answerField}
                className="py-md first:pt-0 last:pb-0 flex flex-col gap-sm"
              >
                <div className="flex flex-wrap items-center justify-between gap-md">
                  <span className="font-body text-body-md text-on-surface flex-1 min-w-65">
                    {questionItem.questionText}{' '}
                    <span className="text-error">*</span>
                  </span>

                  <div
                    className="inline-flex p-xs rounded-md bg-neutral border border-border gap-xs shrink-0"
                    role="radiogroup"
                    aria-label={questionItem.questionText}
                  >
                    <button
                      type="button"
                      onClick={() =>
                        handleDisclosureChange(questionItem, YES_NO_CHOICE.YES)
                      }
                      className={
                        currentAnswer === YES_NO_CHOICE.YES
                          ? 'h-8 px-md rounded-sm bg-primary text-on-primary font-label text-label-md transition-colors duration-150'
                          : 'h-8 px-md rounded-sm text-on-surface-muted hover:bg-surface-subtle font-label text-label-md transition-colors duration-150'
                      }
                    >
                      Yes
                    </button>
                    <button
                      type="button"
                      onClick={() =>
                        handleDisclosureChange(questionItem, YES_NO_CHOICE.NO)
                      }
                      className={
                        currentAnswer === YES_NO_CHOICE.NO
                          ? 'h-8 px-md rounded-sm bg-primary text-on-primary font-label text-label-md transition-colors duration-150'
                          : 'h-8 px-md rounded-sm text-on-surface-muted hover:bg-surface-subtle font-label text-label-md transition-colors duration-150'
                      }
                    >
                      No
                    </button>
                  </div>
                </div>

                <ConditionalPanel
                  isVisible={isTriggered}
                  tone={CONDITIONAL_PANEL_TONE.WARNING}
                >
                  <div className="flex flex-col gap-xs">
                    <label
                      htmlFor={`disclosure-${questionItem.explanationField}`}
                      className="font-label text-label-lg text-on-warning-subtle"
                    >
                      {questionItem.explanationLabel}{' '}
                      <span className="text-error">*</span>
                    </label>
                    <textarea
                      id={`disclosure-${questionItem.explanationField}`}
                      rows={2}
                      placeholder="Provide detailed explanation..."
                      className="p-md rounded-md border border-border bg-surface-input text-body-md text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                      {...register(questionItem.explanationField)}
                    />
                    {fieldError && (
                      <p role="alert" className="font-body text-body-sm text-error">
                        {fieldError}
                      </p>
                    )}
                  </div>
                </ConditionalPanel>
              </div>
            );
          })}
        </div>
      </section>

      {/* Card 3: Acknowledgements & Applicant Attestation */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle">
          <h2 className="font-headline text-headline-lg text-on-surface">
            Acknowledgements &amp; Applicant Attestation
          </h2>
          <p className="font-body text-body-sm text-on-surface-muted">
            Review the MDHHS adverse decision appeal notice and sign to attest
            application accuracy.
          </p>
        </header>

        <div className="grid grid-cols-1 lg:grid-cols-2 gap-4 items-start">
          {/* Left Column: Bordered/tinted acknowledgement checkbox container */}
          <div className="rounded-lg bg-primary-subtle/50 border border-primary/25 p-3.5 flex flex-col gap-xs">
            <label className="flex items-start gap-2.5 cursor-pointer select-none">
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
            {errors.appealNoticeAcknowledged?.message && (
              <p role="alert" className="font-body text-body-sm text-error">
                {errors.appealNoticeAcknowledged.message}
              </p>
            )}
          </div>

          {/* Right Column: Applicant e-Signature * + input + compact pill badge */}
          <div className="flex flex-col gap-2">
            <FormInput
              label="Applicant e-Signature"
              required
              placeholder="Type the applicant's full legal name"
              helperText="Attestation of the correctness and completeness of this application."
              errorMessage={errors.applicantESignature?.message}
              {...register('applicantESignature', {
                onChange: (event) => {
                  const value = (event.target as HTMLInputElement).value;
                  if (value.trim()) {
                    setValue(
                      'eSignatureDateIso',
                      getTodayIsoLocal(),
                      { shouldDirty: true },
                    );
                  }
                },
              })}
            />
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
