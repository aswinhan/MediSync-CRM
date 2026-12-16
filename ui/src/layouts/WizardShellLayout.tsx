import { useEffect, useRef, type ReactNode } from 'react';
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
import { ThemeToggleButton } from '../components/theme/ThemeProvider';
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
      <span className="hidden sm:inline-flex items-center gap-xs text-body-sm text-on-secondary/80 shrink-0">
        <Loader2 className="size-4 animate-spin text-indigo-300" aria-hidden="true" />
        <span>Saving draft...</span>
      </span>
    );
  }

  if (autosaveState === AUTOSAVE_STATE.ERROR) {
    return (
      <span className="hidden sm:inline-flex items-center gap-xs text-body-sm text-rose-300 shrink-0">
        <AlertCircle className="size-4" aria-hidden="true" />
        <span>Autosave failed</span>
      </span>
    );
  }

  if (autosaveState === AUTOSAVE_STATE.SAVED) {
    return (
      <span className="hidden sm:inline-flex items-center gap-xs text-body-sm text-emerald-300 shrink-0">
        <CloudCheck className="size-4" aria-hidden="true" />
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
  const prevStepRef = useRef<number>(activeStepNumber);
  const stepDirectionRef = useRef<'forward' | 'back'>('forward');

  if (prevStepRef.current !== activeStepNumber) {
    stepDirectionRef.current =
      activeStepNumber >= prevStepRef.current ? 'forward' : 'back';
  }

  useEffect(() => {
    prevStepRef.current = activeStepNumber;
  }, [activeStepNumber]);

  const stepAnimationClass =
    stepDirectionRef.current === 'forward'
      ? 'animate-wizard-step-forward'
      : 'animate-wizard-step-back';

  return (
    <div className="h-dvh overflow-hidden flex flex-col bg-neutral text-on-surface">
      {/* Sticky 60px Top Bar (matches sidebar surface) */}
      <header className="h-15 bg-secondary text-on-secondary border-b border-secondary-border sticky top-0 z-30 px-3 sm:px-5 flex items-center justify-between gap-2 sm:gap-md shrink-0">
        <div className="flex items-center gap-1.5 sm:gap-md min-w-0">
          <Link
            to={backTo}
            aria-label={backLabel}
            className="inline-flex items-center gap-xs h-9 px-2 sm:px-sm rounded-md text-on-secondary/80 hover:text-on-secondary hover:bg-secondary-hover font-label text-label-md transition-colors duration-150 shrink-0"
          >
            <ArrowLeft className="size-4.5" aria-hidden="true" />
            <span className="hidden md:inline">{backLabel}</span>
          </Link>

          <span className="text-on-secondary/25 hidden sm:inline" aria-hidden="true">
            |
          </span>

          <div className="flex items-center gap-1.5 sm:gap-sm min-w-0">
            <h1 className="font-headline text-headline-md text-on-secondary truncate">
              {entityTitle}
            </h1>
            {entityTypeBadgeLabel && (
              <StatusBadge
                variant={BADGE_VARIANT.PSV}
                label={entityTypeBadgeLabel}
                className="shrink-0 hidden md:inline-flex"
              />
            )}
            <StatusBadge
              variant={PROFILE_STATUS_BADGE_MAP[entityStatus]}
              label={entityStatus}
              className="shrink-0 hidden sm:inline-flex"
            />
            {renderAutosaveFeedback(autosaveState, autosaveTimestampLabel)}
          </div>
        </div>

        <div className="flex items-center gap-1.5 sm:gap-sm shrink-0">
          <ThemeToggleButton onDarkHeader />

          <Button
            variant={BUTTON_VARIANT.SECONDARY}
            onDarkHeader
            size="sm"
            className="sm:h-9.5 sm:px-md sm:text-label-lg"
            isLoading={isSavingDraft}
            onClick={onSaveDraftAndExit}
          >
            <span className="sm:hidden">Save &amp; Exit</span>
            <span className="hidden sm:inline">Save Draft &amp; Exit</span>
          </Button>

          {onOpenActivityLog && (
            <button
              type="button"
              onClick={onOpenActivityLog}
              aria-label="View Activity Log"
              title="Activity Log"
              className="inline-flex items-center justify-center size-8 sm:size-9 rounded-md border border-secondary-border bg-secondary-hover/70 hover:bg-secondary-hover text-on-secondary/85 hover:text-on-secondary transition-colors duration-150 focus:outline-none focus:ring-2 focus:ring-primary/40"
            >
              <History className="size-4.5" aria-hidden="true" />
            </button>
          )}

          {onContinue && (
            <Button
              variant={BUTTON_VARIANT.PRIMARY}
              className="hidden sm:inline-flex"
              isLoading={isContinueLoading}
              disabled={isContinueDisabled}
              onClick={onContinue}
            >
              {continueLabel}
            </Button>
          )}
        </div>
      </header>

      {/* Compact Mobile Horizontal Stepper (< lg) */}
      <div className="lg:hidden bg-secondary text-on-secondary border-b border-secondary-border px-3 py-2.5 flex flex-col gap-2 shrink-0">
        <div className="flex items-center justify-between gap-2 text-body-sm">
          <span className="font-label text-label-sm text-on-secondary truncate">
            {profileTypeLabel} • Step {activeStepNumber} of {totalSteps}
          </span>
          <span className="font-label text-label-sm text-on-secondary tabular-nums shrink-0">
            {completionPercentage}%
          </span>
        </div>

        <div className="w-full h-1.5 rounded-full bg-secondary-hover overflow-hidden">
          <div
            className={`h-full rounded-full transition-all duration-300 ease-out ${
              isAllCompleted ? 'bg-success' : 'bg-primary'
            }`}
            style={{ width: `${completionPercentage}%` }}
          />
        </div>

        <nav
          aria-label="Mobile wizard steps"
          className="flex items-center gap-1.5 overflow-x-auto pb-0.5"
        >
          {steps.map((stepItem) => {
            const isActive = stepItem.stepNumber === activeStepNumber;
            const isCompleted = stepItem.state === WIZARD_STEP_STATE.COMPLETED;
            const isError = stepItem.state === WIZARD_STEP_STATE.ERROR;

            return (
              <button
                key={stepItem.stepNumber}
                type="button"
                aria-current={isActive ? 'step' : undefined}
                onClick={() => onSelectStep(stepItem.stepNumber)}
                className={[
                  'shrink-0 px-2.5 py-1.5 rounded-md flex items-center gap-1.5 font-label text-label-sm transition-colors duration-150',
                  isActive
                    ? 'bg-primary text-on-primary shadow-sm'
                    : isCompleted
                      ? 'bg-secondary-hover/80 text-on-secondary'
                      : isError
                        ? 'bg-error/20 text-error'
                        : 'bg-secondary-hover/40 text-on-secondary/75',
                ].join(' ')}
              >
                <span className="tabular-nums">{stepItem.stepNumber}.</span>
                <span className="whitespace-nowrap">{stepItem.title}</span>
                {isCompleted && !isActive && (
                  <Check className="size-3.5 text-success shrink-0" aria-hidden="true" />
                )}
              </button>
            );
          })}
        </nav>
      </div>

      {/* Wizard Body: Compact 220px Midnight Indigo-Slate Left Rail (lg+) + Fluid Full-Width Content */}
      <div className="flex-1 flex min-w-0 min-h-0 overflow-hidden">
        <aside className="hidden lg:flex w-55 shrink-0 h-full bg-secondary text-on-secondary border-r border-secondary-border p-4 flex-col justify-between overflow-y-auto">
          <div className="flex flex-col gap-5">
            {/* Rail Header + Overall Progress */}
            <div className="flex flex-col gap-1.5">
              <span className="font-headline text-headline-md text-on-secondary">
                {profileTypeLabel}
              </span>
              <div className="flex items-center justify-between text-body-sm text-on-secondary/75 tabular-nums">
                <span>
                  Step {activeStepNumber} of {totalSteps}
                </span>
                <span className="font-label text-on-secondary">
                  {completionPercentage}%
                </span>
              </div>
              <div className="w-full h-1.5 rounded-full bg-secondary-hover overflow-hidden mt-0.5">
                <div
                  className={`h-full rounded-full transition-all duration-200 ${
                    isAllCompleted ? 'bg-success' : 'bg-primary'
                  }`}
                  style={{ width: `${completionPercentage}%` }}
                />
              </div>
            </div>

            {/* 6-Step Vertical Progress Navigation */}
            <nav aria-label="Wizard steps" className="flex flex-col gap-1">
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
                      'w-full text-left p-2 rounded-md flex items-center gap-2.5 transition-colors duration-150',
                      isActive
                        ? 'bg-primary text-on-primary'
                        : 'hover:bg-secondary-hover text-on-secondary/85',
                    ].join(' ')}
                  >
                    {isActive ? (
                      <span className="size-5.5 rounded-full bg-white/20 text-white font-label text-micro flex items-center justify-center shrink-0 tabular-nums">
                        {stepItem.stepNumber}
                      </span>
                    ) : isCompleted ? (
                      <span className="size-5.5 rounded-full bg-success text-on-success flex items-center justify-center shrink-0">
                        <Check className="size-3.5" aria-hidden="true" />
                      </span>
                    ) : isError ? (
                      <span className="size-5.5 rounded-full bg-error text-on-error font-label text-micro flex items-center justify-center shrink-0 tabular-nums">
                        {stepItem.stepNumber}
                      </span>
                    ) : isPsv ? (
                      <span className="size-5.5 rounded-full border border-tertiary text-tertiary font-label text-micro flex items-center justify-center shrink-0 tabular-nums">
                        {stepItem.stepNumber}
                      </span>
                    ) : (
                      <span className="size-5.5 rounded-full border border-on-secondary/30 text-on-secondary/70 font-label text-micro flex items-center justify-center shrink-0 tabular-nums">
                        {stepItem.stepNumber}
                      </span>
                    )}

                    <div className="flex flex-col min-w-0">
                      <span className="font-label text-label-sm leading-tight truncate">
                        {stepItem.title}
                      </span>

                      {isPsv && !isCompleted && !isActive ? (
                        <StatusBadge
                          variant={BADGE_VARIANT.PSV}
                          label="PSV"
                          icon={<ShieldCheck className="size-3" aria-hidden="true" />}
                          className="mt-0.5"
                        />
                      ) : (
                        <span
                          className={[
                            'font-body text-micro',
                            isActive
                              ? 'text-white/85'
                              : isCompleted
                                ? 'text-success'
                                : isError
                                  ? 'text-error'
                                  : 'text-on-secondary/60',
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
          <div className="p-3 rounded-lg bg-secondary-hover/70 border border-white/10 flex items-start gap-2">
            <Info className="size-4 text-primary-subtle shrink-0 mt-0.5" aria-hidden="true" />
            <p className="font-body text-micro/snug text-on-secondary/75">
              {railHelperMessage}
            </p>
          </div>
        </aside>

        {/* Fluid Full-Width Content Canvas (max-w-360, responsive padding) */}
        <main className="flex-1 min-w-0 min-h-0 overflow-y-auto p-3.5 sm:p-5">
          <div
            key={activeStepNumber}
            className={`w-full max-w-360 mx-auto flex flex-col gap-4 ${stepAnimationClass}`}
          >
            {children ?? <Outlet />}
          </div>
        </main>
      </div>

      {drawer}
    </div>
  );
}
