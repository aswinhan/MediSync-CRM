import { useState, type FormEvent } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import { z } from 'zod';
import {
  AlertCircle,
  Check,
  Eye,
  EyeOff,
  Info,
  ShieldCheck,
} from 'lucide-react';
import { ThemeToggleButton } from '../../components/theme/ThemeProvider';
import { Button, CustomCheckbox } from '../../components/ui';
import { BUTTON_VARIANT, ROUTE_PATH } from '../../types/constants';
import { useAuth } from './authContextStore';

const AUTH_TAB = {
  SIGN_IN: 'sign_in',
  CREATE_ACCOUNT: 'create_account',
} as const;

type AuthTab = (typeof AUTH_TAB)[keyof typeof AUTH_TAB];

const PASSWORD_MIN_LENGTH = 12;

const signInFormSchema = z.object({
  email: z.string().trim().email('Enter a valid work email address.'),
  password: z
    .string()
    .min(
      PASSWORD_MIN_LENGTH,
      'Password must be at least 12 characters',
    ),
});

const createAccountFormSchema = z
  .object({
    fullName: z.string().trim().min(2, 'Please enter your full name.'),
    email: z.string().trim().email('Enter a valid work email address.'),
    password: z
      .string()
      .min(
        PASSWORD_MIN_LENGTH,
        'Password must be at least 12 characters',
      ),
    confirmPassword: z
      .string()
      .min(
        PASSWORD_MIN_LENGTH,
        'Password must be at least 12 characters',
      ),
  })
  .refine((data) => data.password === data.confirmPassword, {
    message: 'Password and Confirm Password do not match.',
    path: ['confirmPassword'],
  });

interface LocationRedirectState {
  from?: string;
}

