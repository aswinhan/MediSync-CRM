import { useCallback, useMemo, useState, type ReactNode } from 'react';
import { USER_ROLE, type UserRole } from '../../types/constants';
import {
  AUTH_METHOD,
  AuthContext,
  type AuthContextValue,
  type AuthMethod,
  type AuthenticatedUser,
  type PendingMfaChallenge,
} from './authContextStore';
import {
  ROLE_PERMISSIONS,
  type PermissionKey,
} from './permissions';

const SESSION_STORAGE_KEY = 'medisync.auth.session.v1';
const RBAC_PERMISSIONS_STORAGE_KEY = 'medisync.rbac.permissions.v1';

function readStoredRolePermissions(): Record<
  UserRole,
  readonly PermissionKey[]
> {
  try {
    const serialized = window.localStorage.getItem(
      RBAC_PERMISSIONS_STORAGE_KEY,
    );
    if (!serialized) {
      return { ...ROLE_PERMISSIONS };
    }
    const parsed = JSON.parse(serialized) as Partial<
      Record<UserRole, readonly PermissionKey[]>
    >;
    return {
      ...ROLE_PERMISSIONS,
      ...parsed,
    };
  } catch {
    return { ...ROLE_PERMISSIONS };
  }
}

function persistRolePermissions(
  nextMap: Record<UserRole, readonly PermissionKey[]>,
): void {
  try {
    window.localStorage.setItem(
      RBAC_PERMISSIONS_STORAGE_KEY,
      JSON.stringify(nextMap),
    );
  } catch {
    // Ignore storage quota errors in prototype mode.
  }
}

interface StoredAuthSession {
  user: AuthenticatedUser;
}

function readStoredUser(): AuthenticatedUser | null {
  try {
    const serialized = window.sessionStorage.getItem(SESSION_STORAGE_KEY);
    if (!serialized) {
      return null;
    }
    const parsed = JSON.parse(serialized) as Partial<StoredAuthSession>;
    if (
      parsed.user &&
      typeof parsed.user.email === 'string' &&
      typeof parsed.user.fullName === 'string' &&
      typeof parsed.user.role === 'string'
    ) {
      return parsed.user;
    }
    return null;
  } catch {
    return null;
  }
}

function persistUser(nextUser: AuthenticatedUser | null): void {
  try {
    if (!nextUser) {
      window.sessionStorage.removeItem(SESSION_STORAGE_KEY);
      return;
    }
    const payload: StoredAuthSession = { user: nextUser };
    window.sessionStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(payload));
  } catch {
    // Ignore storage quota / private mode failures in prototype mode.
  }
}

function deriveDisplayUser(
  email: string,
  authMethod: AuthMethod,
): AuthenticatedUser {
  const normalizedEmail = email.trim().toLowerCase();
  const localPart = normalizedEmail.split('@')[0] ?? 'aswin.admin';
  const nameTokens = localPart
    .split(/[._-]+/)
    .filter((token) => token.length > 0);

  if (normalizedEmail.includes('kowalski')) {
    return {
      id: 'usr_hannah_kowalski',
      fullName: 'Hannah Kowalski',
      initials: 'HK',
      email: normalizedEmail,
      role: USER_ROLE.SUPER_ADMIN,
      authMethod,
    };
  }

  const formattedName =
    nameTokens.length >= 2
      ? nameTokens
          .slice(0, 2)
          .map((token) => token.charAt(0).toUpperCase() + token.slice(1))
          .join(' ')
      : 'Aswin Admin';

  const initials =
    nameTokens.length >= 2
      ? `${nameTokens[0]?.charAt(0) ?? 'A'}${nameTokens[1]?.charAt(0) ?? 'S'}`.toUpperCase()
      : 'AS';

  return {
    id: `usr_${localPart.replace(/[^a-z0-9]/g, '_') || 'admin'}`,
    fullName: formattedName,
    initials,
    email: normalizedEmail || 'aswin.admin@mdhhs-cvo.org',
    role: USER_ROLE.SUPER_ADMIN,
    authMethod,
  };
}

export interface AuthProviderProps {
  children: ReactNode;
}

