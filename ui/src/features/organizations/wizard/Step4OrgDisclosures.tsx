import { useFormContext, useWatch } from 'react-hook-form';
import { AlertTriangle, FileSignature, Scale } from 'lucide-react';
import {
  ConditionalPanel,
  FormInput,
  StatusBadge,
} from '../../../components/ui';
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

  return (
    <div className="space-y-6">
      <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-6 shadow-xs">
        <div className="mb-5 flex flex-wrap items-start justify-between gap-3 border-b border-[#E2E8F0] pb-4">
          <div className="flex items-start gap-3">
            <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-[#EFF4FF] text-[#155EEF]">
              <Scale className="h-5 w-5" aria-hidden="true" />
            </div>
            <div>
              <h2 className="text-[18px] font-semibold text-[#0F172A]">
                Organizational Disclosures &amp; Legal Attestation
              </h2>
              <p className="text-[13px] text-[#64748B]">
                9 mandatory MDHHS organizational history questions. Conditional
                explanations enforce Region 4 audit completeness.
              </p>
            </div>
          </div>
          <StatusBadge variant={BADGE_VARIANT.INFO} label="9 Disclosures" />
        </div>

        {/* 30-day Appeal Acknowledgement */}
        <div className="mb-6 rounded-xl border border-[#BFDBFE] bg-[#EFF4FF] p-4">
          <label className="flex cursor-pointer items-start gap-3">
            <input
              type="checkbox"
              className="mt-0.5 h-4 w-4 rounded border-[#93C5FD] text-[#155EEF] focus:ring-[#155EEF]"
              {...register('appealNoticeAcknowledged')}
            />
            <div>
              <p className="text-[13px] font-semibold text-[#0F172A]">
                30-Day Credentialing Appeal Rights Acknowledgement *
              </p>
              <p className="mt-0.5 text-[12px] text-[#334155]">
                I acknowledge that the organization has reviewed MDHHS Region 4
                PIHP appeal procedures and retains the right to appeal any
                adverse credentialing decision within 30 calendar days.
              </p>
            </div>
          </label>
          {errors.appealNoticeAcknowledged?.message ? (
            <p className="mt-2 text-[12px] font-medium text-[#DC2626]">
              {errors.appealNoticeAcknowledged.message}
            </p>
          ) : null}
        </div>

        {/* Q1 - Q3: Three-option (Yes / No / N/A) where Yes OR N/A reveals explanation */}
        <div className="space-y-4">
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
                className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4"
              >
                <div className="flex flex-col justify-between gap-3 md:flex-row md:items-start">
                  <div className="space-y-1">
                    <p className="text-[13px] font-semibold text-[#0F172A]">
                      {questionSpec.questionNumber}. {questionSpec.prompt}
                    </p>
                    <p className="text-[12px] text-[#64748B]">
                      {questionSpec.helperNote}
                    </p>
                  </div>

                  <div className="inline-flex shrink-0 rounded-lg border border-[#CBD5E1] bg-[#FFFFFF] p-1">
                    {[
                      { value: THREE_OPTION_CHOICE.YES, label: 'Yes' },
                      { value: THREE_OPTION_CHOICE.NO, label: 'No' },
                      { value: THREE_OPTION_CHOICE.NA, label: 'N/A' },
                    ].map((choiceItem) => {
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
                          className={`rounded-md px-3 py-1.5 text-[12px] font-semibold transition-colors ${
                            isSelected
                              ? choiceItem.value === THREE_OPTION_CHOICE.NO
                                ? 'bg-[#0F172A] text-[#FFFFFF]'
                                : 'bg-[#D97706] text-[#FFFFFF]'
                              : 'text-[#475569] hover:text-[#0F172A]'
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
                      className="w-full rounded-lg border border-[#F59E0B] bg-[#FFFFFF] p-3 text-[13px] text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#D97706] focus:ring-2 focus:ring-[#D97706]/20 focus:outline-none"
                      {...register(questionSpec.explanationField)}
                    />
                    {explanationError ? (
                      <p className="mt-1.5 flex items-center gap-1.5 text-[12px] font-medium text-[#DC2626]">
                        <AlertTriangle className="h-3.5 w-3.5" aria-hidden="true" />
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
                className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4"
              >
                <div className="flex flex-col justify-between gap-3 md:flex-row md:items-start">
                  <p className="text-[13px] font-semibold text-[#0F172A]">
                    {questionSpec.questionNumber}. {questionSpec.prompt}
                  </p>

                  <div className="inline-flex shrink-0 rounded-lg border border-[#CBD5E1] bg-[#FFFFFF] p-1">
                    {[
                      { value: YES_NO_CHOICE.YES, label: 'Yes' },
                      { value: YES_NO_CHOICE.NO, label: 'No' },
                    ].map((choiceItem) => {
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
                          className={`rounded-md px-3.5 py-1.5 text-[12px] font-semibold transition-colors ${
                            isSelected
                              ? choiceItem.value === YES_NO_CHOICE.YES
                                ? 'bg-[#D97706] text-[#FFFFFF]'
                                : 'bg-[#0F172A] text-[#FFFFFF]'
                              : 'text-[#475569] hover:text-[#0F172A]'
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
                      className="w-full rounded-lg border border-[#F59E0B] bg-[#FFFFFF] p-3 text-[13px] text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#D97706] focus:ring-2 focus:ring-[#D97706]/20 focus:outline-none"
                      {...register(questionSpec.explanationField)}
                    />
                    {explanationError ? (
                      <p className="mt-1.5 flex items-center gap-1.5 text-[12px] font-medium text-[#DC2626]">
                        <AlertTriangle className="h-3.5 w-3.5" aria-hidden="true" />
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

      {/* Authorized e-Signature */}
      <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-6 shadow-xs">
        <div className="mb-4 flex items-start gap-3 border-b border-[#E2E8F0] pb-4">
          <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-[#EFF4FF] text-[#155EEF]">
            <FileSignature className="h-5 w-5" aria-hidden="true" />
          </div>
          <div>
            <h3 className="text-[16px] font-semibold text-[#0F172A]">
              Authorized Signatory e-Signature
            </h3>
            <p className="text-[13px] text-[#64748B]">
              By signing below, the authorized representative attests that all
              organizational details and disclosures are true and complete.
            </p>
          </div>
        </div>

        <div className="grid grid-cols-1 gap-4 md:grid-cols-3">
          <div className="md:col-span-2">
            <FormInput
              label="Authorized Representative Typed e-Signature"
              required
              placeholder="e.g., Dr. Marcus Vance, Chief Executive Officer"
              errorMessage={errors.authorizedESignature?.message}
              {...register('authorizedESignature')}
            />
          </div>
          <FormInput
            label="Attestation Date"
            type="date"
            required
            errorMessage={errors.eSignatureDateIso?.message}
            {...register('eSignatureDateIso')}
          />
        </div>
      </div>
    </div>
  );
}
