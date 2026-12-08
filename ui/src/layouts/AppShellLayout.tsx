import { useState, type ReactNode } from 'react';
import { NavLink, Outlet, useNavigate } from 'react-router-dom';
import {
  Building2,
  FolderClosed,
  HelpCircle,
  History,
  LayoutDashboard,
  LogOut,
  RefreshCw,
  Search,
  Settings,
  ShieldCheck,
  Stethoscope,
  Users,
} from 'lucide-react';
import { MdHhsGuidelinesDrawer } from '../components/layout/MdHhsGuidelinesDrawer';
import { ThemeToggleButton } from '../components/theme/ThemeProvider';
import { StatusBadge } from '../components/ui/StatusBadge';
import {
  PERMISSION_KEY,
  useAuth,
  type PermissionKey,
} from '../features/auth';
import { useProfileStore } from '../services/profileStore';
import {
  APP_NAV_KEY,
  BADGE_VARIANT,
  ROUTE_PATH,
  SYNC_STATUS,
  USER_ROLE,
  type AppNavKey,
  type BadgeVariant,
  type UserRole,
} from '../types/constants';

export interface AppShellCounts {
  practitioners?: number;
  organizations?: number;
  documents?: number;
  syncQueue?: number;
}

export interface AppShellUserProfile {
  fullName: string;
  initials: string;
  role: UserRole;
}

export interface AppShellLayoutProps {
  counts?: AppShellCounts;
  searchQuery?: string;
  onSearchChange?: (nextQuery: string) => void;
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

export function AppShellLayout({
  counts: controlledCounts,
  searchQuery: controlledSearchQuery,
  onSearchChange,
  onHelpClick,
  headerActions,
  children,
}: AppShellLayoutProps) {
  const navigate = useNavigate();
  const { user, hasPermission, hasAnyPermission, signOut } = useAuth();
  const { practitioners, organizations, documents } = useProfileStore();

  const [isGuidelinesOpen, setIsGuidelinesOpen] = useState(false);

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
    documents: documents.length,
    syncQueue: pendingSyncCount,
  };

  const [localSearchQuery, setLocalSearchQuery] = useState<string>('');
  const activeSearchQuery = controlledSearchQuery ?? localSearchQuery;

  const activeUser: AppShellUserProfile = user ?? {
    fullName: 'Aswin Admin',
    initials: 'AS',
    role: USER_ROLE.SUPER_ADMIN,
  };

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

  function handleHelpTrigger() {
    if (onHelpClick) {
      onHelpClick();
      return;
    }
    setIsGuidelinesOpen(true);
  }

  const primaryNavItems: SidebarNavItem[] = [
    {
      key: APP_NAV_KEY.DASHBOARD,
      label: 'Dashboard',
      to: ROUTE_PATH.DASHBOARD,
      icon: <LayoutDashboard className="h-[18px] w-[18px] shrink-0" aria-hidden="true" />,
    },
    {
      key: APP_NAV_KEY.PRACTITIONERS,
      label: 'Practitioners',
      to: ROUTE_PATH.PRACTITIONERS,
      icon: <Stethoscope className="h-[18px] w-[18px] shrink-0" aria-hidden="true" />,
      badgeCount: counts.practitioners,
      badgeVariant: BADGE_VARIANT.NEUTRAL,
      requiredPermission: PERMISSION_KEY.PRACTITIONER_READ,
    },
    {
      key: APP_NAV_KEY.ORGANIZATIONS,
      label: 'Organizations',
      to: ROUTE_PATH.ORGANIZATIONS,
      icon: <Building2 className="h-[18px] w-[18px] shrink-0" aria-hidden="true" />,
      badgeCount: counts.organizations,
      badgeVariant: BADGE_VARIANT.NEUTRAL,
      requiredPermission: PERMISSION_KEY.ORGANIZATION_READ,
    },
    {
      key: APP_NAV_KEY.DOCUMENTS,
      label: 'Document Vault',
      to: ROUTE_PATH.DOCUMENTS,
      icon: <FolderClosed className="h-[18px] w-[18px] shrink-0" aria-hidden="true" />,
      badgeCount: counts.documents,
      badgeVariant: BADGE_VARIANT.NEUTRAL,
      requiredAnyPermissions: [
        PERMISSION_KEY.PRACTITIONER_READ,
        PERMISSION_KEY.ORGANIZATION_READ,
      ],
    },
    {
      key: APP_NAV_KEY.SYNC_QUEUE,
      label: 'Salesforce Sync Queue',
      to: ROUTE_PATH.SYNC_QUEUE,
      icon: <RefreshCw className="h-[18px] w-[18px] shrink-0" aria-hidden="true" />,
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
      icon: <History className="h-[18px] w-[18px] shrink-0" aria-hidden="true" />,
      requiredPermission: PERMISSION_KEY.AUDIT_VIEW,
    },
  ];

