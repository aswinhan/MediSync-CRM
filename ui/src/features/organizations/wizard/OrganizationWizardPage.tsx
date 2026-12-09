import { useEffect, useMemo, useState } from 'react';
import { FormProvider, useForm, useWatch } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { CheckCircle2 } from 'lucide-react';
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
import { OrgSyncDrawer } from './OrgSyncDrawer';
import {
  computeOrganizationStepCompletion,
  createDefaultOrganizationValues,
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
  const { organizations } = useProfileStore();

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
        ? organizations.find((item) => item.id === routeRecordId)
        : undefined,
    [organizations, routeRecordId],
  );

  const initialFormValues = useMemo<OrganizationWizardFormValues>(() => {
    if (routeRecordId) {
      const savedDraft =
        profileStoreActions.readOrganizationDraft<OrganizationWizardFormValues>(
          routeRecordId,
        );
      if (savedDraft) {
        return savedDraft;
      }
    }
    return createDefaultOrganizationValues(existingSummary);
  }, [existingSummary, routeRecordId]);

  const [baselineSnapshot] = useState<OrganizationWizardFormValues | null>(() =>
    existingSummary ? initialFormValues : null,
  );

  const formMethods = useForm({
    resolver: zodResolver(organizationDraftSchema),
    defaultValues: initialFormValues,
    mode: 'onBlur',
  });

  const actorName = user?.fullName ?? 'Aswin Admin';
  const actorRole = user?.role ?? USER_ROLE.SUPER_ADMIN;
  const canPushSalesforce = hasPermission(PERMISSION_KEY.SALESFORCE_PUSH);

  const { autosaveState, autosaveTimestampLabel, persistDraftNow } =
    useOrganizationAutosave({
      formMethods,
      actorName,
      actorRole,
      isNewRecord,
    });

  const watchedValues = useWatch({
    control: formMethods.control,
  }) as OrganizationWizardFormValues;

  useEffect(() => {
    if (!wizardToast) {
      return;
    }
    const timerId = window.setTimeout(() => setWizardToast(''), 4000);
    return () => window.clearTimeout(timerId);
  }, [wizardToast]);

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

  const isEditAmendment = Boolean(
    existingSummary &&
      existingSummary.profileStatus === PROFILE_STATUS.PUBLISHED,
  );

  function handleStepSwitch(nextStepNumber: number) {
    persistDraftNow();
    setActiveStepNumber(nextStepNumber);
    setSearchParams({ step: String(nextStepNumber) }, { replace: true });
  }

  function handleSaveDraftAndExit() {
    persistDraftNow(PROFILE_STATUS.DRAFT);
    navigate(ROUTE_PATH.ORGANIZATIONS);
  }

  function handleMarkCompleted() {
    persistDraftNow(PROFILE_STATUS.COMPLETED);
    setWizardToast('Organization profile marked Completed.');
  }

  function handlePushToSalesforce() {
    const currentId = formMethods.getValues('recordId');
    if (!formMethods.getValues('salesforceProfileId').trim()) {
      formMethods.setValue(
        'salesforceProfileId',
        `001t000000${Math.floor(100000 + Math.random() * 899999)}AAE`,
        { shouldDirty: true },
      );
    }
    formMethods.setValue('syncStatus', SYNC_STATUS.SYNCED, {
      shouldDirty: false,
    });
    persistDraftNow(PROFILE_STATUS.PUBLISHED);
    profileStoreActions.pushOrganizationToSalesforce(
      currentId,
      actorName,
      actorRole,
    );
    setIsSyncDrawerOpen(false);
    setWizardToast(
      'Pushed Multi-Site Organization payload to MDHHS Salesforce and logged audit event.',
    );
  }

  return (
    <FormProvider {...formMethods}>
      <WizardShellLayout
        profileTypeLabel="Organization Profile"
        entityTitle={entityTitle}
        entityStatus={watchedValues.profileStatus}
        entityTypeBadgeLabel="Organization"
        backLabel="Organizations"
        backTo={ROUTE_PATH.ORGANIZATIONS}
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
            ? 'Review & Sync →'
            : 'Save & Continue →'
        }
        onOpenActivityLog={() => navigate(ROUTE_PATH.AUDIT)}
        drawer={
          <OrgSyncDrawer
            isOpen={isSyncDrawerOpen}
            onClose={() => setIsSyncDrawerOpen(false)}
            formValues={watchedValues}
            baselineSnapshot={baselineSnapshot}
            validationIssueCount={publishValidationCount}
            hasPushPermission={canPushSalesforce}
            isEditAmendment={isEditAmendment}
            onPushToSalesforce={handlePushToSalesforce}
          />
        }
      >
        {wizardToast ? (
          <div className="mb-4 flex items-center gap-2 rounded-lg border border-success/30 bg-success-subtle px-4 py-3 text-body-md font-medium text-on-success-subtle">
            <CheckCircle2 className="size-4 shrink-0" aria-hidden="true" />
            <span>{wizardToast}</span>
          </div>
        ) : null}

        <form
          onSubmit={(event) => event.preventDefault()}
          className="flex flex-col gap-6"
          noValidate
        >
          {activeStepNumber === 1 ? <Step1OrgIdentityContacts /> : null}
          {activeStepNumber === 2 ? <Step2ServiceLocations /> : null}
          {activeStepNumber === 3 ? <Step3AccreditationDocs /> : null}
          {activeStepNumber === 4 ? <Step4OrgDisclosures /> : null}
          {activeStepNumber === 5 ? <Step5OrgPsv /> : null}
          {activeStepNumber === 6 ? (
            <Step6OrgReviewSync
              onEditStep={handleStepSwitch}
              onKeepAsDraft={handleSaveDraftAndExit}
              onMarkCompleted={handleMarkCompleted}
              onOpenSyncDrawer={() => setIsSyncDrawerOpen(true)}
              canPushSalesforce={canPushSalesforce}
            />
          ) : null}

          {activeStepNumber < 6 ? (
            <footer className="flex items-center justify-between gap-4 pt-2">
              <div>
                {activeStepNumber > 1 ? (
                  <Button
                    type="button"
                    variant={BUTTON_VARIANT.SECONDARY}
                    onClick={() => handleStepSwitch(activeStepNumber - 1)}
                  >
                    &larr; Previous Step
                  </Button>
                ) : null}
              </div>

              <Button
                type="button"
                variant={BUTTON_VARIANT.PRIMARY}
                onClick={() => handleStepSwitch(activeStepNumber + 1)}
              >
                {activeStepNumber === 5
                  ? 'Review & Sync →'
                  : 'Save & Continue →'}
              </Button>
            </footer>
          ) : null}
        </form>
      </WizardShellLayout>
    </FormProvider>
  );
}
