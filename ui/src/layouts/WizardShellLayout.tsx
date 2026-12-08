import type { ReactNode } from 'react';
import { Link, Outlet } from 'react-router-dom';
import {
  AlertCircle,
  ArrowLeft,
  Check,
  CloudCheck,
  History,
  Info,
  Loader2,
  ShieldCheck,
} from 'lucide-react';
import {
  AUTOSAVE_STATE,
  BADGE_VARIANT,
  BUTTON_VARIANT,
  PROFILE_STATUS,
  WIZARD_STEP_STATE,
  type AutosaveState,
  type BadgeVariant,
  type ProfileStatus,
  type WizardStepState,
} from '../types/constants';
import { Button } from '../components/ui/Button';
import { StatusBadge } from '../components/ui/StatusBadge';

export interface WizardStepDescriptor {
  stepNumber: number;
  title: string;
  state: WizardStepState;
  isPsvStep?: boolean;
  helperLabel?: string;
}

export interface WizardShellLayoutProps {
  profileTypeLabel: string;
  entityTitle: string;
  entityStatus?: ProfileStatus;
  entityTypeBadgeLabel?: string;
  backLabel: string;
  backTo: string;
  steps: readonly WizardStepDescriptor[];
  activeStepNumber: number;
  onSelectStep: (stepNumber: number) => void;
  autosaveState?: AutosaveState;
  autosaveTimestampLabel?: string;
  onSaveDraftAndExit: () => void;
  onContinue?: () => void;
  continueLabel?: string;
  isSavingDraft?: boolean;
  isContinueLoading?: boolean;
  isContinueDisabled?: boolean;
  onOpenActivityLog?: () => void;
  railHelperMessage?: string;
  drawer?: ReactNode;
  children?: ReactNode;
}

const PROFILE_STATUS_BADGE_MAP: Record<ProfileStatus, BadgeVariant> = {
  [PROFILE_STATUS.DRAFT]: BADGE_VARIANT.DRAFT,
  [PROFILE_STATUS.IN_REVIEW]: BADGE_VARIANT.INFO,
  [PROFILE_STATUS.COMPLETED]: BADGE_VARIANT.VERIFIED,
  [PROFILE_STATUS.PUBLISHED]: BADGE_VARIANT.VERIFIED,
  [PROFILE_STATUS.AMENDMENT_DRAFT]: BADGE_VARIANT.INFO,
  [PROFILE_STATUS.READY_TO_SYNC]: BADGE_VARIANT.VERIFIED,
  [PROFILE_STATUS.SYNC_FAILED]: BADGE_VARIANT.ERROR,
};

function renderAutosaveFeedback(
  autosaveState: AutosaveState,
  autosaveTimestampLabel: string,
) {
  if (autosaveState === AUTOSAVE_STATE.SAVING) {
    return (
      <span className="hidden sm:inline-flex items-center gap-xs text-body-sm text-on-surface-muted shrink-0">
        <Loader2 className="h-4 w-4 animate-spin text-primary" aria-hidden="true" />
        <span>Saving draft...</span>
      </span>
    );
  }

  if (autosaveState === AUTOSAVE_STATE.ERROR) {
    return (
      <span className="hidden sm:inline-flex items-center gap-xs text-body-sm text-error shrink-0">
        <AlertCircle className="h-4 w-4" aria-hidden="true" />
        <span>Autosave failed</span>
      </span>
    );
  }

  if (autosaveState === AUTOSAVE_STATE.SAVED) {
    return (
      <span className="hidden sm:inline-flex items-center gap-xs text-body-sm text-on-success-subtle shrink-0">
        <CloudCheck className="h-4 w-4" aria-hidden="true" />
        <span>{autosaveTimestampLabel}</span>
      </span>
    );
  }

  return null;
}

function getDefaultStepSubtitle(stepDescriptor: WizardStepDescriptor): string {
  if (stepDescriptor.helperLabel) {
    return stepDescriptor.helperLabel;
  }
  switch (stepDescriptor.state) {
    case WIZARD_STEP_STATE.COMPLETED:
      return 'Completed';
    case WIZARD_STEP_STATE.IN_PROGRESS:
      return 'In progress';
    case WIZARD_STEP_STATE.ERROR:
      return 'Needs attention';
    case WIZARD_STEP_STATE.PSV_REQUIRED:
      return 'PSV Verification';
    case WIZARD_STEP_STATE.NOT_STARTED:
    default:
      return 'Not started';
  }
}

