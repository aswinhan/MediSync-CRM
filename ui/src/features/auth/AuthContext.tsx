import { useCallback, useMemo, useState, type ReactNode } from 'react';
import { profileStoreActions } from '../../services/profileStore';
import { USER_ROLE, type UserRole } from '../../types/constants';
import {
  AuthContext,
  type AuthContextValue,
  type AuthenticatedUser,
} from './authContextStore';
import {
  ROLE_PERMISSIONS,
  type PermissionKey,
} from './permissions';

const SESSION_STORAGE_KEY = 'medisync.auth.session.v2';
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
    // Ignore storage quota errors in local mode.
  }
}

interface StoredAuthSession {
  user: AuthenticatedUser;
}

function readStoredUser(): AuthenticatedUser | null {
  try {
    const serialized =
      window.localStorage.getItem(SESSION_STORAGE_KEY) ??
      window.sessionStorage.getItem(SESSION_STORAGE_KEY);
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
      const latestRecord = profileStoreActions.findStaffUserByEmail(
        parsed.user.email,
      );
      if (latestRecord) {
        return {
          ...parsed.user,
          role: latestRecord.role,
          fullName: latestRecord.fullName,
          initials: latestRecord.initials,
        };
      }
      return parsed.user;
    }
    return null;
  } catch {
    return null;
  }
}

function persistUser(
  nextUser: AuthenticatedUser | null,
  rememberMe = false,
): void {
  try {
    if (!nextUser) {
      window.sessionStorage.removeItem(SESSION_STORAGE_KEY);
      window.localStorage.removeItem(SESSION_STORAGE_KEY);
      return;
    }
    const payload = JSON.stringify({ user: nextUser } satisfies StoredAuthSession);
    if (rememberMe) {
      window.localStorage.setItem(SESSION_STORAGE_KEY, payload);
      window.sessionStorage.removeItem(SESSION_STORAGE_KEY);
    } else {
      window.sessionStorage.setItem(SESSION_STORAGE_KEY, payload);
      window.localStorage.removeItem(SESSION_STORAGE_KEY);
    }
  } catch {
    // Ignore storage quota / private mode failures.
  }
}

function deriveUserFromEmail(email: string): AuthenticatedUser {
  const normalizedEmail = email.trim().toLowerCase();
  const matchedStaff = profileStoreActions.findStaffUserByEmail(normalizedEmail);
  if (matchedStaff) {
    return {
      id: matchedStaff.id,
      fullName: matchedStaff.fullName,
      initials: matchedStaff.initials,
      email: matchedStaff.email,
      role: matchedStaff.role,
    };
  }

  const localPart = normalizedEmail.split('@')[0] ?? 'user';
  const nameTokens = localPart
    .split(/[._-]+/)
    .filter((token) => token.length > 0);

  const formattedName =
    nameTokens.length >= 2
      ? nameTokens
          .slice(0, 2)
          .map((token) => token.charAt(0).toUpperCase() + token.slice(1))
          .join(' ')
      : localPart.charAt(0).toUpperCase() + localPart.slice(1);

  const initials =
    nameTokens.length >= 2
      ? `${nameTokens[0]?.charAt(0) ?? 'U'}${nameTokens[1]?.charAt(0) ?? 'S'}`.toUpperCase()
      : formattedName.slice(0, 2).toUpperCase() || 'US';

  return {
    id: `usr_${localPart.replace(/[^a-z0-9]/g, '_') || 'member'}`,
    fullName: formattedName,
    initials,
    email: normalizedEmail,
    role: USER_ROLE.READ_ONLY_VIEWER,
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

  const commitUserSession = useCallback(
    (nextUser: AuthenticatedUser | null, rememberMe = false) => {
      setUser(nextUser);
      persistUser(nextUser, rememberMe);
    },
    [],
  );

  const signInWithDatabaseCredentials = useCallback(
    (
      email: string,
      password: string,
      rememberMe: boolean,
    ): { ok: true } | { ok: false; errorMessage: string } => {
      const trimmedEmail = email.trim().toLowerCase();
      const trimmedPassword = password.trim();

      if (!trimmedEmail || !trimmedEmail.includes('@') || trimmedPassword.length < 4) {
        return {
          ok: false,
          errorMessage:
            'Enter a valid work email address and password (minimum 4 characters).',
        };
      }

      const existingStaff = profileStoreActions.findStaffUserByEmail(trimmedEmail);
      if (existingStaff && !existingStaff.isActive) {
        return {
          ok: false,
          errorMessage:
            'This account has been suspended. Contact a Super Admin in Users & RBAC.',
        };
      }

      if (
        existingStaff &&
        existingStaff.password &&
        existingStaff.password !== password
      ) {
        return {
          ok: false,
          errorMessage: 'Incorrect password for this account.',
        };
      }

      const authenticatedUser = deriveUserFromEmail(trimmedEmail);
      commitUserSession(authenticatedUser, rememberMe);
      return { ok: true };
    },
    [commitUserSession],
  );

  const registerDatabaseAccount = useCallback(
    (
      fullName: string,
      email: string,
      password: string,
    ): { ok: true; user: AuthenticatedUser } | { ok: false; errorMessage: string } => {
      const trimmedName = fullName.trim();
      const normalizedEmail = email.trim().toLowerCase();

      if (!trimmedName || trimmedName.length < 2) {
        return {
          ok: false,
          errorMessage: 'Please enter your full name.',
        };
      }

      if (!normalizedEmail || !normalizedEmail.includes('@')) {
        return {
          ok: false,
          errorMessage: 'Please enter a valid work email address.',
        };
      }

      if (password.trim().length < 8) {
        return {
          ok: false,
          errorMessage: 'Password must be at least 8 characters long.',
        };
      }

      if (profileStoreActions.findStaffUserByEmail(normalizedEmail)) {
        return {
          ok: false,
          errorMessage: 'An account with this work email already exists. Please sign in.',
        };
      }

      const registeredRecord = profileStoreActions.registerStaffUser(
        trimmedName,
        normalizedEmail,
        password,
      );

      const authenticatedUser: AuthenticatedUser = {
        id: registeredRecord.id,
        fullName: registeredRecord.fullName,
        initials: registeredRecord.initials,
        email: registeredRecord.email,
        role: USER_ROLE.READ_ONLY_VIEWER,
      };

      commitUserSession(authenticatedUser, false);
      return { ok: true, user: authenticatedUser };
    },
    [commitUserSession],
  );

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
    commitUserSession(null);
  }, [commitUserSession]);

  const hasPermission = useCallback(
    (permission: PermissionKey) => {
      if (!user) {
        return false;
      }
      const syncedStaff = profileStoreActions.findStaffUserByEmail(user.email);
      const effectiveRole = syncedStaff?.role ?? user.role;
      return (rolePermissionsMap[effectiveRole] ?? []).includes(permission);
    },
    [rolePermissionsMap, user],
  );

  const hasAnyPermission = useCallback(
    (permissions: readonly PermissionKey[]) => {
      if (!user) {
        return false;
      }
      const syncedStaff = profileStoreActions.findStaffUserByEmail(user.email);
      const effectiveRole = syncedStaff?.role ?? user.role;
      const assignedPermissions = rolePermissionsMap[effectiveRole] ?? [];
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
      signInWithDatabaseCredentials,
      registerDatabaseAccount,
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
      signInWithDatabaseCredentials,
      registerDatabaseAccount,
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
