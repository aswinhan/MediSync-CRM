import { useEffect, useMemo, useRef, useState } from 'react';
import {
  columnVisibilityFeature,
  createColumnHelper,
  createPaginatedRowModel,
  createSortedRowModel,
  rowPaginationFeature,
  rowSortingFeature,
  sortFn_alphanumeric,
  sortFn_basic,
  sortFn_text,
  tableFeatures,
  useTable,
  type ColumnVisibilityState,
  type PaginationState,
  type SortingState,
} from '@tanstack/react-table';
import {
  ArrowDown,
  ArrowUp,
  ArrowUpDown,
  CheckCircle2,
  Columns3,
  Download,
  KeyRound,
  Lock,
  RotateCcw,
  Search,
  Shield,
  SlidersHorizontal,
  UserCheck,
  UserPlus,
  Users,
  UserX,
  X,
} from 'lucide-react';
import { DataTablePagination } from '../../components/directory';
import {
  Button,
  CustomSelect,
  FormInput,
  FormSelect,
  SlideOverDrawer,
  StatusBadge,
} from '../../components/ui';
import type { StaffUserRecord } from '../../data/mockProfiles';
import { profileStoreActions, useProfileStore } from '../../services/profileStore';
import {
  exportRecordsAsCsv,
  exportRecordsAsJson,
} from '../../utils/exportHelpers';
import {
  ALL_USER_ROLES,
  PERMISSION_KEY,
  useAuth,
  type PermissionKey,
} from '../auth';
import {
  BADGE_VARIANT,
  BUTTON_SIZE,
  BUTTON_VARIANT,
  USER_ROLE,
  type UserRole,
} from '../../types/constants';

interface PermissionGroupSpec {
  groupTitle: string;
  items: readonly {
    key: PermissionKey;
    label: string;
    description: string;
  }[];
}

const PERMISSION_GROUPS: readonly PermissionGroupSpec[] = [
  {
    groupTitle: 'Practitioner Credentialing',
    items: [
      {
        key: PERMISSION_KEY.PRACTITIONER_READ,
        label: 'View Practitioners',
        description: 'Read practitioner directories and profile forms.',
      },
      {
        key: PERMISSION_KEY.PRACTITIONER_CREATE,
        label: 'Create Practitioners',
        description: 'Start new MDHHS practitioner enrollment drafts.',
      },
      {
        key: PERMISSION_KEY.PRACTITIONER_EDIT_CVO,
        label: 'Edit Practitioner CVO (Steps 1–4)',
        description: 'Modify identity, education, licenses, and disclosures.',
      },
      {
        key: PERMISSION_KEY.PRACTITIONER_EDIT_PSV,
        label: 'Verify Practitioner PSV (Step 5)',
        description: 'Complete sanctions checks and attach PSV PDFs.',
      },
      {
        key: PERMISSION_KEY.PRACTITIONER_DELETE,
        label: 'Delete Practitioner (Admin)',
        description: 'Soft-delete practitioner profiles with mandatory reason.',
      },
    ],
  },
  {
    groupTitle: 'Organization Credentialing',
    items: [
      {
        key: PERMISSION_KEY.ORGANIZATION_READ,
        label: 'View Organizations',
        description: 'Browse organization directories and site rosters.',
      },
      {
        key: PERMISSION_KEY.ORGANIZATION_CREATE,
        label: 'Create Organizations',
        description: 'Initiate new multi-site organization profiles.',
      },
      {
        key: PERMISSION_KEY.ORGANIZATION_EDIT_CVO,
        label: 'Edit Organization CVO (Steps 1–4)',
        description: 'Update sites, direct services, COI docs, and disclosures.',
      },
      {
        key: PERMISSION_KEY.ORGANIZATION_EDIT_PSV,
        label: 'Verify Organization PSV (Step 5)',
        description: 'Complete organizational sanctions & LARA verification.',
      },
      {
        key: PERMISSION_KEY.ORGANIZATION_DELETE,
        label: 'Delete Organization (Admin)',
        description: 'Soft-delete organization profiles with audit reason.',
      },
    ],
  },
  {
    groupTitle: 'Salesforce Integration',
    items: [
      {
        key: PERMISSION_KEY.SALESFORCE_PULL,
        label: 'Pull from Salesforce',
        description: 'Fetch provider records and Service_Listing__c catalog.',
      },
      {
        key: PERMISSION_KEY.SALESFORCE_PUSH,
        label: 'Push Composite / Graph Payload',
        description: 'Publish validated payloads to MDHHS Salesforce CRM.',
      },
    ],
  },
  {
    groupTitle: 'Audit & Administration',
    items: [
      {
        key: PERMISSION_KEY.AUDIT_VIEW,
        label: 'View Activity Audit Trail',
        description: 'Inspect field diffs and Complete_ChangeLog__c records.',
      },
      {
        key: PERMISSION_KEY.AUDIT_EXPORT,
        label: 'Export Compliance Logs',
        description: 'Download CSV compliance logs and directory snapshots.',
      },
      {
        key: PERMISSION_KEY.RBAC_MANAGE,
        label: 'Manage Users & RBAC Matrix',
        description: 'Assign staff roles and customize live permission grants.',
      },
    ],
  },
];