export function LoginPage() {
  const navigate = useNavigate();
  const location = useLocation();
  const {
    isAuthenticated,
    isInitializing,
    signInWithDatabaseCredentials,
    registerDatabaseAccount,
  } = useAuth();

  const redirectState = location.state as LocationRedirectState | null;
  const destinationPath =
    redirectState?.from && redirectState.from !== ROUTE_PATH.LOGIN
      ? redirectState.from
      : ROUTE_PATH.DASHBOARD;

  const [activeTab, setActiveTab] = useState<AuthTab>(AUTH_TAB.SIGN_IN);

  // Sign In form state
  const [workEmail, setWorkEmail] = useState<string>('');
  const [password, setPassword] = useState<string>('');
  const [showPassword, setShowPassword] = useState<boolean>(false);
  const [rememberMe, setRememberMe] = useState<boolean>(true);
  const [forgotPasswordSent, setForgotPasswordSent] = useState<boolean>(false);

  // Create Account form state
  const [registerFullName, setRegisterFullName] = useState<string>('');
  const [registerEmail, setRegisterEmail] = useState<string>('');
  const [registerPassword, setRegisterPassword] = useState<string>('');
  const [registerConfirmPassword, setRegisterConfirmPassword] = useState<string>('');
  const [showRegisterPassword, setShowRegisterPassword] = useState<boolean>(false);

  const [isSubmitting, setIsSubmitting] = useState<boolean>(false);
  const [authErrorMessage, setAuthErrorMessage] = useState<string>('');

  if (!isInitializing && isAuthenticated) {
    return <Navigate to={destinationPath} replace />;
  }

  function handleTabSwitch(nextTab: AuthTab) {
    setActiveTab(nextTab);
    setAuthErrorMessage('');
    setForgotPasswordSent(false);
  }

  async function handleSignInSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setForgotPasswordSent(false);
    const parsed = signInFormSchema.safeParse({ email: workEmail, password });
    if (!parsed.success) {
      setAuthErrorMessage(
        parsed.error.issues[0]?.message ??
          'Password must be at least 12 characters',
      );
      return;
    }

    setIsSubmitting(true);
    try {
      const result = await signInWithDatabaseCredentials(
        workEmail,
        password,
        rememberMe,
      );
      if (!result.ok) {
        setAuthErrorMessage(result.errorMessage);
        return;
      }
      setAuthErrorMessage('');
      navigate(destinationPath, { replace: true });
    } finally {
      setIsSubmitting(false);
    }
  }

  async function handleCreateAccountSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const parsed = createAccountFormSchema.safeParse({
      fullName: registerFullName,
      email: registerEmail,
      password: registerPassword,
      confirmPassword: registerConfirmPassword,
    });
    if (!parsed.success) {
      setAuthErrorMessage(
        parsed.error.issues[0]?.message ??
          'Password must be at least 12 characters',
      );
      return;
    }

    setIsSubmitting(true);
    try {
      const result = await registerDatabaseAccount(
        registerFullName,
        registerEmail,
        registerPassword,
        registerConfirmPassword,
      );
      if (!result.ok) {
        setAuthErrorMessage(result.errorMessage);
        return;
      }

      setAuthErrorMessage('');
      navigate(destinationPath, { replace: true });
    } finally {
      setIsSubmitting(false);
    }
  }

  return (
    <div className="min-h-screen grid grid-cols-1 lg:grid-cols-2 bg-neutral text-on-surface">
      {/* Left Panel: 30% Structural Midnight Indigo-Slate Brand Panel */}
      <aside className="bg-secondary text-on-secondary enterprise-grid-bg border-b lg:border-b-0 lg:border-r border-secondary-hover p-xl lg:p-2xl flex flex-col justify-between min-h-80 lg:min-h-screen">
        <div className="flex items-center gap-sm">
          <div className="size-10 rounded-md bg-primary flex items-center justify-center text-on-primary">
            <ShieldCheck className="size-5.5" aria-hidden="true" />
          </div>
          <div>
            <span className="font-headline text-headline-md text-on-secondary block leading-none">
              MediSync
            </span>
            <span className="font-label text-label-md text-on-secondary/70">
              CVO &amp; PSV CRM
            </span>
          </div>
        </div>

        <div className="max-w-128 my-xl flex flex-col gap-lg">
          <h1 className="font-headline text-headline-display text-on-secondary text-balance">
            MediSync Credentialing &amp; Primary Source Verification CRM
          </h1>

          <ul
            className="flex flex-col gap-md"
            aria-label="Platform capabilities"
          >
            <li className="flex items-center gap-sm">
              <span className="size-6 rounded-full bg-primary/25 border border-primary/40 text-primary-subtle flex items-center justify-center shrink-0">
                <Check className="size-4" aria-hidden="true" />
              </span>
              <span className="font-body text-body-lg text-on-secondary/90">
                Streamlined Practitioner &amp; Organization Intake
              </span>
            </li>
            <li className="flex items-center gap-sm">
              <span className="size-6 rounded-full bg-primary/25 border border-primary/40 text-primary-subtle flex items-center justify-center shrink-0">
                <Check className="size-4" aria-hidden="true" />
              </span>
              <span className="font-body text-body-lg text-on-secondary/90">
                Section-Wise Auto-Save &amp; Encrypted Document Vault
              </span>
            </li>
            <li className="flex items-center gap-sm">
              <span className="size-6 rounded-full bg-primary/25 border border-primary/40 text-primary-subtle flex items-center justify-center shrink-0">
                <Check className="size-4" aria-hidden="true" />
              </span>
              <span className="font-body text-body-lg text-on-secondary/90">
                Controlled MDHHS Salesforce Sync &amp; Audit Trail
              </span>
            </li>
          </ul>
        </div>

        <div className="pt-lg border-t border-white/10">
          <div className="inline-flex items-center gap-xs px-sm py-xs rounded-full bg-secondary-hover border border-white/10 text-label-md font-label text-on-secondary">
            <ShieldCheck className="size-4 text-success" aria-hidden="true" />
            <span>Michigan MDHHS Behavioral Health CVO &amp; PSV</span>
          </div>
        </div>
      </aside>

      {/* Right Panel: Soft Alabaster / Dark Pearl Authentication Card */}
      <main className="relative bg-neutral p-md sm:p-xl lg:p-2xl flex items-center justify-center">
        <div className="absolute top-5 right-5">
          <ThemeToggleButton />
        </div>

        <div className="w-full max-w-110 flex flex-col gap-lg">
          <div className="bg-surface border border-border rounded-xl p-lg sm:p-xl shadow-card flex flex-col gap-lg">
            {/* Clean 2-Tab Switcher: Sign In | Create Account */}
            <div
              role="tablist"
              aria-label="Authentication mode"
              className="grid grid-cols-2 p-1 rounded-lg bg-surface-input border border-border-subtle"
            >
              <button
                type="button"
                role="tab"
                aria-selected={activeTab === AUTH_TAB.SIGN_IN}
                onClick={() => handleTabSwitch(AUTH_TAB.SIGN_IN)}
                className={[
                  'h-9 rounded-md font-label text-label-lg transition-colors duration-150',
                  activeTab === AUTH_TAB.SIGN_IN
                    ? 'bg-primary text-on-primary shadow-sm'
                    : 'text-on-surface-muted hover:text-on-surface',
                ].join(' ')}
              >
                Sign In
              </button>
              <button
                type="button"
                role="tab"
                aria-selected={activeTab === AUTH_TAB.CREATE_ACCOUNT}
                onClick={() => handleTabSwitch(AUTH_TAB.CREATE_ACCOUNT)}
                className={[
                  'h-9 rounded-md font-label text-label-lg transition-colors duration-150',
                  activeTab === AUTH_TAB.CREATE_ACCOUNT
                    ? 'bg-primary text-on-primary shadow-sm'
                    : 'text-on-surface-muted hover:text-on-surface',
                ].join(' ')}
              >
                Create Account
              </button>
            </div>

            {authErrorMessage && (
              <div
                role="alert"
                className="p-md rounded-md bg-error-subtle border border-error/25 flex items-start gap-sm"
              >
                <AlertCircle
                  className="size-4.5 text-error shrink-0 mt-0.5"
                  aria-hidden="true"
                />
                <p className="font-body text-body-sm text-on-error-subtle">
                  {authErrorMessage}
                </p>
              </div>
            )}

            {forgotPasswordSent && (
              <div
                role="status"
                className="p-md rounded-md bg-tertiary-subtle border border-tertiary/25 flex items-start gap-sm"
              >
                <Info
                  className="size-4.5 text-tertiary shrink-0 mt-0.5"
                  aria-hidden="true"
                />
                <p className="font-body text-body-sm text-on-tertiary-subtle">
                  If an account matches <strong className="text-on-surface">{workEmail}</strong>, a password reset link has been queued.
                </p>
              </div>
            )}

            {activeTab === AUTH_TAB.SIGN_IN ? (
              <form
                onSubmit={handleSignInSubmit}
                className="flex flex-col gap-md"
                noValidate
              >
                <div className="flex flex-col gap-1">
                  <h2 className="font-headline text-headline-lg text-on-surface">
                    Sign in to MediSync
                  </h2>
                  <p className="font-body text-body-sm text-on-surface-muted">
                    Enter your registered work email and password.
                  </p>
                </div>

                <div className="flex flex-col gap-xs">
                  <label
                    htmlFor="signin-email"
                    className="font-label text-label-lg text-on-surface"
                  >
                    Work Email
                  </label>
                  <input
                    id="signin-email"
                    type="email"
                    autoComplete="username"
                    required
                    value={workEmail}
                    onChange={(event) => {
                      setWorkEmail(event.target.value);
                      if (authErrorMessage) {
                        setAuthErrorMessage('');
                      }
                    }}
                    placeholder="name@organization.org"
                    className="w-full h-9.5 rounded-md border border-border bg-surface-input px-3 text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                  />
                </div>

                <div className="flex flex-col gap-xs">
                  <label
                    htmlFor="signin-password"
                    className="font-label text-label-lg text-on-surface"
                  >
                    Password
                  </label>
                  <div className="relative">
                    <input
                      id="signin-password"
                      type={showPassword ? 'text' : 'password'}
                      autoComplete="current-password"
                      minLength={12}
                      required
                      value={password}
                      onChange={(event) => {
                        setPassword(event.target.value);
                        if (authErrorMessage) {
                          setAuthErrorMessage('');
                        }
                      }}
                      placeholder="Minimum 12 characters"
                      className="w-full h-9.5 rounded-md border border-border bg-surface-input pl-3 pr-10 text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                    />
                    <button
                      type="button"
                      onClick={() => setShowPassword((prev) => !prev)}
                      aria-label={showPassword ? 'Hide password' : 'Show password'}
                      className="size-8.5 rounded-md text-on-surface-muted hover:text-on-surface flex items-center justify-center absolute right-1 top-1/2 -translate-y-1/2"
                    >
                      {showPassword ? (
                        <EyeOff className="size-4.5" aria-hidden="true" />
                      ) : (
                        <Eye className="size-4.5" aria-hidden="true" />
                      )}
                    </button>
                  </div>
                </div>

                <div className="flex items-center justify-between gap-sm">
                  <label className="inline-flex items-center gap-2 font-body text-body-sm text-on-surface cursor-pointer select-none">
                    <CustomCheckbox
                      checked={rememberMe}
                      onChange={(event) => setRememberMe(event.target.checked)}
                    />
                    <span>Remember me</span>
                  </label>

                  <button
                    type="button"
                    onClick={() => setForgotPasswordSent(true)}
                    className="font-label text-label-md text-primary hover:text-primary-hover"
                  >
                    Forgot password?
                  </button>
                </div>

                <Button
                  type="submit"
                  variant={BUTTON_VARIANT.PRIMARY}
                  isLoading={isSubmitting}
                  disabled={isSubmitting}
                  className="w-full"
                >
                  Sign In
                </Button>
              </form>
            ) : (
              <form
                onSubmit={handleCreateAccountSubmit}
                className="flex flex-col gap-md"
                noValidate
              >
                <div className="flex flex-col gap-1">
                  <h2 className="font-headline text-headline-lg text-on-surface">
                    Create Staff Account
                  </h2>
                  <p className="font-body text-body-sm text-on-surface-muted">
                    Register a new database user account for MediSync CVO.
                  </p>
                </div>

                <div className="p-3 rounded-md bg-primary-subtle/70 border border-primary/25 flex items-start gap-2.5">
                  <Info
                    className="size-4.5 text-primary shrink-0 mt-0.5"
                    aria-hidden="true"
                  />
                  <p className="font-body text-body-sm text-on-primary-subtle">
                    New accounts are automatically assigned <strong>Read-Only Viewer</strong> access. Only a <strong>Super Admin</strong> can update registered user roles and permissions in <strong>Users &amp; RBAC</strong>.
                  </p>
                </div>

                <div className="flex flex-col gap-xs">
                  <label
                    htmlFor="register-fullname"
                    className="font-label text-label-lg text-on-surface"
                  >
                    Full Name
                  </label>
                  <input
                    id="register-fullname"
                    type="text"
                    required
                    value={registerFullName}
                    onChange={(event) => {
                      setRegisterFullName(event.target.value);
                      if (authErrorMessage) {
                        setAuthErrorMessage('');
                      }
                    }}
                    placeholder="Jordan Taylor"
                    className="w-full h-9.5 rounded-md border border-border bg-surface-input px-3 text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                  />
                </div>

                <div className="flex flex-col gap-xs">
                  <label
                    htmlFor="register-email"
                    className="font-label text-label-lg text-on-surface"
                  >
                    Work Email
                  </label>
                  <input
                    id="register-email"
                    type="email"
                    required
                    value={registerEmail}
                    onChange={(event) => {
                      setRegisterEmail(event.target.value);
                      if (authErrorMessage) {
                        setAuthErrorMessage('');
                      }
                    }}
                    placeholder="jordan.taylor@organization.org"
                    className="w-full h-9.5 rounded-md border border-border bg-surface-input px-3 text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                  />
                </div>

                <div className="flex flex-col gap-xs">
                  <label
                    htmlFor="register-password"
                    className="font-label text-label-lg text-on-surface"
                  >
                    Password
                  </label>
                  <div className="relative">
                    <input
                      id="register-password"
                      type={showRegisterPassword ? 'text' : 'password'}
                      autoComplete="new-password"
                      minLength={12}
                      required
                      value={registerPassword}
                      onChange={(event) => {
                        setRegisterPassword(event.target.value);
                        if (authErrorMessage) {
                          setAuthErrorMessage('');
                        }
                      }}
                      placeholder="Minimum 12 characters"
                      className="w-full h-9.5 rounded-md border border-border bg-surface-input pl-3 pr-10 text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                    />
                    <button
                      type="button"
                      onClick={() => setShowRegisterPassword((prev) => !prev)}
                      aria-label={
                        showRegisterPassword ? 'Hide password' : 'Show password'
                      }
                      className="size-8.5 rounded-md text-on-surface-muted hover:text-on-surface flex items-center justify-center absolute right-1 top-1/2 -translate-y-1/2"
                    >
                      {showRegisterPassword ? (
                        <EyeOff className="size-4.5" aria-hidden="true" />
                      ) : (
                        <Eye className="size-4.5" aria-hidden="true" />
                      )}
                    </button>
                  </div>
                  <p className="font-body text-micro text-on-surface-muted">
                    Minimum 12 characters required (matches enterprise Identity policy).
                  </p>
                </div>

                <div className="flex flex-col gap-xs">
                  <label
                    htmlFor="register-confirm-password"
                    className="font-label text-label-lg text-on-surface"
                  >
                    Confirm Password
                  </label>
                  <input
                    id="register-confirm-password"
                    type={showRegisterPassword ? 'text' : 'password'}
                    autoComplete="new-password"
                    minLength={12}
                    required
                    value={registerConfirmPassword}
                    onChange={(event) => {
                      setRegisterConfirmPassword(event.target.value);
                      if (authErrorMessage) {
                        setAuthErrorMessage('');
                      }
                    }}
                    placeholder="Minimum 12 characters"
                    className="w-full h-9.5 rounded-md border border-border bg-surface-input px-3 text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                  />
                </div>

                <Button
                  type="submit"
                  variant={BUTTON_VARIANT.PRIMARY}
                  isLoading={isSubmitting}
                  disabled={isSubmitting}
                  className="w-full"
                >
                  Create Account
                </Button>
              </form>
            )}
          </div>
        </div>
      </main>
    </div>
  );
}