export function AuthProvider({ children }: AuthProviderProps) {
  const [user, setUser] = useState<AuthenticatedUser | null>(() =>
    readStoredUser(),
  );
  const [rolePermissionsMap, setRolePermissionsMap] = useState<
    Record<UserRole, readonly PermissionKey[]>
  >(() => readStoredRolePermissions());
  const [pendingMfaChallenge, setPendingMfaChallenge] =
    useState<PendingMfaChallenge | null>(null);

  const commitUserSession = useCallback((nextUser: AuthenticatedUser | null) => {
    setUser(nextUser);
    persistUser(nextUser);
  }, []);

  const startCredentialsSignIn = useCallback(
    (
      email: string,
      password: string,
      rememberDevice: boolean,
    ): { ok: true } | { ok: false; errorMessage: string } => {
      const trimmedEmail = email.trim();
      const trimmedPassword = password.trim();

      if (!trimmedEmail || !trimmedEmail.includes('@') || trimmedPassword.length < 4) {
        return {
          ok: false,
          errorMessage:
            'Invalid work email or password. Repeated failures will lock this account for 15 minutes.',
        };
      }

      setPendingMfaChallenge({
        email: trimmedEmail,
        rememberDevice,
      });
      return { ok: true };
    },
    [],
  );

  const verifyMfaCode = useCallback(
    (
      sixDigitCode: string,
    ): { ok: true } | { ok: false; errorMessage: string } => {
      const normalizedCode = sixDigitCode.replace(/\D/g, '');
      if (normalizedCode.length !== 6) {
        return {
          ok: false,
          errorMessage:
            'Please enter all 6 digits from your enterprise authenticator app.',
        };
      }

      const targetEmail =
        pendingMfaChallenge?.email ?? 'h.kowalski@mdhhs-cvo.org';
      const authenticatedUser = deriveDisplayUser(
        targetEmail,
        AUTH_METHOD.CREDENTIALS_MFA,
      );
      setPendingMfaChallenge(null);
      commitUserSession(authenticatedUser);
      return { ok: true };
    },
    [commitUserSession, pendingMfaChallenge],
  );

  const cancelMfaChallenge = useCallback(() => {
    setPendingMfaChallenge(null);
  }, []);

  const signInWithPasskey = useCallback(() => {
    setPendingMfaChallenge(null);
    commitUserSession(
      deriveDisplayUser('aswin.admin@mdhhs-cvo.org', AUTH_METHOD.PASSKEY_FIDO2),
    );
  }, [commitUserSession]);

  const signInWithEnterpriseSso = useCallback(() => {
    setPendingMfaChallenge(null);
    commitUserSession(
      deriveDisplayUser('h.kowalski@mdhhs-cvo.org', AUTH_METHOD.ENTERPRISE_SSO),
    );
  }, [commitUserSession]);

  const switchRole = useCallback(
    (nextRole: UserRole) => {
      setUser((currentUser) => {
        if (!currentUser) {
          return currentUser;
        }
        const updatedUser: AuthenticatedUser = {
          ...currentUser,
          role: nextRole,
        };
        persistUser(updatedUser);
        return updatedUser;
      });
    },
    [],
  );

  const updateRolePermissions = useCallback(
    (role: UserRole, nextPermissions: readonly PermissionKey[]) => {
      setRolePermissionsMap((previous) => {
        const updatedMap: Record<UserRole, readonly PermissionKey[]> = {
          ...previous,
          [role]: nextPermissions,
        };
        persistRolePermissions(updatedMap);
        return updatedMap;
      });
    },
    [],
  );

  const resetRolePermissions = useCallback(() => {
    const defaultMap = { ...ROLE_PERMISSIONS };
    persistRolePermissions(defaultMap);
    setRolePermissionsMap(defaultMap);
  }, []);

  const signOut = useCallback(() => {
    setPendingMfaChallenge(null);
    commitUserSession(null);
  }, [commitUserSession]);

  const hasPermission = useCallback(
    (permission: PermissionKey) => {
      if (!user) {
        return false;
      }
      return (rolePermissionsMap[user.role] ?? []).includes(permission);
    },
    [rolePermissionsMap, user],
  );

  const hasAnyPermission = useCallback(
    (permissions: readonly PermissionKey[]) => {
      if (!user) {
        return false;
      }
      const assignedPermissions = rolePermissionsMap[user.role] ?? [];
      return permissions.some((permissionItem) =>
        assignedPermissions.includes(permissionItem),
      );
    },
    [rolePermissionsMap, user],
  );

  const contextValue = useMemo<AuthContextValue>(
    () => ({
      isAuthenticated: user !== null,
      user,
      pendingMfaChallenge,
      startCredentialsSignIn,
      verifyMfaCode,
      cancelMfaChallenge,
      signInWithPasskey,
      signInWithEnterpriseSso,
      switchRole,
      rolePermissionsMap,
      updateRolePermissions,
      resetRolePermissions,
      signOut,
      hasPermission,
      hasAnyPermission,
    }),
    [
      user,
      pendingMfaChallenge,
      startCredentialsSignIn,
      verifyMfaCode,
      cancelMfaChallenge,
      signInWithPasskey,
      signInWithEnterpriseSso,
      switchRole,
      rolePermissionsMap,
      updateRolePermissions,
      resetRolePermissions,
      signOut,
      hasPermission,
      hasAnyPermission,
    ],
  );

  return (
    <AuthContext.Provider value={contextValue}>{children}</AuthContext.Provider>
  );
}
