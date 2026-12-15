import { useId, useMemo, useRef, useState } from 'react';
import {
  Controller,
  useFieldArray,
  useFormContext,
  useWatch,
} from 'react-hook-form';
import { Check, Plus, Search, Trash2 } from 'lucide-react';
import {
  ConditionalPanel,
  ExpandableVerificationUploadCard,
  FormInput,
  FormSelect,
  PdfDropzone,
  StatusBadge,
  TagCombobox,
  type SelectOption,
} from '../../../components/ui';
import { PICKLIST_CATEGORIES } from '../../../constants/credentialingConstants';
import { useMasterData } from '../../../hooks/useMasterData';
import {
  BADGE_VARIANT,
  CONDITIONAL_PANEL_TONE,
} from '../../../types/constants';
import {
  LICENSE_BRANCH_TYPE,
  LICENSE_STATUS_OPTION,
  YES_NO_CHOICE,
  computeLicenseStatusFromExpiration,
  createEmptyLicenseRecord,
  type LicenseBranchType,
  type PractitionerWizardFormValues,
} from './practitionerSchema';

interface SearchableNursingComboboxProps {
  value: string;
  options: readonly SelectOption[];
  onChange: (nextValue: string) => void;
  errorMessage?: string;
}

function SearchableNursingCombobox({
  value,
  options,
  onChange,
  errorMessage,
}: SearchableNursingComboboxProps) {
  const inputId = useId();
  const containerRef = useRef<HTMLDivElement>(null);
  const selectedLabel = useMemo(() => {
    const matched = options.find((optionItem) => optionItem.value === value);
    return matched ? matched.label : value;
  }, [options, value]);

  const [queryText, setQueryText] = useState<string>(selectedLabel);
  const [isDropdownOpen, setIsDropdownOpen] = useState<boolean>(false);

  const filteredOptions = useMemo(() => {
    const normalized = queryText.trim().toLowerCase();
    if (!normalized) {
      return options;
    }
    return options.filter(
      (optionItem) =>
        optionItem.value.toLowerCase().includes(normalized) ||
        optionItem.label.toLowerCase().includes(normalized),
    );
  }, [options, queryText]);

  return (
    <div ref={containerRef} className="relative flex flex-col gap-xs">
      <label
        htmlFor={inputId}
        className="font-label text-label-lg text-on-surface"
      >
        Nursing Certifications (MDHHS Catalog){' '}
        <span className="text-error">*</span>
      </label>

      <div className="relative">
        <Search
          className="size-4 text-on-surface-muted absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none"
          aria-hidden="true"
        />
        <input
          id={inputId}
          type="text"
          role="combobox"
          aria-expanded={isDropdownOpen}
          value={isDropdownOpen ? queryText : selectedLabel}
          placeholder="Search code or title (e.g., PMHNP-BC, FNP-BC, A-GNP)..."
          onFocus={() => {
            setQueryText('');
            setIsDropdownOpen(true);
          }}
          onBlur={() => {
            window.setTimeout(() => {
              setIsDropdownOpen(false);
            }, 150);
          }}
          onChange={(event) => {
            setQueryText(event.target.value);
            setIsDropdownOpen(true);
          }}
          className="w-full h-9.5 pl-9 pr-md rounded-md border border-border bg-surface-input text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
        />
      </div>

      <span className="font-body text-body-sm text-on-surface-muted">
        Type credential code or certifying organization to filter all{' '}
        {options.length} MDHHS nursing credentials.
      </span>

      {isDropdownOpen && (
        <ul
          role="listbox"
          className="absolute top-17 left-0 right-0 z-30 max-h-60 overflow-y-auto rounded-md border border-border-subtle bg-surface py-xs shadow-overlay"
        >
          {filteredOptions.length === 0 ? (
            <li className="px-md py-sm text-body-sm text-on-surface-muted">
              No matching nursing certifications found.
            </li>
          ) : (
            filteredOptions.map((optionItem) => {
              const isSelected = optionItem.value === value;
              return (
                <li
                  key={optionItem.value}
                  role="option"
                  aria-selected={isSelected}
                  onMouseDown={(event) => {
                    event.preventDefault();
                    onChange(optionItem.value);
                    setQueryText(optionItem.label);
                    setIsDropdownOpen(false);
                  }}
                  className="px-md py-sm flex items-center justify-between gap-sm text-body-sm text-on-surface hover:bg-surface-subtle cursor-pointer"
                >
                  <span className={isSelected ? 'font-label text-primary' : ''}>
                    {optionItem.label}
                  </span>
                  {isSelected && (
                    <Check
                      className="size-4 text-primary shrink-0"
                      aria-hidden="true"
                    />
                  )}
                </li>
              );
            })
          )}
        </ul>
      )}

      {errorMessage && (
        <p role="alert" className="font-body text-body-sm text-error">
          {errorMessage}
        </p>
      )}
    </div>
  );
}