const ROLE_DESCRIPTIONS: Record<UserRole, string> = {
  [USER_ROLE.SUPER_ADMIN]:
    'Full platform control across CVO/PSV workflows, Salesforce publishing, deletes, and RBAC.',
  [USER_ROLE.CREDENTIALING_ADMIN]:
    'Manages CVO/PSV queues, Salesforce synchronization, and compliance exports without RBAC admin.',
  [USER_ROLE.CVO_SPECIALIST]:
    'Authors practitioner and organizational enrollments (Steps 1–4) and pulls SF metadata.',
  [USER_ROLE.PSV_VERIFIER]:
    'Executes Step 5 primary source verification checks, sanctions uploads, and audit reviews.',
  [USER_ROLE.COMPLIANCE_AUDITOR]:
    'Read-only oversight with full access to Activity Audit diff inspection and CSV exports.',
  [USER_ROLE.READ_ONLY_VIEWER]:
    'View-only directory and profile inspection without create, edit, push, or delete rights.',
};

const rbacTableFeatures = tableFeatures({
  columnVisibilityFeature,
  rowSortingFeature,
  rowPaginationFeature,
  sortedRowModel: createSortedRowModel(),
  paginatedRowModel: createPaginatedRowModel(),
  sortFns: {
    alphanumeric: sortFn_alphanumeric,
    text: sortFn_text,
    basic: sortFn_basic,
  },
});

const columnHelper = createColumnHelper<
  typeof rbacTableFeatures,
  StaffUserRecord
>();

const ROLE_FILTER_OPTIONS = [
  { value: 'ALL', label: 'All RBAC Roles' },
  ...ALL_USER_ROLES.map((roleItem) => ({ value: roleItem, label: roleItem })),
];

const STATUS_FILTER_OPTIONS = [
  { value: 'ALL', label: 'All Account Statuses' },
  { value: 'ACTIVE', label: 'Active' },
  { value: 'SUSPENDED', label: 'Suspended' },
];

const ASSIGNABLE_ROLE_OPTIONS = ALL_USER_ROLES.map((roleItem) => ({
  value: roleItem,
  label: roleItem,
}));

const COLUMN_LABEL_MAP: Record<string, string> = {
  fullName: 'User & Department',
  role: 'Assigned Role',
  lastActiveLabel: 'Last Active',
  isActive: 'Account Status',
};

