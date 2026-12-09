import { useCallback, useEffect, useRef, useState } from 'react';
import { useWatch, type UseFormReturn } from 'react-hook-form';
import { ApiError, extractApiErrorMessage } from '../../../services/apiClient';
import {
  credentialingApi,
  type BackendPractitionerDetailDto,
} from '../../../services/credentialingApi';
import { AUTOSAVE_STATE, type AutosaveState } from '../../../types/constants';
import {
  mapFormValuesToBackendPractitionerDoc,
  mapFormValuesToBackendPractitionerPsv,
} from './practitionerApiMapper';
import type { PractitionerWizardFormValues } from './practitionerSchema';

export interface UsePractitionerAutosaveOptions {
  formMethods: UseFormReturn<PractitionerWizardFormValues>;
  profileId: string | null;
  activeStepNumber: number;
  isHydrated: boolean;
  isEditLocked: boolean;
  getCurrentEtag: () => string;
  onSyncResponse: (detail: BackendPractitionerDetailDto, etag: string | null) => void;
  onConcurrencyConflict: (message: string) => void;
  onEditLocked: (message: string) => void;
}

export function usePractitionerAutosave({
  formMethods,
  profileId,
  activeStepNumber,
  isHydrated,
  isEditLocked,
  getCurrentEtag,
  onSyncResponse,
  onConcurrencyConflict,
  onEditLocked,
}: UsePractitionerAutosaveOptions) {
  const [autosaveState, setAutosaveState] = useState<AutosaveState>(
    AUTOSAVE_STATE.SAVED,
  );
  const [autosaveTimestampLabel, setAutosaveTimestampLabel] = useState<string>(
    'Auto-saved just now',
  );

  const watchedValues = useWatch({ control: formMethods.control });
  const debounceTimerRef = useRef<number | null>(null);
  const isSavingRef = useRef<boolean>(false);

  const persistDraftNow = useCallback(
    async (options?: { wizardExit?: boolean; forcePsv?: boolean }): Promise<boolean> => {
      if (!profileId || !isHydrated) {
        return false;
      }
      if (isSavingRef.current) {
        return true;
      }

      isSavingRef.current = true;
      setAutosaveState(AUTOSAVE_STATE.SAVING);

      try {
        const currentValues = formMethods.getValues();
        const currentEtag = getCurrentEtag();
        const isPsvSave = options?.forcePsv || activeStepNumber === 5;

        const response = isPsvSave
          ? await credentialingApi.patchPractitionerPsv(
              profileId,
              mapFormValuesToBackendPractitionerPsv(currentValues),
              { ifMatch: currentEtag || undefined },
            )
          : await credentialingApi.patchPractitionerDraft(
              profileId,
              mapFormValuesToBackendPractitionerDoc(currentValues),
              {
                ifMatch: currentEtag || undefined,
                step: activeStepNumber,
                wizardExit: options?.wizardExit ?? false,
              },
            );

        onSyncResponse(response.data, response.etag);
        setAutosaveState(AUTOSAVE_STATE.SAVED);
        setAutosaveTimestampLabel('Auto-saved just now');
        return true;
      } catch (error) {
        setAutosaveState(AUTOSAVE_STATE.ERROR);
        if (error instanceof ApiError) {
          if (error.status === 409) {
            onConcurrencyConflict(
              extractApiErrorMessage(
                error,
                'This practitioner profile was modified by another user. Reload the latest version before saving.',
              ),
            );
            return false;
          }
          if (error.status === 423) {
            onEditLocked(
              extractApiErrorMessage(
                error,
                'PSV and CVO records are currently edit-locked during an active Salesforce CRM transaction.',
              ),
            );
            return false;
          }
        }
        setAutosaveTimestampLabel('Autosave failed');
        return false;
      } finally {
        isSavingRef.current = false;
      }
    },
    [
      profileId,
      isHydrated,
      formMethods,
      getCurrentEtag,
      activeStepNumber,
      onSyncResponse,
      onConcurrencyConflict,
      onEditLocked,
    ],
  );

  useEffect(() => {
    if (!isHydrated || !profileId || !formMethods.formState.isDirty) {
      return;
    }
    if (activeStepNumber === 5 && isEditLocked) {
      return;
    }

    if (debounceTimerRef.current !== null) {
      window.clearTimeout(debounceTimerRef.current);
    }

    debounceTimerRef.current = window.setTimeout(() => {
      void persistDraftNow();
    }, 2000);

    return () => {
      if (debounceTimerRef.current !== null) {
        window.clearTimeout(debounceTimerRef.current);
      }
    };
  }, [
    watchedValues,
    formMethods.formState.isDirty,
    isHydrated,
    profileId,
    activeStepNumber,
    isEditLocked,
    persistDraftNow,
  ]);

  return {
    autosaveState,
    autosaveTimestampLabel,
    persistDraftNow,
  };
}
