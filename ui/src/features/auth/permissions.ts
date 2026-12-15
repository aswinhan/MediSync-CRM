import { USER_ROLE, type UserRole } from '../../types/constants';

export const PERMISSION_KEY = {
  PRACTITIONER_READ: 'practitioner:read',
  PRACTITIONER_CREATE: 'practitioner:create',
  PRACTITIONER_EDIT_CVO: 'practitioner:edit_cvo',
  PRACTITIONER_EDIT_PSV: 'practitioner:edit_psv',
  PRACTITIONER_DELETE: 'practitioner:delete',
  ORGANIZATION_READ: 'organization:read',
  ORGANIZATION_CREATE: 'organization:create',
  ORGANIZATION_EDIT_CVO: 'organization:edit_cvo',
  ORGANIZATION_EDIT_PSV: 'organization:edit_psv',
  ORGANIZATION_DELETE: 'organization:delete',
  PROFILE_APPROVE_COMPLETE: 'profile:approve_complete',
  DOCUMENTS_UPLOAD: 'documents:upload',
  DOCUMENTS_DOWNLOAD: 'documents:download',
  SALESFORCE_PULL: 'salesforce:pull',
  SALESFORCE_PUSH: 'salesforce:push',
  AUDIT_VIEW: 'audit:view',
  AUDIT_EXPORT: 'audit:export',
  RBAC_MANAGE: 'rbac:manage',
  MASTER_DATA_MANAGE: 'master_data:manage',
  DATABASE_BACKUP_MANAGE: 'database_backup:manage',
} as const;

export type PermissionKey = (typeof PERMISSION_KEY)[keyof typeof PERMISSION_KEY];

export const BACKEND_ROLE_NAME = {
  SUPER_ADMIN: 'SuperAdmin',
  CREDENTIALING_ADMIN: 'CredentialingAdmin',
  CVO_SPECIALIST: 'CvoSpecialist',
  PSV_VERIFIER: 'PsvVerifier',
  COMPLIANCE_AUDITOR: 'ComplianceAuditor',
  READ_ONLY_VIEWER: 'ReadOnlyViewer',
} as const;

export type BackendRoleName =
  (typeof BACKEND_ROLE_NAME)[keyof typeof BACKEND_ROLE_NAME];

const BACKEND_TO_DISPLAY_MAP: Record<string, UserRole> = {
  [BACKEND_ROLE_NAME.SUPER_ADMIN]: USER_ROLE.SUPER_ADMIN,
  [BACKEND_ROLE_NAME.CREDENTIALING_ADMIN]: USER_ROLE.CREDENTIALING_ADMIN,
  [BACKEND_ROLE_NAME.CVO_SPECIALIST]: USER_ROLE.CVO_SPECIALIST,
  [BACKEND_ROLE_NAME.PSV_VERIFIER]: USER_ROLE.PSV_VERIFIER,
  [BACKEND_ROLE_NAME.COMPLIANCE_AUDITOR]: USER_ROLE.COMPLIANCE_AUDITOR,
  [BACKEND_ROLE_NAME.READ_ONLY_VIEWER]: USER_ROLE.READ_ONLY_VIEWER,
};

const DISPLAY_TO_BACKEND_MAP: Record<string, string> = {
  [USER_ROLE.SUPER_ADMIN]: BACKEND_ROLE_NAME.SUPER_ADMIN,
  [USER_ROLE.CREDENTIALING_ADMIN]: BACKEND_ROLE_NAME.CREDENTIALING_ADMIN,
  [USER_ROLE.CVO_SPECIALIST]: BACKEND_ROLE_NAME.CVO_SPECIALIST,
  [USER_ROLE.PSV_VERIFIER]: BACKEND_ROLE_NAME.PSV_VERIFIER,
  [USER_ROLE.COMPLIANCE_AUDITOR]: BACKEND_ROLE_NAME.COMPLIANCE_AUDITOR,
  [USER_ROLE.READ_ONLY_VIEWER]: BACKEND_ROLE_NAME.READ_ONLY_VIEWER,
};

export function mapBackendRoleToDisplayLabel(roleName?: string | null): UserRole {
  if (!roleName) {
    return USER_ROLE.READ_ONLY_VIEWER;
  }
  const trimmed = roleName.trim();
  const mapped = BACKEND_TO_DISPLAY_MAP[trimmed];
  if (mapped) {
    return mapped;
  }
  if (Object.values(USER_ROLE).includes(trimmed as UserRole)) {
    return trimmed as UserRole;
  }
  return USER_ROLE.READ_ONLY_VIEWER;
}

export function mapDisplayLabelToBackendRole(roleLabel: string): string {
  const trimmed = roleLabel.trim();
  return DISPLAY_TO_BACKEND_MAP[trimmed] ?? trimmed;
}

export const ALL_USER_ROLES: readonly UserRole[] = [
  USER_ROLE.SUPER_ADMIN,
  USER_ROLE.CREDENTIALING_ADMIN,
  USER_ROLE.CVO_SPECIALIST,
  USER_ROLE.PSV_VERIFIER,
  USER_ROLE.COMPLIANCE_AUDITOR,
  USER_ROLE.READ_ONLY_VIEWER,
] as const;

export const BACKEND_ROLE_OPTIONS: readonly {
  backendName: BackendRoleName;
  displayLabel: UserRole;
}[] = [
  {
    backendName: BACKEND_ROLE_NAME.SUPER_ADMIN,
    displayLabel: USER_ROLE.SUPER_ADMIN,
  },
  {
    backendName: BACKEND_ROLE_NAME.CREDENTIALING_ADMIN,
    displayLabel: USER_ROLE.CREDENTIALING_ADMIN,
  },
  {
    backendName: BACKEND_ROLE_NAME.CVO_SPECIALIST,
    displayLabel: USER_ROLE.CVO_SPECIALIST,
  },
  {
    backendName: BACKEND_ROLE_NAME.PSV_VERIFIER,
    displayLabel: USER_ROLE.PSV_VERIFIER,
  },
  {
    backendName: BACKEND_ROLE_NAME.COMPLIANCE_AUDITOR,
    displayLabel: USER_ROLE.COMPLIANCE_AUDITOR,
  },
  {
    backendName: BACKEND_ROLE_NAME.READ_ONLY_VIEWER,
    displayLabel: USER_ROLE.READ_ONLY_VIEWER,
  },
] as const;
