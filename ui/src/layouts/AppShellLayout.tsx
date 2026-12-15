import { useState, type ReactNode } from 'react';
import { NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import {
  Building2,
  ChevronRight,
  Database,
  FolderClosed,
  HelpCircle,
  History,
  LayoutDashboard,
  ListChecks,
  LogOut,
  RefreshCw,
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
import {
  APP_NAV_KEY,
  BADGE_VARIANT,
  ROUTE_PATH,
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
  onHelpClick?: () => void;
  headerActions?: ReactNode;
  children?: ReactNode;
}

interface HeaderBreadcrumbMeta {
  section?: string;
  pageTitle: string;
}

function resolveHeaderBreadcrumb(pathname: string): HeaderBreadcrumbMeta {
  if (pathname.startsWith(ROUTE_PATH.PRACTITIONERS)) {
    return { section: 'Credentialing', pageTitle: 'Practitioners' };
  }
  if (pathname.startsWith(ROUTE_PATH.ORGANIZATIONS)) {
    return { section: 'Credentialing', pageTitle: 'Organizations' };
  }
  if (pathname.startsWith(ROUTE_PATH.DOCUMENTS)) {
    return { section: 'Custody & Expiry', pageTitle: 'Document Vault' };
  }
  if (pathname.startsWith(ROUTE_PATH.SYNC_QUEUE)) {
    return { section: 'MDHHS Integration', pageTitle: 'Salesforce Sync Queue' };
  }
  if (pathname.startsWith(ROUTE_PATH.AUDIT)) {
    return { section: 'Administration', pageTitle: 'Activity Audit' };
  }
  if (pathname.startsWith(ROUTE_PATH.ADMIN_RBAC)) {
    return { section: 'Administration', pageTitle: 'Users & RBAC' };
  }
  if (pathname.startsWith(ROUTE_PATH.ADMIN_MASTER_DATA)) {
    return { section: 'Administration', pageTitle: 'Master Data' };
  }
  if (pathname.startsWith(ROUTE_PATH.SALESFORCE_SETTINGS)) {
    return { section: 'Administration', pageTitle: 'Salesforce Settings' };
  }
  if (pathname.startsWith(ROUTE_PATH.ADMIN_DATABASE_BACKUP)) {
    return { section: 'Administration', pageTitle: 'Database Backup' };
  }
  return { section: 'Overview', pageTitle: 'Dashboard' };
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
  onHelpClick,
  headerActions,
  children,
}: AppShellLayoutProps) {
  const navigate = useNavigate();
  const location = useLocation();
  const { user, hasPermission, hasAnyPermission, signOut } = useAuth();

  const [isGuidelinesOpen, setIsGuidelinesOpen] = useState(false);
  const headerBreadcrumb = resolveHeaderBreadcrumb(location.pathname);
  const counts: AppShellCounts = controlledCounts ?? {};
  const activeUser: AppShellUserProfile = user ?? {
    fullName: 'Not signed in',
    initials: '',
    role: USER_ROLE.READ_ONLY_VIEWER,
  };

  async function handleSignOutClick() {
    await signOut();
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
      icon: <LayoutDashboard className="size-4.5 shrink-0" aria-hidden="true" />,
    },
    {
      key: APP_NAV_KEY.PRACTITIONERS,
      label: 'Practitioners',
      to: ROUTE_PATH.PRACTITIONERS,
      icon: <Stethoscope className="size-4.5 shrink-0" aria-hidden="true" />,
      badgeCount: counts.practitioners,
      badgeVariant: BADGE_VARIANT.NEUTRAL,
      requiredPermission: PERMISSION_KEY.PRACTITIONER_READ,
    },
    {
      key: APP_NAV_KEY.ORGANIZATIONS,
      label: 'Organizations',
      to: ROUTE_PATH.ORGANIZATIONS,
      icon: <Building2 className="size-4.5 shrink-0" aria-hidden="true" />,
      badgeCount: counts.organizations,
      badgeVariant: BADGE_VARIANT.NEUTRAL,
      requiredPermission: PERMISSION_KEY.ORGANIZATION_READ,
    },
    {
      key: APP_NAV_KEY.DOCUMENTS,
      label: 'Document Vault',
      to: ROUTE_PATH.DOCUMENTS,
      icon: <FolderClosed className="size-4.5 shrink-0" aria-hidden="true" />,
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
      icon: <RefreshCw className="size-4.5 shrink-0" aria-hidden="true" />,
      badgeCount: counts.syncQueue,
      badgeVariant: BADGE_VARIANT.INFO,
      requiredAnyPermissions: [
        PERMISSION_KEY.SALESFORCE_PULL,
        PERMISSION_KEY.SALESFORCE_PUSH,
      ],
    },
  ];

  const adminNavItems: SidebarNavItem[] = [
    {
      key: APP_NAV_KEY.ACTIVITY_AUDIT,
      label: 'Activity Audit',
      to: ROUTE_PATH.AUDIT,
      icon: <History className="size-4.5 shrink-0" aria-hidden="true" />,
      requiredPermission: PERMISSION_KEY.AUDIT_VIEW,
    },
    {
      key: APP_NAV_KEY.MASTER_DATA,
      label: 'Master Data',
      to: ROUTE_PATH.ADMIN_MASTER_DATA,
      icon: <ListChecks className="size-4.5 shrink-0" aria-hidden="true" />,
      requiredPermission: PERMISSION_KEY.MASTER_DATA_MANAGE,
    },
    {
      key: APP_NAV_KEY.USERS_RBAC,
      label: 'Users & RBAC',
      to: ROUTE_PATH.ADMIN_RBAC,
      icon: <Users className="size-4.5 shrink-0" aria-hidden="true" />,
      requiredPermission: PERMISSION_KEY.RBAC_MANAGE,
    },
    {
      key: APP_NAV_KEY.SALESFORCE_SETTINGS,
      label: 'Salesforce Settings',
      to: ROUTE_PATH.SALESFORCE_SETTINGS,
      icon: <Settings className="size-4.5 shrink-0" aria-hidden="true" />,
      requiredPermission: PERMISSION_KEY.RBAC_MANAGE,
    },
    {
      key: APP_NAV_KEY.DATABASE_BACKUP,
      label: 'Database Backup',
      to: ROUTE_PATH.ADMIN_DATABASE_BACKUP,
      icon: <Database className="size-4.5 shrink-0" aria-hidden="true" />,
      requiredPermission: PERMISSION_KEY.DATABASE_BACKUP_MANAGE,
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
            'h-9.5 px-3 rounded-md flex items-center justify-between gap-2 font-label text-label-lg transition-colors duration-150',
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
                  'px-2 py-0.5 rounded-full text-micro font-label tabular-nums shrink-0',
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
      <aside className="w-60 shrink-0 h-screen bg-secondary text-on-secondary border-r border-secondary-hover flex flex-col justify-between sticky top-0">
        <div className="flex flex-col overflow-y-auto">
          {/* Brand Header */}
          <div className="h-15 px-4 border-b border-secondary-hover flex items-center gap-2.5">
            <div className="size-8 rounded-md bg-primary flex items-center justify-center text-on-primary shrink-0">
              <ShieldCheck className="size-4.5" aria-hidden="true" />
            </div>
            <div className="flex flex-col min-w-0">
              <span className="font-headline text-headline-md text-on-secondary leading-none">
                MediSync
              </span>
              <span className="font-label text-label-xs uppercase tracking-wider text-on-secondary/60 mt-0.5">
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
              <div className="size-8.5 rounded-full bg-primary text-on-primary font-label text-label-md flex items-center justify-center shrink-0">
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
              className="size-8 rounded-md text-on-secondary/70 hover:text-on-secondary hover:bg-secondary-hover flex items-center justify-center shrink-0 transition-colors duration-150"
            >
              <LogOut className="size-4" aria-hidden="true" />
            </button>
          </div>
        </div>
      </aside>

      {/* Main Workspace Column */}
      <div className="flex-1 min-w-0 flex flex-col">
        {/* Sticky 60px Top Header matching Sidebar Deep Midnight Indigo-Slate (#181D31) */}
        <header className="h-15 bg-secondary border-b border-secondary-hover text-on-secondary sticky top-0 z-20 px-6 flex items-center justify-between gap-md shrink-0">
          <nav aria-label="Breadcrumb" className="flex items-center gap-2 min-w-0">
            <span className="font-label text-label-md uppercase tracking-wider text-on-secondary/55 hidden sm:inline">
              MediSync
            </span>
            {headerBreadcrumb.section && (
              <>
                <ChevronRight
                  className="size-3.5 text-on-secondary/40 hidden sm:inline shrink-0"
                  aria-hidden="true"
                />
                <span className="font-label text-label-md text-on-secondary/70 hidden sm:inline truncate">
                  {headerBreadcrumb.section}
                </span>
              </>
            )}
            <ChevronRight
              className="size-3.5 text-on-secondary/40 hidden sm:inline shrink-0"
              aria-hidden="true"
            />
            <span className="font-headline text-headline-md text-on-secondary truncate">
              {headerBreadcrumb.pageTitle}
            </span>
          </nav>

          <div className="flex items-center gap-2 shrink-0">
            {headerActions}

            <ThemeToggleButton onDarkHeader />

            <button
              type="button"
              onClick={handleHelpTrigger}
              aria-label="MDHHS compliance help"
              title="MDHHS Compliance Guidelines"
              className="size-9 rounded-md border border-secondary-border bg-secondary-hover/70 hover:bg-secondary-hover text-on-secondary/85 hover:text-on-secondary flex items-center justify-center transition-colors duration-150 focus:outline-none focus:ring-2 focus:ring-primary/40"
            >
              <HelpCircle className="size-4.5" aria-hidden="true" />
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