export function WizardShellLayout({
  profileTypeLabel,
  entityTitle,
  entityStatus = PROFILE_STATUS.DRAFT,
  entityTypeBadgeLabel,
  backLabel,
  backTo,
  steps,
  activeStepNumber,
  onSelectStep,
  autosaveState = AUTOSAVE_STATE.SAVED,
  autosaveTimestampLabel = 'Auto-saved just now',
  onSaveDraftAndExit,
  onContinue,
  continueLabel = 'Save & Continue →',
  isSavingDraft = false,
  isContinueLoading = false,
  isContinueDisabled = false,
  onOpenActivityLog,
  railHelperMessage = 'Leaving halfway? All entries auto-save as Draft every 2 seconds.',
  drawer,
  children,
}: WizardShellLayoutProps) {
  const totalSteps = steps.length || 6;
  const completedStepsCount = steps.filter(
    (stepItem) => stepItem.state === WIZARD_STEP_STATE.COMPLETED,
  ).length;
  const completionPercentage = Math.min(
    100,
    Math.max(
      Math.round((activeStepNumber / totalSteps) * 100),
      Math.round((completedStepsCount / totalSteps) * 100),
    ),
  );
  const isAllCompleted = completedStepsCount === totalSteps;

  return (
    <div className="min-h-screen flex flex-col bg-neutral text-on-surface">
      {/* Sticky 64px Autosave Top Bar */}
      <header className="h-[64px] bg-surface border-b border-border-subtle sticky top-0 z-30 px-lg flex items-center justify-between gap-md shrink-0">
        <div className="flex items-center gap-md min-w-0">
          <Link
            to={backTo}
            className="inline-flex items-center gap-xs h-[36px] px-sm rounded-md text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle font-label text-label-md transition-colors duration-150 shrink-0"
          >
            <ArrowLeft className="h-[18px] w-[18px]" aria-hidden="true" />
            <span>{backLabel}</span>
          </Link>

          <span className="text-border" aria-hidden="true">
            |
          </span>

          <div className="flex items-center gap-sm min-w-0">
            <h1 className="font-headline text-headline-md text-on-surface truncate">
              {entityTitle}
            </h1>
            {entityTypeBadgeLabel && (
              <StatusBadge
                variant={BADGE_VARIANT.PSV}
                label={entityTypeBadgeLabel}
                className="shrink-0"
              />
            )}
            <StatusBadge
              variant={PROFILE_STATUS_BADGE_MAP[entityStatus]}
              label={entityStatus}
              className="shrink-0"
            />
            {renderAutosaveFeedback(autosaveState, autosaveTimestampLabel)}
          </div>
        </div>

        <div className="flex items-center gap-sm shrink-0">
          <Button
            variant={BUTTON_VARIANT.SECONDARY}
            isLoading={isSavingDraft}
            onClick={onSaveDraftAndExit}
          >
            Save Draft &amp; Exit
          </Button>

          {onOpenActivityLog && (
            <button
              type="button"
              onClick={onOpenActivityLog}
              aria-label="View Activity Log"
              title="Activity Log"
              className="inline-flex items-center justify-center w-[40px] h-[40px] rounded-md bg-surface hover:bg-surface-subtle text-on-surface-muted border border-border transition-colors duration-150"
            >
              <History className="h-5 w-5" aria-hidden="true" />
            </button>
          )}

          {onContinue && (
            <Button
              variant={BUTTON_VARIANT.PRIMARY}
              isLoading={isContinueLoading}
              disabled={isContinueDisabled}
              onClick={onContinue}
            >
              {continueLabel}
            </Button>
          )}
        </div>
      </header>

      {/* Wizard Body: 264px Left Progress Rail + Centered Content Canvas */}
      <div className="flex-1 flex">
        <aside className="w-[264px] shrink-0 bg-surface border-r border-border-subtle p-lg flex flex-col justify-between sticky top-[64px] h-[calc(100vh-64px)] overflow-y-auto">
          <div className="flex flex-col gap-lg">
            {/* Rail Header + Overall Progress */}
            <div className="flex flex-col gap-xs">
              <span className="font-headline text-headline-md text-on-surface">
                {profileTypeLabel}
              </span>
              <div className="flex items-center justify-between text-body-sm text-on-surface-muted tabular-nums">
                <span>
                  Step {activeStepNumber} of {totalSteps}
                </span>
                <span
                  className={
                    isAllCompleted
                      ? 'font-label text-on-success-subtle'
                      : 'font-label text-on-primary-subtle'
                  }
                >
                  {completionPercentage}% Complete
                </span>
              </div>
              <div className="w-full h-2 rounded-full bg-surface-subtle overflow-hidden mt-xs">
                <div
                  className={`h-full rounded-full transition-all duration-200 ${
                    isAllCompleted ? 'bg-success' : 'bg-primary'
                  }`}
                  style={{ width: `${completionPercentage}%` }}
                />
              </div>
            </div>

            {/* 6-Step Vertical Progress Navigation */}
            <nav aria-label="Wizard steps" className="flex flex-col gap-xs">
              {steps.map((stepItem) => {
                const isActive = stepItem.stepNumber === activeStepNumber;
                const isCompleted = stepItem.state === WIZARD_STEP_STATE.COMPLETED;
                const isError = stepItem.state === WIZARD_STEP_STATE.ERROR;
                const isPsv = Boolean(stepItem.isPsvStep);

                return (
                  <button
                    key={stepItem.stepNumber}
                    type="button"
                    aria-current={isActive ? 'step' : undefined}
                    onClick={() => onSelectStep(stepItem.stepNumber)}
                    className={[
                      'w-full text-left p-sm rounded-md flex items-center gap-sm transition-colors duration-150',
                      isActive
                        ? 'bg-primary-subtle text-on-primary-subtle'
                        : 'hover:bg-surface-subtle text-on-surface',
                    ].join(' ')}
                  >
                    {isActive ? (
                      <span className="w-[24px] h-[24px] rounded-full bg-primary text-on-primary font-label text-label-md flex items-center justify-center shrink-0 tabular-nums">
                        {stepItem.stepNumber}
                      </span>
                    ) : isCompleted ? (
                      <span className="w-[24px] h-[24px] rounded-full bg-success-subtle text-on-success-subtle flex items-center justify-center shrink-0">
                        <Check className="h-4 w-4" aria-hidden="true" />
                      </span>
                    ) : isError ? (
                      <span className="w-[24px] h-[24px] rounded-full bg-error-subtle text-on-error-subtle font-label text-label-md flex items-center justify-center shrink-0 tabular-nums">
                        {stepItem.stepNumber}
                      </span>
                    ) : isPsv ? (
                      <span className="w-[24px] h-[24px] rounded-full border border-tertiary text-tertiary font-label text-label-md flex items-center justify-center shrink-0 tabular-nums">
                        {stepItem.stepNumber}
                      </span>
                    ) : (
                      <span className="w-[24px] h-[24px] rounded-full border border-border text-on-surface-muted font-label text-label-md flex items-center justify-center shrink-0 tabular-nums">
                        {stepItem.stepNumber}
                      </span>
                    )}

                    <div className="flex flex-col min-w-0">
                      <span className="font-label text-label-md leading-tight truncate">
                        {stepItem.title}
                      </span>

                      {isPsv && !isCompleted ? (
                        <StatusBadge
                          variant={BADGE_VARIANT.PSV}
                          label="PSV"
                          icon={<ShieldCheck className="h-3 w-3" aria-hidden="true" />}
                          className="mt-xs"
                        />
                      ) : (
                        <span
                          className={[
                            'font-body text-body-sm',
                            isActive
                              ? 'text-on-primary-subtle'
                              : isCompleted
                                ? 'text-on-success-subtle'
                                : isError
                                  ? 'text-error'
                                  : 'text-on-surface-muted',
                          ].join(' ')}
                        >
                          {getDefaultStepSubtitle(stepItem)}
                        </span>
                      )}
                    </div>
                  </button>
                );
              })}
            </nav>
          </div>

          {/* Bottom Rail Helper Card */}
          <div className="p-md rounded-lg bg-neutral border border-border-subtle flex items-start gap-sm">
            <Info className="h-[18px] w-[18px] text-primary shrink-0 mt-0.5" aria-hidden="true" />
            <p className="font-body text-body-sm text-on-surface-muted">
              {railHelperMessage}
            </p>
          </div>
        </aside>

        {/* Centered Single-Focus Content Canvas (max-width 920px) */}
        <main className="flex-1 min-w-0 p-xl flex flex-col items-center">
          <div className="w-full max-w-[920px] flex flex-col gap-lg">
            {children ?? <Outlet />}
          </div>
        </main>
      </div>

      {drawer}
    </div>
  );
}
