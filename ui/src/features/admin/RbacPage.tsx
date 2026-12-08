import { useMemo, useState } from 'react';
import {
  CheckCircle2,
  KeyRound,
  Lock,
  RotateCcw,
  Search,
  Shield,
  ShieldCheck,
  UserPlus,
  Users,
} from 'lucide-react';
import {
  Button,
  FormInput,
  FormSelect,
  SlideOverDrawer,
  StatusBadge,
} from '../../components/ui';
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

interface RbacStaffUser {
  id: string;
  fullName: string;
  initials: string;
  email: string;
  department: string;
  role: UserRole;
  authMethodLabel: string;
  mfaEnforced: boolean;
  lastActiveLabel: string;
  isActive: boolean;
}

const INITIAL_RBAC_USERS: readonly RbacStaffUser[] = [
  {
    id: 'usr-01',
    fullName: 'Aswin Admin',
    initials: 'AA',
    email: 'aswin.admin@medisync.org',
    department: 'Platform Security & Architecture',
    role: USER_ROLE.SUPER_ADMIN,
    authMethodLabel: 'Passkey (FIDO2)',
    mfaEnforced: true,
    lastActiveLabel: 'Active now',
    isActive: true,
  },
  {
    id: 'usr-02',
    fullName: 'Hannah Kowalski',
    initials: 'HK',
    email: 'hannah.kowalski@region4pihp.org',
    department: 'Region 4 Credentialing Operations',
    role: USER_ROLE.CREDENTIALING_ADMIN,
    authMethodLabel: 'Enterprise SSO + MFA',
    mfaEnforced: true,
    lastActiveLabel: '14 mins ago',
    isActive: true,
  },
  {
    id: 'usr-03',
    fullName: 'Marcus Vance',
    initials: 'MV',
    email: 'marcus.vance@region4pihp.org',
    department: 'CVO Intake Team',
    role: USER_ROLE.CVO_SPECIALIST,
    authMethodLabel: 'Work Email + 6-Digit MFA',
    mfaEnforced: true,
    lastActiveLabel: '38 mins ago',
    isActive: true,
  },
  {
    id: 'usr-04',
    fullName: 'Priya Patel',
    initials: 'PP',
    email: 'priya.patel@region4pihp.org',
    department: 'Primary Source Verification Unit',
    role: USER_ROLE.PSV_VERIFIER,
    authMethodLabel: 'Enterprise SSO + MFA',
    mfaEnforced: true,
    lastActiveLabel: '1 hr ago',
    isActive: true,
  },
  {
    id: 'usr-05',
    fullName: 'Elena Rostova',
    initials: 'ER',
    email: 'elena.rostova@mdhhs-audit.gov',
    department: 'MDHHS Network Compliance',
    role: USER_ROLE.COMPLIANCE_AUDITOR,
    authMethodLabel: 'Passkey (FIDO2)',
    mfaEnforced: true,
    lastActiveLabel: 'Today, 09:15 AM',
    isActive: true,
  },
  {
    id: 'usr-06',
    fullName: 'David Kim',
    initials: 'DK',
    email: 'david.kim@region4pihp.org',
    department: 'Provider Network Relations',
    role: USER_ROLE.CVO_SPECIALIST,
    authMethodLabel: 'Work Email + 6-Digit MFA',
    mfaEnforced: true,
    lastActiveLabel: 'Yesterday',
    isActive: true,
  },
  {
    id: 'usr-07',
    fullName: 'Samantha Reed',
    initials: 'SR',
    email: 'samantha.reed@region4pihp.org',
    department: 'Quality Improvement Oversight',
    role: USER_ROLE.READ_ONLY_VIEWER,
    authMethodLabel: 'Enterprise SSO + MFA',
    mfaEnforced: true,
    lastActiveLabel: '2 days ago',
    isActive: true,
  },
];

