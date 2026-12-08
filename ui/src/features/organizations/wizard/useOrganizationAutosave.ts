import { useCallback, useEffect, useRef, useState } from 'react';
import { useWatch, type UseFormReturn } from 'react-hook-form';
import type { OrganizationProfileRecord } from '../../../data/mockProfiles';
import { profileStoreActions } from '../../../services/profileStore';
import {
  AUTOSAVE_STATE,
  PROFILE_STATUS,
  PSV_STATUS,
  SYNC_STATUS,
  type AutosaveState,
  type UserRole,
} from '../../../types/constants';
import {
  computeOrganizationStepCompletion,
  deriveAccreditationBadge,
  type OrganizationWizardFormValues,
} from './organizationSchema';

function buildOrganizationSummary(
  values: OrganizationWizardFormValues,
): OrganizationProfileRecord {
  const digitsEin = values.taxId.replace(/\D/g, '');
  const formattedClearEin =
    digitsEin.length === 9
      ? `${digitsEin.slice(0, 2)}-${digitsEin.slice(2)}`
      : digitsEin || '00-0000000';
  const lastFourEin = digitsEin.slice(-4) || '0000';
  const primaryContact =
    values.contacts.find((contactItem) => contactItem.isPrimary) ??
    values.contacts[0];
  const contactName = primaryContact
    ? `${primaryContact.firstName} ${primaryContact.lastName}`.trim() ||
      'Primary Contact'
    : 'Primary Contact';

  const totalServices = values.serviceLocations.reduce(
    (runningCount, locationItem) =>
      runningCount +
      locationItem.directServices.filter((svc) => Boolean(svc.serviceName))
        .length,
    0,
  );

  const docCount = [
    values.w9Document.pdfDocument,
    values.disclosureFormDocument.pdfDocument,
    values.professionalLiabilityDocument.pdfDocument,
    values.commercialLiabilityDocument.pdfDocument,
    values.workersCompDocument.pdfDocument,
    values.cyberLiabilityApplicable
      ? values.cyberLiabilityDocument.pdfDocument
      : values.w9Document.pdfDocument,
  ].filter(Boolean).length;

  const { completedStepsCount } = computeOrganizationStepCompletion(values);
  const accreditationMeta = deriveAccreditationBadge(values);

  return {
    id: values.recordId,
    organizationName:
      values.legalOrganizationName.trim() || 'Untitled Organization Draft',
    primaryContactName: contactName,
    primaryContactTitle: primaryContact?.role || 'Credentialing Contact',
    cityCounty:
      [values.officeAddress.city, values.officeAddress.county]
        .filter(Boolean)
        .join(' / ') || 'Michigan',
    einClear: formattedClearEin,
    einMasked: `••-•••${lastFourEin}`,
    orgNpi: values.orgNpi.replace(/\D/g, '') || '0000000000',
    siteCount: Math.max(1, values.serviceLocations.length),
    directServiceCount: totalServices,
    siteNamesSummary: `${values.serviceLocations.length} configured site(s)`,
    isLicensedFacility: values.serviceLocations.some(
      (locationItem) => locationItem.isLicensedFacility,
    ),
    accreditationBody: accreditationMeta.accreditationBody,
    accreditationBadgeLabel: accreditationMeta.accreditationBadgeLabel,
    requiredDocsActiveCount: docCount,
    requiredDocsTotalCount: 6,
    requiredDocsSummary: `${docCount}/6 ${docCount === 6 ? 'Active' : 'Pending'}`,
    expirationRisk: accreditationMeta.expirationRisk,
    completedSteps: completedStepsCount,
    totalSteps: 6,
    profileStatus: values.profileStatus,
    psvStatus:
      values.psvStatusField === 'Complete'
        ? PSV_STATUS.COMPLETE
        : values.psvRecordStatus,
    syncStatus: values.syncStatus,
    salesforceProfileId: values.salesforceProfileId.trim() || undefined,
    lastSyncedLabel:
      values.syncStatus === SYNC_STATUS.SYNCED ? 'Synced • Just now' : undefined,
    updatedAgoLabel: 'Just now',
  };
}

export interface UseOrganizationAutosaveOptions {
  formMethods: UseFormReturn<OrganizationWizardFormValues>;
  actorName: string;
  actorRole: UserRole;
  isNewRecord: boolean;
}

export function useOrganizationAutosave({
  formMethods,
  actorName,
  actorRole,
  isNewRecord,
}: UseOrganizationAutosaveOptions) {
  const [autosaveState, setAutosaveState] = useState<AutosaveState>(
    AUTOSAVE_STATE.SAVED,
  );
  const [autosaveTimestampLabel, setAutosaveTimestampLabel] = useState<string>(
    isNewRecord ? 'Draft ready' : 'Auto-saved just now',
  );

  const watchedValues = useWatch({ control: formMethods.control });
  const hasMountedRef = useRef<boolean>(false);
  const debounceTimerRef = useRef<number | null>(null);
  const hasCreatedSummaryRef = useRef<boolean>(!isNewRecord);

  const persistDraftNow = useCallback(
    (
      explicitStatusOverride?: (typeof PROFILE_STATUS)[keyof typeof PROFILE_STATUS],
    ) => {
      const currentValues = formMethods.getValues();
      const nextValues: OrganizationWizardFormValues = explicitStatusOverride
        ? { ...currentValues, profileStatus: explicitStatusOverride }
        : currentValues;

      if (explicitStatusOverride) {
        formMethods.setValue('profileStatus', explicitStatusOverride, {
          shouldDirty: false,
        });
      }

      profileStoreActions.saveOrganizationDraft(nextValues.recordId, nextValues);

      const hasMinimumIdentifier = Boolean(
        nextValues.legalOrganizationName.trim() ||
          nextValues.taxId.trim() ||
          hasCreatedSummaryRef.current,
      );

      if (hasMinimumIdentifier) {
        hasCreatedSummaryRef.current = true;
        profileStoreActions.upsertOrganization(
          buildOrganizationSummary(nextValues),
          actorName,
          actorRole,
        );
      }

      const timeLabel = new Date().toLocaleTimeString([], {
        hour: '2-digit',
        minute: '2-digit',
      });
      setAutosaveState(AUTOSAVE_STATE.SAVED);
      setAutosaveTimestampLabel(`Auto-saved at ${timeLabel}`);
    },
    [actorName, actorRole, formMethods],
  );

  useEffect(() => {
    if (!hasMountedRef.current) {
      hasMountedRef.current = true;
      return;
    }

    if (!formMethods.formState.isDirty) {
      return;
    }

    if (debounceTimerRef.current !== null) {
      window.clearTimeout(debounceTimerRef.current);
    }

    debounceTimerRef.current = window.setTimeout(() => {
      persistDraftNow();
    }, 2000);

    return () => {
      if (debounceTimerRef.current !== null) {
        window.clearTimeout(debounceTimerRef.current);
      }
    };
  }, [watchedValues, formMethods.formState.isDirty, persistDraftNow]);

  return {
    autosaveState,
    autosaveTimestampLabel,
    persistDraftNow,
  };
}
