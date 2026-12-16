import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  columnVisibilityFeature,
  createColumnHelper,
  rowSelectionFeature,
  rowSortingFeature,
  tableFeatures,
  useTable,
  type ColumnVisibilityState,
  type PaginationState,
  type RowSelectionState,
  type SortingState,
} from '@tanstack/react-table';
import {
  AlertCircle,
  ArrowDown,
  ArrowUp,
  ArrowUpDown,
  Columns3,
  Download,
  KeyRound,
  Lock,
  RefreshCw,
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
  AnchoredPortalMenu,
  Button,
  CustomCheckbox,
  CustomSelect,
  FormInput,
  SlideOverDrawer,
  StatusBadge,
  TOAST_VARIANT,
  useToast,
} from '../../components/ui';
import { formatUsDateTime } from '../../utils/dateFormat';
import {
  apiClient,
  extractApiErrorMessage,
} from '../../services/apiClient';
import {
  BADGE_VARIANT,
  BUTTON_SIZE,
  BUTTON_VARIANT,
} from '../../types/constants';
import {
  exportRecordsAsCsv,
  exportRecordsAsJson,
} from '../../utils/exportHelpers';
import {
  BACKEND_ROLE_NAME,
  BACKEND_ROLE_OPTIONS,
  PERMISSION_KEY,
  mapBackendRoleToDisplayLabel,
  useAuth,
  type PermissionKey,
} from '../auth';

interface RoleSummaryDto {
  roleId: string;
  name: string;
  description: string;
  isSystemRole: boolean;
  permissions: string[];
  assignedUserCount: number;
}

interface UserSummaryDto {
  userId: string;
  email: string;
  fullName: string;
  isActive: boolean;
  lastLoginUtc: string | null;
  roles: string[];
  permissions: string[];
}

interface PagedUsersResponse {
  items: UserSummaryDto[];
  page: number;
  pageSize: number;
  totalCount: number;
}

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
    groupTitle: 'Workflow & Document Custody',
    items: [
      {
        key: PERMISSION_KEY.PROFILE_APPROVE_COMPLETE,
        label: 'Approve & Mark Profile Completed',
        description: 'Promote verified packets to Completed ready for Salesforce sync.',
      },
      {
        key: PERMISSION_KEY.DOCUMENTS_UPLOAD,
        label: 'Upload Credentialing PDFs',
        description: 'Upload and replace PDF evidence packets in Document Vault.',
      },
      {
        key: PERMISSION_KEY.DOCUMENTS_DOWNLOAD,
        label: 'Preview & Download PDFs',
        description: 'Stream and inspect stored credentialing PDF documents.',
      },
    ],
  },
  {
    groupTitle: 'Salesforce Integration',
    items: [
      {
        key: PERMISSION_KEY.SALESFORCE_PULL,
        label: 'Pull from Salesforce',
        description: 'Fetch provider records and service catalog.',
      },
      {
        key: PERMISSION_KEY.SALESFORCE_PUSH,
        label: 'Sync Profiles to Salesforce',
        description: 'Publish validated profiles to MDHHS Salesforce CRM.',
      },
    ],
  },
  {
    groupTitle: 'Master Data Administration',
    items: [
      {
        key: PERMISSION_KEY.MASTER_DATA_MANAGE,
        label: 'Manage Master Data',
        description: 'View and manage application master picklists used by credentialing forms.',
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
      {
        key: PERMISSION_KEY.DATABASE_BACKUP_MANAGE,
        label: 'Manage Database Backup & Restore',
        description: 'Create, download, and restore SQL Server .bak snapshots.',
      },
    ],
  },
];

const rbacTableFeatures = tableFeatures({
  columnVisibilityFeature,
  rowSelectionFeature,
  rowSortingFeature,
});

const columnHelper = createColumnHelper<
  typeof rbacTableFeatures,
  UserSummaryDto
>();

const ROLE_FILTER_OPTIONS = [
  { value: 'ALL', label: 'All RBAC Roles' },
  ...BACKEND_ROLE_OPTIONS.map((item) => ({
    value: item.backendName,
    label: item.displayLabel,
  })),
];

const STATUS_FILTER_OPTIONS = [
  { value: 'ALL', label: 'All Account Statuses' },
  { value: 'Active', label: 'Active' },
  { value: 'Suspended', label: 'Suspended' },
];

const ASSIGNABLE_ROLE_OPTIONS = BACKEND_ROLE_OPTIONS.map((item) => ({
  value: item.backendName,
  label: item.displayLabel,
}));

const COLUMN_LABEL_MAP: Record<string, string> = {
  fullName: 'User & Email',
  role: 'Assigned Role',
  lastLoginUtc: 'Last Sign-In',
  isActive: 'Account Status',
};

function computeUserInitials(fullName: string, email: string): string {
  const parts = fullName.trim().split(/\s+/).filter(Boolean);
  if (parts.length >= 2) {
    return `${parts[0]?.charAt(0) ?? ''}${parts[parts.length - 1]?.charAt(0) ?? ''}`.toUpperCase();
  }
  if (parts.length === 1 && parts[0]) {
    return parts[0].slice(0, 2).toUpperCase();
  }
  return email.slice(0, 2).toUpperCase() || 'US';
}

