import { lazy, Suspense } from 'react';
import {
  BrowserRouter,
  Navigate,
  Route,
  Routes,
} from 'react-router-dom';
import { PERMISSION_KEY, ProtectedRoute, LoginPage } from '../features/auth';
import { AppShellLayout } from '../layouts';
import { ROUTE_PATH } from '../types/constants';

const MasterDataPage = lazy(() => import('../features/admin/MasterDataPage').then((module) => ({ default: module.MasterDataPage })));
const RbacPage = lazy(() => import('../features/admin/RbacPage').then((module) => ({ default: module.RbacPage })));
const DatabaseBackupPage = lazy(() => import('../features/admin/DatabaseBackupPage').then((module) => ({ default: module.DatabaseBackupPage })));
const AuditLogPage = lazy(() => import('../features/audit/AuditLogPage').then((module) => ({ default: module.AuditLogPage })));
const DashboardPage = lazy(() => import('../features/dashboard/DashboardPage').then((module) => ({ default: module.DashboardPage })));
const DocumentVaultPage = lazy(() => import('../features/documents/DocumentVaultPage').then((module) => ({ default: module.DocumentVaultPage })));
const OrganizationDirectoryPage = lazy(() => import('../features/organizations/OrganizationDirectoryPage').then((module) => ({ default: module.OrganizationDirectoryPage })));
const OrganizationWizardPage = lazy(() => import('../features/organizations/wizard/OrganizationWizardPage').then((module) => ({ default: module.OrganizationWizardPage })));
const PractitionerDirectoryPage = lazy(() => import('../features/practitioners/PractitionerDirectoryPage').then((module) => ({ default: module.PractitionerDirectoryPage })));
const PractitionerWizardPage = lazy(() => import('../features/practitioners/wizard/PractitionerWizardPage').then((module) => ({ default: module.PractitionerWizardPage })));
const SalesforceSettingsPage = lazy(() => import('../features/salesforce/SalesforceSettingsPage').then((module) => ({ default: module.SalesforceSettingsPage })));
const SalesforceSyncQueuePage = lazy(() => import('../features/salesforce/SalesforceSyncQueuePage').then((module) => ({ default: module.SalesforceSyncQueuePage })));

export function AppRouter() {
  return (
    <BrowserRouter>
      <Suspense fallback={<div role="status" className="p-6">Loading page…</div>}>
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
            path={ROUTE_PATH.ADMIN_MASTER_DATA}
            element={
              <ProtectedRoute
                requiredPermission={PERMISSION_KEY.MASTER_DATA_MANAGE}
                wrapInAppShell={false}
              >
                <MasterDataPage />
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

          <Route
            path={ROUTE_PATH.ADMIN_DATABASE_BACKUP}
            element={
              <ProtectedRoute
                requiredPermission={PERMISSION_KEY.DATABASE_BACKUP_MANAGE}
                wrapInAppShell={false}
              >
                <DatabaseBackupPage />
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
      </Suspense>
    </BrowserRouter>
  );
}
