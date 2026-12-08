import { useState } from 'react';
import {
  Controller,
  useFieldArray,
  useFormContext,
  useWatch,
} from 'react-hook-form';
import {
  Building,
  ChevronDown,
  ChevronUp,
  Layers,
  Plus,
  ShieldCheck,
  Trash2,
} from 'lucide-react';
import {
  Button,
  ConditionalPanel,
  FormInput,
  FormSelect,
  StatusBadge,
  TagCombobox,
} from '../../../components/ui';
import {
  ACCESSIBILITY_ACCOMMODATION_OPTIONS,
  ACCOUNT_SITE_OPTIONS,
  SERVICE_LISTING_OPTIONS,
} from '../../../constants/organizationCatalogs';
import {
  BADGE_VARIANT,
  BUTTON_SIZE,
  BUTTON_VARIANT,
  CONDITIONAL_PANEL_TONE,
} from '../../../types/constants';
import { LICENSE_STATUS_OPTION } from '../../practitioners/wizard/practitionerSchema';
import {
  createEmptyOrgDirectService,
  createEmptyOrgServiceLocation,
  type OrganizationWizardFormValues,
} from './organizationSchema';

interface DirectServicesNestedListProps {
  locationIndex: number;
  hasSelectedSite: boolean;
}

function DirectServicesNestedList({
  locationIndex,
  hasSelectedSite,
}: DirectServicesNestedListProps) {
  const {
    register,
    control,
    formState: { errors },
  } = useFormContext<OrganizationWizardFormValues>();

  const {
    fields: serviceFields,
    append: appendService,
    remove: removeService,
  } = useFieldArray({
    control,
    name: `serviceLocations.${locationIndex}.directServices`,
  });

  const locationErrors = errors.serviceLocations?.[locationIndex];

  return (
    <div className="mt-5 rounded-lg border border-[#E2E8F0] bg-[#FFFFFF] p-4">
      <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
        <div>
          <h4 className="flex items-center gap-2 text-[14px] font-semibold text-[#0F172A]">
            <Layers className="h-4 w-4 text-[#0E7490]" aria-hidden="true" />
            Direct Services &amp; Service Location Licenses
          </h4>
          <p className="text-[12px] text-[#64748B]">
            Backed by active Salesforce <span className="font-mono">Service_Listing__c</span> catalog records.
          </p>
        </div>

        <Button
          type="button"
          variant={BUTTON_VARIANT.SECONDARY}
          size={BUTTON_SIZE.SM}
          disabled={!hasSelectedSite}
          leftIcon={<Plus className="h-4 w-4" aria-hidden="true" />}
          onClick={() => appendService(createEmptyOrgDirectService())}
        >
          Add Direct Service
        </Button>
      </div>

      {!hasSelectedSite ? (
        <div className="rounded-lg border border-dashed border-[#CBD5E1] bg-[#F8FAFC] px-4 py-4 text-[13px] text-[#64748B]">
          Select an <strong>Account Site</strong> above to unlock Direct
          Service &amp; Service Location License entries for this site.
        </div>
      ) : serviceFields.length === 0 ? (
        <div className="rounded-lg border border-dashed border-[#CBD5E1] bg-[#F8FAFC] px-4 py-4 text-[13px] text-[#64748B]">
          No direct services added yet for this site. Click{' '}
          <strong>+ Add Direct Service</strong> to attach a service line.
        </div>
      ) : (
        <div className="space-y-3">
          {serviceFields.map((serviceField, serviceIndex) => {
            const serviceError = locationErrors?.directServices?.[serviceIndex];
            return (
              <div
                key={serviceField.id}
                className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3.5"
              >
                <div className="mb-3 flex items-center justify-between">
                  <span className="text-[12px] font-semibold uppercase tracking-wide text-[#475569]">
                    Service Line #{serviceIndex + 1}
                  </span>
                  {serviceFields.length > 1 ? (
                    <Button
                      type="button"
                      variant={BUTTON_VARIANT.GHOST}
                      size={BUTTON_SIZE.SM}
                      leftIcon={
                        <Trash2 className="h-3.5 w-3.5 text-[#DC2626]" aria-hidden="true" />
                      }
                      onClick={() => removeService(serviceIndex)}
                    >
                      Remove
                    </Button>
                  ) : null}
                </div>

                <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
                  <FormSelect
                    label="Direct Service (Service_Listing__c)"
                    required
                    options={SERVICE_LISTING_OPTIONS}
                    placeholder="Select active catalog service..."
                    errorMessage={serviceError?.serviceName?.message}
                    {...register(
                      `serviceLocations.${locationIndex}.directServices.${serviceIndex}.serviceName`,
                    )}
                  />

                  <FormInput
                    label="Service / Location License Number"
                    required
                    isMonospace
                    placeholder="LARA-SL-44019"
                    errorMessage={serviceError?.serviceLicenseNumber?.message}
                    {...register(
                      `serviceLocations.${locationIndex}.directServices.${serviceIndex}.serviceLicenseNumber`,
                    )}
                  />

                  <FormInput
                    label="Expiration Date"
                    type="date"
                    required
                    errorMessage={serviceError?.expirationDate?.message}
                    {...register(
                      `serviceLocations.${locationIndex}.directServices.${serviceIndex}.expirationDate`,
                    )}
                  />

                  <FormSelect
                    label="Service License Status"
                    required
                    options={[
                      {
                        value: LICENSE_STATUS_OPTION.ACTIVE,
                        label: 'Active',
                      },
                      {
                        value: LICENSE_STATUS_OPTION.EXPIRED,
                        label: 'Expired',
                      },
                    ]}
                    {...register(
                      `serviceLocations.${locationIndex}.directServices.${serviceIndex}.status`,
                    )}
                  />
                </div>

                <label className="mt-3 inline-flex cursor-pointer items-center gap-2 text-[12px] font-medium text-[#334155]">
                  <input
                    type="checkbox"
                    className="h-4 w-4 rounded border-[#CBD5E1] text-[#155EEF] focus:ring-[#155EEF]"
                    {...register(
                      `serviceLocations.${locationIndex}.directServices.${serviceIndex}.isCertification`,
                    )}
                  />
                  Programmatic Certification (rather than Facility License)
                </label>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}

export function Step2ServiceLocations() {
  const {
    register,
    control,
    formState: { errors },
  } = useFormContext<OrganizationWizardFormValues>();

  const {
    fields: locationFields,
    append: appendLocation,
    remove: removeLocation,
  } = useFieldArray({
    control,
    name: 'serviceLocations',
  });

  const watchedLocations = useWatch({
    control,
    name: 'serviceLocations',
  });

  const [collapsedMap, setCollapsedMap] = useState<Record<string, boolean>>({});

  const toggleCollapsed = (fieldId: string) => {
    setCollapsedMap((previous) => ({
      ...previous,
      [fieldId]: !previous[fieldId],
    }));
  };

  return (
    <div className="space-y-6">
      <ConditionalPanel
        isVisible
        tone={CONDITIONAL_PANEL_TONE.INFO}
        title="Region 4 New Service Location Guidance"
      >
        <p className="text-[13px] text-[#334155]">
          Adding a new physical service location requires selecting a verified
          Salesforce Account Site, documenting ADA accommodations, confirming
          state facility licensure (if applicable), and attaching at least one
          active Direct Service from the catalog.
        </p>
      </ConditionalPanel>

      <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-6 shadow-xs">
        <div className="mb-5 flex flex-wrap items-center justify-between gap-3 border-b border-[#E2E8F0] pb-4">
          <div className="flex items-start gap-3">
            <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-[#ECFEFF] text-[#0E7490]">
              <Building className="h-5 w-5" aria-hidden="true" />
            </div>
            <div>
              <h2 className="text-[18px] font-semibold text-[#0F172A]">
                Service Locations &amp; Direct Service Catalog
              </h2>
              <p className="text-[13px] text-[#64748B]">
                Configure all clinic sites and nested service lines synchronized
                to Salesforce <span className="font-mono">Service_Location__c</span>.
              </p>
            </div>
          </div>

          <Button
            type="button"
            variant={BUTTON_VARIANT.SECONDARY}
            size={BUTTON_SIZE.SM}
            leftIcon={<Plus className="h-4 w-4" aria-hidden="true" />}
            onClick={() => appendLocation(createEmptyOrgServiceLocation())}
          >
            Add Service Location
          </Button>
        </div>

        <div className="space-y-4">
          {locationFields.map((locationField, locationIndex) => {
            const currentLocation = watchedLocations?.[locationIndex];
            const isCollapsed = Boolean(collapsedMap[locationField.id]);
            const selectedSiteOption = ACCOUNT_SITE_OPTIONS.find(
              (siteOption) => siteOption.value === currentLocation?.accountSiteId,
            );
            const hasSelectedSite = Boolean(
              currentLocation?.accountSiteId?.trim(),
            );
            const accessibilityList =
              currentLocation?.accessibilityOptions ?? [];
            const showOtherAccessibility = accessibilityList.includes('Other');
            const isLicensedFacility = Boolean(
              currentLocation?.isLicensedFacility,
            );
            const facilityLicenseConfirmed = Boolean(
              currentLocation?.facilityLicenseConfirmed,
            );
            const directServiceCount =
              currentLocation?.directServices?.length ?? 0;
            const locationErrors = errors.serviceLocations?.[locationIndex];

            return (
              <div
                key={locationField.id}
                className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-[#F8FAFC]"
              >
                <div className="flex flex-wrap items-center justify-between gap-3 border-b border-[#E2E8F0] bg-[#FFFFFF] px-4 py-3">
                  <button
                    type="button"
                    onClick={() => toggleCollapsed(locationField.id)}
                    className="flex flex-1 items-center gap-2.5 text-left"
                  >
                    {isCollapsed ? (
                      <ChevronDown className="h-4 w-4 text-[#64748B]" aria-hidden="true" />
                    ) : (
                      <ChevronUp className="h-4 w-4 text-[#64748B]" aria-hidden="true" />
                    )}
                    <div>
                      <p className="text-[14px] font-semibold text-[#0F172A]">
                        Site #{locationIndex + 1}:{' '}
                        {selectedSiteOption
                          ? selectedSiteOption.label
                          : 'Unassigned Account Site'}
                      </p>
                      <p className="text-[12px] text-[#64748B]">
                        {currentLocation?.hoursOfOperation ||
                          'Hours not entered'}
                      </p>
                    </div>
                  </button>

                  <div className="flex items-center gap-2">
                    <StatusBadge
                      variant={
                        directServiceCount > 0
                          ? BADGE_VARIANT.VERIFIED
                          : BADGE_VARIANT.DRAFT
                      }
                      label={`${directServiceCount} Service${directServiceCount === 1 ? '' : 's'}`}
                      isTabular
                    />
                    {locationFields.length > 1 ? (
                      <Button
                        type="button"
                        variant={BUTTON_VARIANT.GHOST}
                        size={BUTTON_SIZE.SM}
                        leftIcon={
                          <Trash2 className="h-4 w-4 text-[#DC2626]" aria-hidden="true" />
                        }
                        onClick={() => removeLocation(locationIndex)}
                      >
                        Remove Site
                      </Button>
                    ) : null}
                  </div>
                </div>

                {!isCollapsed ? (
                  <div className="p-5">
                    <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
                      <FormSelect
                        label="Account Site (Salesforce Lookup)"
                        required
                        options={ACCOUNT_SITE_OPTIONS}
                        placeholder="Select physical clinic Account Site..."
                        errorMessage={locationErrors?.accountSiteId?.message}
                        {...register(
                          `serviceLocations.${locationIndex}.accountSiteId`,
                        )}
                      />

                      <FormInput
                        label="Hours of Operation"
                        required
                        placeholder="Mon–Fri 8:00 AM – 6:00 PM"
                        errorMessage={locationErrors?.hoursOfOperation?.message}
                        {...register(
                          `serviceLocations.${locationIndex}.hoursOfOperation`,
                        )}
                      />
                    </div>

                    <div className="mt-4 space-y-3">
                      <Controller
                        control={control}
                        name={`serviceLocations.${locationIndex}.accessibilityOptions`}
                        render={({ field }) => (
                          <TagCombobox
                            label="Accessibility / Accommodations (21 ADA Options)"
                            required
                            options={ACCESSIBILITY_ACCOMMODATION_OPTIONS}
                            selectedValues={field.value}
                            onChange={field.onChange}
                            placeholder="Search and select site ADA features..."
                            errorMessage={
                              locationErrors?.accessibilityOptions?.message
                            }
                          />
                        )}
                      />

                      <ConditionalPanel
                        isVisible={showOtherAccessibility}
                        tone={CONDITIONAL_PANEL_TONE.INFO}
                        title="Accessibility / Accommodations — Other"
                      >
                        <FormInput
                          label="Describe Other Accessibility Accommodations"
                          required
                          placeholder="Detail additional ADA or sensory accommodations..."
                          errorMessage={
                            locationErrors?.otherAccessibility?.message
                          }
                          {...register(
                            `serviceLocations.${locationIndex}.otherAccessibility`,
                          )}
                        />
                      </ConditionalPanel>
                    </div>

                    {/* Two-stage conditional Facility Licensing */}
                    <div className="mt-5 rounded-lg border border-[#E2E8F0] bg-[#FFFFFF] p-4">
                      <label className="flex cursor-pointer items-center gap-2.5 text-[13px] font-semibold text-[#0F172A]">
                        <input
                          type="checkbox"
                          className="h-4 w-4 rounded border-[#CBD5E1] text-[#155EEF] focus:ring-[#155EEF]"
                          {...register(
                            `serviceLocations.${locationIndex}.isLicensedFacility`,
                          )}
                        />
                        <ShieldCheck
                          className="h-4 w-4 text-[#155EEF]"
                          aria-hidden="true"
                        />
                        Licensed Facility? (e.g., LARA SUD, Psychiatric, or
                        AFC Facility License)
                      </label>

                      <ConditionalPanel
                        isVisible={isLicensedFacility}
                        tone={CONDITIONAL_PANEL_TONE.INFO}
                        title="Facility Licensing Confirmation"
                        className="mt-3"
                      >
                        <div className="space-y-4">
                          <label className="flex cursor-pointer items-center gap-2.5 text-[13px] font-medium text-[#0F172A]">
                            <input
                              type="checkbox"
                              className="h-4 w-4 rounded border-[#CBD5E1] text-[#155EEF] focus:ring-[#155EEF]"
                              {...register(
                                `serviceLocations.${locationIndex}.facilityLicenseConfirmed`,
                              )}
                            />
                            Facility License Confirmed (Physical license verified
                            on file)
                          </label>

                          <ConditionalPanel
                            isVisible={facilityLicenseConfirmed}
                            tone={CONDITIONAL_PANEL_TONE.INFO}
                            title="Confirmed Facility License Details"
                          >
                            <div className="grid grid-cols-1 gap-4 md:grid-cols-3">
                              <FormInput
                                label="Facility License Number"
                                required
                                isMonospace
                                placeholder="SUD-82-00412"
                                errorMessage={
                                  locationErrors?.facilityLicenseNumber?.message
                                }
                                {...register(
                                  `serviceLocations.${locationIndex}.facilityLicenseNumber`,
                                )}
                              />

                              <FormInput
                                label="Facility License Expiration"
                                type="date"
                                required
                                errorMessage={
                                  locationErrors
                                    ?.facilityLicenseExpirationDate?.message
                                }
                                {...register(
                                  `serviceLocations.${locationIndex}.facilityLicenseExpirationDate`,
                                )}
                              />

                              <FormSelect
                                label="Facility License Status"
                                required
                                options={[
                                  {
                                    value: LICENSE_STATUS_OPTION.ACTIVE,
                                    label: 'Active',
                                  },
                                  {
                                    value: LICENSE_STATUS_OPTION.EXPIRED,
                                    label: 'Expired',
                                  },
                                ]}
                                {...register(
                                  `serviceLocations.${locationIndex}.facilityLicenseStatus`,
                                )}
                              />
                            </div>
                          </ConditionalPanel>
                        </div>
                      </ConditionalPanel>
                    </div>

                    <DirectServicesNestedList
                      locationIndex={locationIndex}
                      hasSelectedSite={hasSelectedSite}
                    />
                  </div>
                ) : null}
              </div>
            );
          })}
        </div>
      </div>
    </div>
  );
}
