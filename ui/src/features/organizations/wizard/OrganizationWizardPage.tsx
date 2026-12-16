import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { FormProvider, useForm, useWatch } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { AlertTriangle, RefreshCw } from 'lucide-react';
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
  type BackendOrganizationDetailDto,
} from '../../../services/credentialingApi';
import {
  BUTTON_VARIANT,
  PROFILE_STATUS,
  ROUTE_PATH,
  SYNC_STATUS,
  WIZARD_STEP_STATE,
} from '../../../types/constants';
import { PERMISSION_KEY, useAuth } from '../../auth';
import { PreFlightSyncDrawer } from '../../practitioners/wizard/PreFlightSyncDrawer';
import {
  mapBackendOrganizationToFormValues,
  mapFormValuesToBackendOrganizationDoc,
  mapOrganizationServerValidationErrors,
  type MappedOrgServerValidationIssue,
} from './organizationApiMapper';
import {
  computeOrganizationStepCompletion,
  createEmptyOrganizationDraft,
  organizationDraftSchema,
  organizationPublishSchema,
  type OrganizationWizardFormValues,
} from './organizationSchema';
import { Step1OrgIdentityContacts } from './Step1OrgIdentityContacts';
import { Step2ServiceLocations } from './Step2ServiceLocations';
import { Step3AccreditationDocs } from './Step3AccreditationDocs';
import { Step4OrgDisclosures } from './Step4OrgDisclosures';
import { Step5OrgPsv } from './Step5OrgPsv';
import { Step6OrgReviewSync } from './Step6OrgReviewSync';
import { useOrganizationAutosave } from './useOrganizationAutosave';

const ORG_STEP_DEFINITIONS: readonly {
  stepNumber: number;
  title: string;
  isPsvStep?: boolean;
}[] = [
  { stepNumber: 1, title: 'Identity & Contacts' },
  { stepNumber: 2, title: 'Service Locations & Services' },
  { stepNumber: 3, title: 'Accreditation & Documents' },
  { stepNumber: 4, title: 'Disclosures & Attestations' },
  { stepNumber: 5, title: 'Primary Source Verification', isPsvStep: true },
  { stepNumber: 6, title: 'Review & Multi-Site Sync' },
];