export function RbacPage() {
  const {
    user: activeUser,
    rolePermissionsMap,
    updateRolePermissions,
    resetRolePermissions,
    hasPermission,
  } = useAuth();

  const canManageRbac = hasPermission(PERMISSION_KEY.RBAC_MANAGE);

  const [selectedRole, setSelectedRole] = useState<UserRole>(
    USER_ROLE.CVO_SPECIALIST,
  );
  const [staffUsers, setStaffUsers] = useState<readonly RbacStaffUser[]>(
    INITIAL_RBAC_USERS,
  );
  const [userSearchQuery, setUserSearchQuery] = useState<string>('');
  const [roleFilter, setRoleFilter] = useState<string>('ALL');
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
      const matchesQuery =
        !normalizedQuery ||
        staffItem.fullName.toLowerCase().includes(normalizedQuery) ||
        staffItem.email.toLowerCase().includes(normalizedQuery) ||
        staffItem.department.toLowerCase().includes(normalizedQuery);
      return matchesRole && matchesQuery;
    });
  }, [roleFilter, staffUsers, userSearchQuery]);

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

  function handleStaffRoleChange(staffId: string, nextRole: UserRole) {
    if (!canManageRbac) {
      return;
    }
    setStaffUsers((previous) =>
      previous.map((staffItem) =>
        staffItem.id === staffId ? { ...staffItem, role: nextRole } : staffItem,
      ),
    );
    setStatusNotice(`Updated staff user role assignment to ${nextRole}.`);
  }

  function handleInviteUser() {
    if (!inviteFullName.trim() || !inviteEmail.trim()) {
      return;
    }
    const nameParts = inviteFullName.trim().split(/\s+/);
    const initials = `${nameParts[0]?.charAt(0) ?? 'U'}${
      nameParts[1]?.charAt(0) ?? ''
    }`.toUpperCase();
    const newStaffRecord: RbacStaffUser = {
      id: `usr-${Date.now()}`,
      fullName: inviteFullName.trim(),
      initials,
      email: inviteEmail.trim().toLowerCase(),
      department: inviteDepartment.trim() || 'Region 4 Operations',
      role: inviteRole,
      authMethodLabel: 'Work Email + 6-Digit MFA',
      mfaEnforced: true,
      lastActiveLabel: 'Invited (Pending First Login)',
      isActive: true,
    };
    setStaffUsers((previous) => [newStaffRecord, ...previous]);
    setInviteFullName('');
    setInviteEmail('');
    setIsInviteDrawerOpen(false);
    setStatusNotice(
      `Invited ${newStaffRecord.fullName} with ${newStaffRecord.role} privileges.`,
    );
  }

  return (
    <div className="space-y-6">
      {/* Header Bar */}
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <div className="flex items-center gap-2.5">
            <h1 className="text-[24px] font-bold tracking-tight text-[#0F172A]">
              Users &amp; Role-Based Access Control
            </h1>
            <StatusBadge
              variant={BADGE_VARIANT.VERIFIED}
              label="MFA Enforced"
            />
          </div>
          <p className="mt-1 text-[14px] text-[#64748B]">
            Configure Region 4 MDHHS role permissions live and manage
            credentialing team access across practitioner, organization, and
            Salesforce workflows.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2.5">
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
            Invite Staff User
          </Button>
        </div>
      </div>

      {statusNotice ? (
        <div className="flex items-center justify-between gap-3 rounded-lg border border-[#BFDBFE] bg-[#EFF4FF] px-4 py-3 text-[13px] font-medium text-[#1E40AF]">
          <div className="flex items-center gap-2">
            <CheckCircle2 className="h-4 w-4 shrink-0" aria-hidden="true" />
            <span>{statusNotice}</span>
          </div>
          <button
            type="button"
            onClick={() => setStatusNotice('')}
            className="text-[12px] font-semibold underline"
          >
            Dismiss
          </button>
        </div>
      ) : null}

      {/* Policy KPI Row */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-4 shadow-xs">
          <p className="text-[12px] font-medium text-[#64748B]">
            Active Staff Accounts
          </p>
          <p className="mt-1 text-[24px] font-bold tabular-nums text-[#0F172A]">
            {staffUsers.length}
          </p>
          <p className="mt-0.5 text-[12px] text-[#059669]">
            100% FIDO2 / 6-digit MFA enrolled
          </p>
        </div>
        <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-4 shadow-xs">
          <p className="text-[12px] font-medium text-[#64748B]">
            Defined RBAC Roles
          </p>
          <p className="mt-1 text-[24px] font-bold tabular-nums text-[#0F172A]">
            {ALL_USER_ROLES.length}
          </p>
          <p className="mt-0.5 text-[12px] text-[#64748B]">
            Granular CVO / PSV separation
          </p>
        </div>
        <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-4 shadow-xs">
          <p className="text-[12px] font-medium text-[#64748B]">
            Permission Keys
          </p>
          <p className="mt-1 text-[24px] font-bold tabular-nums text-[#0F172A]">
            {totalPermissionCount}
          </p>
          <p className="mt-0.5 text-[12px] text-[#155EEF]">
            Live-bound to UI &amp; routes
          </p>
        </div>
        <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-4 shadow-xs">
          <p className="text-[12px] font-medium text-[#64748B]">
            Your Active Session Role
          </p>
          <p className="mt-1 truncate text-[16px] font-bold text-[#0F172A]">
            {activeUser?.role ?? USER_ROLE.SUPER_ADMIN}
          </p>
          <p className="mt-1 text-[12px] text-[#64748B]">
            {activeUser?.email ?? 'aswin.admin@medisync.org'}
          </p>
        </div>
      </div>

      {/* Role Directory + Live Permission Toggle Matrix */}
      <div className="grid grid-cols-1 gap-6 lg:grid-cols-12">
        {/* Left: Role Directory */}
        <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-5 shadow-xs lg:col-span-4">
          <div className="mb-4 flex items-center gap-2 border-b border-[#E2E8F0] pb-3">
            <Shield className="h-5 w-5 text-[#155EEF]" aria-hidden="true" />
            <h2 className="text-[16px] font-semibold text-[#0F172A]">
              Role Directory
            </h2>
          </div>

          <div className="space-y-2.5">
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
                  className={`w-full rounded-xl border p-3.5 text-left transition-colors ${
                    isSelected
                      ? 'border-[#155EEF] bg-[#EFF4FF]'
                      : 'border-[#E2E8F0] bg-[#F8FAFC] hover:border-[#CBD5E1] hover:bg-[#FFFFFF]'
                  }`}
                >
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-[14px] font-semibold text-[#0F172A]">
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
                  <p className="mt-1 text-[12px] leading-snug text-[#475569]">
                    {ROLE_DESCRIPTIONS[roleItem]}
                  </p>
                  <p className="mt-2 text-[11px] font-semibold text-[#64748B]">
                    {memberCount} assigned user{memberCount === 1 ? '' : 's'}
                  </p>
                </button>
              );
            })}
          </div>
        </div>

        {/* Right: Permission Toggle Matrix */}
        <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-5 shadow-xs lg:col-span-8">
          <div className="mb-4 flex flex-wrap items-center justify-between gap-2 border-b border-[#E2E8F0] pb-3">
            <div className="flex items-center gap-2">
              <KeyRound className="h-5 w-5 text-[#0E7490]" aria-hidden="true" />
              <div>
                <h2 className="text-[16px] font-semibold text-[#0F172A]">
                  Live Permission Matrix &mdash; {selectedRole}
                </h2>
                <p className="text-[12px] text-[#64748B]">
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

          <div className="space-y-5">
            {PERMISSION_GROUPS.map((groupSpec) => (
              <div key={groupSpec.groupTitle}>
                <h3 className="mb-2.5 text-[12px] font-semibold uppercase tracking-wide text-[#475569]">
                  {groupSpec.groupTitle}
                </h3>
                <div className="divide-y divide-[#E2E8F0] rounded-lg border border-[#E2E8F0] bg-[#F8FAFC]">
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
                        className="flex items-center justify-between gap-4 px-4 py-3"
                      >
                        <div>
                          <div className="flex items-center gap-2">
                            <span className="text-[13px] font-semibold text-[#0F172A]">
                              {permissionItem.label}
                            </span>
                            <span className="rounded bg-[#E2E8F0]/70 px-1.5 py-0.5 font-mono text-[11px] text-[#475569]">
                              {permissionItem.key}
                            </span>
                          </div>
                          <p className="mt-0.5 text-[12px] text-[#64748B]">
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
                          className={`relative inline-flex h-6 w-11 shrink-0 items-center rounded-full transition-colors focus:ring-2 focus:ring-[#155EEF]/30 focus:outline-none ${
                            isGranted ? 'bg-[#155EEF]' : 'bg-[#CBD5E1]'
                          } ${
                            !canManageRbac || isProtectedLock
                              ? 'cursor-not-allowed opacity-70'
                              : 'cursor-pointer'
                          }`}
                        >
                          <span
                            className={`inline-flex h-4 w-4 transform items-center justify-center rounded-full bg-[#FFFFFF] shadow-xs transition-transform ${
                              isGranted ? 'translate-x-6' : 'translate-x-1'
                            }`}
                          >
                            {isProtectedLock ? (
                              <Lock
                                className="h-2.5 w-2.5 text-[#155EEF]"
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
        </div>
      </div>

      {/* Searchable Users Directory Table */}
      <div className="rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] p-5 shadow-xs">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3 border-b border-[#E2E8F0] pb-4">
          <div className="flex items-center gap-2">
            <Users className="h-5 w-5 text-[#155EEF]" aria-hidden="true" />
            <div>
              <h2 className="text-[16px] font-semibold text-[#0F172A]">
                Enterprise Credentialing Users Directory
              </h2>
              <p className="text-[12px] text-[#64748B]">
                Search users, verify hardware MFA enrollment, or reassign RBAC
                roles.
              </p>
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-2.5">
            <div className="relative w-64">
              <Search
                className="pointer-events-none absolute top-1/2 left-3 h-4 w-4 -translate-y-1/2 text-[#64748B]"
                aria-hidden="true"
              />
              <input
                type="search"
                value={userSearchQuery}
                onChange={(event) => setUserSearchQuery(event.target.value)}
                placeholder="Search name, email, department..."
                className="h-9 w-full rounded-lg border border-[#CBD5E1] bg-[#FFFFFF] pr-3 pl-9 text-[13px] text-[#0F172A] focus:border-[#155EEF] focus:outline-none"
              />
            </div>

            <select
              aria-label="Filter users by role"
              value={roleFilter}
              onChange={(event) => setRoleFilter(event.target.value)}
              className="h-9 rounded-lg border border-[#CBD5E1] bg-[#FFFFFF] px-3 text-[13px] text-[#0F172A] focus:border-[#155EEF] focus:outline-none"
            >
              <option value="ALL">All Roles</option>
              {ALL_USER_ROLES.map((roleItem) => (
                <option key={roleItem} value={roleItem}>
                  {roleItem}
                </option>
              ))}
            </select>
          </div>
        </div>

        <div className="overflow-x-auto rounded-lg border border-[#E2E8F0]">
          <table className="w-full min-w-[780px] text-left text-[13px]">
            <thead className="bg-[#F8FAFC] text-[12px] font-semibold text-[#475569]">
              <tr>
                <th className="px-4 py-3">User &amp; Department</th>
                <th className="px-4 py-3">Assigned Role</th>
                <th className="px-4 py-3">Auth &amp; MFA</th>
                <th className="px-4 py-3">Last Active</th>
                <th className="px-4 py-3">Status</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#E2E8F0] bg-[#FFFFFF]">
              {filteredStaffUsers.map((staffItem) => (
                <tr key={staffItem.id} className="hover:bg-[#F8FAFC]">
                  <td className="px-4 py-3">
                    <div className="flex items-center gap-3">
                      <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-[#EFF4FF] text-[12px] font-bold text-[#155EEF]">
                        {staffItem.initials}
                      </span>
                      <div>
                        <p className="font-semibold text-[#0F172A]">
                          {staffItem.fullName}
                        </p>
                        <p className="text-[12px] text-[#64748B]">
                          {staffItem.email} &bull; {staffItem.department}
                        </p>
                      </div>
                    </div>
                  </td>

                  <td className="px-4 py-3">
                    <select
                      aria-label={`Role for ${staffItem.fullName}`}
                      value={staffItem.role}
                      disabled={!canManageRbac}
                      onChange={(event) =>
                        handleStaffRoleChange(
                          staffItem.id,
                          event.target.value as UserRole,
                        )
                      }
                      className="h-8 rounded-md border border-[#CBD5E1] bg-[#FFFFFF] px-2.5 text-[12px] font-medium text-[#0F172A] focus:border-[#155EEF] focus:outline-none disabled:opacity-60"
                    >
                      {ALL_USER_ROLES.map((roleItem) => (
                        <option key={roleItem} value={roleItem}>
                          {roleItem}
                        </option>
                      ))}
                    </select>
                  </td>

                  <td className="px-4 py-3">
                    <div className="flex items-center gap-1.5 text-[12px] text-[#334155]">
                      <ShieldCheck
                        className="h-4 w-4 text-[#059669]"
                        aria-hidden="true"
                      />
                      <span>{staffItem.authMethodLabel}</span>
                    </div>
                  </td>

                  <td className="px-4 py-3 font-mono text-[12px] tabular-nums text-[#64748B]">
                    {staffItem.lastActiveLabel}
                  </td>

                  <td className="px-4 py-3">
                    <StatusBadge
                      variant={
                        staffItem.isActive
                          ? BADGE_VARIANT.VERIFIED
                          : BADGE_VARIANT.NEUTRAL
                      }
                      label={staffItem.isActive ? 'Active' : 'Suspended'}
                      showDot
                    />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {/* Invite Staff User Slide-Over Drawer */}
      <SlideOverDrawer
        isOpen={isInviteDrawerOpen}
        onClose={() => setIsInviteDrawerOpen(false)}
        title="Invite Credentialing Team Member"
        footer={
          <div className="flex items-center justify-end gap-2.5">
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
              Send MFA Invite
            </Button>
          </div>
        }
      >
        <div className="space-y-4">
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
            options={ALL_USER_ROLES.map((roleItem) => ({
              value: roleItem,
              label: roleItem,
            }))}
            value={inviteRole}
            onChange={(event) => setInviteRole(event.target.value as UserRole)}
          />
        </div>
      </SlideOverDrawer>
    </div>
  );
}
