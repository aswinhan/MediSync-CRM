import { useCallback, useEffect, useRef, useState } from 'react';
import { FormProvider, useForm, useWatch } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { AlertTriangle, RefreshCw } from 'lucide-react';
import { useNavigate, useParams, useSearchParams } from 'react-router-dom';
import {
  Button,
  DocumentUploadScopeProvider,
  TOAST_VARIANT,
  useToast,
} from '../../../components/ui';
import {
  WizardShellLayout,
  type WizardStepDescriptor,
} from '../../../layouts';
import { ApiError, extractApiErrorMessage } from '../../../services/apiClient';
import {
  credentialingApi,
  formatSalesforcePushError,
  formatSalesforcePushSuccess,
  isSalesforcePushFailure,
  type BackendPractitionerDetailDto,
} from '../../../services/credentialingApi';
import {
  BUTTON_VARIANT,
  PROFILE_STATUS,
  ROUTE_PATH,
  SYNC_STATUS,
  WIZARD_STEP_STATE,
} from '../../../types/constants';
import { PERMISSION_KEY, useAuth } from '../../auth';
import {
  mapBackendPractitionerToFormValues,
  mapFormValuesToBackendPractitionerDoc,
  mapPractitionerServerValidationErrors,
  type MappedServerValidationIssue,
} from './practitionerApiMapper';
import {
  computePractitionerStepCompletion,
  createEmptyPractitionerDraft,
  practitionerDraftSchema,
  practitionerPublishSchema,
  type PractitionerWizardFormValues,
} from './practitionerSchema';
import { PreFlightSyncDrawer } from './PreFlightSyncDrawer';
import { Step1IdentityAddresses } from './Step1IdentityAddresses';
import { Step2EducationTraining } from './Step2EducationTraining';
import { Step3LicensesBackground } from './Step3LicensesBackground';
import { Step4WorkHistoryAttestations } from './Step4WorkHistoryAttestations';
import { Step5PractitionerPsv } from './Step5PractitionerPsv';
import { Step6ReviewSync } from './Step6ReviewSync';
import { usePractitionerAutosave } from './usePractitionerAutosave';

const STEP_DEFINITIONS: readonly {
  stepNumber: number;
  title: string;
  isPsvStep?: boolean;
}[] = [
  { stepNumber: 1, title: 'Identity & Addresses' },
  { stepNumber: 2, title: 'Education & Training' },
  { stepNumber: 3, title: 'Licenses & Background' },
  { stepNumber: 4, title: 'Work History & Attestations' },
  { stepNumber: 5, title: 'Primary Source Verification', isPsvStep: true },
  { stepNumber: 6, title: 'Review & Salesforce Sync' },
];

