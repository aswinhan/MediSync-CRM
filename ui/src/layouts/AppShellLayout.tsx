import { useState, type ReactNode } from 'react';
import { NavLink, Outlet, useNavigate } from 'react-router-dom';
import {
  Bell,
  Building2,
  HelpCircle,
  History,
  LayoutDashboard,
  LogOut,
  RefreshCw,
  Search,
  ShieldCheck,
  Stethoscope,
  Users,
} from 'lucide-react';
import { StatusBadge } from '../components/ui/StatusBadge';
import {
  ALL_USER_ROLES,
  PERMISSION_KEY,
  useAuth,
  type PermissionKey,
} from '../features/auth';
import { useProfileStore } from '../services/profileStore';
import {
  APP_NAV_KEY,
  BADGE_VARIANT,
  ROUTE_PATH,
  SALESFORCE_ENVIRONMENT,
  SALESFORCE_ENVIRONMENT_LABELS,
  SYNC_STATUS,
  USER_ROLE,
  type AppNavKey,
  type BadgeVariant,
  type SalesforceEnvironment,
  type UserRole,
} from '../types/constants';

export interface AppShellCounts {
  practitioners?: number;
  organizations?: number;
  syncQueue?: number;
}

export interface AppShellUserProfile {
  fullName: string;
  initials: string;
  role: UserRole;
}

export interface AppShellLayoutProps {
  environment?: SalesforceEnvironment;
  onEnvironmentChange?: (nextEnvironment: SalesforceEnvironment) => void;
  counts?: AppShellCounts;
  searchQuery?: string;
  onSearchChange?: (nextQuery: string) => void;
  unreadNotificationsCount?: number;
  onNotificationsClick?: () => void;
  onHelpClick?: () => void;
  headerActions?: ReactNode;
  children?: ReactNode;
}

interface SidebarNavItem {
  key: AppNavKey;
  label: string;
  to: string;
  icon: ReactNode;
  badgeCount?: number;
  badgeVariant?: BadgeVariant;
  requiredPermission?: PermissionKey;
  requiredAnyPermissions?: readonly PermissionKey[];
}

const ENVIRONMENT_PILL_CLASSES: Record<SalesforceEnvironment, string> = {
  [SALESFORCE_ENVIRONMENT.SIT]:
    'bg-warning-subtle text-on-warning-subtle border-border-subtle',
  [SALESFORCE_ENVIRONMENT.UAT]:
    'bg-primary-subtle text-on-primary-subtle border-border-subtle',
  [SALESFORCE_ENVIRONMENT.PROD]:
    'bg-error-subtle text-on-error-subtle border-border-subtle',
};