export function Step3LicensesBackground() {
  const {
    register,
    control,
    setValue,
    formState: { errors },
  } = useFormContext<PractitionerWizardFormValues>();
  const masterData = useMasterData();
  const nursingCertificationOptions = masterData.options(PICKLIST_CATEGORIES.nursingCertification);
  const licenseCertificationTypeOptions = masterData.options(PICKLIST_CATEGORIES.licenseCertificationType);
  const laraLicenseTypeOptions = masterData.options(PICKLIST_CATEGORIES.laraLicenseType);
  const boardCertificationOptions = masterData.options(PICKLIST_CATEGORIES.boardCertification);
  const specialtyOptions = masterData.optionsForSubCategory(PICKLIST_CATEGORIES.specialty, 'Practitioner');
  const languageOptions = masterData.options(PICKLIST_CATEGORIES.languageSpoken);

  const {
    fields: licenseFields,
    append: appendLicense,
    remove: removeLicense,
  } = useFieldArray({
    control,
    name: 'licenses',
  });

  const watchedLicenses = useWatch({ control, name: 'licenses' });
  const watchedSpecialties = useWatch({ control, name: 'specialties' });
  const culturalCompetencyTrained = useWatch({
    control,
    name: 'culturalCompetencyTrained',
  });
  const certificateOfLiabilityChecked = useWatch({
    control,
    name: 'certificateOfLiabilityChecked',
  });
  const currentMalpracticeCoverage = useWatch({
    control,
    name: 'currentMalpracticeCoverage',
  });
  const coiExpirationDate = useWatch({
    control,
    name: 'coiExpirationDate',
  });
  const malpracticeExpirationDate = useWatch({
    control,
    name: 'malpracticeExpirationDate',
  });

  const hasOtherSpecialty = watchedSpecialties.includes('Other');

  function handleBranchSwitch(
    licenseIndex: number,
    nextBranch: LicenseBranchType,
  ) {
    setValue(`licenses.${licenseIndex}.branchType`, nextBranch, {
      shouldDirty: true,
    });
    if (nextBranch !== LICENSE_BRANCH_TYPE.LICENSE) {
      setValue(`licenses.${licenseIndex}.laraLicenseType`, '', {
        shouldDirty: true,
      });
      setValue(`licenses.${licenseIndex}.otherLaraLicenseType`, '', {
        shouldDirty: true,
      });
    }
    if (nextBranch !== LICENSE_BRANCH_TYPE.CERTIFICATION) {
      setValue(`licenses.${licenseIndex}.boardCertification`, '', {
        shouldDirty: true,
      });
      setValue(`licenses.${licenseIndex}.otherBoardCertification`, '', {
        shouldDirty: true,
      });
    }
    if (nextBranch !== LICENSE_BRANCH_TYPE.NURSING) {
      setValue(`licenses.${licenseIndex}.nursingCertification`, '', {
        shouldDirty: true,
      });
    }
  }

  return (
    <div className="space-y-4">
      {/* Card 1: Practitioner Licenses & Certifications */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle flex flex-wrap items-center justify-between gap-md">
          <div>
            <h2 className="font-headline text-headline-lg text-on-surface">
              Practitioner Licenses &amp; Certifications
            </h2>
            <p className="font-body text-body-sm text-on-surface-muted">
              At least one active license, board certification, or nursing
              certification is required for MDHHS PSV.
            </p>
          </div>
          <StatusBadge
            variant={BADGE_VARIANT.INFO}
            label="Minimum 1 Required"
          />
        </header>

        <div className="flex flex-col gap-md">
          {licenseFields.map((licenseField, licenseIndex) => {
            const currentLicense = watchedLicenses?.[licenseIndex];
            const activeBranch =
              currentLicense?.branchType ?? LICENSE_BRANCH_TYPE.LICENSE;
            const currentStatus = computeLicenseStatusFromExpiration(
              currentLicense?.expirationDate ?? '',
            );
            const isOtherLara = currentLicense?.laraLicenseType === 'Other';
            const isOtherBoard =
              currentLicense?.boardCertification === 'Other';

            return (
              <div
                key={licenseField.id}
                className="rounded-lg border border-border-subtle bg-surface-subtle p-4 space-y-3.5"
              >
                <div className="flex items-center justify-between gap-sm pb-2.5 border-b border-border-subtle">
                  <div className="flex items-center gap-sm">
                    <span className="font-headline text-headline-md text-on-surface">
                      License / Certification #{licenseIndex + 1}
                    </span>
                    <StatusBadge
                      variant={
                        currentStatus === LICENSE_STATUS_OPTION.ACTIVE
                          ? BADGE_VARIANT.VERIFIED
                          : BADGE_VARIANT.ERROR
                      }
                      label={currentStatus}
                    />
                  </div>

                  <button
                    type="button"
                    disabled={licenseFields.length <= 1}
                    onClick={() => removeLicense(licenseIndex)}
                    aria-label={`Remove License #${licenseIndex + 1}`}
                    title={
                      licenseFields.length <= 1
                        ? 'At least 1 license or certification is required'
                        : 'Remove license record'
                    }
                    className="inline-flex items-center justify-center size-8 rounded-md text-on-surface-muted hover:text-error hover:bg-error-subtle transition-colors duration-150 disabled:opacity-40 disabled:cursor-not-allowed"
                  >
                    <Trash2 className="size-4.5" aria-hidden="true" />
                  </button>
                </div>

                {/* 3-Way Segmented Control */}
                <div className="flex flex-col gap-xs">
                  <span className="font-label text-label-lg text-on-surface">
                    License / Certification Type{' '}
                    <span className="text-error">*</span>
                  </span>
                  <div
                    className="grid grid-cols-3 gap-xs p-xs rounded-md bg-surface border border-border"
                    role="radiogroup"
                    aria-label={`License or Certification Type #${licenseIndex + 1}`}
                  >
                    {licenseCertificationTypeOptions.map((option) => {
                      const branchType = option.value === 'License'
                        ? LICENSE_BRANCH_TYPE.LICENSE
                        : option.value === 'Certification'
                          ? LICENSE_BRANCH_TYPE.CERTIFICATION
                          : option.value === 'Nursing Certification'
                            ? LICENSE_BRANCH_TYPE.NURSING
                            : null;
                      if (!branchType) return null;

                      return (
                        <button
                          key={option.value}
                          type="button"
                          onClick={() => handleBranchSwitch(licenseIndex, branchType)}
                          aria-checked={activeBranch === branchType}
                          role="radio"
                          className={
                            activeBranch === branchType
                              ? 'h-9 px-sm rounded-sm bg-primary text-on-primary font-label text-label-md transition-colors duration-150'
                              : 'h-9 px-sm rounded-sm text-on-surface-muted hover:bg-surface-subtle font-label text-label-md transition-colors duration-150'
                          }
                        >
                          {option.label}
                        </button>
                      );
                    })}
                  </div>
                </div>

                {/* Branch 1: License Types (LARA - 23 options) */}
                {activeBranch === LICENSE_BRANCH_TYPE.LICENSE && (
                  <div className="flex flex-col gap-md">
                    <FormSelect
                      label="License Types (LARA)"
                      required
                      options={laraLicenseTypeOptions}
                      placeholder="Select LARA license type..."
                      errorMessage={
                        errors.licenses?.[licenseIndex]?.laraLicenseType
                          ?.message
                      }
                      {...register(`licenses.${licenseIndex}.laraLicenseType`, {
                        onChange: (event) => {
                          const nextValue = (
                            event.target as HTMLSelectElement
                          ).value;
                          if (nextValue !== 'Other') {
                            setValue(
                              `licenses.${licenseIndex}.otherLaraLicenseType`,
                              '',
                              { shouldDirty: true },
                            );
                          }
                        },
                      })}
                    />

                    <ConditionalPanel
                      isVisible={isOtherLara}
                      tone={CONDITIONAL_PANEL_TONE.INFO}
                    >
                      <FormInput
                        label="Other License Type"
                        required
                        placeholder="Specify license type..."
                        errorMessage={
                          errors.licenses?.[licenseIndex]?.otherLaraLicenseType
                            ?.message
                        }
                        {...register(
                          `licenses.${licenseIndex}.otherLaraLicenseType`,
                        )}
                      />
                    </ConditionalPanel>
                  </div>
                )}

                {/* Branch 2: Board Certifications (20 options) */}
                {activeBranch === LICENSE_BRANCH_TYPE.CERTIFICATION && (
                  <div className="flex flex-col gap-md">
                    <FormSelect
                      label="Board Certifications"
                      required
                      options={boardCertificationOptions}
                      placeholder="Select board certification..."
                      errorMessage={
                        errors.licenses?.[licenseIndex]?.boardCertification
                          ?.message
                      }
                      {...register(
                        `licenses.${licenseIndex}.boardCertification`,
                        {
                          onChange: (event) => {
                            const nextValue = (
                              event.target as HTMLSelectElement
                            ).value;
                            if (nextValue !== 'Other') {
                              setValue(
                                `licenses.${licenseIndex}.otherBoardCertification`,
                                '',
                                { shouldDirty: true },
                              );
                            }
                          },
                        },
                      )}
                    />

                    <ConditionalPanel
                      isVisible={isOtherBoard}
                      tone={CONDITIONAL_PANEL_TONE.INFO}
                    >
                      <FormInput
                        label="Other Board Certification"
                        required
                        placeholder="Specify board certification..."
                        errorMessage={
                          errors.licenses?.[licenseIndex]
                            ?.otherBoardCertification?.message
                        }
                        {...register(
                          `licenses.${licenseIndex}.otherBoardCertification`,
                        )}
                      />
                    </ConditionalPanel>
                  </div>
                )}

                {/* Branch 3: Nursing Certification Searchable Combobox */}
                {activeBranch === LICENSE_BRANCH_TYPE.NURSING && (
                  <Controller
                    control={control}
                    name={`licenses.${licenseIndex}.nursingCertification`}
                    render={({ field, fieldState }) => (
                      <SearchableNursingCombobox
                        value={field.value}
                        options={nursingCertificationOptions}
                        onChange={field.onChange}
                        errorMessage={fieldState.error?.message}
                      />
                    )}
                  />
                )}

                {/* License PDF Dropzone with Single Expiration Date & Auto-Computed Status */}
                <Controller
                  control={control}
                  name={`licenses.${licenseIndex}.pdfDocument`}
                  render={({ field, fieldState }) => {
                    const specificLicenseName =
                      activeBranch === LICENSE_BRANCH_TYPE.LICENSE
                        ? (currentLicense?.laraLicenseType === 'Other'
                            ? currentLicense?.otherLaraLicenseType
                            : currentLicense?.laraLicenseType
                          )?.trim()
                        : activeBranch === LICENSE_BRANCH_TYPE.CERTIFICATION
                          ? (currentLicense?.boardCertification === 'Other'
                              ? currentLicense?.otherBoardCertification
                              : currentLicense?.boardCertification
                            )?.trim()
                          : currentLicense?.nursingCertification?.trim();

                    const slotPrefix =
                      activeBranch === LICENSE_BRANCH_TYPE.CERTIFICATION
                        ? 'Certification'
                        : activeBranch === LICENSE_BRANCH_TYPE.NURSING
                          ? 'Nursing_Certification'
                          : 'License';

                    const computedSlotName = specificLicenseName
                      ? `${slotPrefix}_${specificLicenseName}`
                      : `${slotPrefix}_${licenseIndex + 1}`;

                    const resolvedUcDocumentType =
                      activeBranch === LICENSE_BRANCH_TYPE.CERTIFICATION
                        ? 'Certification'
                        : activeBranch === LICENSE_BRANCH_TYPE.NURSING
                          ? 'NursingCertification'
                          : 'LaraLicense';

                    return (
                      <PdfDropzone
                        label="Upload License / Certificate PDF"
                        ucDocumentType={resolvedUcDocumentType}
                        childItemKey={`license-${licenseIndex + 1}`}
                        documentSlotName={computedSlotName}
                        required
                        attachedFile={field.value}
                        expirationDate={currentLicense?.expirationDate ?? ''}
                        onFileSelect={(nextFile) => field.onChange(nextFile)}
                        onFileRemove={() => field.onChange(null)}
                        onExpirationDateChange={(nextDate) => {
                          setValue(
                            `licenses.${licenseIndex}.expirationDate`,
                            nextDate,
                            { shouldDirty: true, shouldValidate: true },
                          );
                          setValue(
                            `licenses.${licenseIndex}.status`,
                            computeLicenseStatusFromExpiration(nextDate),
                            { shouldDirty: true },
                          );
                        }}
                        errorMessage={
                          fieldState.error?.message ??
                          errors.licenses?.[licenseIndex]?.expirationDate?.message
                        }
                        className="bg-surface"
                      />
                    );
                  }}
                />
              </div>
            );
          })}
        </div>

        <button
          type="button"
          onClick={() => appendLicense(createEmptyLicenseRecord())}
          className="w-full h-11 rounded-md border border-dashed border-border hover:border-primary hover:bg-primary-subtle/40 text-on-primary-subtle font-label text-label-lg inline-flex items-center justify-center gap-xs transition-colors duration-150"
        >
          <Plus className="size-4.5" aria-hidden="true" />
          <span>Add License or Certification</span>
        </button>
      </section>

      {/* Card 2: Professional Background, Specialties & Languages */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle">
          <h2 className="font-headline text-headline-lg text-on-surface">
            Professional Background, Specialties &amp; Languages
          </h2>
          <p className="font-body text-body-sm text-on-surface-muted">
            Behavioral health focus areas, spoken languages, and cultural
            competency training for MDHHS provider matching.
          </p>
        </header>

        <div className="grid grid-cols-1 md:grid-cols-2 gap-3.5">
          <Controller
            control={control}
            name="specialties"
            render={({ field, fieldState }) => (
              <TagCombobox
                label="Specialties"
                required
                options={specialtyOptions}
                selectedValues={field.value}
                onChange={(nextSpecialties) => {
                  field.onChange(nextSpecialties);
                  if (!nextSpecialties.includes('Other')) {
                    setValue('otherSpecialty', '', { shouldDirty: true });
                  }
                }}
                placeholder="Search and add specialties..."
                errorMessage={fieldState.error?.message}
              />
            )}
          />

          <Controller
            control={control}
            name="languagesSpoken"
            render={({ field, fieldState }) => (
              <TagCombobox
                label="Languages Spoken"
                required
                chipTone="neutral"
                options={languageOptions}
                selectedValues={field.value}
                onChange={field.onChange}
                placeholder="Search languages to add..."
                errorMessage={fieldState.error?.message}
              />
            )}
          />

          <ConditionalPanel
            isVisible={hasOtherSpecialty}
            tone={CONDITIONAL_PANEL_TONE.INFO}
            className="md:col-span-2"
          >
            <FormInput
              label="Other Specialty"
              required
              placeholder="e.g., Trauma-Focused CBT (TF-CBT)"
              errorMessage={errors.otherSpecialty?.message}
              {...register('otherSpecialty')}
            />
          </ConditionalPanel>

          {/* Cultural Competency Training */}
          <div className="col-span-full pt-4 border-t border-border-subtle grid grid-cols-1 lg:grid-cols-3 gap-4 items-start">
            <div className="lg:col-span-1 flex flex-col gap-1.5">
              <span className="font-label text-label-lg text-on-surface leading-snug">
                Have you been trained in cultural competency?{' '}
                <span className="text-error">*</span>
              </span>
              <div
                role="radiogroup"
                aria-label="Have you been trained in cultural competency?"
                className="inline-grid grid-cols-2 w-full sm:w-50 h-9.5 p-1 rounded-md border border-border bg-surface-input gap-1"
              >
                <button
                  type="button"
                  role="radio"
                  aria-checked={culturalCompetencyTrained === YES_NO_CHOICE.YES}
                  onClick={() =>
                    setValue('culturalCompetencyTrained', YES_NO_CHOICE.YES, {
                      shouldDirty: true,
                      shouldValidate: true,
                    })
                  }
                  className={[
                    'rounded-xs font-label text-label-md transition-colors duration-150 flex items-center justify-center focus:outline-none focus-visible:ring-2 focus-visible:ring-primary',
                    culturalCompetencyTrained === YES_NO_CHOICE.YES
                      ? 'bg-primary text-white shadow-xs'
                      : 'text-on-surface-muted hover:text-on-surface',
                  ].join(' ')}
                >
                  Yes
                </button>
                <button
                  type="button"
                  role="radio"
                  aria-checked={culturalCompetencyTrained === YES_NO_CHOICE.NO}
                  onClick={() => {
                    setValue('culturalCompetencyTrained', YES_NO_CHOICE.NO, {
                      shouldDirty: true,
                      shouldValidate: true,
                    });
                    setValue('culturalCompetencyDetails', '', {
                      shouldDirty: true,
                    });
                  }}
                  className={[
                    'rounded-xs font-label text-label-md transition-colors duration-150 flex items-center justify-center focus:outline-none focus-visible:ring-2 focus-visible:ring-primary',
                    culturalCompetencyTrained === YES_NO_CHOICE.NO
                      ? 'bg-primary text-white shadow-xs'
                      : 'text-on-surface-muted hover:text-on-surface',
                  ].join(' ')}
                >
                  No
                </button>
              </div>
            </div>

            {culturalCompetencyTrained === YES_NO_CHOICE.YES && (
              <div className="lg:col-span-2 flex flex-col gap-1.5">
                <label
                  htmlFor="cultural-competency-details"
                  className="font-label text-label-lg text-on-surface leading-snug"
                >
                  Cultural Competency Training Details{' '}
                  <span className="text-error">*</span>
                </label>
                <textarea
                  id="cultural-competency-details"
                  rows={3}
                  placeholder="Describe completed cultural and linguistic competency CEUs or training..."
                  className="p-3 rounded-md border border-border bg-surface-input text-body-md text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                  {...register('culturalCompetencyDetails')}
                />
                {errors.culturalCompetencyDetails?.message && (
                  <p role="alert" className="font-body text-body-sm text-error">
                    {errors.culturalCompetencyDetails.message}
                  </p>
                )}
              </div>
            )}
          </div>
        </div>
      </section>

      {/* Card 3: Liability & Malpractice Insurance (Single Authoritative Section) */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle">
          <h2 className="font-headline text-headline-lg text-on-surface">
            Liability &amp; Malpractice Insurance
          </h2>
          <p className="font-body text-body-sm text-on-surface-muted">
            Verify $1M per occurrence general/professional liability and current
            malpractice insurance coverage.
          </p>
        </header>

        {/* Block A: Certificate of Liability */}
        <Controller
          control={control}
          name="coiPdf"
          render={({ field, fieldState }) => (
            <ExpandableVerificationUploadCard
              id="practitioner-coi-checkbox"
              documentCategory="CvoApplication"
              label="Certificate of Liability *"
              helperText="General Liability, Professional Liability (Required $1 Million Per Occurrence)"
              checked={Boolean(certificateOfLiabilityChecked)}
              onCheckedChange={(checked) =>
                setValue('certificateOfLiabilityChecked', checked, {
                  shouldDirty: true,
                  shouldValidate: true,
                })
              }
              attachedFile={field.value}
              expirationDate={coiExpirationDate}
              onFileSelect={(nextFile) => field.onChange(nextFile)}
              onFileRemove={() => field.onChange(null)}
              onExpirationDateChange={(nextDate) =>
                setValue('coiExpirationDate', nextDate, {
                  shouldDirty: true,
                })
              }
              pdfLabel="Certificate of Liability PDF"
              requirementTag="Required"
              errorMessage={
                fieldState.error?.message ?? errors.coiExpirationDate?.message
              }
            />
          )}
        />

        {/* Block B: Current Malpractice Insurance Coverage (Authoritative) */}
        <div className="pt-md border-t border-border-subtle flex flex-col gap-md">
          <div className="flex flex-wrap items-center justify-between gap-md">
            <div className="flex flex-wrap items-center gap-sm">
              <span className="font-label text-label-lg text-on-surface">
                Current Malpractice Insurance Coverage?{' '}
                <span className="text-error">*</span>
              </span>
              <StatusBadge
                variant={BADGE_VARIANT.NEUTRAL}
                label="Selecting 'No' switches to Required Explanation"
              />
            </div>

            <div
              className="inline-flex p-xs rounded-md bg-neutral border border-border gap-xs"
              role="radiogroup"
              aria-label="Current Malpractice Insurance Coverage"
            >
              <button
                type="button"
                onClick={() => {
                  setValue('currentMalpracticeCoverage', YES_NO_CHOICE.YES, {
                    shouldDirty: true,
                  });
                  setValue('malpracticeNoExplanation', '', {
                    shouldDirty: true,
                  });
                }}
                className={
                  currentMalpracticeCoverage === YES_NO_CHOICE.YES
                    ? 'h-8 px-md rounded-sm bg-primary text-on-primary font-label text-label-md transition-colors duration-150'
                    : 'h-8 px-md rounded-sm text-on-surface-muted hover:bg-surface-subtle font-label text-label-md transition-colors duration-150'
                }
              >
                Yes
              </button>
              <button
                type="button"
                onClick={() => {
                  setValue('currentMalpracticeCoverage', YES_NO_CHOICE.NO, {
                    shouldDirty: true,
                  });
                  setValue('malpracticePdf', null, { shouldDirty: true });
                  setValue('malpracticeExpirationDate', '', {
                    shouldDirty: true,
                  });
                }}
                className={
                  currentMalpracticeCoverage === YES_NO_CHOICE.NO
                    ? 'h-8 px-md rounded-sm bg-primary text-on-primary font-label text-label-md transition-colors duration-150'
                    : 'h-8 px-md rounded-sm text-on-surface-muted hover:bg-surface-subtle font-label text-label-md transition-colors duration-150'
                }
              >
                No
              </button>
            </div>
          </div>

          <ConditionalPanel
            isVisible={currentMalpracticeCoverage === YES_NO_CHOICE.YES}
            tone={CONDITIONAL_PANEL_TONE.INFO}
          >
            <Controller
              control={control}
              name="malpracticePdf"
              render={({ field, fieldState }) => (
                <PdfDropzone
                  label="Current Malpractice Insurance Coverage PDF"
                  required
                  attachedFile={field.value}
                  expirationDate={malpracticeExpirationDate}
                  onFileSelect={(nextFile) => field.onChange(nextFile)}
                  onFileRemove={() => field.onChange(null)}
                  onExpirationDateChange={(nextDate) =>
                    setValue('malpracticeExpirationDate', nextDate, {
                      shouldDirty: true,
                    })
                  }
                  errorMessage={
                    fieldState.error?.message ??
                    errors.malpracticeExpirationDate?.message
                  }
                  className="bg-surface"
                />
              )}
            />
          </ConditionalPanel>

          <ConditionalPanel
            isVisible={currentMalpracticeCoverage === YES_NO_CHOICE.NO}
            tone={CONDITIONAL_PANEL_TONE.WARNING}
          >
            <div className="flex flex-col gap-xs">
              <label
                htmlFor="malpractice-no-explanation"
                className="font-label text-label-lg text-on-warning-subtle"
              >
                Explanation — Why no current malpractice coverage{' '}
                <span className="text-error">*</span>
              </label>
              <textarea
                id="malpractice-no-explanation"
                rows={3}
                placeholder="Provide detailed explanation for lack of current malpractice coverage..."
                className="p-md rounded-md border border-border bg-surface-input text-body-md text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                {...register('malpracticeNoExplanation')}
              />
              {errors.malpracticeNoExplanation?.message && (
                <p role="alert" className="font-body text-body-sm text-error">
                  {errors.malpracticeNoExplanation.message}
                </p>
              )}
            </div>
          </ConditionalPanel>
        </div>
      </section>
    </div>
  );
}
