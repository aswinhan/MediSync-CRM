import { useFieldArray, useFormContext, useWatch } from 'react-hook-form';
import {
  Building2,
  ClipboardList,
  GraduationCap,
  Plus,
  Trash2,
} from 'lucide-react';
import {
  Button,
  FormDatePicker,
  FormInput,
  FormSelect,
  StatusBadge,
} from '../../../components/ui';
import {
  DEGREE_OPTIONS,
  TRAINING_SPECIALTY_OPTIONS,
  TRAINING_TYPE_OPTIONS,
} from '../../../constants/practitionerCatalogs';
import { BADGE_VARIANT, BUTTON_SIZE, BUTTON_VARIANT } from '../../../types/constants';
import type { PractitionerWizardFormValues } from './practitionerSchema';

export function Step2EducationTraining() {
  const {
    register,
    control,
    setValue,
    formState: { errors },
  } = useFormContext<PractitionerWizardFormValues>();

  const hasEducationRecords = useWatch({
    control,
    name: 'hasEducationRecords',
  });
  const hasPostGradTraining = useWatch({
    control,
    name: 'hasPostGradTraining',
  });
  const hasHospitalAffiliations = useWatch({
    control,
    name: 'hasHospitalAffiliations',
  });
  const watchedTrainings = useWatch({
    control,
    name: 'trainingRecords',
  });
  const watchedAffiliations = useWatch({
    control,
    name: 'hospitalAffiliations',
  });

  const {
    fields: educationFields,
    append: appendEducation,
    remove: removeEducation,
  } = useFieldArray({
    control,
    name: 'educationRecords',
  });

  const {
    fields: trainingFields,
    append: appendTraining,
    remove: removeTraining,
  } = useFieldArray({
    control,
    name: 'trainingRecords',
  });

  const {
    fields: affiliationFields,
    append: appendAffiliation,
    remove: removeAffiliation,
  } = useFieldArray({
    control,
    name: 'hospitalAffiliations',
  });

  function handleAddEducation() {
    if (!hasEducationRecords) {
      setValue('hasEducationRecords', true, { shouldDirty: true });
    }
    appendEducation({
      degree: '',
      graduationDate: '',
      institutionName: '',
      institutionAddress: '',
    });
  }

  function handleAddTraining() {
    if (!hasPostGradTraining) {
      setValue('hasPostGradTraining', true, { shouldDirty: true });
    }
    appendTraining({
      trainingType: '',
      specialty: '',
      hospitalName: '',
      hospitalAddress: '',
      startDate: '',
      endDate: '',
    });
  }

  function handleAddAffiliation() {
    if (!hasHospitalAffiliations) {
      setValue('hasHospitalAffiliations', true, { shouldDirty: true });
    }
    appendAffiliation({
      hospitalName: '',
      hospitalAddress: '',
      membershipCategory: '',
      isCurrent: false,
      startDate: '',
      endDate: '',
    });
  }

  return (
    <div className="space-y-4">
      {/* Card 1: Education */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle flex flex-wrap items-center justify-between gap-md">
          <div>
            <h2 className="font-headline text-headline-lg text-on-surface">
              Education
            </h2>
            <p className="font-body text-body-sm text-on-surface-muted">
              Add degrees from accredited colleges, universities, or programs.
            </p>
          </div>

          <label className="inline-flex items-center gap-sm cursor-pointer select-none">
            <span className="font-label text-label-lg text-on-surface">
              Has Education Records
            </span>
            <input
              type="checkbox"
              className="sr-only peer"
              {...register('hasEducationRecords', {
                onChange: (event) => {
                  const isChecked = (event.target as HTMLInputElement).checked;
                  if (isChecked && educationFields.length === 0) {
                    appendEducation({
                      degree: '',
                      graduationDate: '',
                      institutionName: '',
                      institutionAddress: '',
                    });
                  }
                },
              })}
            />
            <span className="relative inline-flex w-[44px] h-[24px] rounded-full bg-border peer-checked:bg-primary transition-colors duration-150 after:content-[''] after:absolute after:top-[2px] after:left-[2px] after:w-[20px] after:h-[20px] after:rounded-full after:bg-surface after:transition-transform after:duration-150 peer-checked:after:translate-x-[20px]" />
          </label>
        </header>

        {hasEducationRecords && educationFields.length > 0 ? (
          <>
            <div className="flex flex-col gap-md">
              {educationFields.map((educationField, recordIndex) => (
                <div
                  key={educationField.id}
                  className="rounded-lg border border-border-subtle bg-surface-subtle p-4 space-y-3.5"
                >
                  <div className="flex items-center justify-between gap-sm pb-2.5 border-b border-border-subtle">
                    <span className="font-headline text-headline-md text-on-surface">
                      Education #{recordIndex + 1}
                    </span>
                    <button
                      type="button"
                      onClick={() => {
                        removeEducation(recordIndex);
                        if (educationFields.length <= 1) {
                          setValue('hasEducationRecords', false, {
                            shouldDirty: true,
                          });
                        }
                      }}
                      aria-label={`Remove Education #${recordIndex + 1}`}
                      className="inline-flex items-center justify-center w-[32px] h-[32px] rounded-md text-on-surface-muted hover:text-error hover:bg-error-subtle transition-colors duration-150"
                    >
                      <Trash2 className="h-[18px] w-[18px]" aria-hidden="true" />
                    </button>
                  </div>

                  <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-3.5">
                    <FormSelect
                      label="Degree"
                      required
                      options={DEGREE_OPTIONS}
                      placeholder="Select degree..."
                      errorMessage={
                        errors.educationRecords?.[recordIndex]?.degree?.message
                      }
                      {...register(`educationRecords.${recordIndex}.degree`)}
                    />

                    <FormDatePicker
                      label="Graduation Date"
                      required
                      placeholder="YYYY-MM-DD"
                      errorMessage={
                        errors.educationRecords?.[recordIndex]?.graduationDate
                          ?.message
                      }
                      {...register(
                        `educationRecords.${recordIndex}.graduationDate`,
                      )}
                    />

                    <FormInput
                      label="College / University / Program Name"
                      required
                      placeholder="e.g., Eastern Michigan University"
                      errorMessage={
                        errors.educationRecords?.[recordIndex]?.institutionName
                          ?.message
                      }
                      {...register(
                        `educationRecords.${recordIndex}.institutionName`,
                      )}
                    />

                    <FormInput
                      label="College / University / Program Address"
                      required
                      placeholder="e.g., Ypsilanti, MI 48197"
                      errorMessage={
                        errors.educationRecords?.[recordIndex]
                          ?.institutionAddress?.message
                      }
                      {...register(
                        `educationRecords.${recordIndex}.institutionAddress`,
                      )}
                    />
                  </div>
                </div>
              ))}
            </div>

            <button
              type="button"
              onClick={handleAddEducation}
              className="w-full h-[44px] rounded-md border border-dashed border-border hover:border-primary hover:bg-primary-subtle/40 text-on-primary-subtle font-label text-label-lg inline-flex items-center justify-center gap-xs transition-colors duration-150"
            >
              <Plus className="h-[18px] w-[18px]" aria-hidden="true" />
              <span>Add Another Education Record</span>
            </button>
          </>
        ) : (
          <div className="rounded-lg border border-dashed border-border bg-neutral p-lg flex flex-col items-center justify-center gap-sm text-center">
            <GraduationCap
              className="h-7 w-7 text-on-surface-muted"
              aria-hidden="true"
            />
            <p className="font-body text-body-md text-on-surface-muted">
              No education records added
            </p>
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              size={BUTTON_SIZE.SM}
              onClick={handleAddEducation}
            >
              + Add Education Record
            </Button>
          </div>
        )}
      </section>

      {/* Card 2: Post-Graduate Medical Training */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle flex flex-wrap items-center justify-between gap-md">
          <div>
            <h2 className="font-headline text-headline-lg text-on-surface">
              Post-Graduate Medical Training
            </h2>
            <p className="font-body text-body-sm text-on-surface-muted">
              Include internships, residencies, fellowships, or supervised
              practicums.
            </p>
          </div>

          <label className="inline-flex items-center gap-sm cursor-pointer select-none">
            <span className="font-label text-label-lg text-on-surface">
              Has Post-Graduate Training
            </span>
            <input
              type="checkbox"
              className="sr-only peer"
              {...register('hasPostGradTraining', {
                onChange: (event) => {
                  const isChecked = (event.target as HTMLInputElement).checked;
                  if (isChecked && trainingFields.length === 0) {
                    appendTraining({
                      trainingType: '',
                      specialty: '',
                      hospitalName: '',
                      hospitalAddress: '',
                      startDate: '',
                      endDate: '',
                    });
                  }
                },
              })}
            />
            <span className="relative inline-flex w-[44px] h-[24px] rounded-full bg-border peer-checked:bg-primary transition-colors duration-150 after:content-[''] after:absolute after:top-[2px] after:left-[2px] after:w-[20px] after:h-[20px] after:rounded-full after:bg-surface after:transition-transform after:duration-150 peer-checked:after:translate-x-[20px]" />
          </label>
        </header>

        {hasPostGradTraining && trainingFields.length > 0 ? (
          <>
            <div className="flex flex-col gap-md">
              {trainingFields.map((trainingField, recordIndex) => {
                const selectedType =
                  watchedTrainings?.[recordIndex]?.trainingType;
                return (
                  <div
                    key={trainingField.id}
                    className="rounded-lg border border-border-subtle bg-surface-subtle p-4 space-y-3.5"
                  >
                    <div className="flex items-center justify-between gap-sm pb-2.5 border-b border-border-subtle">
                      <span className="font-headline text-headline-md text-on-surface">
                        Training #{recordIndex + 1}
                        {selectedType ? ` — ${selectedType}` : ''}
                      </span>
                      <button
                        type="button"
                        onClick={() => {
                          removeTraining(recordIndex);
                          if (trainingFields.length <= 1) {
                            setValue('hasPostGradTraining', false, {
                              shouldDirty: true,
                            });
                          }
                        }}
                        aria-label={`Remove Training #${recordIndex + 1}`}
                        className="inline-flex items-center justify-center w-[32px] h-[32px] rounded-md text-on-surface-muted hover:text-error hover:bg-error-subtle transition-colors duration-150"
                      >
                        <Trash2
                          className="h-[18px] w-[18px]"
                          aria-hidden="true"
                        />
                      </button>
                    </div>

                    <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-3.5">
                      <FormSelect
                        label="Medical Training Type"
                        required
                        options={TRAINING_TYPE_OPTIONS}
                        placeholder="Select training type..."
                        errorMessage={
                          errors.trainingRecords?.[recordIndex]?.trainingType
                            ?.message
                        }
                        {...register(
                          `trainingRecords.${recordIndex}.trainingType`,
                        )}
                      />

                      <FormSelect
                        label="Specialty"
                        required
                        options={TRAINING_SPECIALTY_OPTIONS}
                        placeholder="Select specialty..."
                        errorMessage={
                          errors.trainingRecords?.[recordIndex]?.specialty
                            ?.message
                        }
                        {...register(
                          `trainingRecords.${recordIndex}.specialty`,
                        )}
                      />

                      <FormInput
                        label="Training Facility Name"
                        required
                        placeholder="Facility or program site name"
                        errorMessage={
                          errors.trainingRecords?.[recordIndex]?.hospitalName
                            ?.message
                        }
                        {...register(
                          `trainingRecords.${recordIndex}.hospitalName`,
                        )}
                      />

                      <FormInput
                        label="Training Facility Address"
                        required
                        placeholder="Street, city, state, ZIP"
                        errorMessage={
                          errors.trainingRecords?.[recordIndex]?.hospitalAddress
                            ?.message
                        }
                        {...register(
                          `trainingRecords.${recordIndex}.hospitalAddress`,
                        )}
                      />

                      <FormDatePicker
                        label="Training Start Date"
                        required
                        placeholder="YYYY-MM-DD"
                        errorMessage={
                          errors.trainingRecords?.[recordIndex]?.startDate
                            ?.message
                        }
                        {...register(
                          `trainingRecords.${recordIndex}.startDate`,
                        )}
                      />

                      <FormDatePicker
                        label="Training End Date"
                        required
                        placeholder="YYYY-MM-DD"
                        errorMessage={
                          errors.trainingRecords?.[recordIndex]?.endDate
                            ?.message
                        }
                        {...register(`trainingRecords.${recordIndex}.endDate`)}
                      />
                    </div>
                  </div>
                );
              })}
            </div>

            <button
              type="button"
              onClick={handleAddTraining}
              className="w-full h-[44px] rounded-md border border-dashed border-border hover:border-primary hover:bg-primary-subtle/40 text-on-primary-subtle font-label text-label-lg inline-flex items-center justify-center gap-xs transition-colors duration-150"
            >
              <Plus className="h-[18px] w-[18px]" aria-hidden="true" />
              <span>Add Another Training Record</span>
            </button>
          </>
        ) : (
          <div className="rounded-lg border border-dashed border-border bg-neutral p-lg flex flex-col items-center justify-center gap-sm text-center">
            <ClipboardList
              className="h-7 w-7 text-on-surface-muted"
              aria-hidden="true"
            />
            <p className="font-body text-body-md text-on-surface-muted">
              No post-graduate training records added
            </p>
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              size={BUTTON_SIZE.SM}
              onClick={handleAddTraining}
            >
              + Add Training Record
            </Button>
          </div>
        )}
      </section>

      {/* Card 3: Facility Affiliations */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle flex flex-wrap items-center justify-between gap-md">
          <div>
            <h2 className="font-headline text-headline-lg text-on-surface">
              Facility Affiliations
            </h2>
            <p className="font-body text-body-sm text-on-surface-muted">
              List current and past facility privileges or practice
              affiliations.
            </p>
          </div>

          <label className="inline-flex items-center gap-sm cursor-pointer select-none">
            <span className="font-label text-label-lg text-on-surface">
              Has Facility Affiliations
            </span>
            <input
              type="checkbox"
              className="sr-only peer"
              {...register('hasHospitalAffiliations', {
                onChange: (event) => {
                  const isChecked = (event.target as HTMLInputElement).checked;
                  if (isChecked && affiliationFields.length === 0) {
                    appendAffiliation({
                      hospitalName: '',
                      hospitalAddress: '',
                      membershipCategory: '',
                      isCurrent: false,
                      startDate: '',
                      endDate: '',
                    });
                  }
                },
              })}
            />
            <span className="relative inline-flex w-[44px] h-[24px] rounded-full bg-border peer-checked:bg-primary transition-colors duration-150 after:content-[''] after:absolute after:top-[2px] after:left-[2px] after:w-[20px] after:h-[20px] after:rounded-full after:bg-surface after:transition-transform after:duration-150 peer-checked:after:translate-x-[20px]" />
          </label>
        </header>

        {hasHospitalAffiliations && affiliationFields.length > 0 ? (
          <>
            <div className="flex flex-col gap-md">
              {affiliationFields.map((affiliationField, recordIndex) => {
                const isCurrentAffiliation = Boolean(
                  watchedAffiliations?.[recordIndex]?.isCurrent,
                );

                return (
                  <div
                    key={affiliationField.id}
                    className="rounded-lg border border-border-subtle bg-surface-subtle p-4 space-y-3.5"
                  >
                    <div className="flex items-center justify-between gap-sm pb-2.5 border-b border-border-subtle">
                      <div className="flex items-center gap-sm">
                        <span className="font-headline text-headline-md text-on-surface">
                          Affiliation #{recordIndex + 1}
                        </span>
                        {isCurrentAffiliation && (
                          <StatusBadge
                            variant={BADGE_VARIANT.VERIFIED}
                            label="Current Active Affiliation"
                          />
                        )}
                      </div>

                      <button
                        type="button"
                        onClick={() => {
                          removeAffiliation(recordIndex);
                          if (affiliationFields.length <= 1) {
                            setValue('hasHospitalAffiliations', false, {
                              shouldDirty: true,
                            });
                          }
                        }}
                        aria-label={`Remove Affiliation #${recordIndex + 1}`}
                        className="inline-flex items-center justify-center w-[32px] h-[32px] rounded-md text-on-surface-muted hover:text-error hover:bg-error-subtle transition-colors duration-150"
                      >
                        <Trash2
                          className="h-[18px] w-[18px]"
                          aria-hidden="true"
                        />
                      </button>
                    </div>

                    <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-3.5">
                      <FormInput
                        label="Facility Affiliation Name"
                        required
                        placeholder="Facility name"
                        errorMessage={
                          errors.hospitalAffiliations?.[recordIndex]
                            ?.hospitalName?.message
                        }
                        {...register(
                          `hospitalAffiliations.${recordIndex}.hospitalName`,
                        )}
                      />

                      <FormInput
                        label="Facility Affiliation Address"
                        required
                        placeholder="Facility address"
                        errorMessage={
                          errors.hospitalAffiliations?.[recordIndex]
                            ?.hospitalAddress?.message
                        }
                        {...register(
                          `hospitalAffiliations.${recordIndex}.hospitalAddress`,
                        )}
                      />

                      <FormInput
                        label="Category of Membership"
                        required
                        placeholder="e.g., Active Attending, Consulting Staff"
                        containerClassName="lg:col-span-2"
                        errorMessage={
                          errors.hospitalAffiliations?.[recordIndex]
                            ?.membershipCategory?.message
                        }
                        {...register(
                          `hospitalAffiliations.${recordIndex}.membershipCategory`,
                        )}
                      />

                      <div className="md:col-span-2 lg:col-span-3 xl:col-span-4 flex items-center">
                        <label className="inline-flex items-center gap-sm cursor-pointer select-none">
                          <input
                            type="checkbox"
                            className="w-4 h-4 rounded-sm border-border text-primary focus:ring-primary"
                            {...register(
                              `hospitalAffiliations.${recordIndex}.isCurrent`,
                              {
                                onChange: (event) => {
                                  const isChecked = (
                                    event.target as HTMLInputElement
                                  ).checked;
                                  if (isChecked) {
                                    setValue(
                                      `hospitalAffiliations.${recordIndex}.endDate`,
                                      '',
                                      { shouldDirty: true },
                                    );
                                  }
                                },
                              },
                            )}
                          />
                          <span className="font-label text-label-lg text-on-surface">
                            Is this affiliation current?
                          </span>
                        </label>
                      </div>

                      <FormDatePicker
                        label="Start Date of Affiliation"
                        required
                        placeholder="YYYY-MM-DD"
                        errorMessage={
                          errors.hospitalAffiliations?.[recordIndex]?.startDate
                            ?.message
                        }
                        {...register(
                          `hospitalAffiliations.${recordIndex}.startDate`,
                        )}
                      />

                      {!isCurrentAffiliation && (
                        <FormDatePicker
                          label="End Date of Affiliation"
                          required
                          placeholder="YYYY-MM-DD"
                          errorMessage={
                            errors.hospitalAffiliations?.[recordIndex]?.endDate
                              ?.message
                          }
                          {...register(
                            `hospitalAffiliations.${recordIndex}.endDate`,
                          )}
                        />
                      )}
                    </div>
                  </div>
                );
              })}
            </div>

            <button
              type="button"
              onClick={handleAddAffiliation}
              className="w-full h-[44px] rounded-md border border-dashed border-border hover:border-primary hover:bg-primary-subtle/40 text-on-primary-subtle font-label text-label-lg inline-flex items-center justify-center gap-xs transition-colors duration-150"
            >
              <Plus className="h-[18px] w-[18px]" aria-hidden="true" />
              <span>Add Another Facility Affiliation</span>
            </button>
          </>
        ) : (
          <div className="rounded-lg border border-dashed border-border bg-surface-subtle p-lg flex flex-col items-center justify-center gap-sm text-center">
            <Building2
              className="h-7 w-7 text-on-surface-muted"
              aria-hidden="true"
            />
            <p className="font-body text-body-md text-on-surface-muted">
              No facility affiliations added
            </p>
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              size={BUTTON_SIZE.SM}
              onClick={handleAddAffiliation}
            >
              + Add Facility Affiliation
            </Button>
          </div>
        )}
      </section>
    </div>
  );
}
