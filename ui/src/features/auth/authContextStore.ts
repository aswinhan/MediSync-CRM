import { createContext, useContext } from 'react';
import type { UserRole } from '../../types/constants';
import type { PermissionKey } from './permissions';

export interface AuthenticatedUser {
  id: string;
  userId: string;
  fullName: string;
  initials: string;
  email: string;
  role: UserRole;
  roles: readonly string[];
  permissions: readonly string[];
}

export interface AuthContextValue {
  isAuthenticated: boolean;
  isInitializing: boolean;
  user: AuthenticatedUser | null;
  signInWithDatabaseCredentials: (
    email: string,
    password: string,
    rememberMe: boolean,
  ) => Promise<{ ok: true } | { ok: false; errorMessage: string }>;
  registerDatabaseAccount: (
    fullName: string,
    email: string,
    password: string,
    confirmPassword: string,
  ) => Promise<
    { ok: true; user: AuthenticatedUser } | { ok: false; errorMessage: string }
  >;
  refreshSession: () => Promise<void>;
  signOut: () => Promise<void>;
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
