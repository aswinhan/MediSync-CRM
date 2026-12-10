import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from 'react';
import { Moon, Sun } from 'lucide-react';

export const THEME_MODE = {
  LIGHT: 'light',
  DARK: 'dark',
} as const;

export type ThemeMode = (typeof THEME_MODE)[keyof typeof THEME_MODE];

const THEME_STORAGE_KEY = 'medisync.theme.mode.v1';
const LEGACY_APP_STORAGE_KEYS = [
  'medisync.auth.session.v2',
  'medisync.crm.profiles.v2',
  'medisync.crm.practitioner.drafts.v1',
  'medisync.crm.organization.drafts.v1',
] as const;

interface ThemeContextValue {
  theme: ThemeMode;
  isDark: boolean;
  setTheme: (nextTheme: ThemeMode) => void;
  toggleTheme: () => void;
}

const ThemeContext = createContext<ThemeContextValue | null>(null);

function readInitialTheme(): ThemeMode {
  try {
    const stored = window.localStorage.getItem(THEME_STORAGE_KEY);
    if (stored === THEME_MODE.DARK || stored === THEME_MODE.LIGHT) {
      return stored;
    }
  } catch {
    // Ignore storage read errors in restricted contexts.
  }
  return THEME_MODE.LIGHT;
}

export function ThemeProvider({ children }: { children: ReactNode }) {
  const [theme, setThemeState] = useState<ThemeMode>(() => readInitialTheme());

  useEffect(() => {
    try {
      for (const key of LEGACY_APP_STORAGE_KEYS) {
        window.localStorage.removeItem(key);
      }
    } catch {
      // Ignore storage cleanup errors in restricted contexts.
    }
  }, []);

  useEffect(() => {
    const rootElement = document.documentElement;
    if (theme === THEME_MODE.DARK) {
      rootElement.classList.add('dark');
    } else {
      rootElement.classList.remove('dark');
    }

    try {
      window.localStorage.setItem(THEME_STORAGE_KEY, theme);
    } catch {
      // Ignore storage write errors.
    }
  }, [theme]);

  const setTheme = useCallback((nextTheme: ThemeMode) => {
    setThemeState(nextTheme);
  }, []);

  const toggleTheme = useCallback(() => {
    setThemeState((previous) =>
      previous === THEME_MODE.DARK ? THEME_MODE.LIGHT : THEME_MODE.DARK,
    );
  }, []);

  const value = useMemo<ThemeContextValue>(
    () => ({
      theme,
      isDark: theme === THEME_MODE.DARK,
      setTheme,
      toggleTheme,
    }),
    [theme, setTheme, toggleTheme],
  );

  return (
    <ThemeContext.Provider value={value}>{children}</ThemeContext.Provider>
  );
}

export function useTheme(): ThemeContextValue {
  const context = useContext(ThemeContext);
  if (!context) {
    throw new Error('useTheme must be used within a ThemeProvider.');
  }
  return context;
}

export function ThemeToggleButton({
  className = '',
  onDarkHeader = false,
}: {
  className?: string;
  onDarkHeader?: boolean;
}) {
  const { isDark, toggleTheme } = useTheme();

  return (
    <button
      type="button"
      onClick={toggleTheme}
      title={isDark ? 'Switch to Light theme' : 'Switch to Dark theme'}
      aria-label={isDark ? 'Switch to Light theme' : 'Switch to Dark theme'}
      className={[
        onDarkHeader
          ? 'inline-flex items-center justify-center size-9 rounded-md border border-secondary-border bg-secondary-hover/70 text-on-secondary/85 hover:text-on-secondary hover:bg-secondary-hover transition-colors duration-150 focus:outline-none focus:ring-2 focus:ring-primary/40'
          : 'inline-flex items-center justify-center size-9 rounded-md border border-border-subtle bg-surface-input text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle transition-colors duration-150 focus:outline-none focus:ring-2 focus:ring-primary/25',
        className,
      ]
        .filter(Boolean)
        .join(' ')}
    >
      {isDark ? (
        <Sun
          className={`size-4.5 ${onDarkHeader ? 'text-amber-400' : 'text-warning'}`}
          aria-hidden="true"
        />
      ) : (
        <Moon
          className={`size-4.5 ${onDarkHeader ? 'text-indigo-300' : 'text-primary'}`}
          aria-hidden="true"
        />
      )}
    </button>
  );
}
