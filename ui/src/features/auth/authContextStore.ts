import { createContext, useContext } from 'react';
import type { UserRole } from '../../types/constants';
import type { PermissionKey } from './permissions';

export const AUTH_METHOD = {
  CREDENTIALS_MFA: 'credentials_mfa',
  PASSKEY_FIDO2: 'passkey_fido2',
  ENTERPRISE_SSO: 'enterprise_sso',
} as const;

export type AuthMethod = (typeof AUTH_METHOD)[keyof typeof AUTH_METHOD];

export interface AuthenticatedUser {
  id: string;
  fullName: string;
  initials: string;
  email: string;
  role: UserRole;
  authMethod: AuthMethod;
}

export interface PendingMfaChallenge {
  email: string;
  rememberDevice: boolean;
}

export interface AuthContextValue {
  isAuthenticated: boolean;
  user: AuthenticatedUser | null;
  pendingMfaChallenge: PendingMfaChallenge | null;
  startCredentialsSignIn: (
    email: string,
    password: string,
    rememberDevice: boolean,
  ) => { ok: true } | { ok: false; errorMessage: string };
  verifyMfaCode: (
    sixDigitCode: string,
  ) => { ok: true } | { ok: false; errorMessage: string };
  cancelMfaChallenge: () => void;
  signInWithPasskey: () => void;
  signInWithEnterpriseSso: () => void;
  switchRole: (nextRole: UserRole) => void;
  rolePermissionsMap: Record<UserRole, readonly PermissionKey[]>;
  updateRolePermissions: (
    role: UserRole,
    nextPermissions: readonly PermissionKey[],
  ) => void;
  resetRolePermissions: () => void;
  signOut: () => void;
  hasPermission: (permission: PermissionKey) => boolean;
  hasAnyPermission: (permissions: readonly PermissionKey[]) => boolean;
}

export const AuthContext = createContext<AuthContextValue | null>(null);

export function useAuth(): AuthContextValue {
  const contextValue = useContext(AuthContext);
  if (!contextValue) {
    throw new Error('useAuth must be used within an AuthProvider.');
  }
  return contextValue;
}