function formatLastLoginLabel(lastLoginUtc: string | null): string {
  if (!lastLoginUtc) {
    return 'Never signed in';
  }
  return formatUsDateTime(lastLoginUtc);
}

export function RbacPage() {
  const { user: activeUser, hasPermission, refreshSession } = useAuth();
  const canManageRbac = hasPermission(PERMISSION_KEY.RBAC_MANAGE);

  const [roles, setRoles] = useState<RoleSummaryDto[]>([]);
  const [selectedRoleId, setSelectedRoleId] = useState<string>('');
  const [isLoadingRoles, setIsLoadingRoles] = useState<boolean>(true);
  const [isUpdatingPermissions, setIsUpdatingPermissions] =
    useState<boolean>(false);

  const [users, setUsers] = useState<UserSummaryDto[]>([]);
  const [totalUsersCount, setTotalUsersCount] = useState<number>(0);
  const [isLoadingUsers, setIsLoadingUsers] = useState<boolean>(true);
  const [pendingUserActionId, setPendingUserActionId] = useState<string | null>(
    null,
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
  const [rowSelection, setRowSelection] = useState<RowSelectionState>({});

  const { showToast } = useToast();
  const [errorBanner, setErrorBanner] = useState<string>('');

  // Add Staff User Drawer State
  const [isInviteDrawerOpen, setIsInviteDrawerOpen] = useState<boolean>(false);
  const [inviteFullName, setInviteFullName] = useState<string>('');
  const [inviteEmail, setInviteEmail] = useState<string>('');
  const [inviteRoleName, setInviteRoleName] = useState<string>(
    BACKEND_ROLE_NAME.CVO_SPECIALIST,
  );
  const [inviteTemporaryPassword, setInviteTemporaryPassword] =
    useState<string>('');
  const [isCreatingUser, setIsCreatingUser] = useState<boolean>(false);

  const columnsMenuRef = useRef<HTMLDivElement | null>(null);
  const exportMenuRef = useRef<HTMLDivElement | null>(null);

  const totalPermissionCount = PERMISSION_GROUPS.reduce(
    (sum, groupItem) => sum + groupItem.items.length,
    0,
  );

  const loadRoles = useCallback(async () => {
    setIsLoadingRoles(true);
    try {
      const response = await apiClient.get<RoleSummaryDto[]>('/api/v1/rbac/roles');
      const roleList = response.data ?? [];
      setRoles(roleList);
      setSelectedRoleId((prevId) => {
        if (prevId && roleList.some((r) => r.roleId === prevId)) {
          return prevId;
        }
        const preferred =
          roleList.find((r) => r.name === BACKEND_ROLE_NAME.CVO_SPECIALIST) ??
          roleList[0];
        return preferred?.roleId ?? '';
      });
    } catch (error) {
      setErrorBanner(
        extractApiErrorMessage(error, 'Could not load roles.'),
      );
    } finally {
      setIsLoadingRoles(false);
    }
  }, []);

  const loadUsers = useCallback(async () => {
    setIsLoadingUsers(true);
    try {
      const params = new URLSearchParams();
      if (userSearchQuery.trim()) {
        params.set('search', userSearchQuery.trim());
      }
      if (roleFilter !== 'ALL') {
        params.set('role', roleFilter);
      }
      if (accountStatusFilter !== 'ALL') {
        params.set('status', accountStatusFilter);
      }

      const activeSort = sorting[0];
      if (activeSort) {
        const sortFieldMap: Record<string, string> = {
          fullName: 'fullName',
          role: 'role',
          lastLoginUtc: 'lastLoginUtc',
          isActive: 'status',
        };
        params.set('sortBy', sortFieldMap[activeSort.id] ?? 'fullName');
        params.set('sortDir', activeSort.desc ? 'desc' : 'asc');
      }

      params.set('page', String(pagination.pageIndex + 1));
      params.set('pageSize', String(pagination.pageSize));

      const response = await apiClient.get<PagedUsersResponse>(
        `/api/v1/rbac/users?${params.toString()}`,
      );
      setUsers(response.data.items ?? []);
      setTotalUsersCount(response.data.totalCount ?? 0);
    } catch (error) {
      setErrorBanner(
        extractApiErrorMessage(error, 'Failed to load staff users directory.'),
      );
    } finally {
      setIsLoadingUsers(false);
    }
  }, [
    userSearchQuery,
    roleFilter,
    accountStatusFilter,
    sorting,
    pagination.pageIndex,
    pagination.pageSize,
  ]);

  useEffect(() => {
    void loadRoles();
  }, [loadRoles]);

  useEffect(() => {
    void loadUsers();
  }, [loadUsers]);

  const selectedRole = useMemo(
    () => roles.find((item) => item.roleId === selectedRoleId) ?? roles[0] ?? null,
    [roles, selectedRoleId],
  );

  const selectedRolePermissions = selectedRole?.permissions ?? [];

  const totalStaffUsersCount = useMemo(
    () => roles.reduce((sum, r) => sum + r.assignedUserCount, 0) || totalUsersCount,
    [roles, totalUsersCount],
  );
  const activePageUsersCount = useMemo(
    () => users.filter((u) => u.isActive).length,
    [users],
  );

  async function handleTogglePermission(
    permissionKey: PermissionKey,
    permissionLabel: string,
  ) {
    if (!canManageRbac || !selectedRole || isUpdatingPermissions) {
      return;
    }

    if (
      selectedRole.name === BACKEND_ROLE_NAME.SUPER_ADMIN &&
      permissionKey === PERMISSION_KEY.RBAC_MANAGE
    ) {
      showToast(
        'Super Admin requires Manage Users & RBAC Matrix to remain enabled to prevent self-lockout.',
        TOAST_VARIANT.WARNING,
      );
      return;
    }

    const currentlyEnabled = selectedRole.permissions.includes(permissionKey);
    const nextPermissions = currentlyEnabled
      ? selectedRole.permissions.filter((item) => item !== permissionKey)
      : [...selectedRole.permissions, permissionKey];

    setIsUpdatingPermissions(true);
    setErrorBanner('');
    try {
      const response = await apiClient.put<RoleSummaryDto>(
        `/api/v1/rbac/roles/${selectedRole.roleId}/permissions`,
        { permissionCodes: nextPermissions },
      );

      setRoles((prev) =>
        prev.map((r) => (r.roleId === selectedRole.roleId ? response.data : r)),
      );

      const displayRole = mapBackendRoleToDisplayLabel(selectedRole.name);
      showToast(
        `Updated ${displayRole}: ${permissionLabel} ${currentlyEnabled ? 'removed' : 'granted'}.`,
        TOAST_VARIANT.SUCCESS,
      );

      if (activeUser?.roles.includes(selectedRole.name)) {
        await refreshSession();
      }
      await loadUsers();
    } catch (error) {
      setErrorBanner(
        extractApiErrorMessage(error, 'Failed to update role permissions.'),
      );
    } finally {
      setIsUpdatingPermissions(false);
    }
  }

  const handleAssignUserRole = useCallback(
    async (userItem: UserSummaryDto, nextBackendRole: string) => {
      if (!canManageRbac) {
        return;
      }
      setPendingUserActionId(userItem.userId);
      setErrorBanner('');
      try {
        const response = await apiClient.put<UserSummaryDto>(
          `/api/v1/rbac/users/${userItem.userId}/role`,
          { roleName: nextBackendRole },
        );

        setUsers((prev) =>
          prev.map((u) => (u.userId === userItem.userId ? response.data : u)),
        );
        showToast(
          `Updated ${userItem.fullName}'s role to ${mapBackendRoleToDisplayLabel(nextBackendRole)}.`,
          TOAST_VARIANT.SUCCESS,
        );

        await loadRoles();
        if (activeUser?.userId === userItem.userId) {
          await refreshSession();
        }
      } catch (error) {
        setErrorBanner(
          extractApiErrorMessage(error, 'Unable to update user role.'),
        );
      } finally {
        setPendingUserActionId(null);
      }
    },
    [activeUser?.userId, canManageRbac, loadRoles, refreshSession, showToast],
  );

  const handleToggleUserStatus = useCallback(
    async (userItem: UserSummaryDto) => {
      if (!canManageRbac) {
        return;
      }
      const nextIsActive = !userItem.isActive;
      setPendingUserActionId(userItem.userId);
      setErrorBanner('');
      try {
        const response = await apiClient.patch<UserSummaryDto>(
          `/api/v1/rbac/users/${userItem.userId}/status`,
          { isActive: nextIsActive },
        );

        setUsers((prev) =>
          prev.map((u) => (u.userId === userItem.userId ? response.data : u)),
        );
        showToast(
          `${nextIsActive ? 'Reactivated' : 'Suspended'} account for ${userItem.fullName}.`,
          TOAST_VARIANT.SUCCESS,
        );
      } catch (error) {
        setErrorBanner(
          extractApiErrorMessage(error, 'Unable to update account status.'),
        );
      } finally {
        setPendingUserActionId(null);
      }
    },
    [canManageRbac, showToast],
  );

  function handleClearUserFilters() {
    setUserSearchQuery('');
    setRoleFilter('ALL');
    setAccountStatusFilter('ALL');
    setPagination((previous) => ({ ...previous, pageIndex: 0 }));
  }

  const selectedUsers = useMemo(
    () => users.filter((userItem) => Boolean(rowSelection[userItem.userId])),
    [users, rowSelection],
  );

  function buildExportRows(source: readonly UserSummaryDto[]) {
    return source.map((userItem) => ({
      id: userItem.userId,
      fullName: userItem.fullName,
      email: userItem.email,
      role: mapBackendRoleToDisplayLabel(userItem.roles[0]),
      lastSignIn: formatLastLoginLabel(userItem.lastLoginUtc),
      status: userItem.isActive ? 'Active' : 'Suspended',
    }));
  }

  function handleExportCsv(isSelectedOnly = false) {
    const source = isSelectedOnly || selectedUsers.length > 0 ? selectedUsers : users;
    if (isSelectedOnly && source.length === 0) {
      showToast('Select one or more user rows to export selected records.', TOAST_VARIANT.WARNING);
      setIsExportPopoverOpen(false);
      return;
    }
    exportRecordsAsCsv(
      `medisync-users-rbac-${new Date().toISOString().slice(0, 10)}.csv`,
      buildExportRows(source),
      [
        { key: 'id', header: 'User ID' },
        { key: 'fullName', header: 'Full Name' },
        { key: 'email', header: 'Work Email' },
        { key: 'role', header: 'Assigned RBAC Role' },
        { key: 'lastSignIn', header: 'Last Sign-In' },
        { key: 'status', header: 'Status' },
      ],
    );
    setIsExportPopoverOpen(false);
    showToast(
      `Exported ${source.length} ${selectedUsers.length > 0 ? 'selected ' : ''}user account(s) to CSV.`,
      TOAST_VARIANT.SUCCESS,
    );
  }

  function handleExportJson(isSelectedOnly = false) {
    const source = isSelectedOnly || selectedUsers.length > 0 ? selectedUsers : users;
    if (isSelectedOnly && source.length === 0) {
      showToast('Select one or more user rows to export selected records.', TOAST_VARIANT.WARNING);
      setIsExportPopoverOpen(false);
      return;
    }
    exportRecordsAsJson(
      `medisync-users-rbac-${new Date().toISOString().slice(0, 10)}.json`,
      buildExportRows(source),
    );
    setIsExportPopoverOpen(false);
    showToast(
      `Exported ${source.length} ${selectedUsers.length > 0 ? 'selected ' : ''}user account(s) to JSON.`,
      TOAST_VARIANT.SUCCESS,
    );
  }

  async function handleInviteUser() {
    if (!inviteFullName.trim() || !inviteEmail.trim()) {
      setErrorBanner('Full Name and Work Email are required.');
      return;
    }
    if (inviteTemporaryPassword.length < 12) {
      setErrorBanner('Temporary password must be at least 12 characters.');
      return;
    }

    setIsCreatingUser(true);
    setErrorBanner('');
    try {
      const response = await apiClient.post<UserSummaryDto>('/api/v1/rbac/users', {
        fullName: inviteFullName.trim(),
        email: inviteEmail.trim(),
        roleName: inviteRoleName,
        temporaryPassword: inviteTemporaryPassword,
      });

      setInviteFullName('');
      setInviteEmail('');
      setInviteTemporaryPassword('');
      setIsInviteDrawerOpen(false);
      showToast(
        `Added ${response.data.fullName} with ${mapBackendRoleToDisplayLabel(inviteRoleName)} access.`,
        TOAST_VARIANT.SUCCESS,
      );

      await Promise.all([loadRoles(), loadUsers()]);
    } catch (error) {
      setErrorBanner(
        extractApiErrorMessage(
          error,
          'Unable to create user account. Ensure password meets complexity requirements.',
        ),
      );
    } finally {
      setIsCreatingUser(false);
    }
  }

  const columns = useMemo(
    () =>
      columnHelper.columns([
        columnHelper.display({
          id: 'select',
          enableHiding: false,
          header: ({ table }) => (
            <CustomCheckbox
              aria-label="Select all users"
              checked={table.getIsAllRowsSelected()}
              indeterminate={table.getIsSomeRowsSelected() && !table.getIsAllRowsSelected()}
              onChange={table.getToggleAllRowsSelectedHandler()}
            />
          ),
          cell: ({ row }) => (
            <CustomCheckbox
              aria-label={`Select ${row.original.fullName}`}
              checked={row.getIsSelected()}
              onChange={row.getToggleSelectedHandler()}
            />
          ),
        }),
        columnHelper.accessor('fullName', {
          header: 'User & Email',
          cell: ({ row }) => {
            const userItem = row.original;
            return (
              <div className="flex items-center gap-sm">
                <span className="flex size-9 shrink-0 items-center justify-center rounded-full bg-primary-subtle font-label text-label-md font-bold text-on-primary-subtle">
                  {computeUserInitials(userItem.fullName, userItem.email)}
                </span>
                <div>
                  <p className="font-body text-body-md font-semibold text-on-surface">
                    {userItem.fullName}
                  </p>
                  <p className="font-body text-body-sm text-on-surface-muted">
                    {userItem.email}
                  </p>
                </div>
              </div>
            );
          },
        }),
        columnHelper.accessor((row) => row.roles[0] ?? BACKEND_ROLE_NAME.READ_ONLY_VIEWER, {
          id: 'role',
          header: 'Assigned Role',
          cell: ({ row }) => {
            const userItem = row.original;
            const currentBackendRole =
              userItem.roles[0] ?? BACKEND_ROLE_NAME.READ_ONLY_VIEWER;
            const isSelf = activeUser?.userId === userItem.userId;
            return (
              <div className="w-55">
                <CustomSelect
                  compact
                  searchable={false}
                  ariaLabel={`Role for ${userItem.fullName}`}
                  disabled={
                    !canManageRbac ||
                    isSelf ||
                    pendingUserActionId === userItem.userId
                  }
                  options={ASSIGNABLE_ROLE_OPTIONS}
                  value={currentBackendRole}
                  onChange={(nextValue) => {
                    void handleAssignUserRole(userItem, nextValue);
                  }}
                />
              </div>
            );
          },
        }),
        columnHelper.accessor('lastLoginUtc', {
          header: 'Last Sign-In',
          cell: ({ row }) => (
            <span className="mono-id text-label-md text-on-surface-muted tabular-nums">
              {formatLastLoginLabel(row.original.lastLoginUtc)}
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
            const userItem = row.original;
            const isSelf = activeUser?.userId === userItem.userId;
            const isRowBusy = pendingUserActionId === userItem.userId;
            return (
              <div className="flex items-center justify-end">
                <Button
                  type="button"
                  variant={BUTTON_VARIANT.SECONDARY}
                  size={BUTTON_SIZE.SM}
                  disabled={!canManageRbac || isSelf || isRowBusy}
                  isLoading={isRowBusy}
                  leftIcon={
                    userItem.isActive ? (
                      <UserX className="size-3.5" aria-hidden="true" />
                    ) : (
                      <UserCheck className="size-3.5" aria-hidden="true" />
                    )
                  }
                  onClick={() => {
                    void handleToggleUserStatus(userItem);
                  }}
                >
                  {userItem.isActive ? 'Suspend' : 'Activate'}
                </Button>
              </div>
            );
          },
        }),
      ]),
    [
      activeUser?.userId,
      canManageRbac,
      handleAssignUserRole,
      handleToggleUserStatus,
      pendingUserActionId,
    ],
  );

  const table = useTable({
    features: rbacTableFeatures,
    columns,
    data: users,
    getRowId: (recordItem) => recordItem.userId,
    manualSorting: true,
    state: {
      sorting,
      columnVisibility,
      rowSelection,
    },
    onSortingChange: (updater) => {
      setSorting(updater);
      setPagination((prev) => ({ ...prev, pageIndex: 0 }));
    },
    onColumnVisibilityChange: setColumnVisibility,
    onRowSelectionChange: setRowSelection,
  });

  const totalPageCount = Math.max(
    1,
    Math.ceil(totalUsersCount / pagination.pageSize),
  );
  const tableRows = table.getRowModel().rows;

  const activeFilterPills: { key: string; label: string; onClear: () => void }[] =
    [];
  if (userSearchQuery.trim()) {
    activeFilterPills.push({
      key: 'search',
      label: `Search: "${userSearchQuery.trim()}"`,
      onClear: () => {
        setUserSearchQuery('');
        setPagination((prev) => ({ ...prev, pageIndex: 0 }));
      },
    });
  }
  if (roleFilter !== 'ALL') {
    activeFilterPills.push({
      key: 'role',
      label: `Role: ${mapBackendRoleToDisplayLabel(roleFilter)}`,
      onClear: () => {
        setRoleFilter('ALL');
        setPagination((prev) => ({ ...prev, pageIndex: 0 }));
      },
    });
  }
  if (accountStatusFilter !== 'ALL') {
    activeFilterPills.push({
      key: 'status',
      label: `Status: ${accountStatusFilter}`,
      onClear: () => {
        setAccountStatusFilter('ALL');
        setPagination((prev) => ({ ...prev, pageIndex: 0 }));
      },
    });
  }

  return (
    <div className="flex flex-col gap-lg">
      {/* Page Header Bar */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-md">
        <div className="flex flex-col gap-xs">
          <div className="flex flex-wrap items-center gap-sm">
            <h1 className="font-headline text-headline-display text-on-surface">
              Users &amp; Role-Based Access Control
            </h1>
            <StatusBadge
              variant={BADGE_VARIANT.VERIFIED}
              label="Access Control Live"
            />
          </div>
          <p className="font-body text-body-md text-on-surface-muted">
            Configure Region 4 MDHHS role permissions live, promote newly
            registered Read-Only Viewer accounts, and manage credentialing team
            access across all workflows.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-sm">
          <Button
            type="button"
            variant={BUTTON_VARIANT.SECONDARY}
            size={BUTTON_SIZE.MD}
            disabled={isLoadingRoles || isLoadingUsers}
            leftIcon={<RefreshCw className="size-4" aria-hidden="true" />}
            onClick={() => {
              void Promise.all([loadRoles(), loadUsers()]);
              showToast('Roles and staff directory refreshed.', TOAST_VARIANT.INFO);
            }}
          >
            Refresh
          </Button>
          <Button
            type="button"
            variant={BUTTON_VARIANT.PRIMARY}
            size={BUTTON_SIZE.MD}
            disabled={!canManageRbac}
            leftIcon={<UserPlus className="size-4" aria-hidden="true" />}
            onClick={() => setIsInviteDrawerOpen(true)}
          >
            Add Staff User
          </Button>
        </div>
      </div>

      {errorBanner ? (
        <div
          role="alert"
          className="flex items-center justify-between gap-md rounded-lg border border-error/30 bg-error-subtle px-md py-sm text-body-sm font-medium text-on-error-subtle"
        >
          <div className="flex items-center gap-sm">
            <AlertCircle className="size-4 shrink-0" aria-hidden="true" />
            <span>{errorBanner}</span>
          </div>
          <button
            type="button"
            onClick={() => setErrorBanner('')}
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
        <article className="bg-surface border border-border-subtle border-t-3 border-t-primary rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Staff User Accounts
            </span>
            <span className="size-8 rounded-md bg-primary-subtle text-on-primary-subtle flex items-center justify-center shrink-0">
              <Users className="size-4" aria-hidden="true" />
            </span>
          </div>
          <div className="font-headline text-kpi-display text-on-surface tabular-nums">
            {totalStaffUsersCount}
          </div>
          <p className="font-body text-body-sm text-on-success-subtle">
            {activePageUsersCount} active on current view
          </p>
        </article>

        <article className="bg-surface border border-border-subtle border-t-3 border-t-tertiary rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Defined RBAC Roles
            </span>
            <span className="size-8 rounded-md bg-psv-subtle text-on-psv-subtle flex items-center justify-center shrink-0">
              <Shield className="size-4" aria-hidden="true" />
            </span>
          </div>
          <div className="font-headline text-kpi-display text-on-surface tabular-nums">
            {roles.length}
          </div>
          <p className="font-body text-body-sm text-on-surface-muted">
            Granular CVO / PSV separation
          </p>
        </article>

        <article className="bg-surface border border-border-subtle border-t-3 border-t-success rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Permission Grants
            </span>
            <span className="size-8 rounded-md bg-success-subtle text-on-success-subtle flex items-center justify-center shrink-0">
              <KeyRound className="size-4" aria-hidden="true" />
            </span>
          </div>
          <div className="font-headline text-kpi-display text-on-surface tabular-nums">
            {totalPermissionCount}
          </div>
          <p className="font-body text-body-sm text-on-surface-muted">
            Active role-based permissions
          </p>
        </article>

        <article className="bg-surface border border-border-subtle border-t-3 border-t-warning rounded-lg p-lg flex flex-col justify-between gap-sm">
          <div className="flex items-start justify-between gap-sm">
            <span className="font-body text-body-sm text-on-surface-muted font-medium">
              Your Active Session Role
            </span>
          </div>
          <div className="font-headline text-headline-lg text-on-surface truncate">
            {activeUser?.role ?? 'Super Admin'}
          </div>
          <p className="font-body text-body-sm text-on-surface-muted truncate">
            {activeUser?.email ?? ''}
          </p>
        </article>
      </section>

      {/* Role Directory + Live Permission Toggle Matrix */}
      <div className="grid grid-cols-1 gap-lg lg:grid-cols-12">
        {/* Left: Role Directory */}
        <section className="rounded-lg border border-border-subtle bg-surface p-lg lg:col-span-4">
          <div className="mb-md flex items-center gap-sm border-b border-border-subtle pb-sm">
            <Shield className="size-5 text-primary" aria-hidden="true" />
            <h2 className="font-headline text-headline-sm text-on-surface">
              Role Directory
            </h2>
          </div>

          {isLoadingRoles ? (
            <p className="py-md font-body text-body-sm text-on-surface-muted">
              Loading roles...
            </p>
          ) : (
            <div className="flex flex-col gap-sm">
              {roles.map((roleItem) => {
                const isSelected = selectedRole?.roleId === roleItem.roleId;
                const displayRoleName = mapBackendRoleToDisplayLabel(
                  roleItem.name,
                );

                return (
                  <button
                    key={roleItem.roleId}
                    type="button"
                    onClick={() => setSelectedRoleId(roleItem.roleId)}
                    className={`w-full rounded-lg border p-md text-left transition-colors ${
                      isSelected
                        ? 'border-primary bg-primary-subtle'
                        : 'border-border-subtle bg-surface-subtle hover:border-border hover:bg-surface'
                    }`}
                  >
                    <div className="flex items-center justify-between gap-sm">
                      <span className="font-body text-body-md font-semibold text-on-surface">
                        {displayRoleName}
                      </span>
                      <StatusBadge
                        variant={
                          isSelected ? BADGE_VARIANT.INFO : BADGE_VARIANT.NEUTRAL
                        }
                        label={`${roleItem.permissions.length}/${totalPermissionCount}`}
                        isTabular
                      />
                    </div>
                    <p className="mt-1 font-body text-body-sm leading-snug text-on-surface-muted">
                      {roleItem.description}
                    </p>
                    <p className="mt-2 font-label text-label-sm font-semibold text-on-surface-muted">
                      {roleItem.assignedUserCount} assigned user
                      {roleItem.assignedUserCount === 1 ? '' : 's'}
                    </p>
                  </button>
                );
              })}
            </div>
          )}
        </section>

        {/* Right: Permission Toggle Matrix */}
        <section className="rounded-lg border border-border-subtle bg-surface p-lg lg:col-span-8">
          <div className="mb-md flex flex-wrap items-center justify-between gap-sm border-b border-border-subtle pb-sm">
            <div className="flex items-center gap-sm">
              <KeyRound
                className="size-5 text-tertiary shrink-0"
                aria-hidden="true"
              />
              <div>
                <h2 className="font-headline text-headline-sm text-on-surface">
                  Live Permission Matrix &mdash;{' '}
                  {selectedRole
                    ? mapBackendRoleToDisplayLabel(selectedRole.name)
                    : 'Select a Role'}
                </h2>
                <p className="font-body text-body-sm text-on-surface-muted">
                  Changes apply immediately and are recorded in the activity audit log.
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
                      selectedRole?.name === BACKEND_ROLE_NAME.SUPER_ADMIN &&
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
                          </div>
                          <p className="mt-0.5 font-body text-body-sm text-on-surface-muted">
                            {permissionItem.description}
                          </p>
                        </div>

                        <button
                          type="button"
                          role="switch"
                          aria-checked={isGranted}
                          aria-label={`Toggle ${permissionItem.label} for ${selectedRole ? mapBackendRoleToDisplayLabel(selectedRole.name) : 'selected role'}`}
                          disabled={
                            !canManageRbac ||
                            !selectedRole ||
                            isProtectedLock ||
                            isUpdatingPermissions
                          }
                          onClick={() => {
                            void handleTogglePermission(
                              permissionItem.key,
                              permissionItem.label,
                            );
                          }}
                          className={`relative inline-flex h-6 w-11 shrink-0 items-center rounded-full transition-colors focus:ring-2 focus:ring-primary/30 focus:outline-none ${
                            isGranted ? 'bg-primary' : 'bg-border'
                          } ${
                            !canManageRbac ||
                            !selectedRole ||
                            isProtectedLock ||
                            isUpdatingPermissions
                              ? 'cursor-not-allowed opacity-70'
                              : 'cursor-pointer'
                          }`}
                        >
                          <span
                            className={`inline-flex size-4 transform items-center justify-center rounded-full bg-surface shadow-xs transition-transform ${
                              isGranted ? 'translate-x-6' : 'translate-x-1'
                            }`}
                          >
                            {isProtectedLock ? (
                              <Lock
                                className="size-2.5 text-primary"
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
              <Users className="size-5 text-primary shrink-0" aria-hidden="true" />
              <div>
                <h2 className="font-headline text-headline-sm text-on-surface">
                  Enterprise Credentialing Users Directory
                </h2>
                <p className="font-body text-body-sm text-on-surface-muted">
                  Promote newly registered Read-Only Viewer accounts or update
                  staff roles.
                </p>
              </div>
            </div>
          </div>

          <div className="flex flex-wrap items-center justify-between gap-sm">
            <div className="relative flex-1 min-w-65">
              <Search
                className="size-4.5 text-on-surface-muted absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none"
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
                placeholder="Search full name, email, or assigned role..."
                className="w-full h-9.5 pl-9 pr-md rounded-md border border-border bg-surface-input text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
              />
            </div>

            <div className="flex flex-wrap items-center gap-sm">
              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                aria-expanded={showFiltersRow}
                leftIcon={
                  <SlidersHorizontal className="size-4" aria-hidden="true" />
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
                  leftIcon={<Columns3 className="size-4" aria-hidden="true" />}
                  onClick={() => {
                    setIsExportPopoverOpen(false);
                    setIsColumnsPopoverOpen((previous) => !previous);
                  }}
                >
                  Columns
                </Button>

                <AnchoredPortalMenu
                  isOpen={isColumnsPopoverOpen}
                  onClose={() => setIsColumnsPopoverOpen(false)}
                  anchorRef={columnsMenuRef}
                  minWidth={220}
                  className="p-sm flex flex-col gap-xs"
                >
                  <span className="px-xs py-xs font-label text-label-md text-on-surface-muted uppercase">
                    Visible Columns
                  </span>
                  {table
                    .getAllLeafColumns()
                    .filter((columnItem) => columnItem.getCanHide())
                    .map((columnItem) => (
                      <label
                        key={columnItem.id}
                        className="px-xs py-xs rounded-sm hover:bg-surface-subtle flex items-center gap-sm cursor-pointer font-body text-body-sm text-on-surface select-none"
                      >
                        <CustomCheckbox
                          checked={columnItem.getIsVisible()}
                          onChange={columnItem.getToggleVisibilityHandler()}
                        />
                        <span>
                          {COLUMN_LABEL_MAP[columnItem.id] ?? columnItem.id}
                        </span>
                      </label>
                    ))}
                </AnchoredPortalMenu>
              </div>

              {/* Export CSV/JSON Popover */}
              <div ref={exportMenuRef} className="relative">
                <Button
                  variant={BUTTON_VARIANT.SECONDARY}
                  aria-expanded={isExportPopoverOpen}
                  leftIcon={<Download className="size-4" aria-hidden="true" />}
                  onClick={() => {
                    setIsColumnsPopoverOpen(false);
                    setIsExportPopoverOpen((previous) => !previous);
                  }}
                >
                  {selectedUsers.length > 0
                    ? `Export (${selectedUsers.length} selected)`
                    : 'Export CSV/JSON'}
                </Button>

                <AnchoredPortalMenu
                  isOpen={isExportPopoverOpen}
                  onClose={() => setIsExportPopoverOpen(false)}
                  anchorRef={exportMenuRef}
                  minWidth={220}
                  estimatedHeight={150}
                  className="py-xs flex flex-col"
                >
                  <button
                    type="button"
                    onClick={() => handleExportCsv(false)}
                    className="px-md py-sm text-left text-body-sm text-on-surface hover:bg-surface-subtle"
                  >
                    {selectedUsers.length > 0
                      ? `Export Selected CSV (${selectedUsers.length})`
                      : `Export Page CSV (${users.length})`}
                  </button>
                  <button
                    type="button"
                    onClick={() => handleExportJson(false)}
                    className="px-md py-sm text-left text-body-sm text-on-surface hover:bg-surface-subtle"
                  >
                    {selectedUsers.length > 0
                      ? `Export Selected JSON (${selectedUsers.length})`
                      : `Export Page JSON (${users.length})`}
                  </button>
                  {selectedUsers.length === 0 && (
                    <>
                      <div className="my-xs border-t border-border-subtle" />
                      <button
                        type="button"
                        onClick={() => handleExportCsv(true)}
                        className="px-md py-sm text-left text-body-sm text-on-surface-muted hover:bg-surface-subtle"
                      >
                        Export Selected Only (0 selected)
                      </button>
                    </>
                  )}
                </AnchoredPortalMenu>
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
                label="Staff User Directory"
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
                    <X className="size-3.5" aria-hidden="true" />
                  </button>
                </span>
              ))}
            </div>

            <div className="flex items-center gap-sm">
              {selectedUsers.length > 0 && (
                <button
                  type="button"
                  onClick={() => setRowSelection({})}
                  className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-primary-subtle text-on-primary-subtle font-label text-label-md hover:opacity-90"
                >
                  <span>{selectedUsers.length} selected</span>
                  <X className="size-3.5" aria-hidden="true" />
                </button>
              )}
              <span className="font-body text-body-sm text-on-surface-muted tabular-nums">
                {isLoadingUsers
                  ? 'Loading users...'
                  : `${totalUsersCount} matching account${totalUsersCount === 1 ? '' : 's'}`}
              </span>
            </div>
          </div>
        </div>

        {/* Users DataTable Card */}
        <div className="bg-surface border border-border-subtle rounded-lg overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-205 border-collapse text-left">
              <thead className="bg-surface-subtle border-b border-border-subtle">
                {table.getHeaderGroups().map((headerGroup) => (
                  <tr key={headerGroup.id} className="h-11">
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
                                  className="size-3.5"
                                  aria-hidden="true"
                                />
                              ) : sortDirection === 'desc' ? (
                                <ArrowDown
                                  className="size-3.5"
                                  aria-hidden="true"
                                />
                              ) : (
                                <ArrowUpDown
                                  className="size-3.5 opacity-60"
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
                {tableRows.length === 0 ? (
                  <tr>
                    <td
                      colSpan={table.getVisibleLeafColumns().length}
                      className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted"
                    >
                      {isLoadingUsers
                        ? 'Loading staff accounts...'
                        : 'No credentialing staff accounts match your active filters.'}
                    </td>
                  </tr>
                ) : (
                  tableRows.map((row) => (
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
            pageIndex={pagination.pageIndex}
            pageSize={pagination.pageSize}
            totalFilteredCount={totalUsersCount}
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

      {/* Add Staff User Centered Modal */}
      <SlideOverDrawer
        isOpen={isInviteDrawerOpen}
        onClose={() => setIsInviteDrawerOpen(false)}
        title="Add Credentialing Team Member"
        widthClassName="max-w-4xl"
        footer={
          <div className="flex w-full items-center justify-end gap-sm">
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
              isLoading={isCreatingUser}
              disabled={isCreatingUser}
              onClick={() => {
                void handleInviteUser();
              }}
            >
              Create User Account
            </Button>
          </div>
        }
      >
        <div className="grid grid-cols-1 md:grid-cols-2 gap-md">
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
            placeholder="jordan.chen@medisync.local"
            value={inviteEmail}
            onChange={(event) => setInviteEmail(event.target.value)}
          />
          <div className="flex flex-col gap-xs">
            <span className="font-label text-label-lg text-on-surface">
              Assigned RBAC Role <span className="text-error">*</span>
            </span>
            <CustomSelect
              ariaLabel="Assigned RBAC Role"
              searchable={false}
              options={ASSIGNABLE_ROLE_OPTIONS}
              value={inviteRoleName}
              onChange={(nextValue) => setInviteRoleName(nextValue)}
            />
          </div>
          <FormInput
            label="Temporary Password"
            type="password"
            required
            placeholder="Minimum 12 characters"
            value={inviteTemporaryPassword}
            onChange={(event) => setInviteTemporaryPassword(event.target.value)}
          />
          <p className="md:col-span-2 font-body text-body-sm text-on-surface-muted">
            Password must be at least 12 characters with uppercase, lowercase,
            digit, and special character.
          </p>
        </div>
      </SlideOverDrawer>
    </div>
  );
}