export function RbacPage() {
  const {
    user: activeUser,
    rolePermissionsMap,
    updateRolePermissions,
    resetRolePermissions,
    hasPermission,
  } = useAuth();
  const { staffUsers } = useProfileStore();

  const canManageRbac = hasPermission(PERMISSION_KEY.RBAC_MANAGE);
  const actorName = activeUser?.fullName ?? 'Aswin Admin';
  const actorRole = activeUser?.role ?? USER_ROLE.SUPER_ADMIN;

  const [selectedRole, setSelectedRole] = useState<UserRole>(
    USER_ROLE.CVO_SPECIALIST,
  );
  const [userSearchQuery, setUserSearchQuery] = useState<string>('');
  const [roleFilter, setRoleFilter] = useState<string>('ALL');
  const [accountStatusFilter, setAccountStatusFilter] = useState<string>('ALL');
  const [showFiltersRow, setShowFiltersRow] = useState<boolean>(true);
  const [isColumnsPopoverOpen, setIsColumnsPopoverOpen] =
    useState<boolean>(false);
  const [isExportPopoverOpen, setIsExportPopoverOpen] =
    useState<boolean>(false);
  const [sorting, setSorting] = useState<SortingState>([]);
  const [pagination, setPagination] = useState<PaginationState>({
    pageIndex: 0,
    pageSize: 10,
  });
  const [columnVisibility, setColumnVisibility] =
    useState<ColumnVisibilityState>({});

  const [statusNotice, setStatusNotice] = useState<string>('');
  const [isInviteDrawerOpen, setIsInviteDrawerOpen] = useState<boolean>(false);
  const [inviteFullName, setInviteFullName] = useState<string>('');
  const [inviteEmail, setInviteEmail] = useState<string>('');
  const [inviteDepartment, setInviteDepartment] = useState<string>(
    'CVO Intake Team',
  );
  const [inviteRole, setInviteRole] = useState<UserRole>(
    USER_ROLE.CVO_SPECIALIST,
  );

  const columnsMenuRef = useRef<HTMLDivElement | null>(null);
  const exportMenuRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    function handleOutsideClick(event: MouseEvent) {
      const targetNode = event.target as Node;
      if (
        columnsMenuRef.current &&
        !columnsMenuRef.current.contains(targetNode)
      ) {
        setIsColumnsPopoverOpen(false);
      }
      if (
        exportMenuRef.current &&
        !exportMenuRef.current.contains(targetNode)
      ) {
        setIsExportPopoverOpen(false);
      }
    }
    document.addEventListener('click', handleOutsideClick);
    return () => document.removeEventListener('click', handleOutsideClick);
  }, []);

  const totalPermissionCount = PERMISSION_GROUPS.reduce(
    (sum, groupItem) => sum + groupItem.items.length,
    0,
  );

  const selectedRolePermissions = rolePermissionsMap[selectedRole] ?? [];

  const filteredStaffUsers = useMemo(() => {
    const normalizedQuery = userSearchQuery.trim().toLowerCase();
    return staffUsers.filter((staffItem) => {
      const matchesRole =
        roleFilter === 'ALL' || staffItem.role === roleFilter;
      const matchesStatus =
        accountStatusFilter === 'ALL' ||
        (accountStatusFilter === 'ACTIVE' && staffItem.isActive) ||
        (accountStatusFilter === 'SUSPENDED' && !staffItem.isActive);
      const matchesQuery =
        !normalizedQuery ||
        staffItem.fullName.toLowerCase().includes(normalizedQuery) ||
        staffItem.email.toLowerCase().includes(normalizedQuery) ||
        staffItem.department.toLowerCase().includes(normalizedQuery) ||
        staffItem.role.toLowerCase().includes(normalizedQuery);
      return matchesRole && matchesStatus && matchesQuery;
    });
  }, [accountStatusFilter, roleFilter, staffUsers, userSearchQuery]);

  const activeAccountCount = staffUsers.filter(
    (staffItem) => staffItem.isActive,
  ).length;

  function handleTogglePermission(permissionKey: PermissionKey) {
    if (!canManageRbac) {
      return;
    }
    if (
      selectedRole === USER_ROLE.SUPER_ADMIN &&
      permissionKey === PERMISSION_KEY.RBAC_MANAGE
    ) {
      setStatusNotice(
        'Super Admin requires rbac:manage to remain locked ON to prevent self-lockout.',
      );
      return;
    }

    const currentlyEnabled = selectedRolePermissions.includes(permissionKey);
    const nextPermissions = currentlyEnabled
      ? selectedRolePermissions.filter((item) => item !== permissionKey)
      : [...selectedRolePermissions, permissionKey];

    updateRolePermissions(selectedRole, nextPermissions);
    setStatusNotice(
      `Updated ${selectedRole}: ${permissionKey} ${currentlyEnabled ? 'revoked' : 'granted'} live in AuthContext.`,
    );
  }

  function handleClearUserFilters() {
    setUserSearchQuery('');
    setRoleFilter('ALL');
    setAccountStatusFilter('ALL');
    setPagination((previous) => ({ ...previous, pageIndex: 0 }));
  }

  function buildExportRows() {
    return filteredStaffUsers.map((staffItem) => ({
      id: staffItem.id,
      fullName: staffItem.fullName,
      email: staffItem.email,
      department: staffItem.department,
      role: staffItem.role,
      lastActive: staffItem.lastActiveLabel,
      status: staffItem.isActive ? 'Active' : 'Suspended',
    }));
  }

  function handleExportCsv() {
    exportRecordsAsCsv(
      `medisync-users-rbac-${new Date().toISOString().slice(0, 10)}.csv`,
      buildExportRows(),
      [
        { key: 'id', header: 'User ID' },
        { key: 'fullName', header: 'Full Name' },
        { key: 'email', header: 'Work Email' },
        { key: 'department', header: 'Department' },
        { key: 'role', header: 'Assigned RBAC Role' },
        { key: 'lastActive', header: 'Last Active' },
        { key: 'status', header: 'Status' },
      ],
    );
    setIsExportPopoverOpen(false);
  }

  function handleExportJson() {
    exportRecordsAsJson(
      `medisync-users-rbac-${new Date().toISOString().slice(0, 10)}.json`,
      buildExportRows(),
    );
    setIsExportPopoverOpen(false);
  }

  function handleInviteUser() {
    if (!inviteFullName.trim() || !inviteEmail.trim()) {
      return;
    }
    const trimmedName = inviteFullName.trim();
    profileStoreActions.inviteStaffUser(
      trimmedName,
      inviteEmail.trim().toLowerCase(),
      inviteDepartment.trim() || 'Region 4 Operations',
      inviteRole,
      actorName,
      actorRole,
    );
    setInviteFullName('');
    setInviteEmail('');
    setIsInviteDrawerOpen(false);
    setStatusNotice(
      `Provisioned ${trimmedName} with ${inviteRole} privileges in the credentialing directory.`,
    );
  }

  const columns = useMemo(
    () =>
      columnHelper.columns([
        columnHelper.accessor('fullName', {
          header: 'User & Department',
          cell: ({ row }) => {
            const staffItem = row.original;
            return (
              <div className="flex items-center gap-sm">
                <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-primary-subtle font-label text-label-md font-bold text-on-primary-subtle">
                  {staffItem.initials}
                </span>
                <div>
                  <p className="font-body text-body-md font-semibold text-on-surface">
                    {staffItem.fullName}
                  </p>
                  <p className="font-body text-body-sm text-on-surface-muted">
                    {staffItem.email} &bull; {staffItem.department}
                  </p>
                </div>
              </div>
            );
          },
        }),
        columnHelper.accessor('role', {
          header: 'Assigned Role',
          cell: ({ row }) => {
            const staffItem = row.original;
            return (
              <div className="w-[220px]">
                <CustomSelect
                  compact
                  searchable={false}
                  ariaLabel={`Role for ${staffItem.fullName}`}
                  disabled={!canManageRbac}
                  options={ASSIGNABLE_ROLE_OPTIONS}
                  value={staffItem.role}
                  onChange={(nextValue) => {
                    const nextRole = nextValue as UserRole;
                    profileStoreActions.updateStaffUserRole(
                      staffItem.id,
                      nextRole,
                      actorName,
                      actorRole,
                    );
                    setStatusNotice(
                      `Updated ${staffItem.fullName}'s RBAC role to ${nextRole}.`,
                    );
                  }}
                />
              </div>
            );
          },
        }),
        columnHelper.accessor('lastActiveLabel', {
          header: 'Last Active',
          cell: ({ row }) => (
            <span className="mono-id text-label-md text-on-surface-muted tabular-nums">
              {row.original.lastActiveLabel}
            </span>
          ),
        }),
        columnHelper.accessor('isActive', {
          header: 'Account Status',
          cell: ({ row }) => (
            <StatusBadge
              variant={
                row.original.isActive
                  ? BADGE_VARIANT.VERIFIED
                  : BADGE_VARIANT.NEUTRAL
              }
              label={row.original.isActive ? 'Active' : 'Suspended'}
              showDot
            />
          ),
        }),
        columnHelper.display({
          id: 'actions',
          enableHiding: false,
          header: () => <span className="block text-right">Actions</span>,
          cell: ({ row }) => {
            const staffItem = row.original;
            const isSelf =
              activeUser?.email?.toLowerCase() ===
              staffItem.email.toLowerCase();
            return (
              <div className="flex items-center justify-end">
                <Button
                  type="button"
                  variant={BUTTON_VARIANT.SECONDARY}
                  size={BUTTON_SIZE.SM}
                  disabled={!canManageRbac || isSelf}
                  leftIcon={
                    staffItem.isActive ? (
                      <UserX className="h-3.5 w-3.5" aria-hidden="true" />
                    ) : (
                      <UserCheck className="h-3.5 w-3.5" aria-hidden="true" />
                    )
                  }
                  onClick={() => {
                    profileStoreActions.toggleStaffUserStatus(
                      staffItem.id,
                      actorName,
                      actorRole,
                    );
                    setStatusNotice(
                      `${staffItem.isActive ? 'Suspended' : 'Reactivated'} account for ${staffItem.fullName}.`,
                    );
                  }}
                >
                  {staffItem.isActive ? 'Suspend' : 'Activate'}
                </Button>
              </div>
            );
          },
        }),
      ]),
    [activeUser?.email, actorName, actorRole, canManageRbac],
  );

  const table = useTable({
    features: rbacTableFeatures,
    columns,
    data: filteredStaffUsers,
    getRowId: (recordItem) => recordItem.id,
    state: {
      sorting,
      pagination,
      columnVisibility,
    },
    onSortingChange: setSorting,
    onPaginationChange: setPagination,
    onColumnVisibilityChange: setColumnVisibility,
  });

  const currentPageIndex = table.state.pagination.pageIndex;
  const currentPageSize = table.state.pagination.pageSize;
  const totalPageCount = table.getPageCount();
  const paginatedRows = table.getRowModel().rows;

  const activeFilterPills: { key: string; label: string; onClear: () => void }[] =
    [];
  if (userSearchQuery.trim()) {
    activeFilterPills.push({
      key: 'search',
      label: `Search: "${userSearchQuery.trim()}"`,
      onClear: () => setUserSearchQuery(''),
    });
  }
  if (roleFilter !== 'ALL') {
    activeFilterPills.push({
      key: 'role',
      label: `Role: ${roleFilter}`,
      onClear: () => setRoleFilter('ALL'),
    });
  }
  if (accountStatusFilter !== 'ALL') {
    activeFilterPills.push({
      key: 'status',
      label: `Status: ${accountStatusFilter === 'ACTIVE' ? 'Active' : 'Suspended'}`,
      onClear: () => setAccountStatusFilter('ALL'),
    });
  }

  return (
    <div className="flex flex-col gap-lg">
      {/* Page Header Bar */}
      <div className="flex flex-wrap items-start justify-between gap-md">
        <div className="flex flex-col gap-xs">
          <div className="flex flex-wrap items-center gap-sm">
            <h1 className="font-headline text-headline-display text-on-surface">
              Users &amp; Role-Based Access Control
            </h1>
            <StatusBadge
              variant={BADGE_VARIANT.VERIFIED}
              label="Database RBAC Active"
            />
          </div>
          <p className="font-body text-body-md text-on-surface-muted">
            Configure Region 4 MDHHS role permissions live, promote newly
            registered accounts, and manage credentialing team access across all
            workflows.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-sm">
          <Button
            type="button"
            variant={BUTTON_VARIANT.SECONDARY}
            size={BUTTON_SIZE.MD}
            disabled={!canManageRbac}
            leftIcon={<RotateCcw className="h-4 w-4" aria-hidden="true" />}
            onClick={() => {
              resetRolePermissions();
              setStatusNotice(
                'Restored all 6 roles to default MDHHS RBAC permission policies.',
              );
            }}
          >
            Reset Defaults
          </Button>
          <Button
            type="button"
            variant={BUTTON_VARIANT.PRIMARY}
            size={BUTTON_SIZE.MD}
            disabled={!canManageRbac}
            leftIcon={<UserPlus className="h-4 w-4" aria-hidden="true" />}
            onClick={() => setIsInviteDrawerOpen(true)}
          >
            Add Staff User
          </Button>
        </div>
      </div>

      {statusNotice ? (
        <div className="flex items-center justify-between gap-md rounded-lg border border-primary/30 bg-primary-subtle px-md py-sm text-body-sm font-medium text-on-primary-subtle">
          <div className="flex items-center gap-sm">
            <CheckCircle2 className="h-4 w-4 shrink-0" aria-hidden="true" />
            <span>{statusNotice}</span>
          </div>
          <button
            type="button"
            onClick={() => setStatusNotice('')}
            className="text-label-md font-semibold underline"
          >
            Dismiss
          </button>
        </div>
      ) : null}

      {/* Policy KPI Row */}
      <section
        aria-label="RBAC policy telemetry"
        className="grid grid-cols-1 gap-md sm:grid-cols-2 lg:grid-cols-4"
      >
        <article className="bg-surface border border-border-subtle border-t-[3px] border-t-primary rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Staff User Accounts
            </span>
            <span className="h-8 w-8 rounded-md bg-primary-subtle text-on-primary-subtle flex items-center justify-center shrink-0">
              <Users className="h-4 w-4" aria-hidden="true" />
            </span>
          </div>
          <div className="font-headline text-[30px] leading-tight font-bold text-on-surface tabular-nums">
            {staffUsers.length}
          </div>
          <p className="font-body text-body-sm text-on-success-subtle">
            {activeAccountCount} active database accounts
          </p>
        </article>

        <article className="bg-surface border border-border-subtle border-t-[3px] border-t-tertiary rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Defined RBAC Roles
            </span>
            <span className="h-8 w-8 rounded-md bg-psv-subtle text-on-psv-subtle flex items-center justify-center shrink-0">
              <Shield className="h-4 w-4" aria-hidden="true" />
            </span>
          </div>
          <div className="font-headline text-[30px] leading-tight font-bold text-on-surface tabular-nums">
            {ALL_USER_ROLES.length}
          </div>
          <p className="font-body text-body-sm text-on-surface-muted">
            Granular CVO / PSV separation
          </p>
        </article>

        <article className="bg-surface border border-border-subtle border-t-[3px] border-t-success rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Permission Keys
            </span>
            <span className="h-8 w-8 rounded-md bg-success-subtle text-on-success-subtle flex items-center justify-center shrink-0">
              <KeyRound className="h-4 w-4" aria-hidden="true" />
            </span>
          </div>
          <div className="font-headline text-[30px] leading-tight font-bold text-on-surface tabular-nums">
            {totalPermissionCount}
          </div>
          <p className="font-body text-body-sm text-on-surface-muted">
            Live-bound to UI &amp; routes
          </p>
        </article>

        <article className="bg-surface border border-border-subtle border-t-[3px] border-t-warning rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Your Active Session Role
            </span>
          </div>
          <div className="font-headline text-[20px] leading-tight font-bold text-on-surface truncate">
            {activeUser?.role ?? USER_ROLE.SUPER_ADMIN}
          </div>
          <p className="font-body text-body-sm text-on-surface-muted truncate">
            {activeUser?.email ?? 'aswin.admin@medisync.org'}
          </p>
        </article>
      </section>

      {/* Role Directory + Live Permission Toggle Matrix */}
      <div className="grid grid-cols-1 gap-lg lg:grid-cols-12">
        {/* Left: Role Directory */}
        <section className="rounded-lg border border-border-subtle bg-surface p-lg lg:col-span-4">
          <div className="mb-md flex items-center gap-sm border-b border-border-subtle pb-sm">
            <Shield className="h-5 w-5 text-primary" aria-hidden="true" />
            <h2 className="font-headline text-headline-sm text-on-surface">
              Role Directory
            </h2>
          </div>

          <div className="flex flex-col gap-sm">
            {ALL_USER_ROLES.map((roleItem) => {
              const isSelected = selectedRole === roleItem;
              const grantCount = (rolePermissionsMap[roleItem] ?? []).length;
              const memberCount = staffUsers.filter(
                (staffItem) => staffItem.role === roleItem,
              ).length;

              return (
                <button
                  key={roleItem}
                  type="button"
                  onClick={() => setSelectedRole(roleItem)}
                  className={`w-full rounded-lg border p-md text-left transition-colors ${
                    isSelected
                      ? 'border-primary bg-primary-subtle'
                      : 'border-border-subtle bg-surface-subtle hover:border-border hover:bg-surface'
                  }`}
                >
                  <div className="flex items-center justify-between gap-sm">
                    <span className="font-body text-body-md font-semibold text-on-surface">
                      {roleItem}
                    </span>
                    <StatusBadge
                      variant={
                        isSelected ? BADGE_VARIANT.INFO : BADGE_VARIANT.NEUTRAL
                      }
                      label={`${grantCount}/${totalPermissionCount}`}
                      isTabular
                    />
                  </div>
                  <p className="mt-1 font-body text-body-sm leading-snug text-on-surface-muted">
                    {ROLE_DESCRIPTIONS[roleItem]}
                  </p>
                  <p className="mt-2 font-label text-label-sm font-semibold text-on-surface-muted">
                    {memberCount} assigned user{memberCount === 1 ? '' : 's'}
                  </p>
                </button>
              );
            })}
          </div>
        </section>

        {/* Right: Permission Toggle Matrix */}
        <section className="rounded-lg border border-border-subtle bg-surface p-lg lg:col-span-8">
          <div className="mb-md flex flex-wrap items-center justify-between gap-sm border-b border-border-subtle pb-sm">
            <div className="flex items-center gap-sm">
              <KeyRound
                className="h-5 w-5 text-tertiary shrink-0"
                aria-hidden="true"
              />
              <div>
                <h2 className="font-headline text-headline-sm text-on-surface">
                  Live Permission Matrix &mdash; {selectedRole}
                </h2>
                <p className="font-body text-body-sm text-on-surface-muted">
                  Changes apply immediately across route guards, sidebar menus,
                  and Admin actions.
                </p>
              </div>
            </div>
            <StatusBadge
              variant={BADGE_VARIANT.PSV}
              label={`${selectedRolePermissions.length} of ${totalPermissionCount} Active`}
              isTabular
            />
          </div>

          <div className="flex flex-col gap-md">
            {PERMISSION_GROUPS.map((groupSpec) => (
              <div key={groupSpec.groupTitle}>
                <h3 className="mb-2 font-label text-label-md uppercase tracking-wide text-on-surface-muted">
                  {groupSpec.groupTitle}
                </h3>
                <div className="divide-y divide-border-subtle rounded-lg border border-border-subtle bg-surface-subtle">
                  {groupSpec.items.map((permissionItem) => {
                    const isGranted = selectedRolePermissions.includes(
                      permissionItem.key,
                    );
                    const isProtectedLock =
                      selectedRole === USER_ROLE.SUPER_ADMIN &&
                      permissionItem.key === PERMISSION_KEY.RBAC_MANAGE;

                    return (
                      <div
                        key={permissionItem.key}
                        className="flex items-center justify-between gap-md px-md py-sm"
                      >
                        <div>
                          <div className="flex flex-wrap items-center gap-sm">
                            <span className="font-body text-body-sm font-semibold text-on-surface">
                              {permissionItem.label}
                            </span>
                            <span className="rounded bg-surface px-1.5 py-0.5 mono-id text-label-sm text-on-surface-muted border border-border-subtle">
                              {permissionItem.key}
                            </span>
                          </div>
                          <p className="mt-0.5 font-body text-body-sm text-on-surface-muted">
                            {permissionItem.description}
                          </p>
                        </div>

                        <button
                          type="button"
                          role="switch"
                          aria-checked={isGranted}
                          aria-label={`Toggle ${permissionItem.key} for ${selectedRole}`}
                          disabled={!canManageRbac || isProtectedLock}
                          onClick={() =>
                            handleTogglePermission(permissionItem.key)
                          }
                          className={`relative inline-flex h-6 w-11 shrink-0 items-center rounded-full transition-colors focus:ring-2 focus:ring-primary/30 focus:outline-none ${
                            isGranted ? 'bg-primary' : 'bg-border'
                          } ${
                            !canManageRbac || isProtectedLock
                              ? 'cursor-not-allowed opacity-70'
                              : 'cursor-pointer'
                          }`}
                        >
                          <span
                            className={`inline-flex h-4 w-4 transform items-center justify-center rounded-full bg-surface shadow-xs transition-transform ${
                              isGranted ? 'translate-x-6' : 'translate-x-1'
                            }`}
                          >
                            {isProtectedLock ? (
                              <Lock
                                className="h-2.5 w-2.5 text-primary"
                                aria-hidden="true"
                              />
                            ) : null}
                          </span>
                        </button>
                      </div>
                    );
                  })}
                </div>
              </div>
            ))}
          </div>
        </section>
      </div>

      {/* Uniform Enterprise Credentialing Users Directory Section */}
      <section
        aria-label="Enterprise Credentialing Users Directory"
        className="flex flex-col gap-md"
      >
        <div className="bg-surface border border-border-subtle rounded-lg p-md flex flex-col gap-md">
          <div className="flex flex-wrap items-center justify-between gap-sm">
            <div className="flex items-center gap-sm">
              <Users className="h-5 w-5 text-primary shrink-0" aria-hidden="true" />
              <div>
                <h2 className="font-headline text-headline-sm text-on-surface">
                  Enterprise Credentialing Users Directory
                </h2>
                <p className="font-body text-body-sm text-on-surface-muted">
                  Promote newly registered Read-Only Viewer accounts or reassign
                  department roles live.
                </p>
              </div>
            </div>
          </div>

          <div className="flex flex-wrap items-center justify-between gap-sm">
            <div className="relative flex-1 min-w-[260px]">
              <Search
                className="h-[18px] w-[18px] text-on-surface-muted absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none"
                aria-hidden="true"
              />
              <input
                type="search"
                aria-label="Search credentialing users"
                value={userSearchQuery}
                onChange={(event) => {
                  setUserSearchQuery(event.target.value);
                  setPagination((previous) => ({ ...previous, pageIndex: 0 }));
                }}
                placeholder="Search full name, email, department, or assigned role..."
                className="w-full h-[38px] pl-9 pr-md rounded-md border border-border bg-surface-input text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
              />
            </div>

            <div className="flex flex-wrap items-center gap-sm">
              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                aria-expanded={showFiltersRow}
                leftIcon={
                  <SlidersHorizontal className="h-4 w-4" aria-hidden="true" />
                }
                onClick={() => setShowFiltersRow((previous) => !previous)}
              >
                More Filters
              </Button>

              <Button
                variant={BUTTON_VARIANT.GHOST}
                onClick={handleClearUserFilters}
              >
                Clear Filters
              </Button>

              {/* Column Visibility Popover */}
              <div ref={columnsMenuRef} className="relative">
                <Button
                  variant={BUTTON_VARIANT.SECONDARY}
                  aria-expanded={isColumnsPopoverOpen}
                  leftIcon={<Columns3 className="h-4 w-4" aria-hidden="true" />}
                  onClick={(event) => {
                    event.stopPropagation();
                    setIsExportPopoverOpen(false);
                    setIsColumnsPopoverOpen((previous) => !previous);
                  }}
                >
                  Columns
                </Button>

                {isColumnsPopoverOpen && (
                  <div className="absolute right-0 mt-1 z-30 w-[220px] rounded-lg border border-border-subtle bg-surface p-sm shadow-[0_12px_32px_rgba(15,23,42,0.16)] flex flex-col gap-xs">
                    <span className="px-xs py-xs font-label text-label-md text-on-surface-muted uppercase">
                      Visible Columns
                    </span>
                    {table
                      .getAllLeafColumns()
                      .filter((columnItem) => columnItem.getCanHide())
                      .map((columnItem) => (
                        <label
                          key={columnItem.id}
                          className="px-xs py-xs rounded-sm hover:bg-surface-subtle flex items-center gap-sm cursor-pointer font-body text-body-sm text-on-surface"
                        >
                          <input
                            type="checkbox"
                            checked={columnItem.getIsVisible()}
                            onChange={columnItem.getToggleVisibilityHandler()}
                            className="w-4 h-4 rounded-sm border-border text-primary focus:ring-primary"
                          />
                          <span>
                            {COLUMN_LABEL_MAP[columnItem.id] ?? columnItem.id}
                          </span>
                        </label>
                      ))}
                  </div>
                )}
              </div>

              {/* Export CSV/JSON Popover */}
              <div ref={exportMenuRef} className="relative">
                <Button
                  variant={BUTTON_VARIANT.SECONDARY}
                  aria-expanded={isExportPopoverOpen}
                  leftIcon={<Download className="h-4 w-4" aria-hidden="true" />}
                  onClick={(event) => {
                    event.stopPropagation();
                    setIsColumnsPopoverOpen(false);
                    setIsExportPopoverOpen((previous) => !previous);
                  }}
                >
                  Export CSV/JSON
                </Button>

                {isExportPopoverOpen && (
                  <div className="absolute right-0 mt-1 z-30 w-[180px] rounded-lg border border-border-subtle bg-surface py-xs shadow-[0_12px_32px_rgba(15,23,42,0.16)] flex flex-col">
                    <button
                      type="button"
                      onClick={handleExportCsv}
                      className="px-md py-sm text-left text-body-sm text-on-surface hover:bg-surface-subtle"
                    >
                      Export Filtered CSV
                    </button>
                    <button
                      type="button"
                      onClick={handleExportJson}
                      className="px-md py-sm text-left text-body-sm text-on-surface hover:bg-surface-subtle"
                    >
                      Export Filtered JSON
                    </button>
                  </div>
                )}
              </div>
            </div>
          </div>

          {showFiltersRow && (
            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-sm pt-sm border-t border-border-subtle">
              <CustomSelect
                ariaLabel="Filter users by role"
                searchable={false}
                options={ROLE_FILTER_OPTIONS}
                value={roleFilter}
                onChange={(nextValue) => {
                  setRoleFilter(nextValue);
                  setPagination((previous) => ({ ...previous, pageIndex: 0 }));
                }}
              />

              <CustomSelect
                ariaLabel="Filter users by account status"
                searchable={false}
                options={STATUS_FILTER_OPTIONS}
                value={accountStatusFilter}
                onChange={(nextValue) => {
                  setAccountStatusFilter(nextValue);
                  setPagination((previous) => ({ ...previous, pageIndex: 0 }));
                }}
              />
            </div>
          )}

          {/* Active Filter Strip */}
          <div className="flex flex-wrap items-center justify-between gap-sm pt-sm border-t border-border-subtle">
            <div className="flex flex-wrap items-center gap-sm">
              <span className="font-body text-body-sm text-on-surface-muted">
                Active filters:
              </span>
              <StatusBadge
                variant={BADGE_VARIANT.PSV}
                label="Database User Store"
              />
              {activeFilterPills.map((pillItem) => (
                <span
                  key={pillItem.key}
                  className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md"
                >
                  <span>{pillItem.label}</span>
                  <button
                    type="button"
                    onClick={pillItem.onClear}
                    aria-label={`Remove filter ${pillItem.label}`}
                    className="hover:text-on-surface flex items-center"
                  >
                    <X className="h-3.5 w-3.5" aria-hidden="true" />
                  </button>
                </span>
              ))}
            </div>

            <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
              Showing {filteredStaffUsers.length} of {staffUsers.length} users
            </span>
          </div>
        </div>

        {/* Users DataTable Card */}
        <div className="bg-surface border border-border-subtle rounded-lg overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[820px] border-collapse text-left">
              <thead className="bg-surface-subtle border-b border-border-subtle">
                {table.getHeaderGroups().map((headerGroup) => (
                  <tr key={headerGroup.id} className="h-[44px]">
                    {headerGroup.headers.map((header) => {
                      const canSort = header.column.getCanSort();
                      const sortDirection = header.column.getIsSorted();
                      return (
                        <th
                          key={header.id}
                          scope="col"
                          aria-sort={
                            sortDirection === 'asc'
                              ? 'ascending'
                              : sortDirection === 'desc'
                                ? 'descending'
                                : 'none'
                          }
                          className={
                            header.id === 'actions'
                              ? 'px-md font-label text-label-md uppercase text-on-surface-muted text-right'
                              : 'px-md font-label text-label-md uppercase text-on-surface-muted'
                          }
                        >
                          {header.isPlaceholder ? null : canSort ? (
                            <button
                              type="button"
                              onClick={header.column.getToggleSortingHandler()}
                              className="inline-flex items-center gap-xs hover:text-on-surface transition-colors uppercase"
                            >
                              <table.FlexRender header={header} />
                              {sortDirection === 'asc' ? (
                                <ArrowUp
                                  className="h-3.5 w-3.5"
                                  aria-hidden="true"
                                />
                              ) : sortDirection === 'desc' ? (
                                <ArrowDown
                                  className="h-3.5 w-3.5"
                                  aria-hidden="true"
                                />
                              ) : (
                                <ArrowUpDown
                                  className="h-3.5 w-3.5 opacity-60"
                                  aria-hidden="true"
                                />
                              )}
                            </button>
                          ) : (
                            <table.FlexRender header={header} />
                          )}
                        </th>
                      );
                    })}
                  </tr>
                ))}
              </thead>

              <tbody className="divide-y divide-border-subtle">
                {paginatedRows.length === 0 ? (
                  <tr>
                    <td
                      colSpan={table.getVisibleLeafColumns().length}
                      className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted"
                    >
                      No credentialing staff accounts match your active filters.
                    </td>
                  </tr>
                ) : (
                  paginatedRows.map((row) => (
                    <tr
                      key={row.id}
                      className="hover:bg-surface-subtle/60 transition-colors"
                    >
                      {row.getVisibleCells().map((cell) => (
                        <td key={cell.id} className="px-md py-md align-middle">
                          <table.FlexRender cell={cell} />
                        </td>
                      ))}
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>

          <DataTablePagination
            pageIndex={currentPageIndex}
            pageSize={currentPageSize}
            totalFilteredCount={filteredStaffUsers.length}
            pageCount={totalPageCount}
            onPageIndexChange={(nextPageIndex) =>
              setPagination((previous) => ({
                ...previous,
                pageIndex: nextPageIndex,
              }))
            }
            onPageSizeChange={(nextPageSize) =>
              setPagination({ pageIndex: 0, pageSize: nextPageSize })
            }
          />
        </div>
      </section>

      {/* Add Staff User Slide-Over Drawer */}
      <SlideOverDrawer
        isOpen={isInviteDrawerOpen}
        onClose={() => setIsInviteDrawerOpen(false)}
        title="Add Credentialing Team Member"
        footer={
          <div className="flex items-center justify-end gap-sm">
            <Button
              type="button"
              variant={BUTTON_VARIANT.SECONDARY}
              onClick={() => setIsInviteDrawerOpen(false)}
            >
              Cancel
            </Button>
            <Button
              type="button"
              variant={BUTTON_VARIANT.PRIMARY}
              onClick={handleInviteUser}
            >
              Create User Account
            </Button>
          </div>
        }
      >
        <div className="flex flex-col gap-md">
          <FormInput
            label="Full Name"
            required
            placeholder="e.g., Jordan Chen"
            value={inviteFullName}
            onChange={(event) => setInviteFullName(event.target.value)}
          />
          <FormInput
            label="Work Email"
            type="email"
            required
            placeholder="jordan.chen@region4pihp.org"
            value={inviteEmail}
            onChange={(event) => setInviteEmail(event.target.value)}
          />
          <FormInput
            label="Department"
            placeholder="CVO / PSV Verification Unit"
            value={inviteDepartment}
            onChange={(event) => setInviteDepartment(event.target.value)}
          />
          <FormSelect
            label="Assigned RBAC Role"
            required
            options={ASSIGNABLE_ROLE_OPTIONS}
            value={inviteRole}
            onChange={(event) => setInviteRole(event.target.value as UserRole)}
          />
        </div>
      </SlideOverDrawer>
    </div>
  );
}
