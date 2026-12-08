import { useState } from 'react';
import {
  Controller,
  useFieldArray,
  useFormContext,
  useWatch,
} from 'react-hook-form';
import { Building2, Download, MapPin, Plus, Trash2, Users } from 'lucide-react';
import {
  Button,
  ConditionalPanel,
  FormInput,
  FormSelect,
  StatusBadge,
  TagCombobox,
} from '../../../components/ui';
import {
  LANGUAGES_SPOKEN_OPTIONS,
  US_STATE_OPTIONS,
} from '../../../constants/practitionerCatalogs';
import {
  ORG_CONTACT_ROLE_OPTIONS,
  ORG_SPECIALTY_OPTIONS,
} from '../../../constants/organizationCatalogs';
import {
  BADGE_VARIANT,
  BUTTON_SIZE,
  BUTTON_VARIANT,
  CONDITIONAL_PANEL_TONE,
} from '../../../types/constants';
import { YES_NO_CHOICE } from '../../practitioners/wizard/practitionerSchema';
import {
  createEmptyOrgContact,
  type OrganizationWizardFormValues,
} from './organizationSchema';

export function Step1OrgIdentityContacts() {
  const {
    register,
    control,
    getValues,
    setValue,
    formState: { errors },
  } = useFormContext<OrganizationWizardFormValues>();

  const [pullNotice, setPullNotice] = useState<string | null>(null);

  const culturalCompetencyTrained = useWatch({
    control,
    name: 'culturalCompetencyTrained',
  });
  const hasSpecialtyKnownFor = useWatch({
    control,
    name: 'hasSpecialtyKnownFor',
  });
  const specialties = useWatch({
    control,
    name: 'specialties',
  });
  const salesforceProfileId = useWatch({
    control,
    name: 'salesforceProfileId',
  });

  const {
    fields: contactFields,
    append: appendContact,
    remove: removeContact,
  } = useFieldArray({
    control,
    name: 'contacts',
  });

  const showOtherSpecialty =
    Boolean(hasSpecialtyKnownFor) &&
    Array.isArray(specialties) &&
    specialties.includes('Other (Specify)');

  const handlePullSalesforceProfile = () => {
    const profileIdValue = (getValues('salesforceProfileId') || '').trim();
    if (!profileIdValue) {
      setPullNotice('Enter a Salesforce Account/Profile ID first to pull.');
      return;
    }
    if (!getValues('legalOrganizationName').trim()) {
      setValue(
        'legalOrganizationName',
        'Detroit Community Behavioral Network',
        { shouldDirty: true },
      );
    }
    if (!getValues('taxId').trim()) {
      setValue('taxId', '38-4120987', { shouldDirty: true });
    }
    if (!getValues('orgNpi').trim()) {
      setValue('orgNpi', '1780912345', { shouldDirty: true });
    }
    setPullNotice(
      `Pulled latest Salesforce metadata for ${profileIdValue} into editable fields.`,
    );
  };

  return (
    <div className="space-y-6">
      <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-6 shadow-xs">
        <div className="mb-5 flex flex-wrap items-start justify-between gap-3 border-b border-[#E2E8F0] pb-4">
          <div className="flex items-start gap-3">
            <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-[#EFF4FF] text-[#155EEF]">
              <Building2 className="h-5 w-5" aria-hidden="true" />
            </div>
            <div>
              <h2 className="text-[18px] font-semibold text-[#0F172A]">
                Organization Identity &amp; Enrollment Attributes
              </h2>
              <p className="text-[13px] text-[#64748B]">
                Legal entity identifiers, federal/state program participation,
                cultural competency, and specialty capabilities.
              </p>
            </div>
          </div>
          <StatusBadge
            variant={BADGE_VARIANT.INFO}
            label="Step 1 of 6"
          />
        </div>

        <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
          <FormInput
            label="Legal Organization Name"
            required
            placeholder="e.g., Great Lakes Behavioral Health Network, Inc."
            errorMessage={errors.legalOrganizationName?.message}
            {...register('legalOrganizationName')}
          />

          <div>
            <label className="mb-1.5 block text-[12px] font-semibold text-[#475569]">
              Salesforce Account / Profile ID
            </label>
            <div className="flex items-center gap-2">
              <input
                type="text"
                placeholder="001t000000..."
                className="h-10 w-full rounded-lg border border-[#CBD5E1] bg-[#FFFFFF] px-3 font-mono text-[13px] text-[#0F172A] transition-colors focus:border-[#155EEF] focus:ring-2 focus:ring-[#155EEF]/15 focus:outline-none"
                {...register('salesforceProfileId')}
              />
              <Button
                type="button"
                variant={BUTTON_VARIANT.SECONDARY}
                size={BUTTON_SIZE.MD}
                leftIcon={<Download className="h-4 w-4" aria-hidden="true" />}
                onClick={handlePullSalesforceProfile}
              >
                Pull
              </Button>
            </div>
            {pullNotice ? (
              <p className="mt-1 text-[12px] text-[#155EEF]">{pullNotice}</p>
            ) : salesforceProfileId ? (
              <p className="mt-1 text-[12px] text-[#64748B]">
                Linked to Salesforce ID <span className="font-mono">{salesforceProfileId}</span>
              </p>
            ) : null}
          </div>

          <FormInput
            label="Tax ID # (EIN)"
            required
            isMonospace
            isTabular
            placeholder="38-1234567"
            helperText="Exactly 9 numeric digits (dashes optional)."
            errorMessage={errors.taxId?.message}
            {...register('taxId')}
          />

          <FormInput
            label="Organization Type-2 NPI"
            isMonospace
            isTabular
            placeholder="1234567890"
            helperText="10-digit Organizational NPI for institutional billing."
            errorMessage={errors.orgNpi?.message}
            {...register('orgNpi')}
          />

          <FormInput
            label="Group / Network Affiliation"
            placeholder="e.g., Region 4 PIHP Network"
            errorMessage={errors.groupAffiliation?.message}
            {...register('groupAffiliation')}
          />

          <FormInput
            label="Website"
            type="url"
            placeholder="https://organization.org"
            errorMessage={errors.website?.message}
            {...register('website')}
          />

          <FormInput
            label="Primary Organization Email"
            type="email"
            required
            placeholder="credentialing@organization.org"
            errorMessage={errors.primaryEmail?.message}
            {...register('primaryEmail')}
          />

          <div>
            <label className="mb-1.5 block text-[12px] font-semibold text-[#475569]">
              Cultural Competency Training Completed?
            </label>
            <div className="inline-flex rounded-lg border border-[#CBD5E1] bg-[#F8FAFC] p-1">
              {[
                { value: YES_NO_CHOICE.YES, label: 'Yes' },
                { value: YES_NO_CHOICE.NO, label: 'No' },
              ].map((optionItem) => {
                const isSelected = culturalCompetencyTrained === optionItem.value;
                return (
                  <button
                    key={optionItem.value}
                    type="button"
                    onClick={() =>
                      setValue('culturalCompetencyTrained', optionItem.value, {
                        shouldDirty: true,
                        shouldValidate: true,
                      })
                    }
                    className={`rounded-md px-4 py-1.5 text-[13px] font-medium transition-colors ${
                      isSelected
                        ? 'bg-[#155EEF] text-[#FFFFFF] shadow-xs'
                        : 'text-[#475569] hover:text-[#0F172A]'
                    }`}
                  >
                    {optionItem.label}
                  </button>
                );
              })}
            </div>
          </div>
        </div>

        <div className="mt-5">
          <Controller
            control={control}
            name="languagesSpoken"
            render={({ field }) => (
              <TagCombobox
                label="Languages Spoken Across Organization"
                required
                options={LANGUAGES_SPOKEN_OPTIONS}
                selectedValues={field.value}
                onChange={field.onChange}
                placeholder="Search and select supported languages..."
                errorMessage={errors.languagesSpoken?.message}
              />
            )}
          />
        </div>

        <div className="mt-5 grid grid-cols-1 gap-3 sm:grid-cols-2">
          <label className="flex cursor-pointer items-center justify-between rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 hover:border-[#CBD5E1]">
            <div>
              <p className="text-[13px] font-semibold text-[#0F172A]">
                Medicaid Enrolled
              </p>
              <p className="text-[12px] text-[#64748B]">
                Active CHAMPS / Michigan Medicaid enrollment
              </p>
            </div>
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-[#CBD5E1] text-[#155EEF] focus:ring-[#155EEF]"
              {...register('medicaidEnrolled')}
            />
          </label>

          <label className="flex cursor-pointer items-center justify-between rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 hover:border-[#CBD5E1]">
            <div>
              <p className="text-[13px] font-semibold text-[#0F172A]">
                Medicare Enrolled
              </p>
              <p className="text-[12px] text-[#64748B]">
                Institutional Medicare Part A/B certification
              </p>
            </div>
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-[#CBD5E1] text-[#155EEF] focus:ring-[#155EEF]"
              {...register('medicareEnrolled')}
            />
          </label>

          <label className="flex cursor-pointer items-center justify-between rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 hover:border-[#CBD5E1]">
            <div>
              <p className="text-[13px] font-semibold text-[#0F172A]">
                Interpretation Services Offered
              </p>
              <p className="text-[12px] text-[#64748B]">
                ASL and multi-lingual medical interpretation
              </p>
            </div>
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-[#CBD5E1] text-[#155EEF] focus:ring-[#155EEF]"
              {...register('interpretationServicesOffered')}
            />
          </label>

          <label className="flex cursor-pointer items-center justify-between rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 hover:border-[#CBD5E1]">
            <div>
              <p className="text-[13px] font-semibold text-[#0F172A]">
                Is the organization accredited?
              </p>
              <p className="text-[12px] text-[#64748B]">
                Synchronized with Step 3 Accreditation section
              </p>
            </div>
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-[#CBD5E1] text-[#155EEF] focus:ring-[#155EEF]"
              {...register('isAccredited')}
            />
          </label>
        </div>

        <div className="mt-5 space-y-3 border-t border-[#E2E8F0] pt-4">
          <label className="inline-flex cursor-pointer items-center gap-2.5 text-[13px] font-semibold text-[#0F172A]">
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-[#CBD5E1] text-[#155EEF] focus:ring-[#155EEF]"
              {...register('hasSpecialtyKnownFor')}
            />
            Please indicate if you have a specialty known for
          </label>

          <ConditionalPanel
            isVisible={Boolean(hasSpecialtyKnownFor)}
            tone={CONDITIONAL_PANEL_TONE.INFO}
            title="Clinical Specialties"
          >
            <div className="space-y-4">
              <Controller
                control={control}
                name="specialties"
                render={({ field }) => (
                  <TagCombobox
                    label="Specialties"
                    required
                    options={ORG_SPECIALTY_OPTIONS}
                    selectedValues={field.value}
                    onChange={field.onChange}
                    placeholder="Select organization specialties..."
                    errorMessage={errors.specialties?.message}
                  />
                )}
              />

              <ConditionalPanel
                isVisible={showOtherSpecialty}
                tone={CONDITIONAL_PANEL_TONE.INFO}
                title="Other Specialty Specification"
              >
                <FormInput
                  label="Other (Specify)"
                  required
                  placeholder="Describe specialized clinical focus..."
                  errorMessage={errors.otherSpecialty?.message}
                  {...register('otherSpecialty')}
                />
              </ConditionalPanel>
            </div>
          </ConditionalPanel>
        </div>
      </div>

      {/* Primary Office Address & Phones */}
      <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-6 shadow-xs">
        <div className="mb-5 flex items-start gap-3 border-b border-[#E2E8F0] pb-4">
          <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-[#ECFEFF] text-[#0E7490]">
            <MapPin className="h-5 w-5" aria-hidden="true" />
          </div>
          <div>
            <h2 className="text-[18px] font-semibold text-[#0F172A]">
              Primary Office Address &amp; Telecommunications
            </h2>
            <p className="text-[13px] text-[#64748B]">
              Corporate headquarters and administrative mailing address for
              MDHHS notices.
            </p>
          </div>
        </div>

        <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
          <FormInput
            label="Street Address Line 1"
            required
            placeholder="707 W. Milwaukee Ave"
            errorMessage={errors.officeAddress?.street1?.message}
            {...register('officeAddress.street1')}
          />

          <FormInput
            label="Street Address Line 2"
            placeholder="Suite 400"
            errorMessage={errors.officeAddress?.street2?.message}
            {...register('officeAddress.street2')}
          />

          <FormInput
            label="City"
            required
            placeholder="Detroit"
            errorMessage={errors.officeAddress?.city?.message}
            {...register('officeAddress.city')}
          />

          <FormSelect
            label="State"
            required
            options={US_STATE_OPTIONS}
            errorMessage={errors.officeAddress?.state?.message}
            {...register('officeAddress.state')}
          />

          <FormInput
            label="Zipcode"
            required
            isMonospace
            isTabular
            placeholder="48202"
            errorMessage={errors.officeAddress?.zipcode?.message}
            {...register('officeAddress.zipcode')}
          />

          <FormInput
            label="County"
            placeholder="Wayne"
            errorMessage={errors.officeAddress?.county?.message}
            {...register('officeAddress.county')}
          />

          <FormInput
            label="Primary Office Phone"
            isTabular
            placeholder="(313) 555-0100"
            errorMessage={errors.officePhone?.message}
            {...register('officePhone')}
          />

          <FormInput
            label="Secondary Phone"
            isTabular
            placeholder="(313) 555-0140"
            errorMessage={errors.officeSecondaryPhone?.message}
            {...register('officeSecondaryPhone')}
          />

          <FormInput
            label="Office Fax"
            isTabular
            placeholder="(313) 555-0199"
            errorMessage={errors.officeFax?.message}
            {...register('officeFax')}
          />
        </div>
      </div>

      {/* Credentialing Contacts */}
      <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-6 shadow-xs">
        <div className="mb-5 flex flex-wrap items-center justify-between gap-3 border-b border-[#E2E8F0] pb-4">
          <div className="flex items-start gap-3">
            <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-[#EFF4FF] text-[#155EEF]">
              <Users className="h-5 w-5" aria-hidden="true" />
            </div>
            <div>
              <h2 className="text-[18px] font-semibold text-[#0F172A]">
                Organization Contacts &amp; Key Personnel
              </h2>
              <p className="text-[13px] text-[#64748B]">
                Add Primary Contact, Compliance Officer, Recipient Rights
                Officer, or Credentialing contacts.
              </p>
            </div>
          </div>

          <Button
            type="button"
            variant={BUTTON_VARIANT.SECONDARY}
            size={BUTTON_SIZE.SM}
            leftIcon={<Plus className="h-4 w-4" aria-hidden="true" />}
            onClick={() => appendContact(createEmptyOrgContact())}
          >
            Add Contact
          </Button>
        </div>

        <div className="space-y-4">
          {contactFields.map((contactField, contactIndex) => {
            const contactErrors = errors.contacts?.[contactIndex];
            return (
              <div
                key={contactField.id}
                className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-4"
              >
                <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
                  <div className="flex items-center gap-2">
                    <span className="text-[13px] font-semibold text-[#0F172A]">
                      Contact #{contactIndex + 1}
                    </span>
                    <Controller
                      control={control}
                      name={`contacts.${contactIndex}.isPrimary`}
                      render={({ field }) => (
                        <button
                          type="button"
                          onClick={() => field.onChange(!field.value)}
                          className="inline-flex items-center"
                          title="Toggle Primary Contact designation"
                        >
                          <StatusBadge
                            variant={
                              field.value
                                ? BADGE_VARIANT.INFO
                                : BADGE_VARIANT.NEUTRAL
                            }
                            label={
                              field.value
                                ? 'Primary Contact'
                                : 'Mark as Primary'
                            }
                          />
                        </button>
                      )}
                    />
                  </div>

                  {contactFields.length > 1 ? (
                    <Button
                      type="button"
                      variant={BUTTON_VARIANT.GHOST}
                      size={BUTTON_SIZE.SM}
                      leftIcon={
                        <Trash2 className="h-4 w-4 text-[#DC2626]" aria-hidden="true" />
                      }
                      onClick={() => removeContact(contactIndex)}
                    >
                      Remove
                    </Button>
                  ) : null}
                </div>

                <div className="grid grid-cols-1 gap-4 md:grid-cols-3">
                  <FormInput
                    label="First Name"
                    required
                    placeholder="First name"
                    errorMessage={contactErrors?.firstName?.message}
                    {...register(`contacts.${contactIndex}.firstName`)}
                  />
                  <FormInput
                    label="Last Name"
                    required
                    placeholder="Last name"
                    errorMessage={contactErrors?.lastName?.message}
                    {...register(`contacts.${contactIndex}.lastName`)}
                  />
                  <FormSelect
                    label="Organization Role"
                    required
                    options={ORG_CONTACT_ROLE_OPTIONS}
                    errorMessage={contactErrors?.role?.message}
                    {...register(`contacts.${contactIndex}.role`)}
                  />
                  <FormInput
                    label="Email Address"
                    type="email"
                    required
                    placeholder="contact@organization.org"
                    errorMessage={contactErrors?.email?.message}
                    {...register(`contacts.${contactIndex}.email`)}
                  />
                  <FormInput
                    label="Direct Phone"
                    isTabular
                    placeholder="(313) 555-0102"
                    errorMessage={contactErrors?.phone?.message}
                    {...register(`contacts.${contactIndex}.phone`)}
                  />
                </div>
              </div>
            );
          })}
        </div>
      </div>
    </div>
  );
}