export function OrganizationWizardPage() {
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
    MappedOrgServerValidationIssue[]
  >([]);
  const [isActionSubmitting, setIsActionSubmitting] = useState<boolean>(false);
  const [isSyncDrawerOpen, setIsSyncDrawerOpen] = useState<boolean>(false);
  const [pushErrorMessage, setPushErrorMessage] = useState<string>('');
  const { showToast } = useToast();

  const currentEtagRef = useRef<string>('');
  const createdDraftOnceRef = useRef<boolean>(false);

  const formMethods = useForm<OrganizationWizardFormValues>({
    resolver: zodResolver(organizationDraftSchema),
    defaultValues: createEmptyOrganizationDraft(routeRecordId),
    mode: 'onBlur',
  });

  const canPushSalesforce = hasPermission(PERMISSION_KEY.SALESFORCE_PUSH);

  const applyBackendDetail = useCallback(
    (detail: BackendOrganizationDetailDto, etag: string | null) => {
      const nextEtag = etag ?? detail.rowVersionBase64;
      if (nextEtag) {
        currentEtagRef.current = nextEtag;
      }
      const mappedValues = mapBackendOrganizationToFormValues(detail);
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
        const res = await credentialingApi.getOrganization(routeRecordId);
        setActiveProfileId(res.data.id);
        applyBackendDetail(res.data, res.etag);
        setIsHydrated(true);
      } else if (!createdDraftOnceRef.current) {
        createdDraftOnceRef.current = true;
        const initialDraft = createEmptyOrganizationDraft();
        initialDraft.primaryEmail = user?.email ?? '';
        initialDraft.psvOwner = user?.fullName ?? '';
        const res = await credentialingApi.createOrganization(
          mapFormValuesToBackendOrganizationDoc(initialDraft),
        );
        setActiveProfileId(res.data.id);
        applyBackendDetail(res.data, res.etag);
        setIsHydrated(true);
        navigate(
          `/organizations/${res.data.id}/edit?step=${activeStepNumber}`,
          { replace: true },
        );
      }
    } catch (error) {
      setLoadErrorMessage(
        extractApiErrorMessage(error, 'Failed to load organization profile.'),
      );
    } finally {
      setIsLoadingProfile(false);
    }
  }, [
    routeRecordId,
    applyBackendDetail,
    user?.email,
    user?.fullName,
    navigate,
    activeStepNumber,
  ]);

  useEffect(() => {
    void loadOrCreateProfile();
  }, [loadOrCreateProfile]);

  const handleSyncResponse = useCallback(
    (detail: BackendOrganizationDetailDto, etag: string | null) => {
      const nextEtag = etag ?? detail.rowVersionBase64;
      if (nextEtag) {
        currentEtagRef.current = nextEtag;
      }
      formMethods.setValue('recordId', detail.id, { shouldDirty: false });
      if (detail.taxIdLast4) {
        formMethods.setValue(
          'savedMaskedTaxId',
          `**-***${detail.taxIdLast4}`,
          { shouldDirty: false },
        );
      }
      formMethods.reset(formMethods.getValues(), { keepValues: true });
    },
    [formMethods],
  );

  const { autosaveState, autosaveTimestampLabel, persistDraftNow } =
    useOrganizationAutosave({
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
  }) as OrganizationWizardFormValues;

  const { stepCompletionFlags } =
    computeOrganizationStepCompletion(watchedValues);

  const wizardSteps: WizardStepDescriptor[] = ORG_STEP_DEFINITIONS.map(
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

  const publishValidationCount = useMemo(() => {
    const parsed = organizationPublishSchema.safeParse(watchedValues);
    return parsed.success ? 0 : parsed.error.issues.length;
  }, [watchedValues]);

  const entityTitle =
    watchedValues.legalOrganizationName?.trim() || 'New Organization Draft';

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
    navigate(ROUTE_PATH.ORGANIZATIONS);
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
        'Organization',
        cleanId,
        activeProfileId ?? undefined,
      );
      if (pullResult.localProfileId) {
        const refreshed = await credentialingApi.getOrganization(
          pullResult.localProfileId,
        );
        setActiveProfileId(refreshed.data.id);
        applyBackendDetail(refreshed.data, refreshed.etag);
        navigate(
          `/organizations/${refreshed.data.id}/edit?step=${activeStepNumber}`,
          { replace: true },
        );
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
      const completed = await credentialingApi.completeOrganization(
        activeProfileId,
      );
      applyBackendDetail(completed.data, completed.etag);
      showToast('Profile marked as completed.', TOAST_VARIANT.SUCCESS);
    } catch (error) {
      if (error instanceof ApiError && error.errors) {
        const mapped = mapOrganizationServerValidationErrors(error.errors);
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
            'Unable to mark organization profile as completed.',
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
      const amended = await credentialingApi.amendOrganization(activeProfileId);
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
        'Organization',
        activeProfileId,
      );
      const refreshed = await credentialingApi.getOrganization(activeProfileId);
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
          watchedValues.legalOrganizationName?.trim() || 'Organization profile';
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
        value={{ ownerEntityType: 'Organization', ownerEntityId: activeProfileId }}
      >
      <WizardShellLayout
        profileTypeLabel="Organization Profile"
        entityTitle={entityTitle}
        entityStatus={watchedValues.profileStatus}
        entityTypeBadgeLabel="Organization"
        backLabel="Organizations"
        backTo={ROUTE_PATH.ORGANIZATIONS}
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
          activeStepNumber === 5 ? 'Review & Sync →' : 'Save & Continue →'
        }
        onOpenActivityLog={() => navigate(ROUTE_PATH.AUDIT)}
        drawer={
          <PreFlightSyncDrawer
            isOpen={isSyncDrawerOpen}
            onClose={() => {
              setIsSyncDrawerOpen(false);
              setPushErrorMessage('');
            }}
            entityType="organization"
            entityId={watchedValues.recordId}
            entityDisplayName={watchedValues.legalOrganizationName?.trim() || 'Organization'}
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
            className="mb-4 rounded-lg border border-error/40 bg-error-subtle p-md flex flex-wrap items-center justify-between gap-md"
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
            className="mb-4 rounded-lg border border-error/40 bg-error-subtle p-md font-body text-body-sm text-on-error-subtle"
          >
            {loadErrorMessage}
          </div>
        ) : null}

        {isLoadingProfile ? (
          <div className="rounded-lg border border-border-subtle bg-surface p-xl text-center font-body text-body-md text-on-surface-muted">
            Loading Organization credentialing profile...
          </div>
        ) : (
          <form
            onSubmit={(event) => event.preventDefault()}
            className="flex flex-col gap-6"
            noValidate
          >
            {activeStepNumber === 1 ? (
              <Step1OrgIdentityContacts
                onPullSalesforcePrefill={(sfId) => void handlePullPrefill(sfId)}
              />
            ) : null}
            {activeStepNumber === 2 ? <Step2ServiceLocations /> : null}
            {activeStepNumber === 3 ? <Step3AccreditationDocs /> : null}
            {activeStepNumber === 4 ? <Step4OrgDisclosures /> : null}
            {activeStepNumber === 5 ? (
              <Step5OrgPsv editLockBannerMessage={editLockMessage} />
            ) : null}
            {activeStepNumber === 6 ? (
              <Step6OrgReviewSync
                onEditStep={(step) => void handleStepSwitch(step)}
                onKeepAsDraft={() => void handleSaveDraftAndExit()}
                onMarkCompleted={() => void handleMarkCompleted()}
                onAmendProfile={() => void handleAmendProfile()}
                onOpenSyncDrawer={() => setIsSyncDrawerOpen(true)}
                canPushSalesforce={canPushSalesforce}
                isActionSubmitting={isActionSubmitting}
                serverValidationErrors={serverValidationErrors}
              />
            ) : null}

            {activeStepNumber < 6 ? (
              <footer className="flex flex-col-reverse sm:flex-row sm:items-center sm:justify-between gap-3 pt-2">
                <div>
                  {activeStepNumber > 1 ? (
                    <Button
                      type="button"
                      variant={BUTTON_VARIANT.SECONDARY}
                      className="w-full sm:w-auto"
                      onClick={() => void handleStepSwitch(activeStepNumber - 1)}
                    >
                      &larr; Previous Step
                    </Button>
                  ) : null}
                </div>

                <Button
                  type="button"
                  variant={BUTTON_VARIANT.PRIMARY}
                  className="w-full sm:w-auto"
                  onClick={() => void handleStepSwitch(activeStepNumber + 1)}
                >
                  {activeStepNumber === 5
                    ? 'Review & Sync →'
                    : 'Save & Continue →'}
                </Button>
              </footer>
            ) : null}
                  </form>
                )}
                </WizardShellLayout>
                </DocumentUploadScopeProvider>
              </FormProvider>
            );
          }
