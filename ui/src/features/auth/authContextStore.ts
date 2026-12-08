import { createContext, useContext } from 'react';
import type { UserRole } from '../../types/constants';
import type { PermissionKey } from './permissions';

export interface AuthenticatedUser {
  id: string;
  fullName: string;
  initials: string;
  email: string;
  role: UserRole;
}

export interface AuthContextValue {
  isAuthenticated: boolean;
  user: AuthenticatedUser | null;
  signInWithDatabaseCredentials: (
    email: string,
    password: string,
    rememberMe: boolean,
  ) => { ok: true } | { ok: false; errorMessage: string };
  registerDatabaseAccount: (
    fullName: string,
    email: string,
    password: string,
  ) => { ok: true; user: AuthenticatedUser } | { ok: false; errorMessage: string };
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
