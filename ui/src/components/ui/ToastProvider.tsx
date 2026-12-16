import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type CSSProperties,
  type ReactNode,
} from 'react';
import { createPortal } from 'react-dom';
import {
  AlertTriangle,
  CheckCircle2,
  Info,
  X,
  XCircle,
} from 'lucide-react';

export const TOAST_VARIANT = {
  SUCCESS: 'success',
  ERROR: 'error',
  WARNING: 'warning',
  INFO: 'info',
} as const;

export type ToastVariant = (typeof TOAST_VARIANT)[keyof typeof TOAST_VARIANT];

export interface ToastOptions {
  variant?: ToastVariant;
  durationMs?: number;
}

interface ToastEntry {
  id: number;
  message: string;
  variant: ToastVariant;
  durationMs: number;
}

interface ToastContextValue {
  showToast: (message: string, options?: ToastOptions | ToastVariant) => void;
  dismissToast: (id: number) => void;
}

const DEFAULT_DURATION_MS = 4000;
const WARNING_DURATION_MS = 6000;

const TOAST_VARIANT_STYLES: Record<
  ToastVariant,
  {
    containerClass: string;
    iconClass: string;
    progressClass: string;
    closeButtonClass: string;
    Icon: typeof CheckCircle2;
  }
> = {
  success: {
    containerClass:
      'bg-surface/95 border-border-subtle border-l-4 border-l-success text-on-surface',
    iconClass: 'text-success',
    progressClass: 'bg-success',
    closeButtonClass:
      'text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle',
    Icon: CheckCircle2,
  },
  error: {
    containerClass:
      'bg-surface/95 border-border-subtle border-l-4 border-l-error text-on-surface',
    iconClass: 'text-error',
    progressClass: 'bg-error',
    closeButtonClass:
      'text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle',
    Icon: XCircle,
  },
  warning: {
    containerClass:
      'bg-surface/95 border-border-subtle border-l-4 border-l-warning text-on-surface',
    iconClass: 'text-warning',
    progressClass: 'bg-warning',
    closeButtonClass:
      'text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle',
    Icon: AlertTriangle,
  },
  info: {
    containerClass:
      'bg-surface/95 border-border-subtle border-l-4 border-l-tertiary text-on-surface',
    iconClass: 'text-tertiary',
    progressClass: 'bg-tertiary',
    closeButtonClass:
      'text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle',
    Icon: Info,
  },
};

const ToastContext = createContext<ToastContextValue | null>(null);

export function ToastProvider({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<ToastEntry[]>([]);
  const nextIdRef = useRef<number>(1);
  const timersRef = useRef<Map<number, number>>(new Map());

  const dismissToast = useCallback((id: number) => {
    const timer = timersRef.current.get(id);
    if (timer !== undefined) {
      window.clearTimeout(timer);
      timersRef.current.delete(id);
    }
    setToasts((prev) => prev.filter((item) => item.id !== id));
  }, []);

  const showToast = useCallback(
    (message: string, options?: ToastOptions | ToastVariant) => {
      const cleanMessage = message.trim();
      if (!cleanMessage) {
        return;
      }

      const resolvedOptions: ToastOptions =
        typeof options === 'string' ? { variant: options } : (options ?? {});
      const variant = resolvedOptions.variant ?? TOAST_VARIANT.INFO;
      const defaultDuration =
        variant === TOAST_VARIANT.ERROR
          ? 0
          : variant === TOAST_VARIANT.WARNING
            ? WARNING_DURATION_MS
            : DEFAULT_DURATION_MS;
      const durationMs = resolvedOptions.durationMs ?? defaultDuration;
      const id = nextIdRef.current++;

      setToasts((prev) => {
        const trimmedList = prev.slice(-3);
        return [...trimmedList, { id, message: cleanMessage, variant, durationMs }];
      });

      if (durationMs > 0) {
        const timer = window.setTimeout(() => {
          dismissToast(id);
        }, durationMs);
        timersRef.current.set(id, timer);
      }
    },
    [dismissToast],
  );

  useEffect(() => {
    const timers = timersRef.current;
    return () => {
      for (const timer of timers.values()) {
        window.clearTimeout(timer);
      }
      timers.clear();
    };
  }, []);

  const contextValue = useMemo<ToastContextValue>(
    () => ({ showToast, dismissToast }),
    [showToast, dismissToast],
  );

  return (
    <ToastContext.Provider value={contextValue}>
      {children}
      {typeof document !== 'undefined' &&
        createPortal(
          <div
            aria-live="polite"
            aria-label="Notifications"
            className="fixed inset-x-3 top-3 sm:inset-x-auto sm:top-4 sm:right-4 z-[10000] flex flex-col gap-2 sm:w-[min(28rem,calc(100vw-2rem))] max-h-[calc(100vh-1.5rem)] overflow-y-auto pointer-events-none"
          >
            {toasts.map((toast) => {
              const style = TOAST_VARIANT_STYLES[toast.variant];
              const Icon = style.Icon;
              const progressStyle = {
                '--toast-duration': `${toast.durationMs}ms`,
              } as CSSProperties;

              return (
                <div
                  key={toast.id}
                  role={toast.variant === 'error' ? 'alert' : 'status'}
                  className={[
                    'pointer-events-auto relative min-w-0 overflow-hidden rounded-lg border shadow-overlay backdrop-blur-md animate-toast-in',
                    style.containerClass,
                  ].join(' ')}
                >
                  <div className="flex items-start gap-2.5 px-3.5 py-3 min-w-0">
                    <Icon
                      className={`size-4.5 shrink-0 mt-0.5 ${style.iconClass}`}
                      aria-hidden="true"
                    />
                    <p className="flex-1 min-w-0 font-body text-body-sm font-medium leading-snug break-words whitespace-pre-wrap">
                      {toast.message}
                    </p>
                    <button
                      type="button"
                      onClick={() => dismissToast(toast.id)}
                      aria-label="Dismiss notification"
                      className={`size-6 -mr-1 -mt-0.5 rounded-sm flex items-center justify-center shrink-0 transition-colors ${style.closeButtonClass}`}
                    >
                      <X className="size-3.5" aria-hidden="true" />
                    </button>
                  </div>

                  {toast.durationMs > 0 && (
                    <div className="h-[2.5px] w-full bg-black/5 dark:bg-white/10">
                      <div
                        style={progressStyle}
                        className={`h-full w-full animate-toast-progress ${style.progressClass}`}
                      />
                    </div>
                  )}
                </div>
              );
            })}
          </div>,
          document.body,
        )}
    </ToastContext.Provider>
  );
}

export function useToast(): ToastContextValue {
  const context = useContext(ToastContext);
  if (!context) {
    throw new Error('useToast must be used within a ToastProvider.');
  }
  return context;
}