  const adminNavItems: SidebarNavItem[] = [
    {
      key: APP_NAV_KEY.USERS_RBAC,
      label: 'Users & RBAC',
      to: ROUTE_PATH.ADMIN_RBAC,
      icon: <Users className="h-[18px] w-[18px] shrink-0" aria-hidden="true" />,
      requiredPermission: PERMISSION_KEY.RBAC_MANAGE,
    },
    {
      key: APP_NAV_KEY.SALESFORCE_SETTINGS,
      label: 'Salesforce Settings',
      to: ROUTE_PATH.SALESFORCE_SETTINGS,
      icon: <Settings className="h-[18px] w-[18px] shrink-0" aria-hidden="true" />,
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
            'h-[38px] px-3 rounded-md flex items-center justify-between gap-2 font-label text-label-lg transition-colors duration-150',
            isActive
              ? 'bg-primary text-on-primary shadow-sm'
              : 'text-on-secondary/75 hover:bg-secondary-hover hover:text-on-secondary',
          ].join(' ')
        }
      >
        {({ isActive }) => (
          <>
            <span className="flex items-center gap-2.5 min-w-0">
              {navItem.icon}
              <span className="truncate">{navItem.label}</span>
            </span>
            {navItem.badgeCount !== undefined && (
              <span
                className={[
                  'px-2 py-0.5 rounded-full text-[11px] font-label tabular-nums shrink-0',
                  isActive
                    ? 'bg-white/20 text-white'
                    : 'bg-secondary-hover text-on-secondary/90',
                ].join(' ')}
              >
                {navItem.badgeCount}
              </span>
            )}
          </>
        )}
      </NavLink>
    );
  }

  return (
    <div className="min-h-screen flex bg-neutral text-on-surface">
      {/* Fixed 240px Left Sidebar (30% Deep Midnight Indigo-Slate #181D31) */}
      <aside className="w-[240px] shrink-0 min-h-screen bg-secondary text-on-secondary border-r border-secondary-hover flex flex-col justify-between sticky top-0 h-screen">
        <div className="flex flex-col overflow-y-auto">
          {/* Brand Header */}
          <div className="h-[60px] px-4 border-b border-secondary-hover flex items-center gap-2.5">
            <div className="w-[32px] h-[32px] rounded-md bg-primary flex items-center justify-center text-on-primary shrink-0">
              <ShieldCheck className="h-[18px] w-[18px]" aria-hidden="true" />
            </div>
            <div className="flex flex-col min-w-0">
              <span className="font-headline text-headline-md text-on-secondary leading-none">
                MediSync
              </span>
              <span className="font-label text-[10px] uppercase tracking-wider text-on-secondary/60 mt-0.5">
                CVO &amp; PSV CRM
              </span>
            </div>
          </div>

          {/* Primary Navigation */}
          <nav aria-label="Main navigation" className="p-3 flex flex-col gap-1">
            {visiblePrimaryItems.map(renderNavLink)}
          </nav>

          {/* Administration Navigation (RBAC-Gated) */}
          {visibleAdminItems.length > 0 && (
            <div className="px-3 pt-3 pb-4 border-t border-secondary-hover flex flex-col gap-1">
              <span className="px-3 py-1 font-label text-label-md uppercase text-on-secondary/50">
                Administration
              </span>
              {visibleAdminItems.map(renderNavLink)}
            </div>
          )}
        </div>

        {/* Clean Bottom User Card (No prototype role switcher) */}
        <div className="p-3 border-t border-secondary-hover">
          <div className="flex items-center justify-between gap-2 rounded-md bg-secondary-hover/50 p-2">
            <div className="flex items-center gap-2.5 min-w-0">
              <div className="w-[34px] h-[34px] rounded-full bg-primary text-on-primary font-label text-label-md flex items-center justify-center shrink-0">
                {activeUser.initials}
              </div>
              <div className="min-w-0 flex flex-col gap-0.5">
                <p className="font-label text-label-lg text-on-secondary leading-tight truncate">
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
              className="w-[32px] h-[32px] rounded-md text-on-secondary/70 hover:text-on-secondary hover:bg-secondary-hover flex items-center justify-center shrink-0 transition-colors duration-150"
            >
              <LogOut className="h-4 w-4" aria-hidden="true" />
            </button>
          </div>
        </div>
      </aside>

      {/* Main Workspace Column */}
      <div className="flex-1 min-w-0 flex flex-col">
        {/* Sticky 60px Top Header (Soft Alabaster Pearl / Dark Pearl, NO ⌘K badge, NO notification bell) */}
        <header className="h-[60px] bg-surface border-b border-border sticky top-0 z-20 px-6 flex items-center justify-between gap-md shrink-0">
          <div className="relative w-full max-w-[480px]">
            <Search
              className="h-[17px] w-[17px] text-on-surface-muted absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none"
              aria-hidden="true"
            />
            <input
              type="search"
              aria-label="Global quick search"
              value={activeSearchQuery}
              onChange={(event) => handleSearchInput(event.target.value)}
              placeholder="Search Providers, Organizations, NPI, Tax ID, or Salesforce ID..."
              className="w-full h-[38px] pl-9 pr-3 rounded-md border border-border bg-surface-input text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            />
          </div>

          <div className="flex items-center gap-2 shrink-0">
            {headerActions}

            <ThemeToggleButton />

            <button
              type="button"
              onClick={handleHelpTrigger}
              aria-label="MDHHS compliance help"
              title="MDHHS Compliance Guidelines"
              className="w-[36px] h-[36px] rounded-md border border-border-subtle bg-surface-input hover:bg-surface-subtle text-on-surface-muted hover:text-on-surface flex items-center justify-center transition-colors duration-150"
            >
              <HelpCircle className="h-[18px] w-[18px]" aria-hidden="true" />
            </button>
          </div>
        </header>

        {/* Fluid Main Workspace Canvas (#E8ECF1 Light / #0C101D Dark, 24px padding) */}
        <main className="flex-1 p-6 flex flex-col gap-5">
          {children ?? <Outlet />}
        </main>
      </div>

      <MdHhsGuidelinesDrawer
        isOpen={isGuidelinesOpen}
        onClose={() => setIsGuidelinesOpen(false)}
      />
    </div>
  );
}
