import { useEffect, useMemo, useState } from 'react';
import { FormProvider, useForm, useWatch } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { Button } from '../../../components/ui';
import {
  WizardShellLayout,
  type WizardStepDescriptor,
} from '../../../layouts';
import {
  profileStoreActions,
  useProfileStore,
} from '../../../services/profileStore';
import {
  BUTTON_VARIANT,
  PROFILE_STATUS,
  ROUTE_PATH,
  SYNC_STATUS,
  USER_ROLE,
  WIZARD_STEP_STATE,
} from '../../../types/constants';
import { PERMISSION_KEY, useAuth } from '../../auth';
import {
  computePractitionerStepCompletion,
  createDefaultPractitionerValues,
  practitionerDraftSchema,
  type PractitionerWizardFormValues,
} from './practitionerSchema';
import { SalesforceSyncDrawer } from './SalesforceSyncDrawer';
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
  const { practitioners } = useProfileStore();

  const isNewRecord = !routeRecordId;
  const initialStepParam = Number(searchParams.get('step') ?? '1');
  const [activeStepNumber, setActiveStepNumber] = useState<number>(
    Number.isFinite(initialStepParam) &&
      initialStepParam >= 1 &&
      initialStepParam <= 6
      ? initialStepParam
      : 1,
  );
  const [isSyncDrawerOpen, setIsSyncDrawerOpen] = useState<boolean>(false);
  const [wizardToast, setWizardToast] = useState<string>('');

  const existingSummary = useMemo(
    () =>
      routeRecordId
        ? practitioners.find((item) => item.id === routeRecordId)
        : undefined,
    [practitioners, routeRecordId],
  );

  const initialFormValues = useMemo<PractitionerWizardFormValues>(() => {
    if (routeRecordId) {
      const savedDraft =
        profileStoreActions.readPractitionerDraft<PractitionerWizardFormValues>(
          routeRecordId,
        );
      if (savedDraft) {
        return savedDraft;
      }
    }
    return createDefaultPractitionerValues(existingSummary);
  }, [existingSummary, routeRecordId]);

  const formMethods = useForm({
    resolver: zodResolver(practitionerDraftSchema),
    defaultValues: initialFormValues,
    mode: 'onBlur',
  });

  const actorName = user?.fullName ?? 'Aswin Admin';
  const actorRole = user?.role ?? USER_ROLE.SUPER_ADMIN;
  const canPushSalesforce = hasPermission(PERMISSION_KEY.SALESFORCE_PUSH);

  const { autosaveState, autosaveTimestampLabel, persistDraftNow } =
    usePractitionerAutosave({
      formMethods,
      actorName,
      actorRole,
      isNewRecord,
    });

  const watchedValues = useWatch({
    control: formMethods.control,
  }) as PractitionerWizardFormValues;

  useEffect(() => {
    if (!wizardToast) {
      return;
    }
    const timerId = window.setTimeout(() => setWizardToast(''), 3500);
    return () => window.clearTimeout(timerId);
  }, [wizardToast]);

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

  function handleStepSwitch(nextStepNumber: number) {
    persistDraftNow();
    setActiveStepNumber(nextStepNumber);
    setSearchParams({ step: String(nextStepNumber) }, { replace: true });
  }

  function handleSaveDraftAndExit() {
    persistDraftNow(PROFILE_STATUS.DRAFT);
    navigate(ROUTE_PATH.PRACTITIONERS);
  }

  function handlePullPrefill(salesforceId: string) {
    const cleanId = salesforceId.trim() || 'a20BZ000001sPrefill';
    formMethods.setValue('salesforceProfileId', cleanId, { shouldDirty: true });
    if (!formMethods.getValues('firstName').trim()) {
      formMethods.setValue('firstName', 'Ebony', { shouldDirty: true });
      formMethods.setValue('lastName', 'Reynolds', { shouldDirty: true });
      formMethods.setValue('npi', '1124391891', { shouldDirty: true });
      formMethods.setValue('taxId', '384922043', { shouldDirty: true });
    }
    setWizardToast(`Pre-filled profile fields from Salesforce ID ${cleanId}.`);
  }

  function handleMarkCompleted() {
    persistDraftNow(PROFILE_STATUS.COMPLETED);
    setWizardToast('Practitioner profile marked Completed.');
  }

  function handlePushToSalesforce() {
    const currentId = formMethods.getValues('recordId');
    if (!formMethods.getValues('salesforceProfileId').trim()) {
      formMethods.setValue(
        'salesforceProfileId',
        `a20BZ00000${Math.floor(100000 + Math.random() * 899999)}YAU`,
        { shouldDirty: true },
      );
    }
    formMethods.setValue('syncStatus', SYNC_STATUS.SYNCED, {
      shouldDirty: false,
    });
    persistDraftNow(PROFILE_STATUS.PUBLISHED);
    profileStoreActions.pushPractitionerToSalesforce(
      currentId,
      actorName,
      actorRole,
    );
    setWizardToast(
      'Pushed Composite v59.0 payload to MDHHS Salesforce and logged audit event.',
    );
  }

  return (
    <FormProvider {...formMethods}>
      <WizardShellLayout
        profileTypeLabel="Practitioner Profile"
        entityTitle={entityTitle}
        entityStatus={watchedValues.profileStatus}
        backLabel="Practitioners"
        backTo={ROUTE_PATH.PRACTITIONERS}
        steps={wizardSteps}
        activeStepNumber={activeStepNumber}
        onSelectStep={handleStepSwitch}
        autosaveState={autosaveState}
        autosaveTimestampLabel={autosaveTimestampLabel}
        onSaveDraftAndExit={handleSaveDraftAndExit}
        onContinue={
          activeStepNumber < 6
            ? () => handleStepSwitch(activeStepNumber + 1)
            : undefined
        }
        continueLabel={
          activeStepNumber === 5
            ? 'Review & Publish →'
            : 'Save & Continue →'
        }
        onOpenActivityLog={() => navigate(ROUTE_PATH.AUDIT)}
        drawer={
          <SalesforceSyncDrawer
            isOpen={isSyncDrawerOpen}
            onClose={() => setIsSyncDrawerOpen(false)}
            values={watchedValues}
            canPushSalesforce={canPushSalesforce}
            onPushToSalesforce={handlePushToSalesforce}
          />
        }
      >
        <form
          onSubmit={(event) => event.preventDefault()}
          className="flex flex-col gap-lg"
          noValidate
        >
          {activeStepNumber === 1 && (
            <Step1IdentityAddresses
              onPullSalesforcePrefill={handlePullPrefill}
            />
          )}
          {activeStepNumber === 2 && <Step2EducationTraining />}
          {activeStepNumber === 3 && <Step3LicensesBackground />}
          {activeStepNumber === 4 && <Step4WorkHistoryAttestations />}
          {activeStepNumber === 5 && <Step5PractitionerPsv />}
          {activeStepNumber === 6 && (
            <Step6ReviewSync
              onEditStep={handleStepSwitch}
              onKeepAsDraft={handleSaveDraftAndExit}
              onMarkCompleted={handleMarkCompleted}
              onOpenSyncDrawer={() => setIsSyncDrawerOpen(true)}
              canPushSalesforce={canPushSalesforce}
            />
          )}

          {activeStepNumber < 6 && (
            <footer className="pt-sm flex items-center justify-between gap-md">
              <div>
                {activeStepNumber > 1 && (
                  <Button
                    variant={BUTTON_VARIANT.SECONDARY}
                    onClick={() => handleStepSwitch(activeStepNumber - 1)}
                  >
                    ← Back: {STEP_DEFINITIONS[activeStepNumber - 2]?.title}
                  </Button>
                )}
              </div>

              <div className="flex items-center gap-sm">
                <Button
                  variant={BUTTON_VARIANT.SECONDARY}
                  onClick={() => {
                    persistDraftNow(PROFILE_STATUS.DRAFT);
                    setWizardToast('Draft saved to local vault.');
                  }}
                >
                  Save Draft
                </Button>
                <Button
                  variant={BUTTON_VARIANT.PRIMARY}
                  onClick={() => handleStepSwitch(activeStepNumber + 1)}
                >
                  Next: {STEP_DEFINITIONS[activeStepNumber]?.title} →
                </Button>
              </div>
            </footer>
          )}
        </form>
      </WizardShellLayout>

      {wizardToast && (
        <div
          role="status"
          className="fixed bottom-lg right-lg z-50 rounded-md bg-surface-dark text-on-primary px-md py-sm font-body text-body-sm shadow-[0_12px_32px_rgba(15,23,42,0.12)]"
        >
          {wizardToast}
        </div>
      )}
    </FormProvider>
  );
}
