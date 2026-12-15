import { useEffect } from 'react';
import { Controller, useFormContext, useWatch } from 'react-hook-form';
import { AlertTriangle, CloudDownload } from 'lucide-react';
import {
  Button,
  ConditionalPanel,
  CustomCheckbox,
  FormDatePicker,
  FormInput,
  FormSelect,
} from '../../../components/ui';
import {
  normalizeUsStateCode,
  PICKLIST_CATEGORIES,
} from '../../../constants/credentialingConstants';
import { useMasterData } from '../../../hooks/useMasterData';
import {
  BUTTON_SIZE,
  BUTTON_VARIANT,
  CONDITIONAL_PANEL_TONE,
} from '../../../types/constants';
import type { PractitionerWizardFormValues } from './practitionerSchema';

export interface Step1IdentityAddressesProps {
  onPullSalesforcePrefill?: (salesforceId: string) => void;
}

export function Step1IdentityAddresses({
  onPullSalesforcePrefill,
}: Step1IdentityAddressesProps) {
  const {
    register,
    control,
    setValue,
    formState: { errors },
  } = useFormContext<PractitionerWizardFormValues>();
  const masterData = useMasterData();
  const stateOptions = masterData.options(PICKLIST_CATEGORIES.usState);

  const isMedicareProvider = useWatch({
    control,
    name: 'medicareProvider',
  });
  const isSameAsOffice = useWatch({
    control,
    name: 'sameAsOfficeAddress',
  });
  const officeAddress = useWatch({
    control,
    name: 'officeAddress',
  });
  const homeAddress = useWatch({
    control,
    name: 'homeAddress',
  });
  const salesforceProfileId = useWatch({
    control,
    name: 'salesforceProfileId',
  });
  const savedMaskedTaxId = useWatch({
    control,
    name: 'savedMaskedTaxId',
  });
  const currentTaxIdInput = useWatch({
    control,
    name: 'taxId',
  });

  useEffect(() => {
    if (!isSameAsOffice || !officeAddress) {
      return;
    }
    const alreadyMatches =
      homeAddress?.street1 === officeAddress.street1 &&
      homeAddress?.street2 === officeAddress.street2 &&
      homeAddress?.city === officeAddress.city &&
      normalizeUsStateCode(homeAddress?.state) === normalizeUsStateCode(officeAddress.state) &&
      homeAddress?.zipcode === officeAddress.zipcode &&
      homeAddress?.county === officeAddress.county;
    if (alreadyMatches) {
      return;
    }
    setValue('homeAddress', { ...officeAddress }, { shouldDirty: true });
  }, [isSameAsOffice, officeAddress, homeAddress, setValue]);

  return (
    <div className="space-y-4">
      {/* Card 1: Submission & Practitioner Identity */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle">
          <h2 className="font-headline text-headline-lg text-on-surface">
            Submission &amp; Practitioner Identity
          </h2>
          <p className="font-body text-body-sm text-on-surface-muted">
            Enter legal practitioner identifiers exactly as registered with
            NPPES and Michigan LARA.
          </p>
        </header>

        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-3.5">
          <FormDatePicker
            label="Submission Date"
            required
            placeholder="MM/DD/YYYY"
            errorMessage={errors.submissionDate?.message}
            {...register('submissionDate')}
          />

          <FormInput
            label="Salesforce Credentialing Profile ID"
            placeholder="a20BZ..."
            isMonospace
            helperText="Optional: pre-fill from MDHHS if provided by PIHP."
            containerClassName="lg:col-span-2"
            errorMessage={errors.salesforceProfileId?.message}
            rightAdornment={
              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                size={BUTTON_SIZE.MD}
                leftIcon={
                  <CloudDownload className="size-4 text-tertiary" aria-hidden="true" />
                }
                onClick={() =>
                  onPullSalesforcePrefill?.(salesforceProfileId)
                }
              >
                Pull Existing
              </Button>
            }
            {...register('salesforceProfileId')}
          />

          <FormDatePicker
            label="Date of Birth"
            required
            placeholder="MM/DD/YYYY"
            errorMessage={errors.dateOfBirth?.message}
            {...register('dateOfBirth')}
          />

          <FormInput
            label="First Name"
            required
            placeholder="Legal first name"
            errorMessage={errors.firstName?.message}
            {...register('firstName')}
          />

          <FormInput
            label="Middle Initial"
            maxLength={1}
            placeholder="Optional"
            errorMessage={errors.middleInitial?.message}
            {...register('middleInitial')}
          />

          <FormInput
            label="Last Name"
            required
            placeholder="Legal last name"
            errorMessage={errors.lastName?.message}
            {...register('lastName')}
          />

          <FormInput
            label="Former Last Name"
            placeholder="Optional"
            errorMessage={errors.formerLastName?.message}
            {...register('formerLastName')}
          />

          <FormInput
            label="Tax ID #"
            required
            inputMode="numeric"
            maxLength={11}
            isMonospace
            isTabular
            placeholder={savedMaskedTaxId || '9-digit SSN or EIN'}
            helperText={
              savedMaskedTaxId && !currentTaxIdInput?.trim()
                ? `Encrypted & Saved (${savedMaskedTaxId}) — leave blank to keep existing or enter a new 9-digit Tax ID.`
                : '9-digit SSN or EIN (hyphens optional, encrypted at rest).'
            }
            rightAdornment={
              savedMaskedTaxId && !currentTaxIdInput?.trim() ? (
                <span className="inline-flex items-center rounded-full bg-success-subtle text-on-success-subtle px-2 py-0.5 font-label text-micro/tight whitespace-nowrap">
                  Encrypted &amp; Saved
                </span>
              ) : undefined
            }
            errorMessage={errors.taxId?.message}
            {...register('taxId')}
          />

          <div className="md:col-span-2 lg:col-span-3 xl:col-span-2 flex flex-col gap-xs">
            <FormInput
              label="Practitioner NPI #"
              required
              inputMode="numeric"
              maxLength={10}
              isMonospace
              isTabular
              placeholder="10-digit Individual NPI"
              errorMessage={errors.npi?.message}
              {...register('npi')}
            />
            <div className="rounded-md bg-warning-subtle border border-border-subtle border-l-3 border-l-warning p-sm flex items-center gap-sm mt-xs">
              <AlertTriangle
                className="size-4.5 text-warning shrink-0"
                aria-hidden="true"
              />
              <span className="font-body text-body-sm text-on-warning-subtle">
                Important: Individual Practitioner NPI only. Organizational NPI
                number must not be used.
              </span>
            </div>
          </div>

          {/* Medicare Provider Checkbox + Conditional Reveal */}
          <div className="md:col-span-2 lg:col-span-3 xl:col-span-4 pt-sm border-t border-border-subtle flex flex-col gap-md">
            <label className="flex items-start gap-2.5 cursor-pointer select-none">
              <CustomCheckbox
                className="mt-0.5"
                {...register('medicareProvider', {
                  onChange: (event) => {
                    const isChecked = (event.target as HTMLInputElement).checked;
                    if (!isChecked) {
                      setValue('medicareNumber', '', { shouldDirty: true });
                    }
                  },
                })}
              />
              <div className="flex flex-col">
                <span className="font-label text-label-lg text-on-surface">
                  Medicare Provider?
                </span>
                <span className="font-body text-body-sm text-on-surface-muted">
                  Medicare and/or MI Health Link Provider
                </span>
              </div>
            </label>

            <ConditionalPanel
              isVisible={Boolean(isMedicareProvider)}
              tone={CONDITIONAL_PANEL_TONE.INFO}
            >
              <FormInput
                label="Medicare Number"
                required
                inputMode="numeric"
                isMonospace
                isTabular
                placeholder="Enter Medicare / PTAN number"
                helperText="Required when enrolled as a Medicare or MI Health Link provider."
                containerClassName="max-w-110"
                errorMessage={errors.medicareNumber?.message}
                {...register('medicareNumber')}
              />
            </ConditionalPanel>
          </div>
        </div>
      </section>

      {/* Card 2: Office Address */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle">
          <h2 className="font-headline text-headline-lg text-on-surface">
            Office Address
          </h2>
          <p className="font-body text-body-sm text-on-surface-muted">
            Primary practice location for MDHHS provider directory listing.
          </p>
        </header>

        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-3.5">
          <FormInput
            label="Office Address Street 1"
            required
            placeholder="Street address"
            containerClassName="md:col-span-2 lg:col-span-2"
            errorMessage={errors.officeAddress?.street1?.message}
            {...register('officeAddress.street1')}
          />

          <FormInput
            label="Office Address Street 2"
            placeholder="Suite, building, or floor (optional)"
            containerClassName="md:col-span-2 lg:col-span-1 xl:col-span-2"
            errorMessage={errors.officeAddress?.street2?.message}
            {...register('officeAddress.street2')}
          />

          <FormInput
            label="City"
            required
            placeholder="City"
            errorMessage={errors.officeAddress?.city?.message}
            {...register('officeAddress.city')}
          />

          <Controller
            control={control}
            name="officeAddress.state"
            render={({ field }) => (
              <FormSelect
                label="State"
                required
                options={stateOptions}
                placeholder="Select state..."
                errorMessage={errors.officeAddress?.state?.message}
                name={field.name}
                value={normalizeUsStateCode(field.value)}
                onChange={(event) => field.onChange(event.target.value)}
                onBlur={field.onBlur}
              />
            )}
          />

          <FormInput
            label="Zipcode"
            required
            inputMode="numeric"
            isTabular
            placeholder="5-digit ZIP"
            errorMessage={errors.officeAddress?.zipcode?.message}
            {...register('officeAddress.zipcode')}
          />

          <FormInput
            label="County"
            required
            placeholder="e.g., Wayne"
            helperText="Enter county name, e.g., Wayne, Oakland — do not enter country."
            errorMessage={errors.officeAddress?.county?.message}
            {...register('officeAddress.county')}
          />
        </div>
      </section>

      {/* Card 3: Home Address */}
      <section className="bg-surface border border-border-subtle rounded-lg p-4 xl:p-5 space-y-4">
        <header className="pb-3 border-b border-border-subtle flex flex-wrap items-center justify-between gap-md">
          <div>
            <h2 className="font-headline text-headline-lg text-on-surface">
              Home Address
            </h2>
            <p className="font-body text-body-sm text-on-surface-muted">
              Private residential address for MDHHS CVO background verification.
            </p>
          </div>

          <label className="inline-flex items-center gap-2 cursor-pointer select-none">
            <CustomCheckbox
              {...register('sameAsOfficeAddress', {
                onChange: (event) => {
                  const isChecked = (event.target as HTMLInputElement).checked;
                  if (isChecked) {
                    setValue(
                      'homeAddress',
                      { ...officeAddress },
                      { shouldDirty: true },
                    );
                  }
                },
              })}
            />
            <span className="font-label text-label-lg text-on-surface">
              Same as Office Address
            </span>
          </label>
        </header>

        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-3.5">
          <FormInput
            label="Home Address Street 1"
            required={!isSameAsOffice}
            disabled={isSameAsOffice}
            placeholder="Residential street address"
            containerClassName="md:col-span-2 lg:col-span-2"
            errorMessage={errors.homeAddress?.street1?.message}
            {...register('homeAddress.street1')}
          />

          <FormInput
            label="Home Address Street 2"
            disabled={isSameAsOffice}
            placeholder="Apartment or unit (optional)"
            containerClassName="md:col-span-2 lg:col-span-1 xl:col-span-2"
            errorMessage={errors.homeAddress?.street2?.message}
            {...register('homeAddress.street2')}
          />

          <FormInput
            label="City"
            required={!isSameAsOffice}
            disabled={isSameAsOffice}
            placeholder="City"
            errorMessage={errors.homeAddress?.city?.message}
            {...register('homeAddress.city')}
          />

          <Controller
            control={control}
            name="homeAddress.state"
            render={({ field }) => (
              <FormSelect
                label="State"
                required={!isSameAsOffice}
                disabled={isSameAsOffice}
                options={stateOptions}
                placeholder="Select state..."
                errorMessage={errors.homeAddress?.state?.message}
                name={field.name}
                value={normalizeUsStateCode(field.value)}
                onChange={(event) => field.onChange(event.target.value)}
                onBlur={field.onBlur}
              />
            )}
          />

          <FormInput
            label="Zipcode"
            required={!isSameAsOffice}
            disabled={isSameAsOffice}
            inputMode="numeric"
            isTabular
            placeholder="5-digit ZIP"
            errorMessage={errors.homeAddress?.zipcode?.message}
            {...register('homeAddress.zipcode')}
          />

          <FormInput
            label="County"
            required={!isSameAsOffice}
            disabled={isSameAsOffice}
            placeholder="e.g., Wayne"
            errorMessage={errors.homeAddress?.county?.message}
            {...register('homeAddress.county')}
          />
        </div>
      </section>
    </div>
  );
}
