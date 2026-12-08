import { useCallback, useEffect, useRef, useState } from 'react';
import { useWatch, type UseFormReturn } from 'react-hook-form';
import { EXPIRATION_RISK, type PractitionerProfileRecord } from '../../../data/mockProfiles';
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
  computePractitionerStepCompletion,
  type PractitionerWizardFormValues,
} from './practitionerSchema';

function buildSummaryFromWizardValues(
  values: PractitionerWizardFormValues,
): PractitionerProfileRecord {
  const fullName =
    [values.firstName.trim(), values.lastName.trim()]
      .filter(Boolean)
      .join(' ') || 'Untitled Practitioner Draft';

  const digitsTaxId = values.taxId.replace(/\D/g, '');
  const formattedClearTax =
    digitsTaxId.length === 9
      ? `${digitsTaxId.slice(0, 3)}-${digitsTaxId.slice(3, 5)}-${digitsTaxId.slice(5)}`
      : digitsTaxId || '000-00-0000';
  const lastFourTax = digitsTaxId.slice(-4) || '0000';
  const primaryLicense = values.licenses[0];
  const primarySpecialty =
    values.specialties[0] ||
    primaryLicense?.laraLicenseType ||
    'Behavioral Health';

  const { completedStepsCount } = computePractitionerStepCompletion(values);

  return {
    id: values.recordId,
    fullName,
    email: values.email.trim() || 'pending@mdhhs-cvo.org',
    npi: values.npi.replace(/\D/g, '') || '0000000000',
    taxIdClear: formattedClearTax,
    taxIdMasked: `•••-••-${lastFourTax}`,
    specialty: primarySpecialty,
    credentialTitle: values.educationRecords[0]?.degree || 'LMSW',
    laraLicenseNumber: '6801000000',
    laraExpirationDate: primaryLicense?.expirationDate || '2028-01-01',
    expirationRisk: EXPIRATION_RISK.NONE,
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

export interface UsePractitionerAutosaveOptions {
  formMethods: UseFormReturn<PractitionerWizardFormValues>;
  actorName: string;
  actorRole: UserRole;
  isNewRecord: boolean;
}

export function usePractitionerAutosave({
  formMethods,
  actorName,
  actorRole,
  isNewRecord,
}: UsePractitionerAutosaveOptions) {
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
    (explicitStatusOverride?: typeof PROFILE_STATUS[keyof typeof PROFILE_STATUS]) => {
      const currentValues = formMethods.getValues();
      const nextValues: PractitionerWizardFormValues = explicitStatusOverride
        ? { ...currentValues, profileStatus: explicitStatusOverride }
        : currentValues;

      if (explicitStatusOverride) {
        formMethods.setValue('profileStatus', explicitStatusOverride, {
          shouldDirty: false,
        });
      }

      setAutosaveState(AUTOSAVE_STATE.SAVING);
      profileStoreActions.savePractitionerDraft(nextValues.recordId, nextValues);

      const hasMinimumIdentifier = Boolean(
        nextValues.firstName.trim() ||
          nextValues.lastName.trim() ||
          nextValues.npi.trim() ||
          hasCreatedSummaryRef.current,
      );

      if (hasMinimumIdentifier) {
        hasCreatedSummaryRef.current = true;
        profileStoreActions.upsertPractitioner(
          buildSummaryFromWizardValues(nextValues),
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
