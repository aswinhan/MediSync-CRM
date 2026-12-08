import {
  BrowserRouter,
  Navigate,
  Route,
  Routes,
} from 'react-router-dom';
import { RbacPage } from '../features/admin';
import { AuditLogPage } from '../features/audit';
import {
  LoginPage,
  PERMISSION_KEY,
  ProtectedRoute,
} from '../features/auth';
import { DashboardPage } from '../features/dashboard';
import { DocumentVaultPage } from '../features/documents';
import { OrganizationDirectoryPage } from '../features/organizations';
import { OrganizationWizardPage } from '../features/organizations/wizard';
import { PractitionerDirectoryPage } from '../features/practitioners';
import { PractitionerWizardPage } from '../features/practitioners/wizard';
import {
  SalesforceSettingsPage,
  SalesforceSyncQueuePage,
} from '../features/salesforce';
import { AppShellLayout } from '../layouts';
import { ROUTE_PATH } from '../types/constants';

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
            path={ROUTE_PATH.DOCUMENTS}
            element={
              <ProtectedRoute
                requiredAnyPermissions={[
                  PERMISSION_KEY.PRACTITIONER_READ,
                  PERMISSION_KEY.ORGANIZATION_READ,
                ]}
                wrapInAppShell={false}
              >
                <DocumentVaultPage />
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
                <SalesforceSyncQueuePage />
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

          <Route
            path={ROUTE_PATH.SALESFORCE_SETTINGS}
            element={
              <ProtectedRoute
                requiredPermission={PERMISSION_KEY.RBAC_MANAGE}
                wrapInAppShell={false}
              >
                <SalesforceSettingsPage />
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
