import {
  BrowserRouter,
  Navigate,
  Route,
  Routes,
  useNavigate,
} from 'react-router-dom';
import { Button, StatusBadge } from '../components/ui';
import { RbacPage } from '../features/admin';
import { AuditLogPage } from '../features/audit';
import {
  LoginPage,
  PERMISSION_KEY,
  ProtectedRoute,
} from '../features/auth';
import { DashboardPage } from '../features/dashboard';
import { OrganizationDirectoryPage } from '../features/organizations';
import { OrganizationWizardPage } from '../features/organizations/wizard';
import { PractitionerDirectoryPage } from '../features/practitioners';
import { PractitionerWizardPage } from '../features/practitioners/wizard';
import { AppShellLayout } from '../layouts';
import {
  BADGE_VARIANT,
  BUTTON_VARIANT,
  ROUTE_PATH,
} from '../types/constants';

interface DirectoryStubProps {
  title: string;
  description: string;
  createLabel?: string;
  createRoute?: string;
  canCreate?: boolean;
  canDelete?: boolean;
}

function DirectoryPlaceholderPage({
  title,
  description,
  createLabel,
  createRoute,
  canCreate = false,
  canDelete = false,
}: DirectoryStubProps) {
  const navigate = useNavigate();

  return (
    <section className="bg-surface border border-border-subtle rounded-lg p-xl flex flex-col gap-md">
      <div className="flex flex-wrap items-start justify-between gap-md">
        <div className="flex flex-col gap-xs">
          <h1 className="font-headline text-headline-display text-on-surface">
            {title}
          </h1>
          <p className="font-body text-body-md text-on-surface-muted">
            {description}
          </p>
        </div>

        <div className="flex items-center gap-sm">
          {canDelete && (
            <StatusBadge
              variant={BADGE_VARIANT.ERROR}
              label="Admin Delete Enabled"
            />
          )}
          {createLabel && createRoute && (
            <Button
              variant={BUTTON_VARIANT.PRIMARY}
              disabled={!canCreate}
              onClick={() => navigate(createRoute)}
            >
              {createLabel}
            </Button>
          )}
        </div>
      </div>
    </section>
  );
}

export function AppRouter() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path={ROUTE_PATH.LOGIN} element={<LoginPage />} />

        <Route
          element={
            <ProtectedRoute>
              <AppShellLayout />
            </ProtectedRoute>
          }
        >
          <Route path={ROUTE_PATH.DASHBOARD} element={<DashboardPage />} />

          <Route
            path={ROUTE_PATH.PRACTITIONERS}
            element={
              <ProtectedRoute
                requiredPermission={PERMISSION_KEY.PRACTITIONER_READ}
                wrapInAppShell={false}
              >
                <PractitionerDirectoryPage />
              </ProtectedRoute>
            }
          />

          <Route
            path={ROUTE_PATH.ORGANIZATIONS}
            element={
              <ProtectedRoute
                requiredPermission={PERMISSION_KEY.ORGANIZATION_READ}
                wrapInAppShell={false}
              >
                <OrganizationDirectoryPage />
              </ProtectedRoute>
            }
          />

          <Route
            path={ROUTE_PATH.SYNC_QUEUE}
            element={
              <ProtectedRoute
                requiredAnyPermissions={[
                  PERMISSION_KEY.SALESFORCE_PULL,
                  PERMISSION_KEY.SALESFORCE_PUSH,
                ]}
                wrapInAppShell={false}
              >
                <DirectoryPlaceholderPage
                  title="Salesforce Sync Queue"
                  description="Review pending Composite API payloads, edit locks, and MDHHS sync retries."
                />
              </ProtectedRoute>
            }
          />

          <Route
            path={ROUTE_PATH.AUDIT}
            element={
              <ProtectedRoute
                requiredPermission={PERMISSION_KEY.AUDIT_VIEW}
                wrapInAppShell={false}
              >
                <AuditLogPage />
              </ProtectedRoute>
            }
          />

          <Route
            path={ROUTE_PATH.ADMIN_RBAC}
            element={
              <ProtectedRoute
                requiredPermission={PERMISSION_KEY.RBAC_MANAGE}
                wrapInAppShell={false}
              >
                <RbacPage />
              </ProtectedRoute>
            }
          />
        </Route>

        <Route
          path={ROUTE_PATH.PRACTITIONER_NEW}
          element={
            <ProtectedRoute
              requiredPermission={PERMISSION_KEY.PRACTITIONER_CREATE}
            >
              <PractitionerWizardPage />
            </ProtectedRoute>
          }
        />

        <Route
          path={ROUTE_PATH.PRACTITIONER_EDIT}
          element={
            <ProtectedRoute
              requiredAnyPermissions={[
                PERMISSION_KEY.PRACTITIONER_EDIT_CVO,
                PERMISSION_KEY.PRACTITIONER_EDIT_PSV,
              ]}
            >
              <PractitionerWizardPage />
            </ProtectedRoute>
          }
        />

        <Route
          path={ROUTE_PATH.ORGANIZATION_NEW}
          element={
            <ProtectedRoute
              requiredPermission={PERMISSION_KEY.ORGANIZATION_CREATE}
            >
              <OrganizationWizardPage />
            </ProtectedRoute>
          }
        />

        <Route
          path={ROUTE_PATH.ORGANIZATION_EDIT}
          element={
            <ProtectedRoute
              requiredAnyPermissions={[
                PERMISSION_KEY.ORGANIZATION_EDIT_CVO,
                PERMISSION_KEY.ORGANIZATION_EDIT_PSV,
              ]}
            >
              <OrganizationWizardPage />
            </ProtectedRoute>
          }
        />

        <Route
          path={ROUTE_PATH.ROOT}
          element={<Navigate to={ROUTE_PATH.DASHBOARD} replace />}
        />
        <Route
          path="*"
          element={<Navigate to={ROUTE_PATH.DASHBOARD} replace />}
        />
      </Routes>
    </BrowserRouter>
  );
}
