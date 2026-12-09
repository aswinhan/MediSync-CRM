import {
  useCallback,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from 'react';
import {
  apiClient,
  extractApiErrorMessage,
  setCsrfToken,
  setUnauthorizedHandler,
} from '../../services/apiClient';
import {
  AuthContext,
  type AuthContextValue,
  type AuthenticatedUser,
} from './authContextStore';
import {
  mapBackendRoleToDisplayLabel,
  type PermissionKey,
} from './permissions';

export interface AuthSessionResponse {
  userId: string;
  fullName: string;
  email: string;
  roles: string[];
  permissions: string[];
  csrfToken: string;
}

function computeInitials(fullName: string, email: string): string {
  const parts = fullName.trim().split(/\s+/).filter(Boolean);
  if (parts.length >= 2) {
    return `${parts[0]?.charAt(0) ?? ''}${parts[parts.length - 1]?.charAt(0) ?? ''}`.toUpperCase();
  }
  if (parts.length === 1 && parts[0]) {
    return parts[0].slice(0, 2).toUpperCase();
  }
  return email.slice(0, 2).toUpperCase() || 'US';
}

function mapSessionResponseToUser(
  session: AuthSessionResponse,
): AuthenticatedUser {
  const primaryRole = session.roles[0] ?? 'ReadOnlyViewer';
  return {
    id: session.userId,
    userId: session.userId,
    fullName: session.fullName,
    initials: computeInitials(session.fullName, session.email),
    email: session.email,
    role: mapBackendRoleToDisplayLabel(primaryRole),
    roles: session.roles,
    permissions: session.permissions,
  };
}

export interface AuthProviderProps {
  children: ReactNode;
}

export function AuthProvider({ children }: AuthProviderProps) {
  const [user, setUser] = useState<AuthenticatedUser | null>(null);
  const [isInitializing, setIsInitializing] = useState<boolean>(true);

  const applySession = useCallback((session: AuthSessionResponse): AuthenticatedUser => {
    setCsrfToken(session.csrfToken);
    const mappedUser = mapSessionResponseToUser(session);
    setUser(mappedUser);
    return mappedUser;
  }, []);

  const refreshSession = useCallback(async () => {
    try {
      const response = await apiClient.get<AuthSessionResponse>(
        '/api/v1/auth/me',
        { skipAuthRedirect: true },
      );
      applySession(response.data);
    } catch {
      setCsrfToken(null);
      setUser(null);
    }
  }, [applySession]);

  useEffect(() => {
    setUnauthorizedHandler(() => {
      setUser(null);
    });

    let cancelled = false;

    async function hydrateSession() {
      try {
        const response = await apiClient.get<AuthSessionResponse>(
          '/api/v1/auth/me',
          { skipAuthRedirect: true },
        );
        if (!cancelled) {
          applySession(response.data);
        }
      } catch {
        if (!cancelled) {
          setCsrfToken(null);
          setUser(null);
        }
      } finally {
        if (!cancelled) {
          setIsInitializing(false);
        }
      }
    }

    void hydrateSession();

    return () => {
      cancelled = true;
      setUnauthorizedHandler(null);
    };
  }, [applySession]);

  const signInWithDatabaseCredentials = useCallback(
    async (
      email: string,
      password: string,
      rememberMe: boolean,
    ): Promise<{ ok: true } | { ok: false; errorMessage: string }> => {
      try {
        const response = await apiClient.post<AuthSessionResponse>(
          '/api/v1/auth/login',
          {
            email: email.trim(),
            password,
            rememberMe,
          },
          { skipAuthRedirect: true },
        );
        applySession(response.data);
        return { ok: true };
      } catch (error) {
        return {
          ok: false,
          errorMessage: extractApiErrorMessage(
            error,
            'Invalid work email or password.',
          ),
        };
      }
    },
    [applySession],
  );

  const registerDatabaseAccount = useCallback(
    async (
      fullName: string,
      email: string,
      password: string,
      confirmPassword: string,
    ): Promise<
      { ok: true; user: AuthenticatedUser } | { ok: false; errorMessage: string }
    > => {
      try {
        const response = await apiClient.post<AuthSessionResponse>(
          '/api/v1/auth/register',
          {
            fullName: fullName.trim(),
            email: email.trim(),
            password,
            confirmPassword,
          },
          { skipAuthRedirect: true },
        );
        const createdUser = applySession(response.data);
        return { ok: true, user: createdUser };
      } catch (error) {
        return {
          ok: false,
          errorMessage: extractApiErrorMessage(
            error,
            'Unable to create account. Check password policy requirements.',
          ),
        };
      }
    },
    [applySession],
  );

  const signOut = useCallback(async () => {
    try {
      await apiClient.post<void>('/api/v1/auth/logout', undefined, {
        skipAuthRedirect: true,
      });
    } catch {
      // Clear local client auth state regardless of network outcome.
    } finally {
      setCsrfToken(null);
      setUser(null);
    }
  }, []);

  const hasPermission = useCallback(
    (permission: PermissionKey): boolean => {
      if (!user) {
        return false;
      }
      return user.permissions.includes(permission);
    },
    [user],
  );

  const hasAnyPermission = useCallback(
    (permissions: readonly PermissionKey[]): boolean => {
      if (!user) {
        return false;
      }
      return permissions.some((permission) =>
        user.permissions.includes(permission),
      );
    },
    [user],
  );

  const value = useMemo<AuthContextValue>(
    () => ({
      isAuthenticated: user !== null,
      isInitializing,
      user,
      signInWithDatabaseCredentials,
      registerDatabaseAccount,
      refreshSession,
      signOut,
      hasPermission,
      hasAnyPermission,
    }),
    [
      user,
      isInitializing,
      signInWithDatabaseCredentials,
      registerDatabaseAccount,
      refreshSession,
      signOut,
      hasPermission,
      hasAnyPermission,
    ],
  );

  return (
    <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
  );
}
