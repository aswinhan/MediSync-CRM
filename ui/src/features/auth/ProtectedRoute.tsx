import type { ReactNode } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import { ShieldAlert, ShieldCheck } from 'lucide-react';
import { Button, StatusBadge } from '../../components/ui';
import { AppShellLayout } from '../../layouts';
import { BADGE_VARIANT, BUTTON_VARIANT, ROUTE_PATH } from '../../types/constants';
import { useAuth } from './authContextStore';
import type { PermissionKey } from './permissions';

export interface ProtectedRouteProps {
  children: ReactNode;
  requiredPermission?: PermissionKey;
  requiredAnyPermissions?: readonly PermissionKey[];
  wrapInAppShell?: boolean;
}

export function ProtectedRoute({
  children,
  requiredPermission,
  requiredAnyPermissions,
  wrapInAppShell = true,
}: ProtectedRouteProps) {
  const { isAuthenticated, isInitializing, user, hasPermission, hasAnyPermission } = useAuth();
  const location = useLocation();
  const navigate = useNavigate();

  if (isInitializing) {
    return (
      <main className="min-h-screen bg-neutral p-4 sm:p-6 flex items-center justify-center">
        <div className="w-full max-w-xs bg-surface border border-border-subtle rounded-xl px-6 py-6 shadow-card flex flex-col items-center gap-4 text-center">
          <div className="relative flex items-center justify-center">
            <span
              aria-hidden="true"
              className="absolute size-12 rounded-xl bg-primary/25 animate-splash-ring"
            />
            <div className="relative size-12 rounded-xl bg-primary text-on-primary flex items-center justify-center shadow-sm">
              <ShieldCheck className="size-6" aria-hidden="true" />
            </div>
          </div>
          <div className="flex flex-col gap-1">
            <span className="font-headline text-headline-md text-on-surface">
              MediSync CVO &amp; PSV
            </span>
            <span className="font-body text-body-sm text-on-surface-muted">
              Verifying enterprise session...
            </span>
          </div>
          <div className="w-full h-[2.5px] rounded-full bg-surface-subtle overflow-hidden">
            <div className="h-full w-1/2 rounded-full bg-primary animate-splash-bar" />
          </div>
        </div>
      </main>
    );
  }

  if (!isAuthenticated || !user) {
    return (
      <Navigate
        to={ROUTE_PATH.LOGIN}
        state={{ from: location.pathname + location.search }}
        replace
      />
    );
  }

  const satisfiesSingle =
    requiredPermission === undefined || hasPermission(requiredPermission);
  const satisfiesAny =
    requiredAnyPermissions === undefined ||
    hasAnyPermission(requiredAnyPermissions);

  if (!satisfiesSingle || !satisfiesAny) {
    const missingLabel = requiredPermission
      ? requiredPermission
      : requiredAnyPermissions?.join(' | ') ?? 'restricted';

    const accessDeniedCard = (
      <section className="max-w-144 bg-surface border border-border-subtle rounded-lg p-xl flex flex-col gap-md">
        <div className="flex items-start gap-md">
          <div className="size-11 rounded-full bg-error-subtle text-error flex items-center justify-center shrink-0">
            <ShieldAlert className="size-5" aria-hidden="true" />
          </div>
          <div className="flex flex-col gap-xs">
            <div className="flex flex-wrap items-center gap-sm">
              <h1 className="font-headline text-headline-lg text-on-surface">
                Access Restricted by RBAC Policy
              </h1>
              <StatusBadge variant={BADGE_VARIANT.INFO} label={user.role} />
            </div>
            <p className="font-body text-body-md text-on-surface-muted">
              Your active role does not grant permission to view this workspace.
              Switch to an authorized role in the sidebar or return to the Operations
              Dashboard.
            </p>
            <p className="font-body text-body-sm text-on-surface-muted">
              Required permission:{' '}
              <span className="mono-id text-label-sm px-xs py-0.5 rounded-sm bg-surface-subtle text-on-surface">
                {missingLabel}
              </span>
            </p>
          </div>
        </div>

        <div className="pt-sm border-t border-border-subtle flex items-center gap-sm">
          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            onClick={() => navigate(ROUTE_PATH.DASHBOARD)}
          >
            Return to Dashboard
          </Button>
        </div>
      </section>
    );

    if (wrapInAppShell) {
      return <AppShellLayout>{accessDeniedCard}</AppShellLayout>;
    }

    return (
      <main className="min-h-screen bg-neutral p-xl flex items-center justify-center">
        {accessDeniedCard}
      </main>
    );
  }

  return <>{children}</>;
}