export function AppShellLayout({
  environment: controlledEnvironment,
  onEnvironmentChange,
  counts: controlledCounts,
  searchQuery: controlledSearchQuery,
  onSearchChange,
  unreadNotificationsCount = 7,
  onNotificationsClick,
  onHelpClick,
  headerActions,
  children,
}: AppShellLayoutProps) {
  const navigate = useNavigate();
  const { user, hasPermission, hasAnyPermission, switchRole, signOut } =
    useAuth();
  const { practitioners, organizations } = useProfileStore();

  const pendingSyncCount =
    practitioners.filter(
      (item) =>
        item.syncStatus === SYNC_STATUS.FAILED ||
        (item.completedSteps === item.totalSteps &&
          item.syncStatus === SYNC_STATUS.NOT_SYNCED),
    ).length +
    organizations.filter(
      (item) =>
        item.syncStatus === SYNC_STATUS.FAILED ||
        (item.completedSteps === item.totalSteps &&
          item.syncStatus === SYNC_STATUS.NOT_SYNCED),
    ).length;

  const counts: AppShellCounts = controlledCounts ?? {
    practitioners: practitioners.length,
    organizations: organizations.length,
    syncQueue: pendingSyncCount,
  };

  const [localEnvironment, setLocalEnvironment] =
    useState<SalesforceEnvironment>(SALESFORCE_ENVIRONMENT.SIT);
  const [localSearchQuery, setLocalSearchQuery] = useState<string>('');

  const activeEnvironment = controlledEnvironment ?? localEnvironment;
  const activeSearchQuery = controlledSearchQuery ?? localSearchQuery;

  const activeUser: AppShellUserProfile = user ?? {
    fullName: 'Aswin Admin',
    initials: 'AS',
    role: USER_ROLE.SUPER_ADMIN,
  };

  const canSwitchEnvironment = hasAnyPermission([
    PERMISSION_KEY.RBAC_MANAGE,
    PERMISSION_KEY.SALESFORCE_PUSH,
  ]);

  function handleEnvironmentSelect(nextEnvironment: SalesforceEnvironment) {
    if (onEnvironmentChange) {
      onEnvironmentChange(nextEnvironment);
      return;
    }
    setLocalEnvironment(nextEnvironment);
  }

  function handleSearchInput(nextQuery: string) {
    if (onSearchChange) {
      onSearchChange(nextQuery);
      return;
    }
    setLocalSearchQuery(nextQuery);
  }

  function handleSignOutClick() {
    signOut();
    navigate(ROUTE_PATH.LOGIN, { replace: true });
  }

  const primaryNavItems: SidebarNavItem[] = [
    {
      key: APP_NAV_KEY.DASHBOARD,
      label: 'Dashboard',
      to: ROUTE_PATH.DASHBOARD,
      icon: <LayoutDashboard className="h-5 w-5 shrink-0" aria-hidden="true" />,
    },
    {
      key: APP_NAV_KEY.PRACTITIONERS,
      label: 'Practitioners',
      to: ROUTE_PATH.PRACTITIONERS,
      icon: <Stethoscope className="h-5 w-5 shrink-0" aria-hidden="true" />,
      badgeCount: counts.practitioners,
      badgeVariant: BADGE_VARIANT.NEUTRAL,
      requiredPermission: PERMISSION_KEY.PRACTITIONER_READ,
    },
    {
      key: APP_NAV_KEY.ORGANIZATIONS,
      label: 'Organizations',
      to: ROUTE_PATH.ORGANIZATIONS,
      icon: <Building2 className="h-5 w-5 shrink-0" aria-hidden="true" />,
      badgeCount: counts.organizations,
      badgeVariant: BADGE_VARIANT.NEUTRAL,
      requiredPermission: PERMISSION_KEY.ORGANIZATION_READ,
    },
    {
      key: APP_NAV_KEY.SYNC_QUEUE,
      label: 'Salesforce Sync Queue',
      to: ROUTE_PATH.SYNC_QUEUE,
      icon: <RefreshCw className="h-5 w-5 shrink-0" aria-hidden="true" />,
      badgeCount: counts.syncQueue,
      badgeVariant: BADGE_VARIANT.INFO,
      requiredAnyPermissions: [
        PERMISSION_KEY.SALESFORCE_PULL,
        PERMISSION_KEY.SALESFORCE_PUSH,
      ],
    },
    {
      key: APP_NAV_KEY.ACTIVITY_AUDIT,
      label: 'Activity Audit',
      to: ROUTE_PATH.AUDIT,
      icon: <History className="h-5 w-5 shrink-0" aria-hidden="true" />,
      requiredPermission: PERMISSION_KEY.AUDIT_VIEW,
    },
  ];

  const adminNavItems: SidebarNavItem[] = [
    {
      key: APP_NAV_KEY.USERS_RBAC,
      label: 'Users & RBAC',
      to: ROUTE_PATH.ADMIN_RBAC,
      icon: <Users className="h-5 w-5 shrink-0" aria-hidden="true" />,
      requiredPermission: PERMISSION_KEY.RBAC_MANAGE,
    },
  ];

  function isNavItemVisible(navItem: SidebarNavItem): boolean {
    if (
      navItem.requiredPermission &&
      !hasPermission(navItem.requiredPermission)
    ) {
      return false;
    }
    if (
      navItem.requiredAnyPermissions &&
      !hasAnyPermission(navItem.requiredAnyPermissions)
    ) {
      return false;
    }
    return true;
  }

  const visiblePrimaryItems = primaryNavItems.filter(isNavItemVisible);
  const visibleAdminItems = adminNavItems.filter(isNavItemVisible);

  function renderNavLink(navItem: SidebarNavItem) {
    return (
      <NavLink
        key={navItem.key}
        to={navItem.to}
        className={({ isActive }) =>
          [
            'h-[40px] px-sm rounded-md flex items-center justify-between gap-sm font-label text-label-lg transition-colors duration-150',
            isActive
              ? 'bg-primary-subtle text-on-primary-subtle'
              : 'text-on-surface-muted hover:bg-surface-subtle hover:text-on-surface',
          ].join(' ')
        }
      >
        <span className="flex items-center gap-sm min-w-0">
          {navItem.icon}
          <span className="truncate">{navItem.label}</span>
        </span>
        {navItem.badgeCount !== undefined && (
          <StatusBadge
            variant={navItem.badgeVariant ?? BADGE_VARIANT.NEUTRAL}
            label={String(navItem.badgeCount)}
            isTabular
            className="min-w-[26px] justify-center"
          />
        )}
      </NavLink>
    );
  }

  return (
    <div className="min-h-screen flex bg-neutral text-on-surface">
      {/* Fixed 240px Left Sidebar */}
      <aside className="w-[240px] shrink-0 min-h-screen bg-surface border-r border-border-subtle flex flex-col justify-between sticky top-0 h-screen">
        <div className="flex flex-col overflow-y-auto">
          {/* Brand Header + Environment Pill */}
          <div className="p-md border-b border-border-subtle flex flex-col gap-sm">
            <div className="flex items-center gap-sm">
              <div className="w-[32px] h-[32px] rounded-md bg-primary flex items-center justify-center text-on-primary shrink-0">
                <ShieldCheck className="h-[18px] w-[18px]" aria-hidden="true" />
              </div>
              <span className="font-headline text-headline-md text-on-surface leading-none">
                MediSync
              </span>
            </div>

            {canSwitchEnvironment ? (
              <select
                aria-label="Salesforce environment"
                value={activeEnvironment}
                onChange={(event) =>
                  handleEnvironmentSelect(
                    event.target.value as SalesforceEnvironment,
                  )
                }
                className={`w-full h-[32px] px-sm rounded-md border font-label text-label-md focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20 cursor-pointer ${ENVIRONMENT_PILL_CLASSES[activeEnvironment]}`}
              >
                {Object.values(SALESFORCE_ENVIRONMENT).map((environmentKey) => (
                  <option key={environmentKey} value={environmentKey}>
                    {SALESFORCE_ENVIRONMENT_LABELS[environmentKey]}
                  </option>
                ))}
              </select>
            ) : (
              <div
                aria-label="Salesforce environment"
                className={`h-[32px] px-sm rounded-md border flex items-center font-label text-label-md ${ENVIRONMENT_PILL_CLASSES[activeEnvironment]}`}
              >
                {SALESFORCE_ENVIRONMENT_LABELS[activeEnvironment]}
              </div>
            )}
          </div>

          {/* Primary Navigation */}
          <nav aria-label="Main navigation" className="p-md flex flex-col gap-xs">
            {visiblePrimaryItems.map(renderNavLink)}
          </nav>

          {/* Administration Navigation (RBAC-Gated) */}
          {visibleAdminItems.length > 0 && (
            <div className="px-md pt-sm pb-md border-t border-border-subtle flex flex-col gap-xs">
              <span className="px-sm py-xs font-label text-label-md uppercase text-on-surface-muted">
                Administration
              </span>
              {visibleAdminItems.map(renderNavLink)}
            </div>
          )}
        </div>

        {/* Bottom User Card + Discreet Prototype Role Switcher */}
        <div className="p-md border-t border-border-subtle flex flex-col gap-sm">
          <div className="flex items-center justify-between gap-sm">
            <div className="flex items-center gap-sm min-w-0">
              <div className="w-[36px] h-[36px] rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md flex items-center justify-center shrink-0">
                {activeUser.initials}
              </div>
              <div className="min-w-0 flex flex-col gap-1">
                <p className="font-label text-label-lg text-on-surface leading-tight truncate">
                  {activeUser.fullName}
                </p>
                <StatusBadge
                  variant={
                    activeUser.role === USER_ROLE.SUPER_ADMIN ||
                    activeUser.role === USER_ROLE.CREDENTIALING_ADMIN
                      ? BADGE_VARIANT.INFO
                      : activeUser.role === USER_ROLE.PSV_VERIFIER
                        ? BADGE_VARIANT.PSV
                        : BADGE_VARIANT.NEUTRAL
                  }
                  label={activeUser.role}
                />
              </div>
            </div>

            <button
              type="button"
              onClick={handleSignOutClick}
              aria-label="Sign out"
              title="Sign Out"
              className="w-[32px] h-[32px] rounded-md text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle flex items-center justify-center shrink-0 transition-colors duration-150"
            >
              <LogOut className="h-4 w-4" aria-hidden="true" />
            </button>
          </div>

          {/* Discreet RBAC Role Switcher for Prototype Testing */}
          <div className="pt-xs border-t border-border-subtle flex flex-col gap-xs">
            <label
              htmlFor="sidebar-role-switcher"
              className="font-label text-label-sm text-on-surface-muted flex items-center justify-between"
            >
              <span>Test Role (RBAC)</span>
            </label>
            <select
              id="sidebar-role-switcher"
              aria-label="Switch testing role"
              value={activeUser.role}
              onChange={(event) => switchRole(event.target.value as UserRole)}
              className="w-full h-[30px] px-xs rounded-sm border border-border-subtle bg-neutral text-body-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20 cursor-pointer"
            >
              {ALL_USER_ROLES.map((roleOption) => (
                <option key={roleOption} value={roleOption}>
                  {roleOption}
                </option>
              ))}
            </select>
          </div>
        </div>
      </aside>

      {/* Main Workspace Column */}
      <div className="flex-1 min-w-0 flex flex-col">
        {/* Sticky 64px Top Header */}
        <header className="h-[64px] bg-surface border-b border-border-subtle sticky top-0 z-20 px-xl flex items-center justify-between gap-md shrink-0">
          <div className="relative w-full max-w-[512px]">
            <Search
              className="h-[18px] w-[18px] text-on-surface-muted absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none"
              aria-hidden="true"
            />
            <input
              type="search"
              aria-label="Global quick search"
              value={activeSearchQuery}
              onChange={(event) => handleSearchInput(event.target.value)}
              placeholder="Search by Provider Name, NPI, Tax ID, or Salesforce ID..."
              className="w-full h-[40px] pl-9 pr-14 rounded-md border border-border bg-neutral text-body-md text-on-surface placeholder:text-on-surface-muted focus:bg-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            />
            <span className="mono-id text-label-sm text-on-surface-muted bg-surface border border-border-subtle px-xs rounded-sm absolute right-3 top-1/2 -translate-y-1/2 pointer-events-none">
              ⌘K
            </span>
          </div>

          <div className="flex items-center gap-sm shrink-0">
            {headerActions}

            <button
              type="button"
              onClick={onNotificationsClick}
              aria-label={`Notifications (${unreadNotificationsCount} unread)`}
              title="Expiration & PSV notifications"
              className="relative w-[40px] h-[40px] rounded-md border border-border-subtle bg-surface hover:bg-surface-subtle text-on-surface-muted flex items-center justify-center transition-colors duration-150"
            >
              <Bell className="h-5 w-5" aria-hidden="true" />
              {unreadNotificationsCount > 0 && (
                <span
                  aria-hidden="true"
                  className="w-[8px] h-[8px] rounded-full bg-error absolute top-2 right-2"
                />
              )}
            </button>

            <button
              type="button"
              onClick={onHelpClick}
              aria-label="MDHHS compliance help"
              title="MDHHS compliance guidance"
              className="w-[40px] h-[40px] rounded-md border border-border-subtle bg-surface hover:bg-surface-subtle text-on-surface-muted flex items-center justify-center transition-colors duration-150"
            >
              <HelpCircle className="h-5 w-5" aria-hidden="true" />
            </button>
          </div>
        </header>

        {/* Fluid Main Workspace Canvas (#F8FAFC, 32px padding) */}
        <main className="flex-1 p-xl flex flex-col gap-lg">
          {children ?? <Outlet />}
        </main>
      </div>
    </div>
  );
}