export function PractitionerWizardPage() {
  const navigate = useNavigate();
  const { id: routeRecordId } = useParams<{ id: string }>();
  const [searchParams, setSearchParams] = useSearchParams();
  const { user, hasPermission } = useAuth();

  const initialStepParam = Number(searchParams.get('step') ?? '1');
  const [activeStepNumber, setActiveStepNumber] = useState<number>(
    Number.isFinite(initialStepParam) &&
      initialStepParam >= 1 &&
      initialStepParam <= 6
      ? initialStepParam
      : 1,
  );
  const [activeProfileId, setActiveProfileId] = useState<string | null>(
    routeRecordId ?? null,
  );
  const [isHydrated, setIsHydrated] = useState<boolean>(false);
  const [isLoadingProfile, setIsLoadingProfile] = useState<boolean>(true);
  const [loadErrorMessage, setLoadErrorMessage] = useState<string>('');
  const [concurrencyConflictMessage, setConcurrencyConflictMessage] =
    useState<string>('');
  const [editLockMessage, setEditLockMessage] = useState<string>('');
  const [serverValidationErrors, setServerValidationErrors] = useState<
    MappedServerValidationIssue[]
  >([]);
  const [isActionSubmitting, setIsActionSubmitting] = useState<boolean>(false);
  const [isSyncDrawerOpen, setIsSyncDrawerOpen] = useState<boolean>(false);
  const [pushErrorMessage, setPushErrorMessage] = useState<string>('');
  const { showToast } = useToast();

  const currentEtagRef = useRef<string>('');
  const createdDraftOnceRef = useRef<boolean>(false);
  const activeStepNumberRef = useRef<number>(activeStepNumber);
  activeStepNumberRef.current = activeStepNumber;

  const formMethods = useForm<PractitionerWizardFormValues>({
    resolver: zodResolver(practitionerDraftSchema),
    defaultValues: createEmptyPractitionerDraft(routeRecordId),
    mode: 'onBlur',
  });

  const canPushSalesforce = hasPermission(PERMISSION_KEY.SALESFORCE_PUSH);

  const applyBackendDetail = useCallback(
    (detail: BackendPractitionerDetailDto, etag: string | null) => {
      const nextEtag = etag ?? detail.rowVersionBase64;
      if (nextEtag) {
        currentEtagRef.current = nextEtag;
      }
      const mappedValues = mapBackendPractitionerToFormValues(detail);
      formMethods.reset(mappedValues);
      if (mappedValues.syncStatus === SYNC_STATUS.EDIT_LOCKED) {
        setEditLockMessage(
          'This profile is temporarily locked while an update is in review.',
        );
      } else {
        setEditLockMessage('');
      }
    },
    [formMethods],
  );

  const loadOrCreateProfile = useCallback(async () => {
    setIsLoadingProfile(true);
    setLoadErrorMessage('');
    setConcurrencyConflictMessage('');

    try {
      if (routeRecordId) {
        const res = await credentialingApi.getPractitioner(routeRecordId);
        setActiveProfileId(res.data.id);
        applyBackendDetail(res.data, res.etag);
        setIsHydrated(true);
      } else if (!createdDraftOnceRef.current) {
        createdDraftOnceRef.current = true;
        const initialDraft = createEmptyPractitionerDraft();
        initialDraft.psvOwner = user?.fullName ?? '';
        const res = await credentialingApi.createPractitioner(
          mapFormValuesToBackendPractitionerDoc(initialDraft),
        );
        setActiveProfileId(res.data.id);
        applyBackendDetail(res.data, res.etag);
        setIsHydrated(true);
        navigate(
          `/practitioners/${res.data.id}/edit?step=${activeStepNumberRef.current}`,
          { replace: true },
        );
      }
    } catch (error) {
      setLoadErrorMessage(
        extractApiErrorMessage(error, 'Failed to load practitioner profile.'),
      );
    } finally {
      setIsLoadingProfile(false);
    }
  }, [
    routeRecordId,
    applyBackendDetail,
    user?.fullName,
    navigate,
  ]);

  useEffect(() => {
    void loadOrCreateProfile();
  }, [loadOrCreateProfile]);

  const handleSyncResponse = useCallback(
    (detail: BackendPractitionerDetailDto, etag: string | null) => {
      const nextEtag = etag ?? detail.rowVersionBase64;
      if (nextEtag) {
        currentEtagRef.current = nextEtag;
      }
      formMethods.setValue('recordId', detail.id, { shouldDirty: false });
      if (detail.taxIdLast4) {
        formMethods.setValue('savedMaskedTaxId', `***-**-${detail.taxIdLast4}`, {
          shouldDirty: false,
        });
      }
      formMethods.reset(formMethods.getValues(), { keepValues: true });
    },
    [formMethods],
  );

  const { autosaveState, autosaveTimestampLabel, persistDraftNow } =
    usePractitionerAutosave({
      formMethods,
      profileId: activeProfileId,
      activeStepNumber,
      isHydrated,
      isEditLocked: Boolean(editLockMessage),
      getCurrentEtag: () => currentEtagRef.current,
      onSyncResponse: handleSyncResponse,
      onConcurrencyConflict: (message) => setConcurrencyConflictMessage(message),
      onEditLocked: (message) => setEditLockMessage(message),
    });

  const watchedValues = useWatch({
    control: formMethods.control,
  }) as PractitionerWizardFormValues;
  const practitionerPublishValidation = practitionerPublishSchema.safeParse(watchedValues);
  const publishValidationCount = practitionerPublishValidation.success
    ? 0
    : practitionerPublishValidation.error.issues.length;

  const { stepCompletionFlags } =
    computePractitionerStepCompletion(watchedValues);

  const wizardSteps: WizardStepDescriptor[] = STEP_DEFINITIONS.map(
    (stepDefinition, stepIndex) => {
      const isCurrent = stepDefinition.stepNumber === activeStepNumber;
      const isDone = Boolean(stepCompletionFlags[stepIndex]);
      return {
        stepNumber: stepDefinition.stepNumber,
        title: stepDefinition.title,
        isPsvStep: stepDefinition.isPsvStep,
        state: isCurrent
          ? WIZARD_STEP_STATE.IN_PROGRESS
          : isDone
            ? WIZARD_STEP_STATE.COMPLETED
            : stepDefinition.isPsvStep
              ? WIZARD_STEP_STATE.PSV_REQUIRED
              : WIZARD_STEP_STATE.NOT_STARTED,
      };
    },
  );

  const entityTitle =
    [watchedValues.firstName?.trim(), watchedValues.lastName?.trim()]
      .filter(Boolean)
      .join(' ') || 'New Practitioner Draft';

  async function handleStepSwitch(nextStepNumber: number) {
    if (isHydrated && activeProfileId) {
      await persistDraftNow();
    }
    setActiveStepNumber(nextStepNumber);
    setSearchParams({ step: String(nextStepNumber) }, { replace: true });
  }

  async function handleSaveDraftAndExit() {
    if (isHydrated && activeProfileId) {
      await persistDraftNow({ wizardExit: true });
    }
    navigate(ROUTE_PATH.PRACTITIONERS);
  }

  async function handlePullPrefill(salesforceId: string) {
    const cleanId = salesforceId.trim();
    if (!cleanId) return;
    setIsActionSubmitting(true);
    try {
      if (isHydrated && activeProfileId) {
        await persistDraftNow();
      }
      const pullResult = await credentialingApi.pullFromSalesforce(
        'Practitioner',
        cleanId,
        activeProfileId ?? undefined,
      );
      if (pullResult.localProfileId) {
        const refreshed = await credentialingApi.getPractitioner(
          pullResult.localProfileId,
        );
        setActiveProfileId(refreshed.data.id);
        applyBackendDetail(refreshed.data, refreshed.etag);
        navigate(`/practitioners/${refreshed.data.id}/edit?step=${activeStepNumber}`, {
          replace: true,
        });
      }
      showToast(
        `Imported ${pullResult.providerName ?? cleanId} from Salesforce.`,
        TOAST_VARIANT.SUCCESS,
      );
    } catch (error) {
      showToast(
        extractApiErrorMessage(error, 'Could not import profile from Salesforce.'),
        TOAST_VARIANT.ERROR,
      );
    } finally {
      setIsActionSubmitting(false);
    }
  }

  async function handleMarkCompleted() {
    if (!activeProfileId) return;
    setIsActionSubmitting(true);
    setServerValidationErrors([]);
    try {
      const saved = await persistDraftNow();
      if (!saved) {
        setIsActionSubmitting(false);
        return;
      }
      const completed = await credentialingApi.completePractitioner(
        activeProfileId,
      );
      applyBackendDetail(completed.data, completed.etag);
      showToast('Profile marked as completed.', TOAST_VARIANT.SUCCESS);
    } catch (error) {
      if (error instanceof ApiError && error.errors) {
        const mapped = mapPractitionerServerValidationErrors(error.errors);
        setServerValidationErrors(mapped);
        for (const item of mapped) {
          if (item.fieldPath) {
            formMethods.setError(item.fieldPath, {
              type: 'server',
              message: item.message,
            });
          }
        }
        showToast(
          `Please resolve ${mapped.length} validation issue(s) before completing.`,
          TOAST_VARIANT.ERROR,
        );
      } else {
        showToast(
          extractApiErrorMessage(
            error,
            'Unable to mark practitioner profile as completed.',
          ),
          TOAST_VARIANT.ERROR,
        );
      }
    } finally {
      setIsActionSubmitting(false);
    }
  }

  async function handleAmendProfile() {
    if (!activeProfileId) return;
    setIsActionSubmitting(true);
    try {
      const amended = await credentialingApi.amendPractitioner(activeProfileId);
      applyBackendDetail(amended.data, amended.etag);
      showToast('Amendment draft started.', TOAST_VARIANT.INFO);
    } catch (error) {
      showToast(
        extractApiErrorMessage(error, 'Failed to start amendment draft.'),
        TOAST_VARIANT.ERROR,
      );
    } finally {
      setIsActionSubmitting(false);
    }
  }

  async function handlePushToSalesforce() {
    if (!activeProfileId) return;
    setIsActionSubmitting(true);
    setPushErrorMessage('');
    try {
      await persistDraftNow();
      const pushResult = await credentialingApi.pushToSalesforce(
        'Practitioner',
        activeProfileId,
      );
      const refreshed = await credentialingApi.getPractitioner(activeProfileId);
      applyBackendDetail(refreshed.data, refreshed.etag);
      if (isSalesforcePushFailure(pushResult)) {
        const formattedError = formatSalesforcePushError(pushResult);
        setPushErrorMessage(formattedError);
        showToast(
          `Salesforce sync failed: ${formattedError}`,
          TOAST_VARIANT.ERROR,
        );
      } else {
        setIsSyncDrawerOpen(false);
        const displayName =
          [watchedValues.firstName.trim(), watchedValues.lastName.trim()]
            .filter(Boolean)
            .join(' ') || 'Practitioner profile';
        showToast(formatSalesforcePushSuccess(displayName, pushResult), {
          variant: TOAST_VARIANT.SUCCESS,
          durationMs: 6000,
        });
      }
    } catch (error) {
      const formattedError = extractApiErrorMessage(error, 'Salesforce sync failed.');
      setPushErrorMessage(formattedError);
      showToast(formattedError, TOAST_VARIANT.ERROR);
    } finally {
      setIsActionSubmitting(false);
    }
  }

  return (
    <FormProvider {...formMethods}>
      <DocumentUploadScopeProvider
        value={{ ownerEntityType: 'Practitioner', ownerEntityId: activeProfileId }}
      >
      <WizardShellLayout
        profileTypeLabel="Practitioner Profile"
        entityTitle={entityTitle}
        entityStatus={watchedValues.profileStatus}
        backLabel="Practitioners"
        backTo={ROUTE_PATH.PRACTITIONERS}
        steps={wizardSteps}
        activeStepNumber={activeStepNumber}
        onSelectStep={(step) => void handleStepSwitch(step)}
        autosaveState={autosaveState}
        autosaveTimestampLabel={autosaveTimestampLabel}
        onSaveDraftAndExit={() => void handleSaveDraftAndExit()}
        onContinue={
          activeStepNumber < 6
            ? () => void handleStepSwitch(activeStepNumber + 1)
            : undefined
        }
        continueLabel={
          activeStepNumber === 5
            ? 'Review & Publish →'
            : 'Save & Continue →'
        }
        onOpenActivityLog={() => navigate(ROUTE_PATH.AUDIT)}
        drawer={
          <PreFlightSyncDrawer
            isOpen={isSyncDrawerOpen}
            onClose={() => {
              setIsSyncDrawerOpen(false);
              setPushErrorMessage('');
            }}
            entityType="practitioner"
            entityId={watchedValues.recordId}
            entityDisplayName={[watchedValues.firstName.trim(), watchedValues.lastName.trim()].filter(Boolean).join(' ') || 'Practitioner'}
            isProfileCompleted={watchedValues.profileStatus === PROFILE_STATUS.COMPLETED || watchedValues.profileStatus === PROFILE_STATUS.AMENDMENT_DRAFT}
            validationIssueCount={publishValidationCount}
            hasPushPermission={canPushSalesforce}
            pushErrorMessage={pushErrorMessage}
            onPushToSalesforce={() => void handlePushToSalesforce()}
          />
        }
      >
        {concurrencyConflictMessage ? (
          <div
            role="alert"
            className="mb-md rounded-lg border border-error/40 bg-error-subtle p-md flex flex-wrap items-center justify-between gap-md"
          >
            <div className="flex items-start gap-sm">
              <AlertTriangle className="size-5 text-error shrink-0 mt-0.5" aria-hidden="true" />
              <div>
                <p className="font-label text-label-lg text-on-error-subtle">
                  Profile Updated Elsewhere
                </p>
                <p className="font-body text-body-sm text-on-error-subtle">
                  {concurrencyConflictMessage}
                </p>
              </div>
            </div>
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              leftIcon={<RefreshCw className="size-4" aria-hidden="true" />}
              onClick={() => void loadOrCreateProfile()}
            >
              Reload Latest Profile
            </Button>
          </div>
        ) : null}

        {loadErrorMessage ? (
          <div
            role="alert"
            className="mb-md rounded-lg border border-error/40 bg-error-subtle p-md font-body text-body-sm text-on-error-subtle"
          >
            {loadErrorMessage}
          </div>
        ) : null}

        {isLoadingProfile ? (
          <div className="rounded-lg border border-border-subtle bg-surface p-xl text-center font-body text-body-md text-on-surface-muted">
            Loading Practitioner credentialing profile...
          </div>
        ) : (
          <form
            onSubmit={(event) => event.preventDefault()}
            className="flex flex-col gap-lg"
            noValidate
          >
            {activeStepNumber === 1 && (
              <Step1IdentityAddresses
                onPullSalesforcePrefill={(sfId) => void handlePullPrefill(sfId)}
              />
            )}
            {activeStepNumber === 2 && <Step2EducationTraining />}
            {activeStepNumber === 3 && <Step3LicensesBackground />}
            {activeStepNumber === 4 && <Step4WorkHistoryAttestations />}
            {activeStepNumber === 5 && (
              <Step5PractitionerPsv editLockBannerMessage={editLockMessage} />
            )}
            {activeStepNumber === 6 && (
              <Step6ReviewSync
                onEditStep={(step) => void handleStepSwitch(step)}
                onKeepAsDraft={() => void handleSaveDraftAndExit()}
                onMarkCompleted={() => void handleMarkCompleted()}
                onAmendProfile={() => void handleAmendProfile()}
                onOpenSyncDrawer={() => setIsSyncDrawerOpen(true)}
                canPushSalesforce={canPushSalesforce}
                isActionSubmitting={isActionSubmitting}
                serverValidationErrors={serverValidationErrors}
              />
            )}

            {activeStepNumber < 6 && (
              <footer className="pt-sm flex flex-col-reverse sm:flex-row sm:items-center sm:justify-between gap-3">
                <div>
                  {activeStepNumber > 1 && (
                    <Button
                      variant={BUTTON_VARIANT.SECONDARY}
                      className="w-full sm:w-auto"
                      onClick={() => void handleStepSwitch(activeStepNumber - 1)}
                    >
                      ← Back: {STEP_DEFINITIONS[activeStepNumber - 2]?.title}
                    </Button>
                  )}
                </div>

                <div className="flex flex-col sm:flex-row items-stretch sm:items-center gap-2 sm:gap-sm">
                  <Button
                    variant={BUTTON_VARIANT.SECONDARY}
                    className="w-full sm:w-auto"
                    onClick={() => {
                      void persistDraftNow().then((ok) => {
                        if (ok) {
                          showToast('Draft saved successfully.', TOAST_VARIANT.SUCCESS);
                        } else {
                          showToast('Could not save draft. Please try again.', TOAST_VARIANT.ERROR);
                        }
                      });
                    }}
                  >
                    Save Draft
                  </Button>
                  <Button
                    variant={BUTTON_VARIANT.PRIMARY}
                    className="w-full sm:w-auto"
                    onClick={() => void handleStepSwitch(activeStepNumber + 1)}
                  >
                    Next: {STEP_DEFINITIONS[activeStepNumber]?.title} →
                  </Button>
                </div>
              </footer>
            )}
          </form>
        )}
      </WizardShellLayout>
      </DocumentUploadScopeProvider>
    </FormProvider>
  );
}
