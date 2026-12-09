import { useEffect, useState } from 'react';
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
  CustomCheckbox,
  FormDatePicker,
  FormInput,
  FormSelect,
  StatusBadge,
  TagCombobox,
  type SelectOption,
} from '../../../components/ui';
import {
  ACCESSIBILITY_ACCOMMODATION_OPTIONS,
  ACCOUNT_SITE_OPTIONS,
  SERVICE_LISTING_OPTIONS,
} from '../../../constants/organizationCatalogs';
import { credentialingApi } from '../../../services/credentialingApi';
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
  serviceListingOptions: readonly SelectOption[];
}

function DirectServicesNestedList({
  locationIndex,
  hasSelectedSite,
  serviceListingOptions,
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
    <div className="mt-4 rounded-lg border border-border-subtle bg-surface p-4">
      <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
        <div>
          <h4 className="flex items-center gap-2 font-body text-body-md font-semibold text-on-surface">
            <Layers className="size-4 text-tertiary" aria-hidden="true" />
            Direct Services &amp; Service Location Licenses
          </h4>
          <p className="font-body text-body-sm text-on-surface-muted">
            Backed by active Salesforce <span className="mono-id">Service_Listing__c</span> catalog records.
          </p>
        </div>

        <Button
          type="button"
          variant={BUTTON_VARIANT.SECONDARY}
          size={BUTTON_SIZE.SM}
          disabled={!hasSelectedSite}
          leftIcon={<Plus className="size-4" aria-hidden="true" />}
          onClick={() => appendService(createEmptyOrgDirectService())}
        >
          Add Direct Service
        </Button>
      </div>

      {!hasSelectedSite ? (
        <div className="rounded-lg border border-dashed border-border bg-surface-subtle px-4 py-4 font-body text-body-sm text-on-surface-muted">
          Select an <strong>Account Site</strong> above to unlock Direct
          Service &amp; Service Location License entries for this site.
        </div>
      ) : serviceFields.length === 0 ? (
        <div className="rounded-lg border border-dashed border-border bg-surface-subtle px-4 py-4 font-body text-body-sm text-on-surface-muted">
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
                className="rounded-lg border border-border-subtle bg-surface-subtle p-3.5"
              >
                <div className="mb-3 flex items-center justify-between">
                  <span className="font-label text-label-md uppercase tracking-wide text-on-surface-muted">
                    Service Line #{serviceIndex + 1}
                  </span>
                  {serviceFields.length > 1 ? (
                    <Button
                      type="button"
                      variant={BUTTON_VARIANT.GHOST}
                      size={BUTTON_SIZE.SM}
                      leftIcon={
                        <Trash2 className="size-3.5 text-error" aria-hidden="true" />
                      }
                      onClick={() => removeService(serviceIndex)}
                    >
                      Remove
                    </Button>
                  ) : null}
                </div>

                <div className="grid grid-cols-1 gap-3.5 md:grid-cols-2 lg:grid-cols-4">
                  <FormSelect
                    label="Direct Service (Service_Listing__c)"
                    required
                    options={serviceListingOptions}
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

                  <FormDatePicker
                    label="Expiration Date"
                    required
                    placeholder="YYYY-MM-DD"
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

                <label className="mt-3 inline-flex cursor-pointer items-center gap-2 font-body text-body-sm font-medium text-on-surface select-none">
                  <CustomCheckbox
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
  const salesforceProfileId = useWatch({
    control,
    name: 'salesforceProfileId',
  });

  const [collapsedMap, setCollapsedMap] = useState<Record<string, boolean>>({});
  const [accountSiteOptions, setAccountSiteOptions] = useState<
    readonly SelectOption[]
  >(ACCOUNT_SITE_OPTIONS);
  const [serviceListingOptions, setServiceListingOptions] = useState<
    readonly SelectOption[]
  >(SERVICE_LISTING_OPTIONS);

  useEffect(() => {
    let isMounted = true;
    void credentialingApi
      .getServiceListings()
      .then((items) => {
        if (!isMounted || items.length === 0) return;
        setServiceListingOptions(
          items.map((item) => ({ value: item.id, label: item.name })),
        );
      })
      .catch(() => {
        // Keep static catalog fallback if Salesforce lookup is unreachable
      });
    return () => {
      isMounted = false;
    };
  }, []);

  useEffect(() => {
    const trimmedSfId = salesforceProfileId?.trim();
    if (!trimmedSfId) {
      setAccountSiteOptions(ACCOUNT_SITE_OPTIONS);
      return;
    }
    let isMounted = true;
    void credentialingApi
      .getAccountSites(trimmedSfId)
      .then((items) => {
        if (!isMounted || items.length === 0) return;
        setAccountSiteOptions(
          items.map((item) => ({
            value: item.id,
            label: item.addressSummary
              ? `${item.name} — ${item.addressSummary}`
              : item.name,
          })),
        );
      })
      .catch(() => {
        if (isMounted) setAccountSiteOptions(ACCOUNT_SITE_OPTIONS);
      });
    return () => {
      isMounted = false;
    };
  }, [salesforceProfileId]);

  const toggleCollapsed = (fieldId: string) => {
    setCollapsedMap((previous) => ({
      ...previous,
      [fieldId]: !previous[fieldId],
    }));
  };

  return (
    <div className="space-y-4">
      <ConditionalPanel
        isVisible
        tone={CONDITIONAL_PANEL_TONE.INFO}
        title="Region 4 New Service Location Guidance"
      >
        <p className="font-body text-body-sm text-on-surface">
          Adding a new physical service location requires selecting a verified
          Salesforce Account Site, documenting ADA accommodations, confirming
          state facility licensure (if applicable), and attaching at least one
          active Direct Service from the catalog.
        </p>
      </ConditionalPanel>

      <div className="rounded-lg border border-border-subtle bg-surface p-4 xl:p-5 space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-border-subtle pb-3">
          <div className="flex items-start gap-3">
            <div className="flex size-10 shrink-0 items-center justify-center rounded-lg bg-psv-subtle text-on-psv-subtle">
              <Building className="size-5" aria-hidden="true" />
            </div>
            <div>
              <h2 className="font-headline text-headline-lg text-on-surface">
                Service Locations &amp; Direct Service Catalog
              </h2>
              <p className="font-body text-body-sm text-on-surface-muted">
                Configure all service sites and nested service lines synchronized
                to Salesforce <span className="mono-id">Service_Location__c</span>.
              </p>
            </div>
          </div>

          <Button
            type="button"
            variant={BUTTON_VARIANT.SECONDARY}
            size={BUTTON_SIZE.SM}
            leftIcon={<Plus className="size-4" aria-hidden="true" />}
            onClick={() => appendLocation(createEmptyOrgServiceLocation())}
          >
            Add Service Location
          </Button>
        </div>

        <div className="space-y-3.5">
          {locationFields.map((locationField, locationIndex) => {
            const currentLocation = watchedLocations?.[locationIndex];
            const isCollapsed = Boolean(collapsedMap[locationField.id]);
            const selectedSiteOption = accountSiteOptions.find(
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
                className="overflow-hidden rounded-lg border border-border-subtle bg-surface-subtle"
              >
                <div className="flex flex-wrap items-center justify-between gap-3 border-b border-border-subtle bg-surface px-4 py-3">
                  <button
                    type="button"
                    onClick={() => toggleCollapsed(locationField.id)}
                    className="flex flex-1 items-center gap-2.5 text-left"
                  >
                    {isCollapsed ? (
                      <ChevronDown className="size-4 text-on-surface-muted" aria-hidden="true" />
                    ) : (
                      <ChevronUp className="size-4 text-on-surface-muted" aria-hidden="true" />
                    )}
                    <div>
                      <p className="font-body text-body-md font-semibold text-on-surface">
                        Site #{locationIndex + 1}:{' '}
                        {selectedSiteOption
                          ? selectedSiteOption.label
                          : 'Unassigned Account Site'}
                      </p>
                      <p className="font-body text-body-sm text-on-surface-muted">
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
                          <Trash2 className="size-4 text-error" aria-hidden="true" />
                        }
                        onClick={() => removeLocation(locationIndex)}
                      >
                        Remove Site
                      </Button>
                    ) : null}
                  </div>
                </div>

                {!isCollapsed ? (
                  <div className="p-4 space-y-4">
                    <div className="grid grid-cols-1 gap-3.5 md:grid-cols-2 lg:grid-cols-3">
                      <FormSelect
                        label="Account Site (Salesforce Lookup)"
                        required
                        options={accountSiteOptions}
                        placeholder="Select physical site Account Site..."
                        containerClassName="lg:col-span-2"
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
                    <div className="rounded-lg border border-border-subtle bg-surface p-4">
                      <label className="flex cursor-pointer items-center gap-2.5 font-body text-body-sm font-semibold text-on-surface select-none">
                        <CustomCheckbox
                          {...register(
                            `serviceLocations.${locationIndex}.isLicensedFacility`,
                          )}
                        />
                        <ShieldCheck
                          className="size-4 text-primary"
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
                          <label className="flex cursor-pointer items-center gap-2.5 font-body text-body-sm font-medium text-on-surface select-none">
                            <CustomCheckbox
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
                            <div className="grid grid-cols-1 gap-3.5 md:grid-cols-3">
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

                              <FormDatePicker
                                label="Facility License Expiration"
                                required
                                placeholder="YYYY-MM-DD"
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
                      serviceListingOptions={serviceListingOptions}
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
