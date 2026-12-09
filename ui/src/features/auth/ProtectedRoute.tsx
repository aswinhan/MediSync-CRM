import type { ReactNode } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import { ShieldAlert } from 'lucide-react';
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
      <main className="min-h-screen bg-neutral p-xl flex items-center justify-center">
        <div className="bg-surface border border-border-subtle rounded-lg px-lg py-md shadow-card flex items-center gap-sm font-body text-body-md text-on-surface-muted">
          <span className="size-4 rounded-full border-2 border-primary border-t-transparent animate-spin" />
          <span>Verifying enterprise session...</span>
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
